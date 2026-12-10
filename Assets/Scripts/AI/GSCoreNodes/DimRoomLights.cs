using BehaviorTree;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Night in this room: every light (and the ambient light) turned down to a fraction of its brightness, and the
/// warm daylight through the window turned to cool moonlight. Instant: at bedtime the room is already like this when
/// she walks in (done as the room loads), so there's no visible change.
/// </summary>
public class DimRoomLights : Node
{
    [Range(0f, 1f)] public float _toFraction = 0.3f;
    [Tooltip("Already dim when the room loads during this phase.")]
    public GamePhase _dimOnLoadDuring = GamePhase.SLEEP_TIME;
    [Tooltip("Warm lights (the sun through the window) become this.")]
    public Color _moonlight = new Color(0.55f, 0.68f, 1f);
    [Tooltip("How far every other light is pulled towards the moonlight colour.")]
    [Range(0f, 1f)] public float _coolOthers = 0.45f;

    // Rooms (loaded scenes) that have been dimmed, so nothing is ever dimmed twice.
    static readonly HashSet<Scene> Dimmed = new HashSet<Scene>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Dimmed.Clear();

    void Start()
    {
        var data = StoryDatastore.Instance;
        if (data != null && data.CurrentGamePhase.Value == _dimOnLoadDuring) MakeNight();
    }

    public override NodeState Evaluate()
    {
        MakeNight();
        state = NodeState.SUCCESS;
        return state;
    }

    void MakeNight()
    {
        var scene = gameObject.scene;
        if (!scene.IsValid() || !Dimmed.Add(scene)) return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                light.intensity *= _toFraction;
                var c = light.color;
                bool sunlight = c.r - c.b > 0.5f; // the strongly orange window light
                light.color = sunlight ? _moonlight : Color.Lerp(c, _moonlight, _coolOthers);
            }
        RenderSettings.ambientIntensity *= _toFraction;
    }
}
