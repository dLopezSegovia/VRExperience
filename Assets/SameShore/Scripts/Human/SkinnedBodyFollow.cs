using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// Drives the bones of the rigged (skinned) human model from the procedural segment pivots that
    /// HumanAvatar / HumanPuppet solve (pivot at the proximal joint, +Y along the bone, +Z forward).
    ///
    /// QA fix (neck gap, stretched arms): only the ROOT bone (Hips) is placed at its pivot. Every other bone keeps
    /// its rest attachment to its parent, so the skin can never tear at the neck or the shoulders, and the limbs are
    /// re-solved with an analytic two-bone IK on the model's own bone lengths: the hand/foot reaches the solver's
    /// wrist/ankle target when it can, the elbow/knee bends towards the solver's elbow/knee, and nothing is stretched
    /// when the target is out of reach (the arm extends fully and stops). Twist comes from the solver's pivots.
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
            [System.NonSerialized] public Vector3 dirLocal;   // bone-space direction towards its child joint
        }

        public Link[] links;
        [Tooltip("The model's facing direction at rest, local space.")]
        public Vector3 restForward = Vector3.forward;
        [Tooltip("First-person body: the head bone is collapsed so the camera (the eyes) never sees the inside of the head.")]
        public Transform hideBone;
        [Tooltip("Legacy: every bone at its pivot position (stretches the skin). Off = root only + IK chains.")]
        public bool followPositions = false;
        [Tooltip("First person: hide a forearm (and hand) when it comes closer than this to the camera (drinking, eating). 0 = off.")]
        public float hideArmNearCamera = 0f;

        bool _ready;
        Link _root;
        Chain[] _chains;
        Link _head;

        class Chain
        {
            public Link a, b, c;      // upper, lower, end (hand / foot)
            public float l1, l2;
            public bool arm;
            public bool hidden;
        }

        void Awake() => Capture();

        Link Find(string boneName)
        {
            foreach (var l in links) if (l != null && l.bone != null && l.bone.name == boneName) return l;
            return null;
        }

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
                l.dirLocal = Quaternion.Inverse(l.bone.rotation) * dir;
            }
            _root = Find("Hips") ?? (links.Length > 0 ? links[0] : null);
            _head = Find("Head");
            var list = new System.Collections.Generic.List<Chain>();
            foreach (var s in new[] { "L", "R" })
            {
                foreach (var (u, m, e, arm) in new[] { ("UpperArm.", "Forearm.", "Hand.", true), ("Thigh.", "Shin.", "Foot.", false) })
                {
                    var a = Find(u + s); var b = Find(m + s); var c = Find(e + s);
                    if (a == null || b == null || c == null) continue;
                    list.Add(new Chain { a = a, b = b, c = c, arm = arm,
                                         l1 = (b.bone.position - a.bone.position).magnitude, l2 = (c.bone.position - b.bone.position).magnitude });
                }
            }
            _chains = list.ToArray();
            _ready = true;
        }

        void LateUpdate()
        {
            if (!_ready || links == null) return;
            if (followPositions) { Legacy(); return; }

            // root: the pivot's pose
            if (_root != null && _root.pivot != null)
            {
                _root.bone.rotation = _root.pivot.rotation * _root.offset;
                _root.bone.position = _root.pivot.position;
            }
            // head: rotation only (stays attached to the neck)
            if (_head != null && _head.pivot != null && hideBone != _head.bone)
                _head.bone.rotation = _head.pivot.rotation * _head.offset;

            Transform cam = hideArmNearCamera > 0f ? PlayerRig.Head : null;
            foreach (var ch in _chains)
            {
                if (ch.a.pivot == null || ch.b.pivot == null || ch.c.pivot == null) continue;
                Vector3 shoulder = ch.a.bone.position;
                Vector3 target = ch.c.pivot.position;
                Vector3 elbow = SolveIK(shoulder, target, ch.l1, ch.l2, ch.b.pivot.position);
                Aim(ch.a, elbow - shoulder);
                Aim(ch.b, target - ch.b.bone.position);
                ch.c.bone.rotation = ch.c.pivot.rotation * ch.c.offset;
                Vector3 endScale = ch.c.copyScale ? ch.c.pivot.localScale : Vector3.one;
                if (ch.arm && cam != null)
                {
                    // first person: an arm passing right in front of the eyes (phone or bottle at the face, the shoulder
                    // when looking down to the side) would fill the view: the whole arm is hidden from the shoulder while
                    // any of it is that close (the controller's hand model is still drawn). Collapsing only the forearm
                    // left torn-looking flaps of skin.
                    Vector3 c = cam.position;
                    float dist = Mathf.Min(SegDist(c, ch.a.bone.position, ch.b.bone.position), SegDist(c, ch.b.bone.position, target));
                    if (!ch.hidden && dist < hideArmNearCamera) ch.hidden = true;
                    else if (ch.hidden && dist > hideArmNearCamera + 0.05f) ch.hidden = false;
                    ch.a.bone.localScale = ch.hidden ? Vector3.one * 0.001f : Vector3.one;
                }
                if (ch.c.copyScale) ch.c.bone.localScale = endScale;
            }
            if (hideBone != null) hideBone.localScale = Vector3.one * 0.001f;
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        /// <summary>Bone pose from the solver pivot (keeps the twist), turned so it points exactly along 'dir'.</summary>
        static void Aim(Link l, Vector3 dir)
        {
            if (dir.sqrMagnitude < 1e-10f) return;
            Quaternion q = l.pivot.rotation * l.offset;
            Vector3 cur = q * l.dirLocal;
            l.bone.rotation = Quaternion.FromToRotation(cur, dir.normalized) * q;
        }

        static Vector3 SolveIK(Vector3 a, Vector3 target, float l1, float l2, Vector3 pole)
        {
            Vector3 ab = target - a;
            float d = Mathf.Clamp(ab.magnitude, Mathf.Abs(l1 - l2) + 0.005f, l1 + l2 - 0.0005f);
            Vector3 dir = ab.sqrMagnitude > 1e-10f ? ab.normalized : Vector3.down;
            float x = (l1 * l1 - l2 * l2 + d * d) / (2 * d);
            float h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
            Vector3 bend = Vector3.ProjectOnPlane(pole - a, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Vector3.forward, dir);
            return a + dir * x + bend.normalized * h;
        }

        void Legacy()
        {
            foreach (var l in links)
            {
                if (l == null || l.bone == null || l.pivot == null) continue;
                l.bone.rotation = l.pivot.rotation * l.offset;
                l.bone.position = l.pivot.position;
                if (l.copyScale) l.bone.localScale = l.pivot.localScale;
            }
            if (hideBone != null) hideBone.localScale = Vector3.one * 0.001f;
        }
    }
}
