using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Gives every UI button the same feel as clicking objects in the rooms, with no per-button setup:
///  - a button grows slightly while the pointer is over it,
///  - pressing it plays a short stepped "pop" (a few held frames, stop-motion style),
///  - any sound the button plays from its On Click list gets a little random pitch, so repeated clicks
///    don't sound identical.
/// It boots itself, lives across scenes, and runs on real time so it also works in the pause menu.
/// Set <see cref="Enabled"/> to false to switch it all off.
/// </summary>
public class UIClickFeel : MonoBehaviour
{
    public static bool Enabled = true;

    private const float HoverSize = 1.04f;
    // Sizes a button steps through when pressed (relative to its resting size), and how long each is held.
    private static readonly float[] PressFrames = { 0.92f, 1.07f, 1.02f };
    private const float PressFrameTime = 0.045f;
    private const float PitchVariation = 0.06f;

    private class Feel
    {
        public Vector3 restingScale;
        // What this script last set the button's size to, to spot something else resizing it.
        public Vector3 applied;
        public float hover = 1f, press = 1f;
        public bool pressing;
    }

    private readonly Dictionary<Transform, Feel> _feels = new Dictionary<Transform, Feel>();
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();
    private readonly List<Transform> _finished = new List<Transform>();
    private Transform _hovered;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindObjectsOfType<UIClickFeel>().Length > 0) return;
        var go = new GameObject("UIClickFeel (runtime)");
        DontDestroyOnLoad(go);
        go.AddComponent<UIClickFeel>();
    }

    /// <summary>The button or toggle under the pointer, if it can currently be used.</summary>
    private Selectable FindUnderPointer()
    {
        var events = EventSystem.current;
        if (events == null) return null;
        var pointer = new PointerEventData(events) { position = Input.mousePosition };
        _hits.Clear();
        events.RaycastAll(pointer, _hits);
        if (_hits.Count == 0) return null;
        // Only the front-most thing counts: a button hidden behind a panel is not being hovered.
        var selectable = _hits[0].gameObject.GetComponentInParent<Selectable>();
        if (selectable == null || !selectable.IsInteractable()) return null;
        return (selectable is Button || selectable is Toggle) ? selectable : null;
    }

    private Feel GetFeel(Transform target)
    {
        if (!_feels.TryGetValue(target, out Feel feel))
        {
            feel = new Feel { restingScale = target.localScale, applied = target.localScale };
            _feels[target] = feel;
        }
        return feel;
    }

    private void Update()
    {
        Selectable under = Enabled ? FindUnderPointer() : null;
        Transform hovered = under != null ? under.transform : null;

        if (hovered != _hovered)
        {
            if (_hovered != null && _feels.TryGetValue(_hovered, out Feel old)) old.hover = 1f;
            _hovered = hovered;
            if (_hovered != null) GetFeel(_hovered).hover = HoverSize;
        }

        if (under != null && Input.GetMouseButtonDown(0))
        {
            VaryClickSoundPitch(under);
            Feel feel = GetFeel(under.transform);
            if (!feel.pressing) StartCoroutine(Press(under.transform, feel));
        }

        // Apply, and forget buttons that are back to normal (or were destroyed with their scene).
        _finished.Clear();
        foreach (var entry in _feels)
        {
            Transform target = entry.Key;
            Feel feel = entry.Value;
            if (target == null) { _finished.Add(target); continue; }
            // If the size is not what was left here last frame, something else is animating the button
            // (the title buttons zoom in, for one). Follow it, so the size it ends on is the resting size
            // rather than whatever it happened to be when the pointer first touched it.
            if ((target.localScale - feel.applied).sqrMagnitude > 1e-10f) feel.restingScale = target.localScale;
            feel.applied = feel.restingScale * (feel.hover * feel.press);
            target.localScale = feel.applied;
            if (!feel.pressing && feel.hover == 1f) _finished.Add(target);
        }
        foreach (Transform target in _finished) _feels.Remove(target);
    }

    private IEnumerator Press(Transform target, Feel feel)
    {
        feel.pressing = true;
        foreach (float size in PressFrames)
        {
            feel.press = size;
            yield return new WaitForSecondsRealtime(PressFrameTime);
            if (target == null) yield break;
        }
        feel.press = 1f;
        feel.pressing = false;
    }

    /// <summary>
    /// Buttons play their click sound by calling an AudioSource from the On Click list in the inspector.
    /// The click fires on release, so nudging those sources' pitch on press changes how this click sounds.
    /// </summary>
    private static void VaryClickSoundPitch(Selectable selectable)
    {
        if (!(selectable is Button button)) return;
        int count = button.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            // Only one-shot click sounds; never retune a looping source such as music.
            if (button.onClick.GetPersistentTarget(i) is AudioSource source
                && button.onClick.GetPersistentMethodName(i) == "PlayOneShot" && !source.loop)
            {
                source.pitch = Random.Range(1f - PitchVariation, 1f + PitchVariation);
            }
        }
    }
}
