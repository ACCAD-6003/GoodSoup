using BehaviorTree;
using System.Collections.Generic;
using static StoryDatastore;

/// <summary>
/// Runs its nodes in order, but only if a story value matches when this node is first reached
/// (e.g. only walk over and close the curtains if they're open). Otherwise it is skipped.
/// </summary>
public class RunIfStoryData : Node
{
    public StoryDataType _storyData;
    public string _value = "TRUE";
    public List<Node> nodes = new List<Node>();
    bool _decided, _run;

    public override NodeState Evaluate()
    {
        if (!_decided)
        {
            _decided = true;
            var current = Instance.GetStoryDataValue(_storyData);
            _run = current != null && string.Equals(current.ToString(), _value, System.StringComparison.OrdinalIgnoreCase);
        }
        if (!_run) { state = NodeState.SUCCESS; return state; }
        foreach (Node node in nodes)
        {
            var result = node.Evaluate();
            if (result == NodeState.SUCCESS) continue;
            state = result;
            return state;
        }
        state = NodeState.SUCCESS;
        return state;
    }
}
