using System.Collections;
using System.Collections.Generic;
using Assets.Scripts.AI;
using Assets.Scripts.UI;
using UnityEngine;

/// <summary>
/// Something Amber can break off her routine to go and deal with: a clock ringing, a cabinet left open.
/// </summary>
public interface IAmberErrand
{
    /// <summary>What she walks up to and faces.</summary>
    Transform ErrandTarget { get; }
    /// <summary>Where to stand. Null picks the nearest tile she can reach.</summary>
    tile ErrandTile { get; }
    /// <summary>Checked before she sets off and on the way; false drops the errand.</summary>
    bool ErrandStillNeeded { get; }
    /// <summary>Runs once she's there and facing it.</summary>
    IEnumerator PerformErrand();
}

/// <summary>
/// A reaction layer on top of Amber's scripted routine. Her routine (the behaviour tree) is a fixed script that
/// can't be interrupted, so this pauses it, has her go and deal with something (stand up if she's sitting, walk
/// over, face it, do the thing), brings her back to where she was (sitting back down if she was sitting), and
/// lets the routine carry on. Each errand is self-contained, so it can happen any number of times.
///
/// Errands queue with <see cref="Request"/> and only run when she's free: not in the tutorial, not asleep, not
/// mid pose-change, not during a fade or an ending, and not while something else (the stove check) has her.
/// </summary>
public class AmberDirector : MonoBehaviour
{
    [Tooltip("Give up walking to something after this long (blocked path, etc).")]
    [SerializeField] float walkTimeout = 12f;
    [Tooltip("Pause after she arrives and faces it, before doing anything.")]
    [SerializeField] float lookBeat = 0.3f;

    static AmberDirector _instance;
    readonly List<IAmberErrand> _queue = new List<IAmberErrand>();

    /// <summary>Whatever currently has Amber's attention (an errand in progress, the stove check). Null when free.
    /// A destroyed owner (scene unloaded mid-errand) reads as free.</summary>
    public static Object BusyWith;
    public static bool Busy => BusyWith != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { BusyWith = null; _instance = null; }

    /// <summary>Ask Amber to deal with something when she's next free. Asking twice is ignored.</summary>
    public static void Request(IAmberErrand errand)
    {
        if (errand == null) return;
        if (_instance == null) _instance = new GameObject("Amber Director").AddComponent<AmberDirector>();
        if (!_instance._queue.Contains(errand) && !ReferenceEquals(_instance._current, errand)) _instance._queue.Add(errand);
    }

    /// <summary>Drop a queued errand (it no longer needs doing).</summary>
    public static void Cancel(IAmberErrand errand)
    {
        if (_instance != null) _instance._queue.Remove(errand);
    }

    public static bool IsQueuedOrRunning(IAmberErrand errand) =>
        _instance != null && (_instance._queue.Contains(errand) || ReferenceEquals(_instance._current, errand));

    /// <summary>Most annoyance the ghost can cause per run just by interrupting her (making her get up for a clock,
    /// tidy something). Keeps repeated pranks from piling up into the bad ending.</summary>
    public const float InterruptionAnnoyanceCap = 1f;

    /// <summary>
    /// Annoyance from being interrupted. Each thing only annoys her the first time it gets her up, and all of them
    /// together stop at <see cref="InterruptionAnnoyanceCap"/>. Returns how much was actually added.
    /// </summary>
    public static float AnnoyFromInterruption(Component source, float amount)
    {
        var data = StoryDatastore.Instance;
        if (data == null || source == null || amount <= 0f) return 0f;
        string key = source.gameObject.scene.name + "/" + source.gameObject.name;
        if (!data.InterruptionsAnnoyedBy.Add(key)) return 0f;
        float gain = Mathf.Clamp(amount, 0f, InterruptionAnnoyanceCap - data.InterruptionAnnoyanceGiven);
        if (gain <= 0f) return 0f;
        data.InterruptionAnnoyanceGiven += gain;
        data.Annoyance.Value += gain;
        Debug.Log($"Interrupted by {key}: annoyance +{gain} ({data.InterruptionAnnoyanceGiven}/{InterruptionAnnoyanceCap} from interruptions)");
        return gain;
    }

    IAmberErrand _current;
    float _nextAllowed;
    [Tooltip("Breather between one errand and the next, so each reaction gets its moment.")]
    [SerializeField] float gapBetweenErrands = 1.2f;

    void Awake()
    {
        // Lives across room loads; errands from a room that unloaded are dropped (their objects are gone).
        DontDestroyOnLoad(gameObject);
    }

    void Update()
    {
        _queue.RemoveAll(e => e == null || (e is Object o && o == null));
        if (_current != null || Busy || _queue.Count == 0 || Time.time < _nextAllowed) return;
        if (!AmberIsFree(out var amber)) return;
        // A ringing clock comes before anything else; other errands wait until it's off.
        var next = RingingClock.AnyRinging ? _queue.Find(e => e is RingingClock) : _queue[0];
        if (next == null) return;
        _queue.Remove(next);
        if (!next.ErrandStillNeeded) return;
        StartCoroutine(Run(next, amber));
    }

    struct AmberState
    {
        public BehaviorTree.Tree tree;
        public grid_manager grid;
        public GridCharacter ch;
        public AmberMount walk, showing;
    }

    /// <summary>
    /// Asleep in bed or dozing in a chair (the kitchen nap): she isn't noticing anything. Drowsy on her feet
    /// (the sleepy bubble while she heads for the chair) still counts as awake.
    /// </summary>
    public static bool Dozing
    {
        get
        {
            var ui = UIManager.Instance;
            if (ui == null || !ui.IsShowing(UIElements.BubbleIcon.SLEEPING)) return false;
            var player = GameObject.FindGameObjectWithTag("Player");
            var walk = player != null ? player.GetComponent<AmberMount>() : null;
            return walk == null || !walk.IsShowing;
        }
    }

    /// <summary>Can she drop what she's doing right now?</summary>
    static bool AmberIsFree(out AmberState s)
    {
        s = default;
        var data = StoryDatastore.Instance;
        if (data == null || data.CurrentGamePhase.Value == GamePhase.TUTORIAL_BEDROOM || data.CurrentGamePhase.Value == GamePhase.SLEEP_TIME) return false;
        if (ScreenFader.Busy || PauseScreen.Paused) return false;
        s.grid = FindObjectOfType<grid_manager>();
        if (s.grid == null || s.grid.char_s == null) return false;
        s.ch = s.grid.char_s;
        var player = GameObject.FindGameObjectWithTag("Player");
        s.walk = player != null ? player.GetComponent<AmberMount>() : null;
        if (s.walk == null) return false;
        foreach (var m in FindObjectsOfType<AmberMount>())
        {
            if (m.IsSwitching) return false;
            if (m.IsShowing) s.showing = m;
        }
        if (s.showing == null) return false; // she isn't in this room
        if (Dozing) return false;
        // Her routine has to be running: a stopped tree means an ending, the fire, or a scripted moment owns her.
        foreach (var t in FindObjectsOfType<BehaviorTree.Tree>())
            if (t.enabled && t.gameObject.scene == s.grid.gameObject.scene) { s.tree = t; break; }
        return s.tree != null;
    }

    IEnumerator Run(IAmberErrand errand, AmberState s)
    {
        _current = errand;
        BusyWith = this;
        s.tree.enabled = false;
        bool wasSitting = s.showing != s.walk;
        tile returnTile = s.ch.tile_s;
        tile resumeDest = s.grid.dest_tile;
        Quaternion facing = s.ch.tr_body != null ? s.ch.tr_body.rotation : Quaternion.identity;

        if (wasSitting) yield return Remount(s.walk);

        if (errand.ErrandStillNeeded)
        {
            yield return WalkTo(s, errand.ErrandTile, errand.ErrandTarget != null ? errand.ErrandTarget.position : s.ch.transform.position);
            if (errand.ErrandTarget != null) Face(s.ch, errand.ErrandTarget.position);
            yield return new WaitForSeconds(lookBeat);
            if (errand.ErrandStillNeeded) yield return errand.PerformErrand();
        }

        // Back to where she was, as she was.
        if (returnTile != null && s.ch.tile_s != returnTile) yield return WalkTo(s, returnTile, returnTile.transform.position);
        if (s.ch.tr_body != null && !s.ch.moving) s.ch.tr_body.rotation = facing;
        if (wasSitting && s.showing != null) yield return Remount(s.showing);
        if (s.grid != null) s.grid.dest_tile = resumeDest;

        // Hand her back to the routine, unless something else (an ending) took over meanwhile.
        if (s.tree != null && !ScreenFader.Busy) s.tree.enabled = true;
        if (BusyWith == this) BusyWith = null;
        _current = null;
        _nextAllowed = Time.time + gapBetweenErrands;
    }

    static IEnumerator Remount(AmberMount mount)
    {
        if (mount == null) yield break;
        bool done = false;
        void Finished() => done = true;
        mount.CompletedMounting += Finished;
        mount.Mount();
        float until = Time.time + 3f;
        while (!done && Time.time < until && mount != null) yield return null;
        if (mount != null) mount.CompletedMounting -= Finished;
    }

    static void Face(GridCharacter ch, Vector3 point)
    {
        if (ch == null || ch.tr_body == null) return;
        Vector3 d = point - ch.tr_body.position; d.y = 0f;
        if (d.sqrMagnitude > 0.0001f) ch.SetArbitraryRot(d.normalized);
    }

    /// <summary>
    /// Walks her to a tile: the one given if she can get there, else the nearest tile to the point that she can
    /// reach (things often sit on furniture whose own tiles are blocked).
    /// </summary>
    IEnumerator WalkTo(AmberState s, tile target, Vector3 near)
    {
        // Let her finish the step she's on (asking the pathfinder mid-walk would scramble her current path).
        if (s.ch.moving)
        {
            s.grid.dest_tile = s.ch.tile_s;
            float settle = Time.time + 2f;
            while (s.ch.moving && Time.time < settle) yield return null;
        }
        var candidates = new List<tile>();
        if (target != null) candidates.Add(target);
        if (s.grid.db_tiles != null)
        {
            var tiles = new List<tile>(s.grid.db_tiles);
            tiles.RemoveAll(t => t == null || t == target || !t.gameObject.activeInHierarchy);
            tiles.Sort((a, b) => Flat(a.transform.position, near).CompareTo(Flat(b.transform.position, near)));
            for (int i = 0; i < tiles.Count && i < 40; i++) candidates.Add(tiles[i]);
        }
        tile go = null;
        foreach (var t in candidates)
        {
            if (t == s.ch.tile_s) { go = t; break; }
            s.grid.find_paths_realtime(s.ch, t);
            if (t.db_path_lowest != null && t.db_path_lowest.Count > 0) { go = t; break; }
            yield return null; // spread the searches out
        }
        if (go == null || go == s.ch.tile_s) yield break;
        s.grid.dest_tile = go;
        float until = Time.time + walkTimeout;
        yield return null; yield return null;
        while (Time.time < until && (s.ch.moving || s.ch.tile_s != go))
        {
            if (!s.ch.moving && s.ch.tile_s != go) break; // stopped short
            yield return null;
        }
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return (a - b).sqrMagnitude; }
}
