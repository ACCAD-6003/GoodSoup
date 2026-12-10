using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One-time "here's a rule" moments, shown the first time the player runs into a mechanic (clicking something
/// Amber is looking at, spooking her). The game pauses, the screen dims except for a spotlight on the object that
/// tripped it (which also gets a white outline), and a short message waits for OK. Each one shows once per save.
/// </summary>
public class TeachingMoment : MonoBehaviour
{
    /// <summary>True while a moment is on screen (the game is paused and clicks go to the OK button).</summary>
    public static bool Showing { get; private set; }
    /// <summary>Frame the last moment closed on, so the key that closed it doesn't also open the pause menu.</summary>
    public static int ClosedFrame = -1;

    static TeachingMoment _current;

    // Look.
    static readonly Color DimColour = new Color(0.05f, 0.02f, 0.10f, 0.72f);
    static readonly Color PanelColour = new Color(0.16f, 0.09f, 0.24f, 0.97f);
    static readonly Color PanelEdge = new Color(0.93f, 0.86f, 1f, 1f);
    static readonly Color ButtonColour = new Color(0.98f, 0.80f, 0.45f, 1f);
    static readonly Color ButtonText = new Color(0.20f, 0.10f, 0.25f, 1f);
    static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Showing = false; _current = null; }

    /// <summary>Has this moment been shown in this save already?</summary>
    public static bool Seen(string key) => Globals.TipsSeen != null && Globals.TipsSeen.Contains(key);

    /// <summary>Remember a moment as shown (also used by non-pausing tips like the wake-up nudge).</summary>
    public static void MarkSeen(string key)
    {
        Globals.TipsSeen ??= new List<string>();
        if (Globals.TipsSeen.Contains(key)) return;
        Globals.TipsSeen.Add(key);
        Globals.SaveGame();
    }

    /// <summary>Show a moment unless it's been seen before, or another moment / the pause menu is up.</summary>
    public static bool ShowOnce(string key, Object about, string title, string body, bool centred = false)
    {
        if (Seen(key) || Showing || PauseScreen.Paused) return false;
        MarkSeen(key);
        var go = new GameObject("Teaching Moment: " + key);
        _current = go.AddComponent<TeachingMoment>();
        _current.Build(about, title, body, centred);
        return true;
    }

    float _timeScale;
    readonly List<(Renderer r, Color original)> _outlined = new List<(Renderer, Color)>();
    MaterialPropertyBlock _block;
    RectTransform _hole, _top, _bottom, _left, _right, _canvasRect;
    Bounds _bounds;
    bool _hasTarget, _centred;
    RectTransform _panel;
    float _shownAt;

    void Build(Object about, string title, string body, bool centred)
    {
        // Pause, like the pause menu does.
        _timeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Showing = true;
        _shownAt = Time.unscaledTime;

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        _canvasRect = (RectTransform)transform;

        // Spotlight: a soft round hole, with plain dim panels filling the rest of the screen around it.
        Transform target = about is Component c ? c.transform : about is GameObject g ? g.transform : null;
        _hasTarget = target != null && TryGetBounds(target, out _bounds);
        _hole = Rect("Spotlight", transform); var holeImg = _hole.gameObject.AddComponent<RawImage>(); holeImg.texture = HoleTexture(); holeImg.color = DimColour;
        _top = Dim("Dim top"); _bottom = Dim("Dim bottom"); _left = Dim("Dim left"); _right = Dim("Dim right");
        if (_hasTarget) Outline(target); else _hole.gameObject.SetActive(false);
        PlaceSpotlight();

        // Message box.
        var font = Resources.Load<TMP_FontAsset>("Textures/OutlinedGrapeSoda");
        var panel = _panel = Rect("Panel", transform);
        _centred = centred;
        // Bottom of the screen by default; centred when asked.
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, centred ? 0.5f : 0f);
        panel.pivot = new Vector2(0.5f, centred ? 0.5f : 0f);
        panel.sizeDelta = new Vector2(900, 300);
        panel.anchoredPosition = new Vector2(0, centred ? 0 : 70);
        panel.gameObject.AddComponent<Image>().color = PanelEdge;
        var inner = Rect("Inner", panel); Stretch(inner, 6); inner.gameObject.AddComponent<Image>().color = PanelColour;

        var titleText = Text("Title", inner, font, title, 46, PanelEdge);
        titleText.rectTransform.anchorMin = new Vector2(0, 1); titleText.rectTransform.anchorMax = new Vector2(1, 1);
        titleText.rectTransform.pivot = new Vector2(0.5f, 1); titleText.rectTransform.sizeDelta = new Vector2(-60, 64);
        titleText.rectTransform.anchoredPosition = new Vector2(0, -18);
        var bodyText = Text("Body", inner, font, body, 28, Color.white);
        bodyText.rectTransform.anchorMin = new Vector2(0, 0); bodyText.rectTransform.anchorMax = new Vector2(1, 1);
        bodyText.rectTransform.offsetMin = new Vector2(40, 96); bodyText.rectTransform.offsetMax = new Vector2(-40, -84);

        var button = Rect("OK", inner);
        button.anchorMin = button.anchorMax = new Vector2(0.5f, 0f); button.pivot = new Vector2(0.5f, 0f);
        button.sizeDelta = new Vector2(180, 60); button.anchoredPosition = new Vector2(0, 18);
        var buttonImage = button.gameObject.AddComponent<Image>(); buttonImage.color = ButtonColour;
        var b = button.gameObject.AddComponent<Button>();
        b.targetGraphic = buttonImage;
        var colours = b.colors; colours.highlightedColor = new Color(1f, 0.92f, 0.7f); colours.pressedColor = new Color(0.85f, 0.65f, 0.35f); b.colors = colours;
        b.onClick.AddListener(Close);
        var okText = Text("Label", button, font, "OK", 34, ButtonText);
        Stretch(okText.rectTransform, 0);

        EnsureEventSystem();
        PlaceSpotlight(); // again, now the panel exists to be placed
    }

    void Update()
    {
        // Keep the spotlight on the object if the window changes size.
        PlaceSpotlight();
        // Keyboard: Enter / Space / Escape also continue (after a moment, so a held key doesn't skip it).
        if (Time.unscaledTime - _shownAt > 0.4f &&
            (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            Close();
    }

    void Close()
    {
        if (this == null) return;
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        foreach (var (r, original) in _outlined)
        {
            if (r == null) continue;
            r.GetPropertyBlock(_block);
            _block.SetColor(OutlineColorId, original);
            r.SetPropertyBlock(_block);
        }
        if (_current == this)
        {
            Time.timeScale = _timeScale;
            AudioListener.pause = false;
            Showing = false;
            _current = null;
            ClosedFrame = Time.frameCount;
        }
    }

    // ---- Spotlight -------------------------------------------------------------------------------------------

    void PlaceSpotlight()
    {
        Vector2 size = _canvasRect.rect.size;
        Vector2 centre = size * 0.5f;
        float radius = 0f;
        var cam = Camera.main;
        if (_hasTarget && cam != null)
        {
            // Screen-space box around the object, converted to canvas units.
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue), max = new Vector3(float.MinValue, float.MinValue);
            Vector3 e = _bounds.extents, ctr = _bounds.center;
            for (int i = 0; i < 8; i++)
            {
                var p = cam.WorldToScreenPoint(ctr + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                min = Vector3.Min(min, p); max = Vector3.Max(max, p);
            }
            float toCanvas = size.x / Mathf.Max(1, Screen.width);
            centre = (Vector2)(min + max) * 0.5f * toCanvas;
            radius = Mathf.Max(90f, Mathf.Max(max.x - min.x, max.y - min.y) * toCanvas * 0.75f + 40f);
        }
        FitPanel(size);
        if (_centred) PlacePanel(size, centre, radius);
        float d = radius * 2f;
        Place(_hole, centre.x - radius, centre.y - radius, d, d);
        // The four dim panels around the hole (they overlap at the corners, which is fine: same colour, but
        // avoid stacking by making left/right only as tall as the hole).
        float x0 = centre.x - radius, x1 = centre.x + radius, y0 = centre.y - radius, y1 = centre.y + radius;
        if (!_hasTarget) { x0 = x1 = centre.x; y0 = y1 = centre.y; }
        Place(_bottom, 0, 0, size.x, Mathf.Max(0, y0));
        Place(_top, 0, y1, size.x, Mathf.Max(0, size.y - y1));
        Place(_left, 0, y0, Mathf.Max(0, x0), y1 - y0);
        Place(_right, x1, y0, Mathf.Max(0, size.x - x1), y1 - y0);
    }

    /// <summary>Shrink the panel on a very narrow or short window so it never runs off the screen.</summary>
    void FitPanel(Vector2 screen)
    {
        if (_panel == null) return;
        const float margin = 20f;
        Vector2 need = _panel.sizeDelta + Vector2.one * (2f * margin);
        float scale = Mathf.Min(1f, screen.x / need.x, (screen.y - (_centred ? 0f : _panel.anchoredPosition.y - margin)) / need.y);
        _panel.localScale = Vector3.one * Mathf.Max(0.1f, scale);
    }

    /// <summary>Centred panel: stays in the middle of the screen unless that would cover the spotlit object,
    /// in which case it moves to the middle of whichever half (top or bottom) the object isn't in.</summary>
    void PlacePanel(Vector2 screen, Vector2 spot, float radius)
    {
        if (_panel == null) return;
        Vector2 half = _panel.sizeDelta * 0.5f * _panel.localScale.x;
        float y = screen.y * 0.5f;
        if (_hasTarget)
        {
            bool overlapsX = Mathf.Abs(spot.x - screen.x * 0.5f) < half.x + radius;
            bool overlapsY = Mathf.Abs(spot.y - y) < half.y + radius;
            if (overlapsX && overlapsY)
            {
                y = spot.y > screen.y * 0.5f ? screen.y * 0.25f : screen.y * 0.75f;
                y = Mathf.Clamp(y, half.y + 20f, screen.y - half.y - 20f);
            }
        }
        _panel.anchoredPosition = new Vector2(0, y - screen.y * 0.5f);
    }

    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    static Texture2D _holeTexture;
    /// <summary>White everywhere except a soft round hole in the middle; tinted with the dim colour.</summary>
    static Texture2D HoleTexture()
    {
        if (_holeTexture != null) return _holeTexture;
        const int n = 128;
        _holeTexture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1.0f, r));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        _holeTexture.SetPixels32(px);
        _holeTexture.Apply();
        return _holeTexture;
    }

    // ---- Highlight -------------------------------------------------------------------------------------------

    void Outline(Transform target)
    {
        _block ??= new MaterialPropertyBlock();
        foreach (var r in target.GetComponentsInChildren<Renderer>())
        {
            if (r == null || !r.enabled || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(OutlineColorId)) continue;
            _outlined.Add((r, r.sharedMaterial.GetColor(OutlineColorId)));
            r.GetPropertyBlock(_block);
            _block.SetColor(OutlineColorId, Color.white);
            r.SetPropertyBlock(_block);
        }
    }

    static bool TryGetBounds(Transform t, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (!any) { b = new Bounds(t.position, Vector3.one * 0.5f); }
        return true;
    }

    // ---- UI helpers ------------------------------------------------------------------------------------------

    RectTransform Dim(string name)
    {
        var rt = Rect(name, transform);
        rt.gameObject.AddComponent<Image>().color = DimColour;
        return rt;
    }

    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
    }

    static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, string text, float size, Color colour)
    {
        var t = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = colour;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }

    static void EnsureEventSystem()
    {
        if (UnityEngine.EventSystems.EventSystem.current != null) return;
        var es = new GameObject("EventSystem (teaching moment)", typeof(UnityEngine.EventSystems.EventSystem));
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        es.transform.SetParent(_current.transform, false);
    }
}
