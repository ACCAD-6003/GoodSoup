using BehaviorTree;
using System;

namespace Assets.Scripts.AI
{
    internal class WaitForBookHit : Node
    {
        private bool _performed = false;
        public const float WokenByBookAnnoyance = 0.5f;
        public void Awake()
        {
            StoryDatastore.Instance.AnyBookDropped.Changed += InteractionCompleted;
        }
        private void InteractionCompleted(bool b, bool b2)
        {
            if (!b2) {
                return;
            }
            // Woken by a book hitting the floor: a little annoyed. (Blowing the whole shelf over is worse; see
            // PullObjectWithPhysics.)
            if (!StoryDatastore.Instance.AmberOutOfBed.Value)
            {
                StoryDatastore.Instance.Annoyance.Value += WokenByBookAnnoyance;
            }
            _performed = true;
        }
        public override NodeState Evaluate()
        {
            return _performed ? NodeState.SUCCESS : NodeState.FAILURE;
        }
    }
}