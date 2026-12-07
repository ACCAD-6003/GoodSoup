using System.Collections;
using System.Collections.Generic;
using Assets.Scripts.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Makes the floating GOOD SOUP logo on the title screen a toy: every letter can be clicked and hops or spins
/// with its own note, and clicking the O Amber sits on (or Amber herself) knocks her off. She yelps, tumbles
/// off the bottom of the screen, then drops back in from the top and lands on the O again.
/// It is added to the logo by <see cref="GoodSoupBobbing"/> and needs nothing set up in the scene: letters are
/// the logo's mesh children, and clicks are matched against where each one is drawn on screen.
/// </summary>
public class LogoLetters : MonoBehaviour
{
    // Sizes a letter steps through when clicked (1 = normal), a few held frames each, stop-motion style.
    private static readonly float[] HopSizes = { 1.28f, 0.90f, 1.08f };
    // How far up it is on each of those frames, as a fraction of the letter's own height.
    private static readonly float[] HopHeights = { 0.22f, 0.0f, 0.05f };
    private const float FrameTime = 0.05f;
    // A spin is one full turn in this many held frames.
    private const int SpinFrames = 8;
    private const float SpinChance = 0.4f;
    // Notes for the letters, left to right (semitones above the lowest): a major scale.
    private static readonly int[] Scale = { 0, 2, 4, 5, 7, 9, 11, 12, 14 };

    private const float DropSeconds = 0.55f;    // how long the drop back in from the top takes
    private const float SecondsOffScreen = 0.6f;
    private static readonly float[] LandSizes = { 0.88f, 1.07f };

    private class Letter
    {
        public Transform transform;
        public Renderer renderer;
        public Vector3 restPosition, restScale;
        public Quaternion restRotation;
        public bool canSpin = true;
        public bool busy;
        public float pitch = 1f;
        public GameObject outline;
    }

    // Hover outline, the same kind the rooms use on things you can touch.
    private static readonly Color HoverColor = Color.white;
    private const float HoverWidth = 3f;
    // Letter outline thickness, in screen pixels at 1080p.
    private const float LetterOutlinePixels = 7f;
    private Material _outlineMaterial;
    private Letter _hoveredLetter;
    private bool _amberOutlined;
    private Outline _amberOutline;

    private readonly List<Letter> _letters = new List<Letter>();
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();
    private GoodSoupBobbing _logo;
    private Camera _camera;
    private AudioSource _notes, _voice;
    private AudioClip _blip;
    private readonly List<AudioClip> _yelps = new List<AudioClip>();

    private Transform _amber;
    private Renderer[] _amberRenderers;
    private Vector3 _amberRestPosition, _amberRestScale;
    private Quaternion _amberRestRotation;
    private Letter _amberSeat;
    private bool _amberFalling, _setUp;

    private void Awake()
    {
        _logo = GetComponent<GoodSoupBobbing>();

        foreach (Transform child in transform)
        {
            var renderer = child.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                if (!child.gameObject.activeSelf) continue;
                _letters.Add(new Letter
                {
                    transform = child,
                    renderer = renderer,
                    restPosition = child.localPosition,
                    restScale = child.localScale,
                    restRotation = child.localRotation,
                    // The soup bowl is already being turned by the logo script every frame.
                    canSpin = _logo == null || _logo.soup == null || child != _logo.soup.transform,
                });
            }
            else if (_amber == null && child.GetComponentsInChildren<Renderer>(true).Length > 0)
            {
                _amber = child;
                _amberRenderers = child.GetComponentsInChildren<Renderer>();
                _amberRestPosition = child.localPosition;
                _amberRestScale = child.localScale;
                _amberRestRotation = child.localRotation;
            }
        }

        // Two small sources of our own, so changing pitch never touches the logo's whoosh.
        _notes = gameObject.AddComponent<AudioSource>();
        _voice = gameObject.AddComponent<AudioSource>();
        _notes.playOnAwake = _voice.playOnAwake = false;
        _notes.volume = 0.5f;
        _voice.volume = 0.8f;

        GameObject blips = GameObject.Find("BlipSounds");
        var blipSource = blips != null ? blips.GetComponent<AudioSource>() : null;
        _blip = blipSource != null && blipSource.clip != null ? blipSource.clip : (_logo != null ? _logo.whoosh : null);

        // Amber's voice clips live with her thought bubbles.
        var bubbles = Resources.Load<UIElements>("Textures/BubbleIcons/Bubbles");
        if (bubbles != null && bubbles.Bubbles != null)
        {
            foreach (var mood in new[] { UIElements.BubbleIcon.PARANOID, UIElements.BubbleIcon.ANNOYANCE, UIElements.BubbleIcon.SAD })
            {
                if (!bubbles.Bubbles.TryGetValue(mood, out var data) || data == null || data.audioClips == null) continue;
                foreach (AudioClip clip in data.audioClips) if (clip != null) _yelps.Add(clip);
            }
        }
    }

    private void OnDisable()
    {
        // Leaving for the endings book or credits mid-animation: put everything back where it belongs.
        StopAllCoroutines();
        SetHover(null, false);
        foreach (Letter letter in _letters)
        {
            if (letter.transform == null) continue;
            letter.busy = false;
            letter.transform.localPosition = letter.restPosition;
            letter.transform.localScale = letter.restScale;
            if (letter.canSpin) letter.transform.localRotation = letter.restRotation;
        }
        _amberFalling = false;
        if (_amber != null)
        {
            _amber.localPosition = _amberRestPosition;
            _amber.localScale = _amberRestScale;
            _amber.localRotation = _amberRestRotation;
        }
    }

    private void Update()
    {
        bool usable = !PauseScreen.Paused && (_logo == null || !_logo.IntroRunning) && FindCamera() && !IsOverButton();
        if (!usable)
        {
            SetHover(null, false);
            return;
        }
        if (!_setUp) { _setUp = true; SetUp(); }

        Vector2 mouse = Input.mousePosition;

        // Amber first: she is drawn on top of her letter.
        bool overAmber = _amber != null && !_amberFalling && AmberRect(out Rect amberRect) && amberRect.Contains(mouse);
        Letter over = null;
        if (!overAmber)
        {
            float best = float.MaxValue;
            foreach (Letter letter in _letters)
            {
                if (!ScreenRect(letter.renderer, out Rect rect) || !rect.Contains(mouse)) continue;
                // Letters overlap a little on screen; take the one whose middle is nearest the pointer.
                float distance = (rect.center - mouse).sqrMagnitude;
                if (distance < best) { best = distance; over = letter; }
            }
        }

        // Pointing at her seat lights her up too, since clicking it knocks her off.
        SetHover(over, !_amberFalling && (overAmber || (over != null && over == _amberSeat)));

        if (!Input.GetMouseButtonDown(0)) return;
        if (overAmber)
        {
            if (_amberSeat != null) Poke(_amberSeat, false);
            StartCoroutine(AmberFalls());
        }
        else if (over != null)
        {
            Poke(over, true);
            if (over == _amberSeat && !_amberFalling) StartCoroutine(AmberFalls());
        }
    }

    /// <summary>Outlines the letter under the pointer (and Amber, when she is what a click would affect).</summary>
    private void SetHover(Letter letter, bool amber)
    {
        if (letter != _hoveredLetter)
        {
            if (_hoveredLetter != null && _hoveredLetter.outline != null) _hoveredLetter.outline.SetActive(false);
            _hoveredLetter = letter;
            if (letter != null)
            {
                if (letter.outline == null) letter.outline = BuildLetterOutline(letter);
                if (letter.outline != null) letter.outline.SetActive(true);
            }
        }
        if (amber != _amberOutlined && _amber != null)
        {
            _amberOutlined = amber;
            if (amber && _amberOutline == null) _amberOutline = AddOutline(_amber.gameObject);
            if (_amberOutline != null) _amberOutline.enabled = amber;
        }
    }

    /// <summary>
    /// The letters are flat, so the usual outline (which pushes the surface outwards) has nothing to push.
    /// Instead: eight plain white copies of the letter, nudged a few pixels in each direction and tucked just
    /// behind it. They are children of the letter, so they hop and spin with it.
    /// </summary>
    private GameObject BuildLetterOutline(Letter letter)
    {
        var filter = letter.transform.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null || _camera == null) return null;

        if (_outlineMaterial == null)
        {
            // Same shader as the letters, set up to ignore lighting and show flat white.
            _outlineMaterial = new Material(letter.renderer.sharedMaterial) { name = "Logo Hover Outline" };
            if (_outlineMaterial.HasProperty("_BaseMap")) _outlineMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture);
            _outlineMaterial.SetColor("_BaseColor", HoverColor);
            _outlineMaterial.SetColor("_AmbientLight", new Color(8f, 8f, 8f, 1f));
            _outlineMaterial.SetColor("_OutlineColor", new Color(0f, 0f, 0f, 0f));
            _outlineMaterial.SetColor("_EdgeHighlightColor", new Color(0.5f, 0.5f, 0.5f, 0f));
        }

        var holder = new GameObject("Hover Outline");
        holder.layer = letter.transform.gameObject.layer;
        holder.transform.SetParent(letter.transform, false);

        float worldPerPixel = 2f * _camera.orthographicSize / 1080f;
        float width = LetterOutlinePixels * worldPerPixel;
        Transform view = _camera.transform;
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            Vector3 world = (view.right * Mathf.Cos(angle) + view.up * Mathf.Sin(angle)) * width + view.forward * (width * 0.5f);
            var copy = new GameObject("Outline " + i);
            copy.layer = holder.layer;
            copy.transform.SetParent(holder.transform, false);
            copy.transform.localPosition = letter.transform.InverseTransformVector(world);
            copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            var renderer = copy.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _outlineMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        holder.SetActive(false);
        return holder;
    }

    private void OnDestroy()
    {
        if (_outlineMaterial != null) Destroy(_outlineMaterial);
    }

    private static Outline AddOutline(GameObject target)
    {
        var outline = target.GetComponent<Outline>();
        if (outline == null) outline = target.AddComponent<Outline>();
        outline.OutlineMode = Outline.Mode.OutlineAll;
        outline.OutlineColor = HoverColor;
        outline.OutlineWidth = HoverWidth;
        // The component only starts drawing the second time it is switched on.
        outline.enabled = false;
        return outline;
    }

    /// <summary>Gives each letter its note (left to right) and works out which one Amber is sitting on.</summary>
    private void SetUp()
    {
        var byPosition = new List<Letter>(_letters);
        byPosition.Sort((a, b) => _camera.WorldToScreenPoint(a.renderer.bounds.center).x.CompareTo(_camera.WorldToScreenPoint(b.renderer.bounds.center).x));
        for (int i = 0; i < byPosition.Count; i++)
        {
            byPosition[i].pitch = Mathf.Pow(2f, Scale[i % Scale.Length] / 12f) * 0.8f;
        }

        if (_amber == null)
        {
            Debug.LogWarning("Logo: could not find Amber on the title logo, so she can't be knocked off.");
            return;
        }
        // Her seat is the letter nearest to where she is placed. (Her model's reported size can't be trusted:
        // it is far bigger than what is drawn.)
        Vector2 amberAt = _camera.WorldToScreenPoint(_amber.position);
        float best = float.MaxValue;
        foreach (Letter letter in _letters)
        {
            if (!ScreenRect(letter.renderer, out Rect rect)) continue;
            float distance = (rect.center - amberAt).sqrMagnitude;
            if (distance < best) { best = distance; _amberSeat = letter; }
        }
        Debug.Log($"Logo: Amber is '{_amber.name}', sitting on '{(_amberSeat != null ? _amberSeat.transform.name : "nothing")}'");
    }

    private void Poke(Letter letter, bool withSound)
    {
        if (withSound && _blip != null)
        {
            _notes.pitch = letter.pitch * Random.Range(0.98f, 1.02f);
            _notes.PlayOneShot(_blip);
        }
        if (letter.busy) return;
        bool spin = letter.canSpin && letter != _amberSeat && Random.value < SpinChance;
        StartCoroutine(spin ? Spin(letter) : Hop(letter));
    }

    // ---- Letter moves -------------------------------------------------------------------------------

    private IEnumerator Hop(Letter letter)
    {
        letter.busy = true;
        Vector3 centre = LocalCentre(letter);
        Vector3 up = transform.InverseTransformVector(_camera.transform.up * letter.renderer.bounds.size.y);
        for (int i = 0; i < HopSizes.Length; i++)
        {
            Pose(letter, centre, HopSizes[i], 0f, up * HopHeights[i]);
            yield return new WaitForSecondsRealtime(FrameTime);
        }
        Pose(letter, centre, 1f, 0f, Vector3.zero);
        letter.busy = false;
    }

    private IEnumerator Spin(Letter letter)
    {
        letter.busy = true;
        Vector3 centre = LocalCentre(letter);
        float direction = Random.value < 0.5f ? 1f : -1f;
        for (int i = 1; i <= SpinFrames; i++)
        {
            float turn = i / (float)SpinFrames;
            // A little bigger through the middle of the turn.
            Pose(letter, centre, 1f + 0.18f * Mathf.Sin(turn * Mathf.PI), 360f * turn * direction, Vector3.zero);
            yield return new WaitForSecondsRealtime(FrameTime * 0.8f);
        }
        Pose(letter, centre, 1f, 0f, Vector3.zero);
        letter.busy = false;
    }

    /// <summary>Middle of the letter as drawn, in the logo's space. Letters' pivots are not at their middles.</summary>
    private Vector3 LocalCentre(Letter letter)
    {
        // Measure from the resting pose so repeated clicks never drift.
        letter.transform.localPosition = letter.restPosition;
        letter.transform.localScale = letter.restScale;
        return transform.InverseTransformPoint(letter.renderer.bounds.center);
    }

    /// <summary>Scales and turns a letter about its middle (turning about the line of sight), plus an offset.</summary>
    private void Pose(Letter letter, Vector3 centre, float size, float degrees, Vector3 offset)
    {
        Quaternion turn = Quaternion.identity;
        if (degrees != 0f && letter.canSpin)
        {
            Vector3 axis = transform.InverseTransformDirection(_camera.transform.forward);
            turn = Quaternion.AngleAxis(degrees, axis);
        }
        letter.transform.localPosition = centre + turn * (letter.restPosition - centre) * size + offset;
        letter.transform.localScale = letter.restScale * size;
        if (letter.canSpin) letter.transform.localRotation = turn * letter.restRotation;
    }

    // ---- Amber ----------------------------------------------------------------------------------------

    private IEnumerator AmberFalls()
    {
        _amberFalling = true;
        SetHover(_hoveredLetter, false);
        if (_yelps.Count > 0)
        {
            _voice.pitch = Random.Range(0.96f, 1.06f);
            _voice.PlayOneShot(_yelps[Random.Range(0, _yelps.Count)]);
        }

        // Directions and distances in the logo's own space, so she keeps bobbing along with it.
        Vector3 down = transform.InverseTransformDirection(-_camera.transform.up).normalized;
        float unitsPerPixel = 2f * _camera.orthographicSize / Mathf.Max(1, _camera.pixelHeight);
        float logoScale = Mathf.Max(0.0001f, transform.lossyScale.y);
        // Distances come from where she is on screen, never from her model's size.
        float screenHeight = _camera.pixelHeight;
        float amberY = Mathf.Clamp(_camera.WorldToScreenPoint(_amber.position).y, 0f, screenHeight);
        float clearance = screenHeight * 0.45f;   // enough to carry all of her past the edge
        float toBottom = (amberY + clearance) * unitsPerPixel / logoScale;
        float toTop = (screenHeight - amberY + clearance) * unitsPerPixel / logoScale;
        float gravity = 2f * toTop / (DropSeconds * DropSeconds);

        Debug.Log($"Logo fall: start. screenY={amberY:0} of {screenHeight:0}, toBottom={toBottom:0.00}, toTop={toTop:0.00}, gravity={gravity:0.00}, down={down}, rest={_amberRestPosition}, logoScale={logoScale:0.00}");
        // Straight down off the bottom of the screen: no hop, no drift.
        float speed = 0f;
        float fallen = 0f, time = 0f;
        while (fallen < toBottom && time < 3f)
        {
            float dt = Time.unscaledDeltaTime;
            time += dt;
            speed += gravity * dt;
            fallen += speed * dt;
            // No turning or stretching: she stays exactly as posed and just drops.
            _amber.localPosition = _amberRestPosition + down * fallen;
            yield return null;
        }

        Debug.Log($"Logo fall: off the bottom after {time:0.00}s, fallen={fallen:0.00}, screen={_camera.WorldToScreenPoint(_amber.position)}");
        yield return new WaitForSecondsRealtime(SecondsOffScreen);
        Debug.Log("Logo fall: coming back in");

        // Back in from above, straight down onto the O.
        _amber.localRotation = _amberRestRotation;
        _amber.localScale = _amberRestScale;
        float height = toTop;
        speed = 0f;
        while (height > 0f)
        {
            float dt = Time.unscaledDeltaTime;
            speed += gravity * dt;
            height -= speed * dt;
            _amber.localPosition = _amberRestPosition - down * Mathf.Max(0f, height);
            yield return null;
        }

        // Landing: she squashes for a couple of frames and the O takes the hit.
        if (_blip != null)
        {
            _notes.pitch = 0.6f;
            _notes.PlayOneShot(_blip);
        }
        if (_amberSeat != null && !_amberSeat.busy) StartCoroutine(Hop(_amberSeat));
        foreach (float size in LandSizes)
        {
            // Even in every direction: her model's own axes don't line up with the screen.
            _amber.localScale = _amberRestScale * size;
            yield return new WaitForSecondsRealtime(FrameTime);
        }
        _amber.localPosition = _amberRestPosition;
        _amber.localScale = _amberRestScale;
        _amber.localRotation = _amberRestRotation;
        _amberFalling = false;
        int shown = 0, total = 0;
        foreach (Renderer renderer in _amberRenderers) { total++; if (renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy && renderer.isVisible) shown++; }
        Debug.Log($"Logo fall: landed. local={_amber.localPosition}, screen={_camera.WorldToScreenPoint(_amber.position)}, active={_amber.gameObject.activeInHierarchy}, renderers visible {shown}/{total}");
    }

    // ---- Helpers --------------------------------------------------------------------------------------

    private bool FindCamera()
    {
        if (_camera == null) _camera = Camera.main != null ? Camera.main : FindObjectOfType<Camera>();
        return _camera != null;
    }

    /// <summary>True when the click belongs to a UI button instead (menu buttons sit close to the logo).</summary>
    private bool IsOverButton()
    {
        var events = EventSystem.current;
        if (events == null) return false;
        var pointer = new PointerEventData(events) { position = Input.mousePosition };
        _hits.Clear();
        events.RaycastAll(pointer, _hits);
        foreach (RaycastResult hit in _hits)
        {
            if (hit.gameObject.GetComponentInParent<Selectable>() != null) return true;
        }
        return false;
    }

    /// <summary>Where Amber can be clicked: the space just above the letter she sits on.</summary>
    private bool AmberRect(out Rect rect)
    {
        rect = default;
        if (_amberSeat == null || !ScreenRect(_amberSeat.renderer, out Rect seat)) return false;
        rect = Rect.MinMaxRect(seat.xMin, seat.yMax - seat.height * 0.15f, seat.xMax, seat.yMax + seat.height * 1.3f);
        return true;
    }

    private bool ScreenRect(Renderer renderer, out Rect rect)
    {
        return ScreenRect(new[] { renderer }, out rect);
    }

    /// <summary>The box a set of renderers covers on screen, in pixels.</summary>
    private bool ScreenRect(Renderer[] renderers, out Rect rect)
    {
        rect = default;
        if (renderers == null || _camera == null) return false;
        bool any = false;
        Vector2 min = Vector2.zero, max = Vector2.zero;
        foreach (Renderer renderer in renderers)
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            Bounds b = renderer.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector2 p = _camera.WorldToScreenPoint(corner);
                if (!any) { min = max = p; any = true; }
                else { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            }
        }
        if (any) rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return any;
    }
}
