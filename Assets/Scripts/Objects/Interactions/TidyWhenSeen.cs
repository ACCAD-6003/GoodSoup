using System.Collections;
using Assets.Scripts.AI;
using Assets.Scripts.UI;
using UnityEngine;

/// <summary>
/// Something the ghost can leave in a weird state (a cabinet door hanging open) that Amber puts right when she
/// notices it: she walks over, undoes it (with a sound), and is a little annoyed. Only for changes that are
/// odd or a nuisance; things that are an improvement (laundry in the hamper) she just accepts, so they don't
/// get this. Goes on the object with the player's Move.
/// </summary>
public class TidyWhenSeen : MonoBehaviour, IAmberErrand
{
    [Tooltip("The Move she undoes. Empty uses the player's Move on this object.")]
    [SerializeField] MoveObject move;
    [Tooltip("She goes over once it has been in view this long in total (glances while walking past add up).")]
    [SerializeField] float noticeAfter = 0.6f;
    [Tooltip("Played when she puts it back.")]
    [SerializeField] AudioClip tidySound;
    [SerializeField, Range(0f, 1f)] float tidyVolume = 0.6f;
    [Tooltip("Annoyance each time she has to put it back.")]
    [SerializeField] float annoyance = 0.35f;
    [Tooltip("Accent icon in her bubble (Resources/Textures/BubbleIcons/Accents).")]
    [SerializeField] string accent = "cabinet";

    InteractableObject _io;
    ObjectInteraction _oi;
    AudioSource _src;
    float _seenFor;

    void Awake()
    {
        _io = GetComponent<InteractableObject>();
        if (move == null)
            foreach (var m in GetComponents<MoveObject>()) if (m.isPlayer) { move = m; break; }
    }

    bool OutOfPlace => move != null && move._moved != null && move._moved.Value && !move.IsInProgress;

    void Update()
    {
        if (!OutOfPlace || AmberDirector.IsQueuedOrRunning(this)) { _seenFor = 0f; return; }
        if (_oi == null) _oi = FindObjectOfType<ObjectInteraction>();
        if (_oi == null || AmberDirector.Dozing) return;
        // She notices it once it has been in view for a moment.
        if (_oi.IsInAmberSightlines(transform.position)) _seenFor += Time.deltaTime;
        // A ringing clock comes first; she'll get to this after.
        if (_seenFor >= noticeAfter && !RingingClock.AnyRinging) { _seenFor = 0f; AmberDirector.Request(this); }
    }

    // ---- Errand -----------------------------------------------------------------------------------------
    public Transform ErrandTarget => transform;
    public tile ErrandTile => _io != null ? _io.AssociatedTile : null;
    public bool ErrandStillNeeded => this != null && isActiveAndEnabled && OutOfPlace;

    public IEnumerator PerformErrand()
    {
        // Put it back the way the ghost's own click would, so it's saved the same way.
        move.StartAction();
        if (tidySound != null)
        {
            if (_src == null)
            {
                _src = gameObject.AddComponent<AudioSource>();
                _src.playOnAwake = false;
                _src.spatialBlend = 0f;
                var ui = FindObjectOfType<UIManager>()?.GetComponent<AudioSource>();
                if (ui != null) _src.outputAudioMixerGroup = ui.outputAudioMixerGroup;
            }
            _src.pitch = Random.Range(0.9f, 1.05f);
            _src.PlayOneShot(tidySound, tidyVolume);
        }
        InteractionPunch.Play(transform, this);
        if (UIManager.Instance != null)
            UIManager.Instance.DisplayQuickReaction(UIElements.BubbleIcon.ANNOYANCE, 1.4f, ReactionAccents.Get(accent));
        var data = StoryDatastore.Instance;
        AmberDirector.AnnoyFromInterruption(this, annoyance);
        yield return new WaitForSeconds(0.9f);
    }
}
