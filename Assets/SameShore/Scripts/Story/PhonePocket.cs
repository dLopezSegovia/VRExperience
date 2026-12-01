using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// The phone's pocket (QA: the phone could stay floating in the air when the player walked away). While the
    /// photo scene is on, the phone lives in a virtual trouser pocket at the hip on the side of the main hand
    /// (right, or left in left-controller mode): it follows the body's position and yaw (not the head's pitch or roll,
    /// not the arm), sits slightly forward of the hip so the arm hanging down never touches it, and is reachable with a
    /// natural "reach down to the pocket" motion. Taking it is a normal grab; letting go of it near the pocket puts it
    /// back; dropping it anywhere else makes it slip back into the pocket after a moment, so it is never lost.
    /// </summary>
    [RequireComponent(typeof(VRGrabbable))]
    public class PhonePocket : MonoBehaviour
    {
        [SerializeField] private float returnRadius = 0.4f;
        [SerializeField] private float returnDelay = 1.2f;

        public bool Active { get; private set; }
        public bool InPocket { get; private set; }
        public int Returns { get; private set; }

        VRGrabbable _g;
        HumanAvatar _avatar;
        float _releasedAt = -1f;
        float _flyT = 1f;
        Vector3 _flyFrom;
        Quaternion _flyFromRot;

        void Awake()
        {
            _g = GetComponent<VRGrabbable>();
            _g.Released += (g, h) => OnReleased();
            _g.Grabbed += (g, h) => { InPocket = false; _releasedAt = -1f; _flyT = 1f; };
        }

        /// <summary>Puts the phone in the pocket and keeps it there until <see cref="Deactivate"/>.</summary>
        public void Activate()
        {
            Active = true;
            gameObject.SetActive(true);
            PocketPose(out Vector3 p, out Quaternion r);
            transform.SetPositionAndRotation(p, r);
            _g.Body.isKinematic = true;
            _g.Body.position = p;
            _g.Body.rotation = r;
            InPocket = true;
            var rec = GetComponent<RecoverableItem>();
            if (rec != null) rec.Retired = true;   // the pocket looks after it
        }

        public void Deactivate() => Active = false;

        /// <summary>Where the pocket is right now (world).</summary>
        public void PocketPose(out Vector3 pos, out Quaternion rot)
        {
            Transform head = PlayerRig.Head;
            if (_avatar == null) _avatar = FindFirstObjectByType<HumanAvatar>();
            Vector3 hips;
            Vector3 fwd;
            if (_avatar != null && _avatar.torso != null && _avatar.isActiveAndEnabled)
            {
                hips = _avatar.torso.position;
                fwd = Vector3.ProjectOnPlane(_avatar.torso.forward, Vector3.up);
            }
            else
            {
                Vector3 hp = head != null ? head.position : transform.position;
                float floor = PlayerRig.Root != null ? PlayerRig.Root.position.y : hp.y - 1.6f;
                hips = new Vector3(hp.x, Mathf.Min(floor + 0.95f, hp.y - 0.6f), hp.z);
                fwd = PlayerRig.FlatForward;
            }
            if (fwd.sqrMagnitude < 1e-4f) fwd = PlayerRig.FlatForward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float side = ControlScheme.OneHand && ControlScheme.MainHand == Hand.Left ? -1f : 1f;
            pos = hips + right * (0.2f * side) + fwd * 0.07f - Vector3.up * 0.04f;
            // Desktop Testing (no hands, the mouse look cannot reach the hip): a "pocket" in front of the chest
            if (DesktopTestingMode.Active && head != null) pos = head.position + fwd * 0.38f + right * 0.12f - Vector3.up * 0.5f;
            // upright in the pocket, screen facing the thigh, top up: a natural grab from above
            rot = Quaternion.LookRotation(right * side, Vector3.up) * Quaternion.Euler(0f, 0f, 0f);
        }

        void OnReleased()
        {
            if (!Active) return;
            PocketPose(out Vector3 p, out _);
            if ((transform.position - p).magnitude < returnRadius) BeginReturn();
            else
            {
                // dropped: it falls like a phone (never hangs in the air), then slips back into the pocket
                _g.Body.isKinematic = false;
                _releasedAt = Time.time;
            }
        }

        void BeginReturn()
        {
            _flyFrom = transform.position;
            _flyFromRot = transform.rotation;
            _flyT = 0f;
            _releasedAt = -1f;
            _g.Body.isKinematic = true;
            Returns++;
        }

        void LateUpdate()
        {
            if (!Active || _g.IsHeld) return;
            if (_releasedAt >= 0f && Time.time - _releasedAt > returnDelay) BeginReturn();
            PocketPose(out Vector3 p, out Quaternion r);
            if (_flyT < 1f)
            {
                _flyT = Mathf.Min(1f, _flyT + Time.deltaTime / 0.35f);
                float e = _flyT * _flyT * (3f - 2f * _flyT);
                p = Vector3.Lerp(_flyFrom, p, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.08f;
                r = Quaternion.Slerp(_flyFromRot, r, e);
                if (_flyT >= 1f)
                {
                    InPocket = true;
                    AudioOneShot.PlayAt(SameShoreAssets.I.pickup, p, 0.3f, 0.3f, 4f, 1.2f);
                }
            }
            if (InPocket || _flyT < 1f)
            {
                transform.SetPositionAndRotation(p, r);
                _g.Body.position = p;
                _g.Body.rotation = r;
            }
        }
    }
}
