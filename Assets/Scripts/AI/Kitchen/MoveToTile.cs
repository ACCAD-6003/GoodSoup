using BehaviorTree;
using System;
using System.Collections.Generic;
using System.Linq;

using System.Text;
using System.Threading.Tasks;

using UnityEngine;

namespace Assets.Scripts.AI.Kitchen
{
    public enum MoveDir { UP, DOWN, LEFT, RIGHT }
    public class MoveToTile : Node
    {
        public static Dictionary<MoveDir, Vector3> MoveDirections = new()
        {
            { MoveDir.UP, new Vector3(0,0,1) },
            { MoveDir.DOWN, new Vector3(0,0,-1) },
            { MoveDir.LEFT, new Vector3(-1,0,0) },
            { MoveDir.RIGHT, new Vector3(1, 0, 0) }
        };
        public grid_manager _grid;
        bool _subscribed = false, _destReached = false;
        public tile _tile;
        public MoveDir _dirAtEnd;
        private void ReachedDest() {
            // PathfindingCompleted fires for every finished walk; ignore ones that didn't end on our tile.
            if (_destReached || _grid.char_s.tile_s != _tile) return;
            _grid.char_s.PathfindingCompleted -= ReachedDest;
            _destReached = true;
            _grid.char_s.SetArbitraryRot(MoveDirections[_dirAtEnd]);
        }
        public override NodeState Evaluate()
        {
            if (_destReached) {
                state = NodeState.SUCCESS;
                return NodeState.SUCCESS;
            }
            if (!_subscribed) {
                _subscribed = true;
                _grid.char_s.PathfindingCompleted += ReachedDest;
            }
            if (_grid.dest_tile != _tile) {
                // First run, or another node sent Amber somewhere else in the meantime.
                _grid.dest_tile = _tile;
                _grid.char_s.SetLookRotWhenComplete(MoveDirections[_dirAtEnd]);
            }
            // Already standing there: no walk happens, so no completion event would ever arrive.
            if (!_grid.char_s.moving && _grid.char_s.tile_s == _tile) ReachedDest();
            if (_destReached) {
                state = NodeState.SUCCESS;
                return NodeState.SUCCESS;
            }
            state = NodeState.RUNNING;
            return NodeState.RUNNING;
        }
        private void OnDestroy() {
            if (_subscribed && _grid != null && _grid.char_s != null) _grid.char_s.PathfindingCompleted -= ReachedDest;
        }
    }
}
