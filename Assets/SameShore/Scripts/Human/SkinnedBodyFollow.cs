using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// Drives the bones of the rigged (skinned) human model from the procedural segment pivots that
    /// HumanAvatar / HumanPuppet already solve (pivot at the proximal joint, +Y along the bone, +Z forward).
    /// At Awake the bones are in their rest (A-) pose: for each link the rotation offset between the pivot frame
    /// that matches that rest pose and the bone is stored, then every frame bone = pivot * offset.
    /// Runs after the solvers (LateUpdate, late execution order).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class SkinnedBodyFollow : MonoBehaviour
    {
        [System.Serializable]
        public class Link
        {
            public Transform pivot;
            public Transform bone;
            [Tooltip("Rest direction of the bone (proximal -> distal), in this model's local space.")]
            public Vector3 restDir = Vector3.up;
            [Tooltip("Pivot posed as LookRotation(forward, up) (feet) instead of along the bone.")]
            public bool upright;
            [Tooltip("Copy the pivot's scale (used to collapse the hands when the controller hands are drawn).")]
            public bool copyScale;
            [System.NonSerialized] public Quaternion offset;
        }

        public Link[] links;
        [Tooltip("The model's facing direction at rest, local space.")]
        public Vector3 restForward = Vector3.forward;
        [Tooltip("First-person body: the head bone is collapsed so the camera (the eyes) never sees the inside of the head.")]
        public Transform hideBone;
        public bool followPositions = true;

        bool _ready;

        void Awake() => Capture();

        void Capture()
        {
            if (links == null) return;
            Vector3 fwd = transform.TransformDirection(restForward);
            foreach (var l in links)
            {
                if (l == null || l.bone == null) continue;
                Vector3 dir = transform.TransformDirection(l.restDir).normalized;
                Quaternion pivotRest = l.upright
                    ? Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, Vector3.up).normalized, Vector3.up)
                    : Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, dir).normalized, dir);
                l.offset = Quaternion.Inverse(pivotRest) * l.bone.rotation;
            }
            _ready = true;
        }

        void LateUpdate()
        {
            if (!_ready || links == null) return;
            foreach (var l in links)
            {
                if (l == null || l.bone == null || l.pivot == null) continue;
                l.bone.rotation = l.pivot.rotation * l.offset;
                if (followPositions) l.bone.position = l.pivot.position;
                if (l.copyScale) l.bone.localScale = l.pivot.localScale;
            }
            if (hideBone != null) hideBone.localScale = Vector3.one * 0.001f;
        }
    }
}
