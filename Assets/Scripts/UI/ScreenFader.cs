using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// A black screen that fades in over everything, loads a scene behind it, then fades back out.
/// Lives on its own object that survives the load, so the fade-in happens in the new scene too.
/// </summary>
public class ScreenFader : MonoBehaviour
{
    /// <summary>How long each half of an ordinary scene change takes.</summary>
    public const float QuickFade = 0.45f;

    static ScreenFader _current;
    Image _black;
    bool _loading;

    /// <summary>True while a fade is running (a scene is about to change, or has just changed).</summary>
    public static bool Busy => _current != null && _current._loading;

    /// <summary>Fades to black, loads the scene, fades back in. Ignored if a fade is already under way.</summary>
    public static void LoadScene(string sceneName, float fadeOut = QuickFade, float fadeIn = QuickFade)
    {
        // One scene change at a time; but a screen that was only faded to black (FadeToBlack) can go on to load.
        if (_current != null && _current._loading) return;
        if (_current == null) Create();
        _current._loading = true;
        _current.StopAllCoroutines();
        _current.StartCoroutine(_current.FadeAndLoad(sceneName, fadeOut, fadeIn));
    }

    /// <summary>Fades to black and stays black (see IsBlack). A later LoadScene then loads straight away and
    /// only fades in. If something else changes the scene instead (quitting from the pause menu), the black
    /// goes away with the old scene.</summary>
    public static void FadeToBlack(float seconds)
    {
        if (_current != null && _current._loading) return;
        if (_current == null) Create();
        _current.StopAllCoroutines();
        _current.StartCoroutine(_current.Fade(_current._black.color.a, 1f, seconds));
    }

    /// <summary>True once the screen is fully black.</summary>
    public static bool IsBlack => _current != null && _current._black.color.a >= 1f;

    void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Additive loads are rooms swapping in under the black; only a full scene change we didn't ask for ends it.
        if (!_loading && mode == LoadSceneMode.Single) Destroy(gameObject);
    }

    static ScreenFader Create()
    {
        var go = new GameObject("Screen Fader");
        DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        go.AddComponent<GraphicRaycaster>();
        var image = new GameObject("Black", typeof(RectTransform), typeof(Image));
        image.transform.SetParent(go.transform, false);
        var rect = (RectTransform)image.transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        _current = go.AddComponent<ScreenFader>();
        _current._black = image.GetComponent<Image>();
        // Swallows clicks while the screen is going dark.
        _current._black.raycastTarget = true;
        _current._black.color = new Color(0f, 0f, 0f, 0f);
        return _current;
    }

    IEnumerator FadeAndLoad(string sceneName, float fadeOut, float fadeIn)
    {
        yield return Fade(_black.color.a, 1f, fadeOut * (1f - _black.color.a));
        SceneManager.LoadScene(sceneName);
        // Let the new scene draw its first frame under the black before revealing it.
        yield return null;
        yield return null;
        yield return Fade(1f, 0f, fadeIn);
        _current = null;
        Destroy(gameObject);
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        // Unscaled: pop-ups and the pause menu set timeScale to 0.
        for (float t = 0f; t < seconds && seconds > 0f; t += Time.unscaledDeltaTime)
        {
            _black.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        _black.color = new Color(0f, 0f, 0f, to);
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (_current == this) _current = null;
    }
}
