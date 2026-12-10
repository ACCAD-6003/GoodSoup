using System;
using System.Collections;
using UnityEngine;

namespace Assets.Scripts.AI
{
    public enum MountState { BED, NAVIGATION, SITTING }
    public class AmberMount : MonoBehaviour
    {
        public Action CompletedMounting;
        [SerializeField] private GameObject _mount;
        [SerializeField] private bool _enabledOnLoad = false;

        // Each mount is a separately posed copy of Amber, so switching is a hard swap of one model for another.
        // To soften it, the outgoing pose dips for a single frame, then the incoming pose hops across from where
        // the old one was and pops up to size. It is stepped on purpose (a few held frames) to read as stop
        // motion, and kept very short so you never watch her visibly shrink. The swap still takes the same
        // total time as before (the frames are padded with a plain wait), so her routine timing is unchanged.
        [Header("Pose change")]
        [Tooltip("Off = the old instant swap.")]
        [SerializeField] private bool _easePoseChange = true;
        [Tooltip("How long each held frame lasts, in seconds.")]
        [SerializeField] private float _poseFrameTime = 0.045f;
        [Tooltip("The new pose only hops across if the old one was within this distance; further than that it just pops in.")]
        [SerializeField] private float _maxHopDistance = 4f;

        // Size of the outgoing pose on each held frame, then of the incoming pose (with how far along the hop it is).
        private static readonly float[] ShrinkFrames = { 0.93f };
        private static readonly float[] GrowFrames = { 0.90f, 1.06f };
        private static readonly float[] HopFrames = { 0.55f, 1.00f };
        // Length of each half of the swap, as it has always been.
        private const float HalfSwapSeconds = 0.3f;

        private bool _posed;
        private Vector3 _homeLocalPosition, _homeLocalScale;

        void Awake() {
            // She's moved by the grid; her animations' root motion would only drift the model (she'd sink).
            PinnedRootMotion.PinAll(_mount);
            if (_enabledOnLoad && StoryDatastore.Instance.CurrentGamePhase.Value == GamePhase.TUTORIAL_BEDROOM) {
                PerformMount();
                return;
            }
            if (_enabledOnLoad) {
                PerformMount();
            }
            _mount.SetActive(false);
        }
        public void Mount() {
            StartCoroutine(nameof(MountWithDelay));
        }
        private void PerformMount() {
            _mount.SetActive(true);
            FindObjectOfType<ObjectInteraction>().Amber = _mount.transform;
        }
        /// <summary>True while this pose of Amber is the one showing.</summary>
        public bool IsShowing => _mount != null && _mount.activeInHierarchy;
        /// <summary>True while this pose is part-way through swapping in.</summary>
        public bool IsSwitching => _switching && isActiveAndEnabled;
        private bool _switching;

        public void RefreshAmberAppearance() {

        }
        private void UnMountAllOthers() {
            foreach (AmberMount mount in FindObjectsOfType<AmberMount>())
            {
                if (mount != this)
                {
                    mount.UnMount();
                }
            }
        }
        private IEnumerator MountWithDelay() {
            _switching = true;
            // The pose that is currently showing, if any.
            AmberMount outgoing = null;
            foreach (AmberMount mount in FindObjectsOfType<AmberMount>())
            {
                if (mount != this && mount._mount != null && mount._mount.activeInHierarchy) outgoing = mount;
            }

            bool ease = _easePoseChange && _mount != null && !_mount.activeInHierarchy;
            Vector3 outgoingCentre = Vector3.zero;
            bool hasOutgoing = ease && outgoing != null && outgoing.TryGetFeet(out outgoingCentre);

            if (hasOutgoing)
            {
                // Hold still, then the outgoing pose dips for one frame right before it goes.
                float dip = ShrinkFrames.Length * _poseFrameTime;
                yield return new WaitForSeconds(Mathf.Max(0f, HalfSwapSeconds - dip));
                outgoing.BeginPose();
                foreach (float size in ShrinkFrames)
                {
                    outgoing.ApplyPose(size, Vector3.zero);
                    yield return new WaitForSeconds(_poseFrameTime);
                }
            }
            else
            {
                yield return new WaitForSeconds(HalfSwapSeconds);
            }

            PerformMount();
            UnMountAllOthers();

            if (ease && TryGetFeet(out Vector3 homeCentre))
            {
                // Incoming pose hops over from where the old one stood, and pops up to full size.
                Vector3 hop = hasOutgoing ? outgoingCentre - homeCentre : Vector3.zero;
                if (hop.magnitude > _maxHopDistance) hop = Vector3.zero;
                BeginPose();
                for (int i = 0; i < GrowFrames.Length; i++)
                {
                    ApplyPose(GrowFrames[i], hop * (1f - HopFrames[i]));
                    yield return new WaitForSeconds(_poseFrameTime);
                }
                EndPose();
                yield return new WaitForSeconds(Mathf.Max(0f, HalfSwapSeconds - GrowFrames.Length * _poseFrameTime));
            }
            else
            {
                yield return new WaitForSeconds(HalfSwapSeconds);
            }
            _switching = false;
            CompletedMounting?.Invoke();
        }
        public void UnMount() {
            EndPose();
            _mount.SetActive(false);
        }

        /// <summary>Bottom-centre of the visible model, which is steadier than its pivot (pivots are not always at her feet).</summary>
        private bool TryGetFeet(out Vector3 feet) {
            feet = Vector3.zero;
            var renderers = _mount.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return false;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            return true;
        }
        private void BeginPose() {
            if (_posed) return;
            _posed = true;
            _homeLocalPosition = _mount.transform.localPosition;
            _homeLocalScale = _mount.transform.localScale;
        }
        /// <summary>Scales the model about its feet and nudges it by a world-space offset, relative to its resting place.</summary>
        private void ApplyPose(float size, Vector3 worldOffset) {
            if (!_posed) return;
            Transform model = _mount.transform;
            model.localPosition = _homeLocalPosition;
            model.localScale = _homeLocalScale;
            if (!TryGetFeet(out Vector3 feet)) return;
            // Uniform scale about a point: move the pivot towards that point by the same factor.
            model.position = feet + (model.position - feet) * size + worldOffset;
            model.localScale = _homeLocalScale * size;
        }
        private void EndPose() {
            if (!_posed) return;
            _posed = false;
            _mount.transform.localPosition = _homeLocalPosition;
            _mount.transform.localScale = _homeLocalScale;
        }
    }
}
