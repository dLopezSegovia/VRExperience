using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// Procedural flipper animation for the hatchling model (player body and NPC siblings).
    /// Front flippers do a power stroke (sweep back + press down) per crawl stroke; rear flippers
    /// push alternately; idle breathing otherwise.
    /// </summary>
    public class HatchlingAvatar : MonoBehaviour
    {
        public Transform flipperFL, flipperFR, flipperBL, flipperBR, head;
        [Tooltip("Base of the neck (player avatar: turns towards where the player looks, within anatomical limits).")]
        public Transform neck;
        [Header("Neck follows the gaze (player avatar only)")]
        [Tooltip("QA: the camera stays 1:1 with the headset; only the MODEL's neck follows the gaze, limited and smoothed.")]
        public bool followGaze;
        public float maxNeckYaw = 38f;
        public float minNeckPitch = -14f, maxNeckPitch = 16f;
        [Tooltip("Degrees per second the avatar's neck can turn (the real head is never slowed).")]
        public float neckSpeed = 70f;
        public float neckSmoothing = 0.22f;
        [Tooltip("Optional driver. When empty, Phase/Moving are set from code (NPC siblings).")]
        public TurtleController controller;
        public float sweepAngle = 55f;
        public float liftAngle = 18f;
        public float idleSpeed = 1.3f;

        /// <summary>Used when there is no controller: 0..1 stroke phase or -1.</summary>
        public float Phase { get; set; } = -1f;

        Quaternion _fl, _fr, _bl, _br, _head, _neck;
        float _neckYaw, _neckPitch, _neckYawVel, _neckPitchVel;
        /// <summary>Current neck angles of the model (tests).</summary>
        public Vector2 NeckAngles => new Vector2(_neckYaw, _neckPitch);
        float _idle;
        float _recover; // eases flippers back after a stroke

        void Awake()
        {
            if (flipperFL) _fl = flipperFL.localRotation;
            if (flipperFR) _fr = flipperFR.localRotation;
            if (flipperBL) _bl = flipperBL.localRotation;
            if (flipperBR) _br = flipperBR.localRotation;
            if (head) _head = head.localRotation;
            if (neck) _neck = neck.localRotation;
            _idle = Random.value * 10f;
        }

        void LateUpdate()
        {
            float phase = controller != null ? controller.StrokePhase : Phase;
            bool backward = controller != null && controller.StrokeIsBackward;
            _idle += Time.deltaTime * idleSpeed;

            float sweep, lift, rear;
            if (phase >= 0f)
            {
                // reach forward (0-0.15), power stroke back (0.15-0.7), recover (0.7-1)
                float s = phase < 0.15f ? -Mathf.Sin(phase / 0.15f * Mathf.PI * 0.5f)
                        : phase < 0.7f ? Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0, 1, (phase - 0.15f) / 0.55f))
                        : Mathf.Lerp(1f, 0f, (phase - 0.7f) / 0.3f);
                if (backward) s = -s;
                sweep = s;
                lift = Mathf.Sin(phase * Mathf.PI) * (phase < 0.7f ? -1f : 1f);
                rear = Mathf.Sin(phase * Mathf.PI * 2f);
                _recover = 1f;
            }
            else
            {
                _recover = Mathf.MoveTowards(_recover, 0f, Time.deltaTime * 3f);
                sweep = Mathf.Sin(_idle) * 0.08f;
                lift = Mathf.Sin(_idle * 0.7f) * 0.1f;
                rear = Mathf.Sin(_idle * 0.9f) * 0.1f;
            }

            Vector3 up = transform.up, fwd = transform.forward;
            Pose(flipperFL, _fl, -sweep * sweepAngle, lift * liftAngle, up, fwd, -1);
            Pose(flipperFR, _fr, sweep * sweepAngle, lift * liftAngle, up, fwd, 1);
            Pose(flipperBL, _bl, rear * 25f, 0f, up, fwd, -1);
            Pose(flipperBR, _br, -rear * 25f, 0f, up, fwd, 1);
            if (followGaze && PlayerRig.Head != null) { NeckFollow(up, fwd); return; }
            if (head) head.localRotation = _head * Quaternion.Euler(Mathf.Sin(_idle * 0.6f) * 4f, Mathf.Sin(_idle * 0.37f) * 6f, 0);
        }

        /// <summary>
        /// The visible neck turns towards the gaze, separated from the body's heading (the body still turns only with the
        /// stick): yaw and pitch relative to the body are clamped to a hatchling's range, rate-limited and smoothed, and
        /// split between the neck base (60 %) and the middle segment (40 %) so it bends instead of twisting at one joint.
        /// </summary>
        void NeckFollow(Vector3 up, Vector3 fwd)
        {
            Transform cam = PlayerRig.Head;
            Vector3 f = cam.forward;
            Vector3 flat = Vector3.ProjectOnPlane(f, up);
            float yaw = flat.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(fwd, flat.normalized, up) : 0f;
            float pitch = -Mathf.Asin(Mathf.Clamp(Vector3.Dot(f, up), -1f, 1f)) * Mathf.Rad2Deg;   // + = looking down
            float ty = Mathf.Clamp(yaw, -maxNeckYaw, maxNeckYaw);
            // looking far behind: the neck relaxes back to the front instead of snapping from one side to the other
            if (Mathf.Abs(yaw) > 120f) ty = 0f;
            float tp = Mathf.Clamp(pitch, minNeckPitch, maxNeckPitch);
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            float ny = Mathf.SmoothDamp(_neckYaw, ty, ref _neckYawVel, neckSmoothing, neckSpeed, dt);
            float np = Mathf.SmoothDamp(_neckPitch, tp, ref _neckPitchVel, neckSmoothing, neckSpeed * 0.7f, dt);
            _neckYaw = ny;
            _neckPitch = np;
            Vector3 right = Vector3.Cross(up, fwd);
            if (neck) NeckJoint(neck, _neck, _neckYaw * 0.6f, _neckPitch * 0.6f, up, right);
            if (head) NeckJoint(head, _head, _neckYaw * 0.4f, _neckPitch * 0.4f, up, right);
        }

        static void NeckJoint(Transform t, Quaternion rest, float yaw, float pitch, Vector3 worldUp, Vector3 worldRight)
        {
            Transform p = t.parent;
            Vector3 upL = p != null ? p.InverseTransformDirection(worldUp) : worldUp;
            Vector3 rightL = p != null ? p.InverseTransformDirection(worldRight) : worldRight;
            t.localRotation = Quaternion.AngleAxis(yaw, upL) * Quaternion.AngleAxis(pitch, rightL) * rest;
        }

        static void Pose(Transform t, Quaternion rest, float yawDeg, float rollDeg, Vector3 worldUp, Vector3 worldFwd, int side)
        {
            if (t == null) return;
            Transform p = t.parent;
            Vector3 upL = p != null ? p.InverseTransformDirection(worldUp) : worldUp;
            Vector3 fwdL = p != null ? p.InverseTransformDirection(worldFwd) : worldFwd;
            t.localRotation = Quaternion.AngleAxis(yawDeg, upL) * Quaternion.AngleAxis(rollDeg * side, fwdL) * rest;
        }
    }
}
