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

    public bool IsInAmberSightlines(InteractableObject o)
    {
        if (Amber == null || o == null) return false;
        var cone = Amber.gameObject.GetComponentInChildren<FuckedUpLightCone>();
        if (cone == null) return false;
        Transform viewCone = cone.transform;

        Vector3 amberFacing = -viewCone.forward;
        Vector3 fromAmberToObject = o.transform.position - viewCone.position;

        float angle = Vector3.Angle(amberFacing, fromAmberToObject);

        return angle < amberSightAngle;
    }

    bool CanInteractWith(InteractableObject o)
    {
        if (o == null || o.PlayerInteraction == null || PopUpOpened || PauseScreen.Paused)
        {
            return false;
        }
        return (!o.PlayerInteraction.IsInProgress && !IsInAmberSightlines(o)) || o.CanInteractWhileAmberLooking || o.TryGetComponent(out PopUp _);
    }

    /// <summary>True when the only thing stopping the player is that Amber can see the object.</summary>
    bool IsBlockedBySight(InteractableObject o)
    {
        if (o == null || o.PlayerInteraction == null || PopUpOpened || PauseScreen.Paused) return false;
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
    }
    
    private void Start()
    {
        interactions = new();

        interactAction = (CallbackContext c) =>
        {
            InteractableObject targettedObject = _overUI ? null : GetTarget();

            if (targettedObject != null && CanInteractWith(targettedObject) && !coolingDownClickAction)
            {
                coolingDownClickAction = true;
                RememberHowAmberLastSawIt(targettedObject);
                targettedObject.PlayerInteraction.StartAction();
                StartCoroutine(WatchForCloseCall(targettedObject));
                // A little random pitch so repeated clicks don't sound identical.
                playerInteractSoundSource.pitch = Random.Range(1f - blipPitchVariation, 1f + blipPitchVariation);
                playerInteractSoundSource.PlayOneShot(playerInteractBlip);
                if (targettedObject != null) StartCoroutine(Punch(targettedObject.transform));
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

    private readonly HashSet<Transform> _punching = new HashSet<Transform>();

    /// <summary>Plays the interaction blip at a given pitch, for other bits of UI that want the same sound.</summary>
    public void PlayBlip(float pitch, float volume = 1f)
    {
        if (playerInteractSoundSource == null || playerInteractBlip == null) return;
        playerInteractSoundSource.pitch = pitch;
        playerInteractSoundSource.PlayOneShot(playerInteractBlip, volume);
    }

    /// <summary>A few held frames of scale, stop-motion style, so a click visibly lands on the object.</summary>
    IEnumerator Punch(Transform target)
    {
        if (punchFrames == null || punchFrames.Length == 0 || !_punching.Add(target)) yield break;
        Vector3 restingScale = target.localScale;
        foreach (float size in punchFrames)
        {
            if (target == null) break;
            target.localScale = restingScale * size;
            yield return new WaitForSecondsRealtime(punchFrameTime);
        }
        if (target != null) target.localScale = restingScale;
        _punching.Remove(target);
    }
    // ---- Close calls --------------------------------------------------------------------------------
    // Amber gets a little paranoid when she catches something the player just touched: it is still
    // mid-action, or only just finished, when it comes into her view. Things she finds changed later
    // are free (that is the game), and the total from this is capped per run so it can nudge the
    // paranoid ending but never decide it on its own. The big scripted moments are separate and unchanged.
    [Header("Close calls (Amber catches something just after you touched it)")]
    [Tooltip("Paranoia added per close call.")]
    [SerializeField] float closeCallParanoia = 0.75f;
    [Tooltip("Most paranoia a whole run can gain from close calls. The paranoid ending needs 12 for five stars; scripted moments give 3 each.")]
    [SerializeField] float closeCallParanoiaCap = 4.5f;
    [Tooltip("How long after an action finishes it can still be caught.")]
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

    /// <summary>
    /// A description of how an object currently looks: which parts are showing, where they are, and what
    /// they are made of. Two equal fingerprints mean Amber could not tell the difference.
    /// </summary>
    string Fingerprint(InteractableObject o)
    {
        var text = new System.Text.StringBuilder();
        foreach (Interaction interaction in o.GetComponents<Interaction>()) text.Append(interaction.HiddenState).Append('|');
        foreach (Transform part in o.GetComponentsInChildren<Transform>(true))
        {
            text.Append(part.gameObject.activeSelf ? '1' : '0');
            // The object's own size and position are left out: the click "pop" is still playing on them.
            if (part != o.transform)
            {
                Vector3 p = part.localPosition, s = part.localScale, r = part.localEulerAngles;
                text.Append(Mathf.RoundToInt(p.x * 50f)).Append(',').Append(Mathf.RoundToInt(p.y * 50f)).Append(',').Append(Mathf.RoundToInt(p.z * 50f)).Append(';');
                text.Append(Mathf.RoundToInt(s.x * 50f)).Append(',').Append(Mathf.RoundToInt(s.y * 50f)).Append(',').Append(Mathf.RoundToInt(s.z * 50f)).Append(';');
                text.Append(Mathf.RoundToInt(r.x / 3f)).Append(',').Append(Mathf.RoundToInt(r.y / 3f)).Append(',').Append(Mathf.RoundToInt(r.z / 3f)).Append(';');
            }
            else
            {
                Vector3 r = part.localEulerAngles;
                text.Append(Mathf.RoundToInt(r.x / 3f)).Append(',').Append(Mathf.RoundToInt(r.y / 3f)).Append(',').Append(Mathf.RoundToInt(r.z / 3f)).Append(';');
            }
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
        if (_lastCloseCall.TryGetValue(o, out float last) && Time.time - last < closeCallObjectCooldown) yield break;

        Interaction action = o.PlayerInteraction;
        float watched = 0f, sinceFinished = 0f;
        _watchers.TryGetValue(o, out int watching);
        _watchers[o] = watching + 1;
        while (watched < closeCallMaxWatchSeconds && sinceFinished < closeCallGraceSeconds)
        {
            if (o == null || action == null) break;
            if (IsInAmberSightlines(o))
            {
                // She has now seen it as it is, so whatever comes next is compared against this.
                bool hadBaseline = _asLastSeen.TryGetValue(o, out string asLastSeen);
                _asLastSeen.Remove(o);
                bool stillChanging = action.IsInProgress && !action.usedUp;
                // Another click's watcher already dealt with this look, or the player put it back exactly
                // how she last saw it: nothing for her to notice.
                if (!hadBaseline || (!stillChanging && asLastSeen == Fingerprint(o)))
                {
                    if (hadBaseline) Debug.Log($"Close call on {o.name} avoided: it was put back how she last saw it.");
                    break;
                }
                _lastCloseCall[o] = Time.time;
                data = StoryDatastore.Instance;
                if (data == null) yield break;
                float room = closeCallParanoiaCap - data.CloseCallParanoiaGiven;
                float gain = Mathf.Min(closeCallParanoia, room);
                if (gain > 0f)
                {
                    data.CloseCallParanoiaGiven += gain;
                    data.Paranoia.Value += gain;
                    // If she is already mid-gasp from something else, the paranoia still counts but she
                    // doesn't yelp and jolt a second time.
                    bool alreadyReacting = UIManager.Instance != null && UIManager.Instance.JustReacted(UIElements.BubbleIcon.PARANOID);
                    if (UIManager.Instance != null) UIManager.Instance.DisplaySimpleBubbleForSeconds(UIElements.BubbleIcon.PARANOID, 1.5f);
                    var shake = FindObjectOfType<CameraShake>();
                    if (shake != null && !alreadyReacting) shake.ShakeCamera(0.15f, 0.04f);
                    Debug.Log($"Close call on {o.name}: paranoia +{gain} (now {data.Paranoia.Value}, {data.CloseCallParanoiaGiven}/{closeCallParanoiaCap} from close calls)");
                }
                break;
            }
            // usedUp keeps IsInProgress true forever on single-use objects, so treat those as finished.
            bool running = action.IsInProgress && !action.usedUp;
            if (!running) sinceFinished += Time.deltaTime;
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
