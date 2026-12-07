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
    private void Start()
    {
        if (particles) particles.Stop();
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

        // Nothing heats up (or burns down) unless something is actually cooking.
        if (!cooking) return;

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

    IEnumerator TransitionAway() {
        StoryDatastore.Instance.ChosenEnding.Value = Ending.BURNT_DOWN;
        // Stop Amber's routine so she can't walk out and unload the kitchen (and this coroutine) mid-fire.
        var tree = FindObjectOfType<BehaviorTree.Tree>();
        if (tree) tree.enabled = false;
        yield return new WaitForSeconds(5f);
        SceneManager.LoadScene("Endings");
    }
}
