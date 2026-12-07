using UnityEngine;

/// <summary>
/// Keeps the game rendering at 1920x1080 on every monitor, so the pixel art, dithering and UI are the
/// same size on a 1080p, 1440p or 4K display (the display just scales the finished picture up).
/// Without this, a saved setting or a fullscreen toggle can switch the game to the monitor's native
/// resolution, where every "3 screen pixel" effect comes out smaller.
/// Builds only: in the editor, set the Game view to "Full HD (1920x1080)" to see the same thing.
/// </summary>
public class FixedRenderResolution : MonoBehaviour
{
    private const int Width = 1920;
    private const int Height = 1080;
    private const float CheckInterval = 1f;

    private float _nextCheck;

#if !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        // Borderless fullscreen: works on every graphics API and never changes the monitor's own mode.
        Screen.SetResolution(Width, Height, FullScreenMode.FullScreenWindow);

        var go = new GameObject("FixedRenderResolution (runtime)");
        DontDestroyOnLoad(go);
        go.AddComponent<FixedRenderResolution>();
    }
#endif

    private void Update()
    {
        // Alt+Enter and similar can change the resolution behind our back; put it back, keeping
        // whichever of fullscreen / windowed the player chose.
        if (Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + CheckInterval;
        if (Screen.width != Width || Screen.height != Height)
        {
            Screen.SetResolution(Width, Height, Screen.fullScreenMode);
        }
    }
}
