using System.Collections;
using Assets.Scripts.AI;
using Assets.Scripts.UI;
using UnityEngine;

/// <summary>
/// A clock the ghost can set ringing. It keeps ringing until Amber gets up, walks over and turns it off. Breaking
/// off her routine for it annoys her (the first time; see <see cref="AmberDirector.AnnoyFromInterruption"/>), but
/// waking her from her nap at the table is the neutral way to get her going again, so that doesn't. Goes on the clock's interactable object next to its player interaction.
///
/// Two ways it starts ringing:
/// - The ghost clicks it. If its interaction is free, that runs as normal (the kitchen clock's Move swaps to the
///   "ringing" model and her routine already has a branch to come and turn it off); otherwise (locked while she
///   isn't sitting) the clock rings by itself and <see cref="AmberDirector"/> sends her over.
/// - With a linked Move (the kitchen clock), whenever that Move is in its moved/ringing state.
/// It stops when she turns it off (either way), or after <see cref="maxRingTime"/> if she never can.
/// </summary>
public class RingingClock : MonoBehaviour, IAmberErrand
{
    [Tooltip("Looped while ringing.")]
    [SerializeField] AudioClip ringLoop;
    [SerializeField, Range(0f, 1f)] float ringVolume = 0.3f;
    [Tooltip("Part of the clip to loop, in seconds (trims silence so the rings stay evenly spaced). End 0 = whole clip.")]
    [SerializeField] float loopStart, loopEnd;
    [Tooltip("Played when she turns it off.")]
    [SerializeField] AudioClip offSound;
    [SerializeField, Range(0f, 1f)] float offVolume = 0.6f;
    [Tooltip("Annoyance when it interrupts her routine and she has to go turn it off (first time only, shared cap). Not when it wakes her from a nap. No paranoia: an alarm going off is normal.")]
    [SerializeField] float annoyance = 0.5f;
    [Tooltip("Stops on its own after this long, in case she can't get to it (asleep, an ending).")]
    [SerializeField] float maxRingTime = 30f;
    [Tooltip("Optional: the clock's Move (kitchen). While it's in its moved state the clock rings, and her routine's own response turns it back.")]
    [SerializeField] MoveObject linkedMove;
    [Tooltip("Optional: Amber's own Move for this clock, run when she turns it off, so a linked Move goes back too.")]
    [SerializeField] MoveObject amberMove;
    [Tooltip("Where she stands to turn it off. Empty uses the interactable's tile, else the nearest she can reach.")]
    [SerializeField] tile standTile;

    InteractableObject _io;
    AudioSource _loop;
    float _ringingSince, _startAt;
    bool _ringing, _linkedWasMoved;

    public bool IsRinging => _ringing;
    static int _ringingCount;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => _ringingCount = 0;
    /// <summary>True while any clock is ringing (other errands wait for it).</summary>
    public static bool AnyRinging => _ringingCount > 0;
    public bool HasLinkedMove => linkedMove != null;
    bool _ghostSwitchedOff;

    /// <summary>The ghost is about to toggle the linked Move back itself: stop quietly, she didn't do it.</summary>
    public void GhostSwitchingOff() { if (_ringing) _ghostSwitchedOff = true; }

    void Awake()
    {
        _io = GetComponent<InteractableObject>();
        _loop = gameObject.AddComponent<AudioSource>();
        _loop.clip = ringLoop;
        _loop.loop = true;
        _loop.playOnAwake = false;
        _loop.volume = ringVolume;
        _loop.spatialBlend = 0f;
        // Same mixer as the clock's own sounds, so volume settings apply.
        foreach (var src in GetComponents<AudioSource>())
            if (src != _loop && src.outputAudioMixerGroup != null) { _loop.outputAudioMixerGroup = src.outputAudioMixerGroup; break; }
        if (_loop.outputAudioMixerGroup == null)
        {
            var any = FindObjectOfType<UIManager>()?.GetComponent<AudioSource>();
            if (any != null) _loop.outputAudioMixerGroup = any.outputAudioMixerGroup;
        }
    }

    void OnDisable() => StopRinging();

    /// <summary>Whether the ghost can set it off right now even though its interaction is locked.</summary>
    public bool CanRingWhileLocked =>
        !_ringing && isActiveAndEnabled && AmberCanAnswer() && ClockShowing();

    bool ClockShowing()
    {
        foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) return true;
        return false;
    }

    /// <summary>Not the morning wake-up, and she isn't asleep: otherwise the clock just rings once, like before.</summary>
    static bool AmberCanAnswer()
    {
        var data = StoryDatastore.Instance;
        return data != null && data.CurrentGamePhase.Value != GamePhase.TUTORIAL_BEDROOM
            && data.CurrentGamePhase.Value != GamePhase.SLEEP_TIME && !AmberDirector.Dozing;
    }

    /// <summary>The ghost clicked it. Rings until she deals with it; no effect if it can't (asleep, tutorial).</summary>
    public void Ring()
    {
        if (_ringing || !AmberCanAnswer()) return;
        StartRinging();
        // With a linked Move her routine may come for it (kitchen chair); the director also asks, and whichever
        // gets there first turns it off. The director waits while her routine is busy anyway.
        AmberDirector.Request(this);
    }

    void StartRinging(float delay = 0f)
    {
        if (!_ringing) _ringingCount++;
        _ringing = true;
        _ringingSince = Time.time;
        _startAt = Time.time + delay;
        _loop.Stop();
    }

    void StopRinging()
    {
        if (_ringing) _ringingCount = Mathf.Max(0, _ringingCount - 1);
        _ringing = false;
        if (_loop != null) _loop.Stop();
        AmberDirector.Cancel(this);
    }

    void Update()
    {
        if (linkedMove != null && linkedMove._moved != null)
        {
            bool moved = linkedMove._moved.Value;
            // The Move plays the first ring itself; the loop picks up after it.
            // Her routine answers this one (it's how the ghost wakes her from a nap at the table), so it always rings.
            if (moved && !_linkedWasMoved && !_ringing)
                StartRinging(linkedMove._optionalSoundForBeforeMovedToAfter != null ? linkedMove._optionalSoundForBeforeMovedToAfter.length : 0f);
            // Her routine turned it back (the chair branch): she switched it off.
            // That's the ghost waking her from her nap to get her going again: no annoyance.
            if (!moved && _linkedWasMoved && _ringing) { StopRinging(); if (!_ghostSwitchedOff) React(interrupted: false); }
            if (!moved) _ghostSwitchedOff = false;
            _linkedWasMoved = moved;
        }
        if (_ringing)
        {
            if (Time.time - _ringingSince > maxRingTime) { StopRinging(); return; }
            if (_loop.clip == null) return;
            // Quiet while the game is paused.
            if (PauseScreen.Paused) { if (_loop.isPlaying) _loop.Pause(); return; }
            if (!_loop.isPlaying && Time.time >= _startAt) { _loop.time = Mathf.Clamp(loopStart, 0f, _loop.clip.length - 0.05f); _loop.Play(); }
            else if (_loop.isPlaying && loopEnd > loopStart && _loop.time >= loopEnd) _loop.time = loopStart;
        }
    }

    /// <summary>A single ring she can't get up for: a grumpy look (counts as its one interruption, at half).</summary>
    public void AnnoyedFromAfar()
    {
        if (Time.time - _lastFarReaction < 2.5f) return;
        _lastFarReaction = Time.time;
        var ui = UIManager.Instance;
        if (ui != null) ui.DisplayQuickReaction(UIElements.BubbleIcon.ANNOYANCE, 1.4f, ReactionAccents.Get("clock"));
        AmberDirector.AnnoyFromInterruption(this, annoyance * 0.5f);
    }
    float _lastFarReaction = -100f;

    void React(bool interrupted)
    {
        if (offSound != null) _loop.PlayOneShot(offSound, offVolume);
        InteractionPunch.Play(transform, this);
        // Woken from a nap, her routine shows its own bubble; she isn't put out.
        if (!interrupted) return;
        var ui = UIManager.Instance;
        if (ui != null) ui.DisplayQuickReaction(UIElements.BubbleIcon.ANNOYANCE, 1.6f, ReactionAccents.Get("clock"));
        AmberDirector.AnnoyFromInterruption(this, annoyance);
    }

    // ---- Errand: she comes over and turns it off ------------------------------------------------------------
    public Transform ErrandTarget => transform;
    public tile ErrandTile => standTile != null ? standTile : _io != null ? _io.AssociatedTile : null;
    public bool ErrandStillNeeded => _ringing && this != null && isActiveAndEnabled;

    public IEnumerator PerformErrand()
    {
        StopRinging();
        // Put a linked Move back through her own interaction, so the routine sees it as dealt with.
        if (linkedMove != null && linkedMove._moved != null && linkedMove._moved.Value)
        {
            if (amberMove != null && !amberMove.IsInProgress) amberMove.StartAction();
            _linkedWasMoved = false;
        }
        React(interrupted: true);
        yield return new WaitForSeconds(1.2f);
    }
}
