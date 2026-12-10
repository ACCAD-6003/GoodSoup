using Assets.Scripts.UI;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class HeatingDevice : MonoBehaviour
{
    public GameObject TempCanvas;
    bool cooking = false;
    bool _wasActivelyCooking = false;
    public ParticleSystem particles;
    public HeatSetting setting = HeatSetting.LOW_TEMP;
    Dictionary<HeatSetting, float> timeUnderHeat = new() {
        { HeatSetting.LOW_TEMP, 0f },
        { HeatSetting.MEDIUM_TEMP, 0f },
        { HeatSetting.HIGH_TEMP, 0f }
    };
    public TempParticleDictionary TempParticleDictionary;
    public CycleTemp ct;
    public AudioSource src;
    public AudioClip fireAlarm;
    public bool isOven = false;
    public GameObject SmokeFillRoom;
    bool notAlreadyTransitioningAway = true;

    [Header("Amber checking on her food")]
    [Tooltip("While she's up and about (not sitting), she checks on her cooking this often.")]
    [SerializeField] float checkEverySeconds = 4f;
    [Tooltip("She also checks this soon after getting up.")]
    [SerializeField] float checkAfterStandingUp = 0.75f;
    [Tooltip("1st time she finds the heat changed she's just confused. 2nd time she's annoyed by this much.")]
    [SerializeField] float meddlingAnnoyance = 0.5f;
    [Tooltip("From the 3rd time on it spooks her: this much paranoia (shares the close-call cap).")]
    [SerializeField] float meddlingParanoia = 0.75f;
    [Tooltip("How long she looks at the stove before turning the knob back, and after.")]
    [SerializeField] float lookBeforeFixing = 0.7f, lookAfterFixing = 0.45f;
    [Tooltip("Plays when she turns the knob back.")]
    [SerializeField] AudioClip knobClick;
    [Header("Cooking sound")]
    [Tooltip("Looped while cooking; louder and harsher the hotter it is.")]
    [SerializeField] AudioClip sizzle;
    [SerializeField] float sizzleVolumeLow = 0.18f, sizzleVolumeMedium = 0.32f, sizzleVolumeHigh = 0.5f;
    [SerializeField] float sizzlePitchLow = 0.85f, sizzlePitchMedium = 1f, sizzlePitchHigh = 1.2f;
    AudioSource _sizzle;
    bool _reacting;
    [Tooltip("She puts the heat back to how she had it, so burning the place down needs her sat down for a while.")]
    [SerializeField] bool amberFixesTheHeat = true;
    HeatSetting _heatAmberWants;
    float _upFor, _sinceCheck;
    Assets.Scripts.AI.AmberMount _walking;
    private void Start()
    {
        if (particles) particles.Stop();
        if (sizzle != null)
        {
            _sizzle = gameObject.AddComponent<AudioSource>();
            _sizzle.clip = sizzle; _sizzle.loop = true; _sizzle.playOnAwake = false; _sizzle.volume = 0f;
            if (src != null)
            {
                _sizzle.outputAudioMixerGroup = src.outputAudioMixerGroup;
                _sizzle.spatialBlend = src.spatialBlend; _sizzle.minDistance = src.minDistance; _sizzle.maxDistance = src.maxDistance;
                _sizzle.rolloffMode = src.rolloffMode;
            }
        }
    }

    /// <summary>The cooking sound follows the heat, so turning it up (or her turning it back down) is audible.</summary>
    void UpdateSizzle()
    {
        if (_sizzle == null) return;
        if (!cooking)
        {
            _sizzle.volume = Mathf.MoveTowards(_sizzle.volume, 0f, Time.deltaTime);
            if (_sizzle.isPlaying && _sizzle.volume <= 0f) _sizzle.Stop();
            return;
        }
        if (!_sizzle.isPlaying) _sizzle.Play();
        float vol = setting == HeatSetting.HIGH_TEMP ? sizzleVolumeHigh : setting == HeatSetting.MEDIUM_TEMP ? sizzleVolumeMedium : sizzleVolumeLow;
        float pitch = setting == HeatSetting.HIGH_TEMP ? sizzlePitchHigh : setting == HeatSetting.MEDIUM_TEMP ? sizzlePitchMedium : sizzlePitchLow;
        _sizzle.volume = Mathf.MoveTowards(_sizzle.volume, vol, Time.deltaTime * 0.8f);
        _sizzle.pitch = Mathf.MoveTowards(_sizzle.pitch, pitch, Time.deltaTime * 1.5f);
    }

    [System.Obsolete]
    void Update()
    {
        var data = StoryDatastore.Instance;
        if (data == null) return;
        bool active = data.ActivelyCooking.Value;
        // The oven cooks the souffle, the burner cooks the soup.
        bool myTurn = isOven != data.GoodSoupPuzzleSolved.Value;

        if (!cooking && active && !_wasActivelyCooking && myTurn)
        {
            // start cooking (only on the frame cooking begins, so a leftover flag can't start the wrong device)
            cooking = true;
            setting = data.HeatSetting.Value;
            TempCanvas.SetActive(true);
            particles.emissionRate = TempParticleDictionary.particleCountPerTemp[setting];
            particles.Play();
            ct.EndAction();
            ct.RefreshSprite();
            timeUnderHeat[HeatSetting.LOW_TEMP] = 0f;
            timeUnderHeat[HeatSetting.MEDIUM_TEMP] = 0f;
            timeUnderHeat[HeatSetting.HIGH_TEMP] = 0f;
            // Whatever it's on when she starts is what she wants.
            _heatAmberWants = setting;
            _upFor = 0f; _sinceCheck = 0f;
        }
        else if (cooking && (!active || !myTurn))
        {
            // stop cooking
            cooking = false;
            TempCanvas.SetActive(false);
            particles.Stop();
            ct.PutInProgress();
            // !myTurn means the souffle was abandoned because the recipe puzzle got solved: don't score it.
            if (myTurn) ScoreFood();
        }
        _wasActivelyCooking = active;
        UpdateSizzle();

        // Nothing heats up (or burns down) unless something is actually cooking.
        if (!cooking) return;

        CheckOnFood(data);

        if (data.HeatSetting.Value != setting) {
            setting = data.HeatSetting.Value;
            particles.emissionRate = TempParticleDictionary.particleCountPerTemp[setting];
        }
        timeUnderHeat[setting] += Time.deltaTime;
        if (timeUnderHeat[HeatSetting.HIGH_TEMP] > 10f && isOven && notAlreadyTransitioningAway) {
            SmokeFillRoom.SetActive(true);
            if (src && fireAlarm) src.PlayOneShot(fireAlarm);
            notAlreadyTransitioningAway = false;
            UIManager.Instance.DisplaySimpleBubbleForSeconds(UIElements.BubbleIcon.OK_IM_COMING, 4f);
            StartCoroutine(TransitionAway());
        }
    }

    void ScoreFood()
    {
        HeatSetting settingWithMostTimeSpentOnIt = HeatSetting.LOW_TEMP;
        float mostTimeSpent = -1f;
        foreach (var heatSetting in timeUnderHeat) {
            if (heatSetting.Value > mostTimeSpent) {
                settingWithMostTimeSpentOnIt = heatSetting.Key;
                mostTimeSpent = heatSetting.Value;
            }
        }
        switch (settingWithMostTimeSpentOnIt)
        {
            case HeatSetting.HIGH_TEMP:
            case HeatSetting.MEDIUM_TEMP:
                StoryDatastore.Instance.FoodQuality.Value -= mostTimeSpent;
                break;
            case HeatSetting.LOW_TEMP:
                StoryDatastore.Instance.FoodQuality.Value += 5f;
                break;
        }
    }

    /// <summary>
    /// While Amber is on her feet she keeps half an eye on her cooking. If the heat isn't how she left it,
    /// she stops, looks at the stove, reacts and turns it back. Sitting down is the player's window.
    /// </summary>
    void CheckOnFood(StoryDatastore data)
    {
        if (!notAlreadyTransitioningAway || _reacting) return;
        if (_walking == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player) _walking = player.GetComponent<Assets.Scripts.AI.AmberMount>();
            if (_walking == null) return;
        }
        if (!_walking.IsShowing) { _upFor = 0f; _sinceCheck = 0f; return; }
        float before = _upFor;
        _upFor += Time.deltaTime;
        _sinceCheck += Time.deltaTime;
        bool justGotUp = before < checkAfterStandingUp && _upFor >= checkAfterStandingUp;
        if (!justGotUp && _sinceCheck < checkEverySeconds) return;
        _sinceCheck = 0f;
        if (data.HeatSetting.Value == _heatAmberWants) return;
        Debug.Log($"Amber checked on the {(isOven ? "oven" : "stove")}: heat is {data.HeatSetting.Value}, she had it on {_heatAmberWants}");
        StartCoroutine(NoticeMeddling(data));
    }

    static UIElements.BubbleIcon ConfusedIcon(HeatSetting found) => found switch
    {
        HeatSetting.HIGH_TEMP => UIElements.BubbleIcon.CONFUSED_HIGH_HEAT,
        HeatSetting.MEDIUM_TEMP => UIElements.BubbleIcon.CONFUSED_MEDIUM_HEAT,
        _ => UIElements.BubbleIcon.CONFUSED_LOW_HEAT,
    };

    /// <summary>
    /// She stops, turns to the stove, reacts, and turns the knob back with a click. The reaction escalates:
    /// confused the first time, annoyed the second, spooked from then on.
    /// </summary>
    IEnumerator NoticeMeddling(StoryDatastore data)
    {
        _reacting = true;
        HeatSetting found = data.HeatSetting.Value;
        // Hold her routine and her walk for the beat.
        var tree = FindObjectOfType<BehaviorTree.Tree>();
        bool pausedTree = tree != null && tree.enabled;
        if (pausedTree) tree.enabled = false;
        var grid = FindObjectOfType<grid_manager>();
        GridCharacter ch = grid != null ? grid.char_s : null;
        bool pausedWalk = ch != null && ch.enabled;
        if (pausedWalk) ch.enabled = false;
        Quaternion facingBefore = ch != null && ch.tr_body != null ? ch.tr_body.rotation : Quaternion.identity;
        if (ch != null && ch.tr_body != null)
        {
            Vector3 toStove = transform.position - ch.tr_body.position; toStove.y = 0f;
            if (toStove.sqrMagnitude > 0.0001f) ch.SetArbitraryRot(toStove.normalized);
        }

        int times = ++data.StoveMeddlingNoticed;
        var ui = UIManager.Instance;
        if (times == 1)
        {
            if (ui != null) ui.DisplayQuickReaction(ConfusedIcon(found), lookBeforeFixing + lookAfterFixing + 0.6f);
        }
        else if (times == 2)
        {
            if (ui != null) ui.DisplayQuickReaction(UIElements.BubbleIcon.ANNOYANCE, lookBeforeFixing + lookAfterFixing + 0.6f);
            data.Annoyance.Value += meddlingAnnoyance;
        }
        else
        {
            var oi = FindObjectOfType<ObjectInteraction>();
            if (oi) oi.Spook(this, meddlingParanoia, "found the heat changed again");
        }

        yield return new WaitForSeconds(lookBeforeFixing);
        if (amberFixesTheHeat && notAlreadyTransitioningAway && cooking && data.HeatSetting.Value != _heatAmberWants)
        {
            data.HeatSetting.Value = _heatAmberWants;
            if (ct) ct.RefreshSprite();
            var clickFrom = src != null ? src : _sizzle;
            if (clickFrom != null && knobClick != null) clickFrom.PlayOneShot(knobClick);
        }
        yield return new WaitForSeconds(lookAfterFixing);

        // Back to what she was doing (unless the fire ending has taken over).
        if (ch != null)
        {
            if (!ch.moving && ch.tr_body != null) ch.tr_body.rotation = facingBefore;
            if (pausedWalk) ch.enabled = true;
        }
        if (pausedTree && tree != null && notAlreadyTransitioningAway) tree.enabled = true;
        _sinceCheck = 0f;
        _reacting = false;
    }

    IEnumerator TransitionAway() {
        StoryDatastore.Instance.ChosenEnding.Value = Ending.BURNT_DOWN;
        // Stop Amber's routine so she can't walk out and unload the kitchen (and this coroutine) mid-fire.
        var tree = FindObjectOfType<BehaviorTree.Tree>();
        if (tree) tree.enabled = false;
        yield return new WaitForSeconds(5f);
        ScreenFader.LoadScene("Endings");
    }
}
