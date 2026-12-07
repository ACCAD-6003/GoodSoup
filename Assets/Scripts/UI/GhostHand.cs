using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class GhostHand : MonoBehaviour
{
    public List<Texture2D> frames;
    private int currFrameIndex = 0;
    [SerializeField] int FPS;

    private static float _wiggleUntil;
    /// <summary>Shakes the cursor side to side for a moment ("can't do that").</summary>
    public static void Wiggle(float seconds)
    {
        _wiggleUntil = Time.unscaledTime + seconds;
    }
    
    private void Awake()
    {
        if (FindObjectsOfType<GhostHand>().Length > 1) {
            Destroy(gameObject);
            return;
        }
        StartCoroutine(PlayGhostHandAnimation());
        DontDestroyOnLoad(transform);
    }
    IEnumerator PlayGhostHandAnimation() {
        // Real time, so the hand keeps animating while paused or in a pop-up and ignores the stopwatch.
        var hotspot = new Vector2(16, 21);
        bool flip = false;
        while (true) {
            if (Time.unscaledTime < _wiggleUntil) {
                // Moving the hotspot slides the picture under the pointer; alternate sides on held frames.
                flip = !flip;
                Cursor.SetCursor(frames[currFrameIndex], hotspot + new Vector2(flip ? 5f : -5f, 0f), CursorMode.ForceSoftware);
                yield return new WaitForSecondsRealtime(0.04f);
                continue;
            }
            Cursor.SetCursor(frames[currFrameIndex], hotspot, CursorMode.ForceSoftware);
            // Wait in short slices so a wiggle starts straight away instead of after the current frame.
            float frameEnds = Time.unscaledTime + 1f / Mathf.Max(1, FPS);
            while (Time.unscaledTime < frameEnds && Time.unscaledTime >= _wiggleUntil) yield return null;
            if (Time.unscaledTime >= frameEnds) currFrameIndex = (currFrameIndex + 1) % frames.Count;
        }
    }
}
