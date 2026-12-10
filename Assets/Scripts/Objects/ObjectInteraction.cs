using Assets.Scripts.Objects.Interactions;
using Assets.Scripts.UI;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using static UnityEngine.InputSystem.InputAction;

public class ObjectInteraction : MonoBehaviour
{
    [SerializeField]
    public Transform Amber;

    [SerializeField]
    float amberSightAngle = 40;

    [SerializeField]
    AudioSource playerInteractSoundSource;

    [SerializeField]
    AudioClip playerInteractBlip;

    public bool PopUpOpened = false;
    #nullable enable

    float searchDistance = 100f;

    private System.Action<CallbackContext> interactAction;
    private Outline? _hovered;
    private bool _hoveredBlocked;
    private Color _hoveredColor;
    private float _hoveredWidth;
    private bool _overUI;
    private bool coolingDownClickAction = false;

    private GhostInput interactions;
    /// <summary>When the player last clicked in the room (the wake-up nudge waits for them to stall).</summary>
    public static float LastPlayerClickTime;

    public bool IsInAmberSightlines(InteractableObject o) => o != null && IsInAmberSightlines(o.transform.position);

    /// <summary>
    /// The very start: Amber is fast asleep in bed and isn't watching anything, so she has no view cone and
    /// nothing is blocked. She wakes when the alarm gets her up, a book hits the floor, or the sun comes in.
    /// </summary>
    public static bool AmberAsleepInBed
    {
        get
        {
            var data = StoryDatastore.Instance;
            if (data == null || data.CurrentGamePhase.Value != GamePhase.TUTORIAL_BEDROOM) return false;
            if (data.AmberOutOfBed.Value || data.AnyBookDropped.Value || data.CurtainsOpen.Value) return false;
            return UIManager.Instance != null && UIManager.Instance.IsShowing(UIElements.BubbleIcon.SLEEPING);
        }
    }

    public bool IsInAmberSightlines(Vector3 point)
    {
        if (Amber == null || AmberAsleepInBed) return false;
        var cone = Amber.gameObject.GetComponentInChildren<FuckedUpLightCone>();
        if (cone == null) return false;
        Transform viewCone = cone.transform;

        Vector3 amberFacing = -viewCone.forward;
        Vector3 fromAmberToObject = point - viewCone.position;

        float angle = Vector3.Angle(amberFacing, fromAmberToObject);

        return angle < amberSightAngle;
    }

    bool CanInteractWith(InteractableObject o)
    {
        if (o == null || o.PlayerInteraction == null || PopUpOpened || PauseScreen.Paused || TeachingMoment.Showing)
        {
            return false;
        }
        return (!o.PlayerInteraction.IsInProgress && !IsInAmberSightlines(o)) || o.CanInteractWhileAmberLooking || o.TryGetComponent(out PopUp _)
            || (CanRingLocked(o) && !IsInAmberSightlines(o));
    }

    /// <summary>A clock whose interaction is locked (she isn't sitting by it) can still be set ringing.</summary>
    static bool CanRingLocked(InteractableObject o) =>
        o.PlayerInteraction.IsInProgress && o.TryGetComponent(out RingingClock clock) && clock.CanRingWhileLocked;

    /// <summary>True when the only thing stopping the player is that Amber can see the object.</summary>
    bool IsBlockedBySight(InteractableObject o)
    {
        if (o == null || o.PlayerInteraction == null || PopUpOpened || PauseScreen.Paused || TeachingMoment.Showing) return false;
        if (o.CanInteractWhileAmberLooking || o.TryGetComponent(out PopUp _)) return false;
        return !o.PlayerInteraction.IsInProgress && IsInAmberSightlines(o);
    }

    InteractableObject? GetTarget()
    {
        if (Camera.main == null) return null;
        Ray mouseTarget = Camera.main.ScreenPointToRay(Input.mousePosition);

        bool didHit = Physics.Raycast(mouseTarget, out RaycastHit hitInfo, searchDistance, ~(1<<8));

        if (!didHit)
        {
            return null;
        }

        return hitInfo.transform.GetComponentInParent<InteractableObject>();
    }

    void TurnOffOutlines()
    {
        foreach (Outline o in FindObjectsOfType<Outline>()) {
            o.enabled = false;
        }
    }

    void Awake()
    {
        if (Amber == null)
        {
            var amber = GameObject.FindGameObjectWithTag("Body");
            if (amber != null) {
                Amber = amber.transform;
            }
        }
        TurnOffOutlines();
        // Amber's interactions use the same pop as the player's clicks.
        InteractionPunch.Frames = punchFrames;
        InteractionPunch.FrameTime = punchFrameTime;
        InteractionPunch.Host = this;
    }

    private void Start()
    {
        interactions = new();

        interactAction = (CallbackContext c) =>
        {
            if (!_overUI) LastPlayerClickTime = Time.time;
            InteractableObject targettedObject = _overUI ? null : GetTarget();

            if (targettedObject != null && CanInteractWith(targettedObject) && !coolingDownClickAction)
            {
                coolingDownClickAction = true;
                UseAsPlayer(targettedObject);
                // A little random pitch so repeated clicks don't sound identical.
                playerInteractSoundSource.pitch = Random.Range(1f - blipPitchVariation, 1f + blipPitchVariation);
                playerInteractSoundSource.PlayOneShot(playerInteractBlip);
                if (targettedObject != null) InteractionPunch.Play(targettedObject.transform, this);
                StartCoroutine(AllowClicking());
            }
            else if (targettedObject != null && !coolingDownClickAction && IsBlockedBySight(targettedObject))
            {
                // She's looking: say "no" instead of silently ignoring the click.
                coolingDownClickAction = true;
                playerInteractSoundSource.pitch = deniedBlipPitch;
                playerInteractSoundSource.PlayOneShot(playerInteractBlip, deniedBlipVolume);
                GhostHand.Wiggle(0.25f);
                StartCoroutine(AllowClicking());
                // The first time, explain why (pauses the game until they press OK).
                TeachingMoment.ShowOnce("blocked-by-sight", targettedObject, "SHE'S WATCHING!",
                    "YOU CAN'T MESS WITH THINGS WHILE AMBER IS LOOKING AT THEM.\nWAIT FOR HER TO LOOK AWAY, THEN TRY AGAIN.");
            }
        };

        interactions.Interactions.Interact.performed += interactAction;

        interactions.Interactions.Enable();
    }
    // Polled every frame (not on mouse-move events) so the outline also updates when Amber turns
    // towards an object, an action starts, or a pop-up opens while the mouse is still.
    private void Update()
    {
        _overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        InteractableObject? target = (_overUI || PopUpOpened || PauseScreen.Paused) ? null : GetTarget();
        bool can = target != null && CanInteractWith(target);
        // Things she is looking at still get an outline, dimmer and tinted, so they read as "not right now".
        bool blocked = target != null && !can && IsBlockedBySight(target);
        Outline? want = (target != null && (can || blocked)) ? target.GetComponent<Outline>() : null;
        // The pixel-art outline (ProPixelizer's own outline colour) is what actually shows on screen; the Outline
        // component's extra pass barely does under the pixel effect. White = go ahead, tinted = she's watching.
        // (A teaching moment owns the outline while it's up; pick up again afterwards.)
        if (TeachingMoment.Showing) { _tintedRenderers.Clear(); _tinted = null; }
        else TintPixelOutline((target != null && (can || blocked)) ? target : null, blocked ? blockedOutlineColor : Color.white);
        if (want != _hovered)
        {
            ClearHover();
            _hovered = want;
            if (_hovered != null)
            {
                _hoveredColor = _hovered.OutlineColor;
                _hoveredWidth = _hovered.OutlineWidth;
                _hovered.enabled = true;
            }
        }
        if (_hovered != null && blocked != _hoveredBlocked)
        {
            _hoveredBlocked = blocked;
            _hovered.OutlineColor = blocked ? blockedOutlineColor : _hoveredColor;
            _hovered.OutlineWidth = blocked ? _hoveredWidth * blockedOutlineWidthScale : _hoveredWidth;
        }
    }
    static readonly int PixelOutlineColorId = Shader.PropertyToID("_OutlineColor");
    InteractableObject _tinted;
    Color _tint;
    readonly List<Renderer> _tintedRenderers = new List<Renderer>();
    MaterialPropertyBlock _tintBlock;

    void TintPixelOutline(InteractableObject target, Color colour)
    {
        if (target == _tinted && colour == _tint) return;
        _tintBlock ??= new MaterialPropertyBlock();
        // Put the last one back to its own outline colour.
        foreach (var r in _tintedRenderers)
        {
            if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(PixelOutlineColorId)) continue;
            r.GetPropertyBlock(_tintBlock);
            _tintBlock.SetColor(PixelOutlineColorId, r.sharedMaterial.GetColor(PixelOutlineColorId));
            r.SetPropertyBlock(_tintBlock);
        }
        _tintedRenderers.Clear();
        _tinted = target;
        _tint = colour;
        if (target == null) return;
        foreach (var r in target.GetComponentsInChildren<Renderer>())
        {
            if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(PixelOutlineColorId)) continue;
            r.GetPropertyBlock(_tintBlock);
            _tintBlock.SetColor(PixelOutlineColorId, colour);
            r.SetPropertyBlock(_tintBlock);
            _tintedRenderers.Add(r);
        }
    }

    void ClearHover()
    {
        if (_hovered == null) return;
        if (_hoveredBlocked)
        {
            _hovered.OutlineColor = _hoveredColor;
            _hovered.OutlineWidth = _hoveredWidth;
        }
        _hovered.enabled = false;
        _hovered = null;
        _hoveredBlocked = false;
    }

    // ---- Click feel ---------------------------------------------------------------------------------
    [Header("Click feel")]
    [Tooltip("Random pitch range on the interaction blip (0.05 = plus or minus 5%).")]
    [SerializeField] float blipPitchVariation = 0.06f;
    [Tooltip("Pitch and volume of the blip when a click is refused because Amber is looking.")]
    [SerializeField] float deniedBlipPitch = 0.6f;
    [SerializeField] float deniedBlipVolume = 0.6f;
    [Tooltip("Outline colour for objects Amber is currently looking at.")]
    [SerializeField] Color blockedOutlineColor = new Color(0.85f, 0.35f, 0.4f, 1f);
    [SerializeField] float blockedOutlineWidthScale = 0.6f;
    [Tooltip("Sizes an object steps through when the player uses it (1 = normal). Empty = no pop.")]
    [SerializeField] float[] punchFrames = { 1.08f, 1.03f, 0.97f };
    [SerializeField] float punchFrameTime = 0.05f;

    /// <summary>Plays the interaction blip at a given pitch, for other bits of UI that want the same sound.</summary>
    public void PlayBlip(float pitch, float volume = 1f)
    {
        if (playerInteractSoundSource == null || playerInteractBlip == null) return;
        playerInteractSoundSource.pitch = pitch;
        playerInteractSoundSource.PlayOneShot(playerInteractBlip, volume);
    }

    // ---- Close calls --------------------------------------------------------------------------------
    // Amber gets a little paranoid when she catches the player at it. Each interaction says what counts
    // (Interaction.CloseCall): most only if she sees the thing actually moving (a bounce, a falling book, a
    // shirt or curtain mid-swap); a few obvious ones (the mirror) also if she sees them changed shortly after;
    // instant shuffles (MoveObject) and subtle ones (radiator, stove dial, fans) never. Loud things (the
    // alarm clock) are heard from anywhere once she's awake. Things she finds changed later are free (that is
    // the game), and the total is capped per run so it can nudge the paranoid ending but never decide it.
    [Header("Close calls (Amber catches something just after you touched it)")]
    [Tooltip("Paranoia added per close call.")]
    [SerializeField] float closeCallParanoia = 0.75f;
    [Tooltip("Paranoia added when she hears something loud go off (the alarm clock) while she's awake.")]
    [SerializeField] float heardItParanoia = 1.5f;
    [Tooltip("How long her startled bubble stays up. Kept short so it reads as a flinch, not a punishment.")]
    [SerializeField] float closeCallBubbleSeconds = 0.8f;
    [Tooltip("Most paranoia a whole run can gain from close calls. The paranoid ending needs 12 for five stars; scripted moments give 3 each.")]
    [SerializeField] float closeCallParanoiaCap = 4.5f;
    [Tooltip("For changes she can notice after the fact (the mirror): how long after it settles she can still catch it.")]
    [SerializeField] float closeCallGraceSeconds = 2.5f;
    [Tooltip("Longest an action is watched for, so endless or toggled actions don't count forever.")]
    [SerializeField] float closeCallMaxWatchSeconds = 8f;
    [Tooltip("The same object can't cause another close call for this long.")]
    [SerializeField] float closeCallObjectCooldown = 45f;

    private readonly Dictionary<InteractableObject, float> _lastCloseCall = new Dictionary<InteractableObject, float>();

    // What each recently touched object looked like before the player started on it (i.e. how Amber last saw
    // it), and how many close-call watchers are currently following it.
    private readonly Dictionary<InteractableObject, string> _asLastSeen = new Dictionary<InteractableObject, string>();
    private readonly Dictionary<InteractableObject, int> _watchers = new Dictionary<InteractableObject, int>();

    /// <summary>Called just before the player changes something: note its state if it isn't already noted.</summary>
    void RememberHowAmberLastSawIt(InteractableObject o)
    {
        if (o == null) return;
        // Keep the existing note only while something is still watching the object; otherwise it is out of date.
        if (_asLastSeen.ContainsKey(o) && _watchers.ContainsKey(o)) return;
        _asLastSeen[o] = Fingerprint(o);
    }

    /// <summary>The player uses an object: do it, and work out whether Amber caught them at it.</summary>
    public void UseAsPlayer(InteractableObject o)
    {
        if (o == null || o.PlayerInteraction == null) return;
        // Clocks ring until she turns them off; that annoys her rather than scaring her, so no "heard it".
        if (o.TryGetComponent(out RingingClock clock) && clock.isActiveAndEnabled)
        {
            if (CanRingLocked(o)) { clock.Ring(); return; }
            bool answers = clock.CanRingWhileLocked || clock.IsRinging;
            RememberHowAmberLastSawIt(o);
            if (clock.HasLinkedMove) clock.GhostSwitchingOff();
            o.PlayerInteraction.StartAction();
            if (answers)
            {
                // She's going to come over and look at it anyway: the hop isn't a close call.
                if (!clock.HasLinkedMove) clock.Ring();
                return;
            }
            // She can't come and turn it off (the morning wake-up, or bedtime): just one ring. Awake, it
            // still annoys her; asleep, it's the alarm doing its job.
            if (UIManager.Instance == null || !UIManager.Instance.IsShowing(UIElements.BubbleIcon.SLEEPING)) clock.AnnoyedFromAfar();
            StartCoroutine(WatchForCloseCall(o));
            return;
        }
        RememberHowAmberLastSawIt(o);
        var visibleBefore = WatchesInstantSwap(o) ? SnapshotVisibility(o.gameObject.scene) : null;
        o.PlayerInteraction.StartAction();
        if (visibleBefore != null) CheckSwapInSight(o, visibleBefore);
        // Heard first: if she hears it, that is the reaction, and the cooldown stops a second one when she looks.
        CheckIfAmberHeardIt(o);
        StartCoroutine(WatchForCloseCall(o));
    }

    bool WatchesInstantSwap(InteractableObject o)
    {
        var data = StoryDatastore.Instance;
        if (data == null || o == null || o.PlayerInteraction == null) return false;
        if (data.CurrentGamePhase.Value == GamePhase.TUTORIAL_BEDROOM) return false;
        if (o.CanInteractWhileAmberLooking || o.TryGetComponent(out PopUp _)) return false;
        if (o.PlayerInteraction.CloseCall != Interaction.CloseCallRule.AppearsInSight) return false;
        if (Amber == null || !Amber.gameObject.activeInHierarchy) return false;
        return !(_lastCloseCall.TryGetValue(o, out float last) && Time.time - last < closeCallObjectCooldown);
    }

    /// <summary>The first close call: let her yelp first, then pause and explain.</summary>
    IEnumerator TeachCloseCall(UnityEngine.Object what, bool heard)
    {
        if (TeachingMoment.Seen("close-call")) yield break;
        yield return new WaitForSecondsRealtime(0.7f);
        if (heard)
            TeachingMoment.ShowOnce("close-call", what, "SHE HEARD THAT!",
                "AMBER GETS SPOOKED WHEN THINGS HAPPEN RIGHT UNDER HER NOSE.", centred: true);
        else
            TeachingMoment.ShowOnce("close-call", what, "SHE SAW THAT!",
                "AMBER GETS SPOOKED WHEN THINGS MOVE RIGHT IN FRONT OF HER.", centred: true);
    }

    /// <summary>Which renderers in the room are showing right now, and where.</summary>
    Dictionary<Renderer, Bounds> SnapshotVisibility(UnityEngine.SceneManagement.Scene scene)
    {
        var shown = new Dictionary<Renderer, Bounds>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            if (r.gameObject.scene != scene || r is ParticleSystemRenderer) continue;
            if (r.enabled && r.gameObject.activeInHierarchy) shown[r] = r.bounds;
        }
        return shown;
    }

    /// <summary>
    /// An instant swap just happened. If anything popped into or out of view inside Amber's line of sight
    /// (a shirt landing on the bed she's looking at), she saw it happen.
    /// </summary>
    void CheckSwapInSight(InteractableObject o, Dictionary<Renderer, Bounds> before)
    {
        var after = SnapshotVisibility(o.gameObject.scene);
        Renderer seen = null;
        foreach (var kv in after)
            if (!before.ContainsKey(kv.Key) && IsInAmberSightlines(kv.Value.center)) { seen = kv.Key; break; }
        if (seen == null)
            foreach (var kv in before)
                if (!after.ContainsKey(kv.Key) && IsInAmberSightlines(kv.Value.center)) { seen = kv.Key; break; }
        if (seen == null) return;
        _lastCloseCall[o] = Time.time;
        Spook(o, closeCallParanoia, "saw " + seen.name + (after.ContainsKey(seen) ? " appear" : " vanish"), true);
    }

    /// <summary>The player set off something loud. If Amber is here and awake, she hears it wherever she's looking.</summary>
    void CheckIfAmberHeardIt(InteractableObject o)
    {
        var data = StoryDatastore.Instance;
        if (data == null || o == null || o.PlayerInteraction == null || !o.PlayerInteraction.amberHearsIt) return;
        if (Amber == null || !Amber.gameObject.activeInHierarchy) return;
        // Asleep, this is just the alarm doing its job (it's what wakes her up).
        if (UIManager.Instance != null && UIManager.Instance.IsShowing(UIElements.BubbleIcon.SLEEPING)) return;
        if (_lastCloseCall.TryGetValue(o, out float last) && Time.time - last < closeCallObjectCooldown) return;
        _lastCloseCall[o] = Time.time;
        Spook(o, heardItParanoia, "heard", true);
    }

    /// <summary>Amber notices something off (a close call, or meddling found some other way).</summary>
    public void Spook(UnityEngine.Object what, float amount, string how) => Spook(what, amount, how, false);

    /// <summary>Paranoia from Amber catching something. <paramref name="closeCall"/>: one of the player's own
    /// actions (seen or heard); the first of those pauses to explain the mechanic.</summary>
    void Spook(UnityEngine.Object what, float amount, string how, bool closeCall)
    {
        var data = StoryDatastore.Instance;
        if (data == null) return;
        float room = closeCallParanoiaCap - data.CloseCallParanoiaGiven;
        float gain = Mathf.Min(amount, room);
        if (gain <= 0f) return;
        data.CloseCallParanoiaGiven += gain;
        data.Paranoia.Value += gain;
        // If she is already mid-gasp from something else, the paranoia still counts but she
        // doesn't yelp and jolt a second time.
        bool alreadyReacting = UIManager.Instance != null && UIManager.Instance.JustReacted(UIElements.BubbleIcon.PARANOID);
        // A small icon of what set her off (a sound wave if she only heard it), so "paranoid" has a cause.
        var accent = how == "heard" ? ReactionAccents.Get("sound") : ReactionAccents.For(what);
        if (UIManager.Instance != null) UIManager.Instance.DisplayQuickReaction(UIElements.BubbleIcon.PARANOID, closeCallBubbleSeconds, accent);
        var shake = FindObjectOfType<CameraShake>();
        if (shake != null && !alreadyReacting) shake.ShakeCamera(0.12f, 0.03f);
        Debug.Log($"Close call ({how}) on {(what ? what.name : "?")}: paranoia +{gain} (now {data.Paranoia.Value}, {data.CloseCallParanoiaGiven}/{closeCallParanoiaCap} from close calls)");
        if (closeCall) StartCoroutine(TeachCloseCall(what, how == "heard"));
    }

    /// <summary>
    /// What Amber would actually notice about an object: which parts are showing and what they are made of,
    /// plus any state that isn't visible on the object itself. Positions and sizes are left out on purpose:
    /// things wobbling, hopping or being nudged over don't count, only the object looking plainly different.
    /// </summary>
    string Fingerprint(InteractableObject o)
    {
        var text = new System.Text.StringBuilder();
        foreach (Interaction interaction in o.GetComponents<Interaction>()) text.Append(interaction.HiddenState).Append('|');
        foreach (Transform part in o.GetComponentsInChildren<Transform>(true))
        {
            text.Append(part.gameObject.activeSelf ? '1' : '0');
            if (part.TryGetComponent(out Renderer renderer))
            {
                text.Append(renderer.enabled ? 'R' : 'r');
                foreach (Material material in renderer.sharedMaterials)
                {
                    // Hover outlines come and go with the mouse, and are not part of the object.
                    if (material == null || material.name.StartsWith("Outline")) continue;
                    text.Append(material.name.Replace(" (Instance)", ""));
                    if (material.HasProperty(BaseColorId))
                    {
                        Color c = material.GetColor(BaseColorId);
                        text.Append(Mathf.RoundToInt(c.r * 20f)).Append(Mathf.RoundToInt(c.g * 20f)).Append(Mathf.RoundToInt(c.b * 20f));
                    }
                    text.Append('/');
                }
            }
            text.Append('\n');
        }
        return text.ToString();
    }
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    IEnumerator WatchForCloseCall(InteractableObject o)
    {
        var data = StoryDatastore.Instance;
        if (data == null || o == null) yield break;
        // Not while she is being introduced, and not for things that are meant to be used in front of her.
        if (data.CurrentGamePhase.Value == GamePhase.TUTORIAL_BEDROOM) yield break;
        if (o.CanInteractWhileAmberLooking || o.TryGetComponent(out PopUp _)) yield break;
        Interaction action = o.PlayerInteraction;
        if (action == null) yield break;
        var rule = action.CloseCall;
        // Instant swaps are judged the moment they happen (CheckSwapInSight).
        if (rule == Interaction.CloseCallRule.Never || rule == Interaction.CloseCallRule.AppearsInSight) yield break;
        if (_lastCloseCall.TryGetValue(o, out float last) && Time.time - last < closeCallObjectCooldown) yield break;

        float watched = 0f, sinceStopped = 0f;
        _watchers.TryGetValue(o, out int watching);
        _watchers[o] = watching + 1;
        while (watched < closeCallMaxWatchSeconds)
        {
            if (o == null || action == null) break;
            bool moving = action.IsVisiblyMoving;
            if (!moving)
            {
                // Things she has to see in motion are safe once they've settled.
                if (rule == Interaction.CloseCallRule.SeenMoving) break;
                sinceStopped += Time.deltaTime;
                if (sinceStopped >= closeCallGraceSeconds) break;
            }
            if (IsInAmberSightlines(o))
            {
                if (moving)
                {
                    _asLastSeen.Remove(o);
                    _lastCloseCall[o] = Time.time;
                    Spook(o, closeCallParanoia, "seen it move", true);
                    break;
                }
                // Settled, but changed: does it look different from how she last saw it?
                bool hadBaseline = _asLastSeen.TryGetValue(o, out string asLastSeen);
                _asLastSeen.Remove(o);
                // Another click's watcher already dealt with this look.
                if (!hadBaseline) break;
                if (asLastSeen == Fingerprint(o))
                {
                    Debug.Log($"Close call on {o.name} avoided: it looks how she last saw it.");
                    break;
                }
                _lastCloseCall[o] = Time.time;
                Spook(o, closeCallParanoia, "seen it changed", true);
                break;
            }
            watched += Time.deltaTime;
            yield return null;
        }
        if (o != null && _watchers.TryGetValue(o, out int left))
        {
            if (left <= 1)
            {
                // Nobody is watching this object any more, so the remembered state is no longer trustworthy.
                _watchers.Remove(o);
                _asLastSeen.Remove(o);
            }
            else _watchers[o] = left - 1;
        }
    }

    IEnumerator AllowClicking() {
        yield return new WaitForSecondsRealtime(0.05f);
        coolingDownClickAction = false;
    }
    private void OnDestroy()
    {
        if (interactions == null) return;
        interactions.Interactions.Interact.performed -= interactAction;
        
        interactions.Interactions.Disable();
        interactions.Dispose();
    }
}
