using BehaviorTree;

/// <summary>Fades the whole screen to black and waits until it is. The next scene load fades back in.</summary>
public class FadeScreenToBlack : Node
{
    public float _seconds = 1.5f;
    bool _started;

    public override NodeState Evaluate()
    {
        if (!_started)
        {
            _started = true;
            ScreenFader.FadeToBlack(_seconds);
        }
        state = ScreenFader.IsBlack ? NodeState.SUCCESS : NodeState.RUNNING;
        return state;
    }
}
