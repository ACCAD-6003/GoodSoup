using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The little stop-motion scale pop an object gets when someone uses it. Shared by the player's clicks
/// and Amber's own interactions so both land the same way.
/// </summary>
public static class InteractionPunch
{
    /// <summary>Sizes the object steps through (1 = normal). ObjectInteraction overwrites these with its inspector values.</summary>
    public static float[] Frames = { 1.08f, 1.03f, 0.97f };
    public static float FrameTime = 0.05f;

    /// <summary>Long-lived object to run the pop on, so it still finishes if the used object switches itself off.</summary>
    public static MonoBehaviour Host;

    static readonly HashSet<Transform> Punching = new HashSet<Transform>();

    public static void Play(Transform target, MonoBehaviour fallbackHost = null)
    {
        if (target == null || Frames == null || Frames.Length == 0) return;
        var host = Host != null && Host.isActiveAndEnabled ? Host : fallbackHost;
        if (host == null || !host.isActiveAndEnabled || !Punching.Add(target)) return;
        host.StartCoroutine(Run(target));
    }

    static IEnumerator Run(Transform target)
    {
        Vector3 restingScale = target.localScale;
        try
        {
            foreach (float size in Frames)
            {
                if (target == null) yield break;
                target.localScale = restingScale * size;
                yield return new WaitForSecondsRealtime(FrameTime);
            }
            if (target != null) target.localScale = restingScale;
        }
        finally
        {
            Punching.Remove(target);
        }
    }
}
