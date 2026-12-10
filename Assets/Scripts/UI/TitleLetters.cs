using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Click the GOOD SOUP letters on the title screen and they react: a hop, a spin, a colour flash or a wobble.
/// Clicking the letter Amber is sitting on (or Amber) knocks her off: she yells, falls off the bottom of the
/// screen and drops back onto her spot from above (the "Fall" animation on her title animator).
/// Sits on the GOODSOUP object; the letters are its children.
/// </summary>
// Runs before GoodSoupBobbing, so last frame's reaction offsets are taken off before the bobbing moves things.
[DefaultExecutionOrder(-100)]
public class TitleLetters : MonoBehaviour
{
    [Tooltip("The letter meshes. Left empty, every active child with a MeshRenderer is used.")]
    [SerializeField] List<Transform> letters = new List<Transform>();
    [Tooltip("The letter Amber sits on.")]
    [SerializeField] Transform amberLetter;
    [Tooltip("Amber's title-screen model (has the animator with the Fall trigger).")]
    [SerializeField] Animator amber;
    [SerializeField] AudioSource source;
    [SerializeField] AudioClip yell;
    [Tooltip("Played on every letter click. Optional.")]
    [SerializeField] AudioClip pop;
    [SerializeField, Range(0f, 1f)] float popVolume = 0.6f;
    [Tooltip("How long into the Fall animation she leaves the letter (the yell lines up with this).")]
    [SerializeField] float yellDelay = 0.15f;
    [Tooltip("Hover outline on the letters.")]
    [SerializeField] Color outlineColour = Color.white;
    [SerializeField, Range(0f, 10f)] float outlineWidth = 4f;
    [Tooltip("Screen shake when she's knocked off and when she lands, in world units at the title's scale.")]
    [SerializeField] float knockShake = 14f;
    [SerializeField] float landShake = 22f;
    [SerializeField] Color[] flashColours = { new Color(1f, 0.55f, 0.85f), new Color(1f, 0.93f, 0.45f), new Color(0.6f, 1f, 0.7f), Color.white };

    enum Reaction { Hop, Spin, Flash, Wobble }

    // Stepped (held-frame) timings, to match the rest of the game's stop-motion feel.
    const float FrameTime = 0.05f;

    class LetterState
    {
        public Transform t;
        // What LateUpdate added on top of the letter's own pose this frame, so it can be taken off again.
        public Vector3 appliedLocalOffset;
        public Quaternion appliedSpin = Quaternion.identity;
        public float appliedScale = 1f;
        public Outline outline;
        public Vector3 offsetWorld;      // added to its resting world position
        public float spinDegrees;        // about the camera's view axis
        public float scale = 1f;
        public Coroutine running;
        public Reaction last = (Reaction)(-1);
        public Renderer[] renderers;
    }

    LetterState _hovered;
    readonly Dictionary<Transform, LetterState> _states = new Dictionary<Transform, LetterState>();
    MaterialPropertyBlock _block;
    Camera _cam;
    GoodSoupBobbing _bobbing;
    bool _amberFalling;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int FallState = Animator.StringToHash("fall");

    void Awake()
    {
        _block = new MaterialPropertyBlock();
        _bobbing = GetComponent<GoodSoupBobbing>();
        if (letters.Count == 0)
            foreach (Transform child in transform)
                if (child.gameObject.activeSelf && child.GetComponent<MeshRenderer>() != null) letters.Add(child);
        foreach (var letter in letters)
        {
            if (letter == null) continue;
            // The letters ship without colliders; clicks need something to hit. A box, not a mesh collider:
            // the letters are flat planes and a ray coming at a mesh collider's back face goes straight through.
            if (letter.GetComponent<Collider>() == null)
            {
                var box = letter.gameObject.AddComponent<BoxCollider>();
                var mesh = letter.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh != null)
                {
                    Vector3 size = mesh.bounds.size;
                    float thick = Mathf.Max(size.x, size.y, size.z) * 0.25f;
                    box.center = mesh.bounds.center;
                    box.size = new Vector3(Mathf.Max(size.x, thick), Mathf.Max(size.y, thick), Mathf.Max(size.z, thick));
                }
            }
            var outline = letter.GetComponent<Outline>();
            if (outline == null)
            {
                outline = letter.gameObject.AddComponent<Outline>();
                outline.OutlineMode = Outline.Mode.OutlineVisible;
                outline.OutlineColor = outlineColour;
                outline.OutlineWidth = outlineWidth;
            }
            outline.enabled = false;
            _states[letter] = new LetterState
            {
                t = letter,
                renderers = letter.GetComponentsInChildren<Renderer>(),
                outline = outline,
            };
        }
    }

    void Update()
    {
        // Take off last frame's reaction offsets first, so whatever else moves the letters (the soup bowl's
        // spin) works from their real pose, and idle letters are never touched.
        foreach (var st in _states.Values) Unapply(st);

        bool live = !(_bobbing != null && _bobbing.IntroRunning) && !PauseScreen.Paused;
        Transform hoverLetter = null; bool hoverAmber = false;
        if (live && !OverButton()) Pick(out hoverLetter, out hoverAmber);
        SetHover(hoverLetter != null ? _states[hoverLetter] : null);

        if (!Input.GetMouseButtonDown(0) || (hoverLetter == null && !hoverAmber)) return;
        GhostHand.Wiggle(0.25f);
        if (source != null && pop != null) { source.pitch = Random.Range(0.92f, 1.12f); source.PlayOneShot(pop, popVolume); }
        if (hoverLetter != null) React(_states[hoverLetter]);
        if (hoverAmber || hoverLetter == amberLetter) KnockAmberOff();
    }

    void SetHover(LetterState s)
    {
        if (s == _hovered) return;
        if (_hovered != null && _hovered.outline != null) _hovered.outline.enabled = false;
        _hovered = s;
        if (_hovered != null && _hovered.outline != null) _hovered.outline.enabled = true;
    }

    void Pick(out Transform hitLetter, out bool hitAmber)
    {
        hitLetter = null; hitAmber = false;
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;
        // Every layer: the letters live on Ignore Raycast, which a default raycast skips.
        var hits = Physics.RaycastAll(_cam.ScreenPointToRay(Input.mousePosition), 100000f, ~0, QueryTriggerInteraction.Collide);
        float best = float.MaxValue;
        foreach (var hit in hits)
        {
            if (hit.distance >= best) continue;
            if (amber != null && hit.transform.IsChildOf(amber.transform)) { hitAmber = true; hitLetter = null; best = hit.distance; continue; }
            foreach (var letter in letters)
                if (letter != null && hit.transform.IsChildOf(letter)) { hitLetter = letter; hitAmber = false; best = hit.distance; }
        }
    }

    /// <summary>Clicks on the menu buttons shouldn't also poke the letters behind them.</summary>
    static bool OverButton()
    {
        if (EventSystem.current == null) return false;
        var data = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(data, results);
        foreach (var r in results)
            if (r.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null) return true;
        return false;
    }

    void React(LetterState s)
    {
        // A different reaction from last time, so mashing one letter stays fun.
        // The soup bowl already spins on its own (GoodSoupBobbing), so it only hops and flashes.
        bool isSoup = _bobbing != null && _bobbing.soup != null && s.t == _bobbing.soup.transform;
        Reaction r;
        do r = isSoup ? (Random.value < 0.5f ? Reaction.Hop : Reaction.Flash) : (Reaction)Random.Range(0, 4);
        while (r == s.last);
        s.last = r;
        if (s.running != null) { StopCoroutine(s.running); Settle(s); }
        s.running = StartCoroutine(r switch
        {
            Reaction.Hop => Hop(s),
            Reaction.Spin => Spin(s),
            Reaction.Flash => Flash(s),
            _ => Wobble(s),
        });
    }

    void Settle(LetterState s)
    {
        s.offsetWorld = Vector3.zero; s.spinDegrees = 0f; s.scale = 1f;
        SetTint(s, null);
    }

    IEnumerator Hop(LetterState s)
    {
        // Squash, leap, land, squash.
        float[] heights = { 0f, 30f, 55f, 65f, 55f, 30f, 0f, 0f };
        float[] scales = { 0.9f, 1.05f, 1.05f, 1f, 1f, 1f, 0.92f, 1f };
        for (int i = 0; i < heights.Length; i++)
        {
            s.offsetWorld = Vector3.up * heights[i]; s.scale = scales[i];
            yield return new WaitForSeconds(FrameTime);
        }
        Settle(s); s.running = null;
    }

    IEnumerator Spin(LetterState s)
    {
        int dir = Random.value < 0.5f ? 1 : -1;
        const int steps = 12;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            s.spinDegrees = dir * 360f * (1f - (1f - t) * (1f - t));
            s.scale = 1f + 0.1f * Mathf.Sin(t * Mathf.PI);
            yield return new WaitForSeconds(FrameTime);
        }
        Settle(s); s.running = null;
    }

    IEnumerator Flash(LetterState s)
    {
        Color c = flashColours.Length > 0 ? flashColours[Random.Range(0, flashColours.Length)] : Color.white;
        for (int blink = 0; blink < 3; blink++)
        {
            SetTint(s, c); s.scale = 1.08f;
            yield return new WaitForSeconds(FrameTime * 2f);
            SetTint(s, null); s.scale = 1f;
            yield return new WaitForSeconds(FrameTime * 1.5f);
        }
        Settle(s); s.running = null;
    }

    IEnumerator Wobble(LetterState s)
    {
        float[] angles = { 14f, -11f, 8f, -5f, 3f, 0f };
        foreach (float a in angles)
        {
            s.spinDegrees = a;
            yield return new WaitForSeconds(FrameTime);
        }
        Settle(s); s.running = null;
    }

    void SetTint(LetterState s, Color? tint)
    {
        foreach (var r in s.renderers)
        {
            if (r == null) continue;
            if (tint == null) { r.SetPropertyBlock(null); continue; }
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, tint.Value);
            _block.SetColor(ColorId, tint.Value);
            r.SetPropertyBlock(_block);
        }
    }

    void LateUpdate()
    {
        // Reactions go on top of wherever the letter is this frame, and come off again next Update.
        foreach (var s in _states.Values)
        {
            Transform t = s.t;
            if (t == null || s.running == null) continue;
            Transform parent = t.parent;
            s.appliedLocalOffset = parent != null ? parent.InverseTransformVector(s.offsetWorld) : s.offsetWorld;
            t.localPosition += s.appliedLocalOffset;
            // Spin about the camera's view axis, expressed in the parent's space.
            Quaternion world = Quaternion.AngleAxis(s.spinDegrees, Vector3.forward);
            s.appliedSpin = parent != null ? Quaternion.Inverse(parent.rotation) * world * parent.rotation : world;
            t.localRotation = s.appliedSpin * t.localRotation;
            s.appliedScale = s.scale;
            t.localScale *= s.appliedScale;
        }
    }

    static void Unapply(LetterState s)
    {
        Transform t = s.t;
        if (t == null) return;
        if (s.appliedLocalOffset != Vector3.zero) t.localPosition -= s.appliedLocalOffset;
        if (s.appliedSpin != Quaternion.identity) t.localRotation = Quaternion.Inverse(s.appliedSpin) * t.localRotation;
        if (!Mathf.Approximately(s.appliedScale, 1f)) t.localScale /= s.appliedScale;
        s.appliedLocalOffset = Vector3.zero; s.appliedSpin = Quaternion.identity; s.appliedScale = 1f;
    }

    Vector3 _shakeOffset;
    int _shakes;

    /// <summary>A short, stepped camera jolt (it moves the camera and puts it back).</summary>
    IEnumerator Shake(float amount, float seconds)
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam == null || amount <= 0f) yield break;
        _shakes++;
        Transform cam = _cam.transform;
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            float k = (end - Time.time) / seconds;
            Vector3 next = (cam.right * Random.Range(-1f, 1f) + cam.up * Random.Range(-1f, 1f)) * amount * k;
            cam.position += next - _shakeOffset;
            _shakeOffset = next;
            yield return new WaitForSeconds(FrameTime);
        }
        if (--_shakes == 0) { cam.position -= _shakeOffset; _shakeOffset = Vector3.zero; }
    }

    void KnockAmberOff()
    {
        if (amber == null || _amberFalling) return;
        StartCoroutine(Fall());
    }

    IEnumerator Fall()
    {
        _amberFalling = true;
        // Her model's own animator (set up by AmberVisual) uses root motion, which pins the mesh in place in
        // world space and stops it following the fall. Switch that off while she falls.
        var pinned = new List<Animator>();
        foreach (var a in amber.GetComponentsInChildren<Animator>())
            if (a != amber && a.applyRootMotion) { a.applyRootMotion = false; pinned.Add(a); }
        amber.SetTrigger("Fall");
        yield return new WaitForSeconds(yellDelay);
        if (source != null && yell != null) { source.pitch = 1f; source.PlayOneShot(yell); }
        StartCoroutine(Shake(knockShake, 0.25f));
        // Wait until she has gone through the fall and is back sitting. The animation only just takes her
        // past the bottom edge, so while she's down there she is hidden (otherwise her head peeks in).
        var shown = new List<Renderer>();
        foreach (var r in amber.GetComponentsInChildren<Renderer>()) if (r.enabled) shown.Add(r);
        Renderer torso = shown.Find(r => r.name == "Torso");
        if (_cam == null) _cam = Camera.main;
        float timeout = Time.time + 6f;
        while (Time.time < timeout && amber.GetCurrentAnimatorStateInfo(0).shortNameHash != FallState) yield return null;
        while (Time.time < timeout && amber.GetCurrentAnimatorStateInfo(0).shortNameHash == FallState)
        {
            bool offBottom = torso != null && _cam != null && _cam.WorldToViewportPoint(torso.bounds.center).y < 0f;
            foreach (var r in shown) if (r) r.enabled = !offBottom;
            yield return null;
        }
        foreach (var r in shown) if (r) r.enabled = true;
        StartCoroutine(Shake(landShake, 0.3f));
        foreach (var a in pinned) if (a) { a.applyRootMotion = true; a.transform.localPosition = Vector3.zero; }
        amber.ResetTrigger("Fall");
        _amberFalling = false;
    }
}
