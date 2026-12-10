using UnityEngine;

namespace Assets.Scripts.AI
{
    /// <summary>
    /// Amber's models have "Apply Root Motion" on, but she is moved by the grid, not by her animations. Left alone,
    /// every walk start/stop nudges the model off its resting spot, and those nudges add up until she sinks into
    /// the floor. Having this on the same object as the Animator takes over root motion (Unity hands it to
    /// <see cref="OnAnimatorMove"/>), so it's thrown away, and the model is held at the offset it was placed at.
    /// </summary>
    [DisallowMultipleComponent]
    public class PinnedRootMotion : MonoBehaviour
    {
        Vector3 _restingLocalPosition;

        void Awake() => _restingLocalPosition = transform.localPosition;

        // Root motion arrives here instead of moving the transform; ignore it.
        void OnAnimatorMove() { }

        void LateUpdate()
        {
            if (transform.localPosition != _restingLocalPosition) transform.localPosition = _restingLocalPosition;
        }

        /// <summary>Pins every root-motion Animator under (and including) this object.</summary>
        public static void PinAll(GameObject root)
        {
            if (root == null) return;
            foreach (var a in root.GetComponentsInChildren<Animator>(true))
                if (a.applyRootMotion && a.GetComponent<PinnedRootMotion>() == null)
                    a.gameObject.AddComponent<PinnedRootMotion>();
        }
    }
}
