using BehaviorTree;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Eases every light in this room (and the ambient light) down to a fraction of its brightness.</summary>
public class DimRoomLights : Node
{
    [Range(0f, 1f)] public float _toFraction = 0.3f;
    public float _seconds = 1.5f;
    readonly List<(Light light, float from)> _lights = new List<(Light, float)>();
    float _ambientFrom, _started = -1f;

    public override NodeState Evaluate()
    {
        if (_started < 0f)
        {
            _started = Time.time;
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var light in root.GetComponentsInChildren<Light>())
                    _lights.Add((light, light.intensity));
            _ambientFrom = RenderSettings.ambientIntensity;
        }
        float t = _seconds <= 0f ? 1f : Mathf.Clamp01((Time.time - _started) / _seconds);
        float k = Mathf.Lerp(1f, _toFraction, Mathf.SmoothStep(0f, 1f, t));
        foreach (var (light, from) in _lights) if (light) light.intensity = from * k;
        RenderSettings.ambientIntensity = _ambientFrom * k;
        state = t >= 1f ? NodeState.SUCCESS : NodeState.RUNNING;
        return state;
    }
}
