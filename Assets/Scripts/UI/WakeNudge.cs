using Assets.Scripts.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// First run only: the gentle way to wake Amber (alarm clock, then the curtains) isn't obvious, so if the player
/// hangs around without doing anything, a small tooltip points at the next step. Doesn't pause; disappears as soon as
/// they act. Once she's out of bed it never shows again (remembered in the save).
/// </summary>
public class WakeNudge : MonoBehaviour
{
    const string Key = "wake-nudge";
    // Seconds of the player doing nothing before each hint appears.
    const float IdleBeforeClockHint = 12f, IdleBeforeCurtainHint = 8f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Bedroom" || TeachingMoment.Seen(Key)) return;
        var data = StoryDatastore.Instance;
        if (data == null || data.CurrentGamePhase.Value != GamePhase.TUTORIAL_BEDROOM) return;
        var go = new GameObject("Wake Nudge");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<WakeNudge>();
    }

    Transform _clock, _curtains;
    RectTransform _tip, _canvasRect;
    TextMeshProUGUI _text;
    Transform _pointingAt;
    bool _sittingUp;
    float _sittingUpAt = -1f, _startedAt;

    void Start()
    {
        _startedAt = Time.time;
        var clock = FindAnyObjectByType<RingingClock>();
        _clock = clock != null ? clock.transform : null;
        var curtains = FindAnyObjectByType<SwitchCurtains>();
        var curtainsObject = curtains != null ? curtains.GetComponentInParent<InteractableObject>() : null;
        _curtains = curtainsObject != null ? curtainsObject.transform : curtains != null ? curtains.transform : null;
        BuildTip();
    }

    void Update()
    {
        var data = StoryDatastore.Instance;
        if (data == null || data.CurrentGamePhase.Value != GamePhase.TUTORIAL_BEDROOM || data.AmberOutOfBed.Value)
        {
            // She's up: the player has the idea now (or found another way). Don't show this again.
            TeachingMoment.MarkSeen(Key);
            Destroy(gameObject);
            return;
        }

        var ui = UIManager.Instance;
        if (!_sittingUp && ui != null && ui.IsShowing(UIElements.BubbleIcon.OK_IM_COMING)) { _sittingUp = true; _sittingUpAt = Time.time; }

        float idle = Time.time - Mathf.Max(Mathf.Max(ObjectInteraction.LastPlayerClickTime, _startedAt), _sittingUp ? _sittingUpAt : 0f);
        Transform want = null;
        string say = null;
        if (data.AnyBookDropped.Value || data.CurtainsOpen.Value) want = null; // woken another way
        else if (!_sittingUp && ObjectInteraction.AmberAsleepInBed && idle > IdleBeforeClockHint) { want = _clock; say = "PSST... THE ALARM CLOCK"; }
        else if (_sittingUp && idle > IdleBeforeCurtainHint) { want = _curtains; say = "STILL GROGGY... LET SOME SUN IN!"; }
        if (PauseScreen.Paused || TeachingMoment.Showing) want = null;

        _pointingAt = want;
        _tip.gameObject.SetActive(want != null);
        if (want == null) return;
        if (_text.text != say) _text.text = say;
        Follow();
    }

    void Follow()
    {
        var cam = Camera.main;
        if (cam == null || _pointingAt == null) return;
        Vector3 top = _pointingAt.position;
        foreach (var r in _pointingAt.GetComponentsInChildren<Renderer>())
            if (r.enabled && r.gameObject.activeInHierarchy) top.y = Mathf.Max(top.y, r.bounds.max.y);
        Vector3 screen = cam.WorldToScreenPoint(top);
        float toCanvas = _canvasRect.rect.width / Mathf.Max(1, Screen.width);
        // A slow bob so it catches the eye.
        float bob = Mathf.Round(Mathf.Sin(Time.unscaledTime * 3f) * 1.5f) * 4f;
        _tip.anchoredPosition = new Vector2(screen.x * toCanvas, screen.y * toCanvas + 30f + bob);
    }

    void BuildTip()
    {
        var canvasGo = new GameObject("Wake Nudge Canvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        _canvasRect = (RectTransform)canvasGo.transform;

        _tip = NewRect("Tip", canvasGo.transform);
        _tip.anchorMin = _tip.anchorMax = Vector2.zero;
        _tip.pivot = new Vector2(0.5f, 0f);
        _tip.sizeDelta = new Vector2(520, 74);

        // Arrow under the box (a diamond, half hidden behind it), then the box with a light border.
        var arrow = NewRect("Arrow", _tip);
        arrow.anchorMin = arrow.anchorMax = new Vector2(0.5f, 0f);
        arrow.sizeDelta = new Vector2(26, 26);
        arrow.anchoredPosition = new Vector2(0, 0);
        arrow.localRotation = Quaternion.Euler(0, 0, 45);
        arrow.gameObject.AddComponent<Image>().color = new Color(0.93f, 0.86f, 1f, 1f);
        var box = NewRect("Box", _tip);
        box.anchorMin = Vector2.zero; box.anchorMax = Vector2.one; box.offsetMin = Vector2.zero; box.offsetMax = Vector2.zero;
        box.gameObject.AddComponent<Image>().color = new Color(0.93f, 0.86f, 1f, 1f);
        var inner = NewRect("Inner", box);
        inner.anchorMin = Vector2.zero; inner.anchorMax = Vector2.one; inner.offsetMin = new Vector2(4, 4); inner.offsetMax = new Vector2(-4, -4);
        inner.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.09f, 0.24f, 0.97f);

        _text = NewRect("Text", inner).gameObject.AddComponent<TextMeshProUGUI>();
        var font = Resources.Load<TMP_FontAsset>("Textures/OutlinedGrapeSoda");
        if (font != null) _text.font = font;
        _text.fontSize = 26;
        _text.color = Color.white;
        _text.alignment = TextAlignmentOptions.Center;
        _text.textWrappingMode = TextWrappingModes.Normal;
        _text.raycastTarget = false;
        var tr = _text.rectTransform; tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = new Vector2(14, 4); tr.offsetMax = new Vector2(-14, -4);
        foreach (var g in _tip.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
        _tip.gameObject.SetActive(false);
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}
