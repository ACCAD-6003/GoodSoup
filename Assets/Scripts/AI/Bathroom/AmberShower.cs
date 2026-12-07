using Assets.Scripts.Objects.Interactions;
using Assets.Scripts.UI;
using BehaviorTree;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AmberShower : Node
{
    bool startedShowering = false;
    bool finishedShowering = false;
    public AmberUseShower _shower;
    public override NodeState Evaluate()
    {
        // The preceding "Start Shower" node starts the shower. If this node is ever used without
        // it, start it here, but never a second time (that re-ran the whole shower start-up).
        if (!startedShowering) {
            startedShowering = true;
            if (_shower._showerState == AmberUseShower.ShowerState.NOT_USING && !StoryDatastore.Instance.DoneShowering.Value)
            {
                _shower.StartAction();
            }
        }
        if (finishedShowering) {
            state = NodeState.SUCCESS;
            return NodeState.SUCCESS;
        }
        if (StoryDatastore.Instance.DoneShowering.Value)
        {
            finishedShowering = true;
            _shower.TurnOffShower();
            state = NodeState.SUCCESS;
            return NodeState.SUCCESS;
        }
        return NodeState.RUNNING;
    }
}