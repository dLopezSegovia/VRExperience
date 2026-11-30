using System.Collections;
using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// Brings a grabbable back to where it started when it is lost (QA: no task can be blocked by a lost object):
    ///  - it fell through the sand or under the world,
    ///  - it is lying in the sea,
    ///  - it ended up far from its starting place AND far from the player (thrown away, rolled down the beach),
    /// and it stays lost for a moment (a throw in flight is never interrupted). It is never moved while held, never
    /// in the hatchling's act (the beach keeps what the human left), and never once it is <see cref="Retired"/>: used,
    /// placed or consumed objects (a can that already counted, the reel once the lights are up, the eaten sandwich)
    /// stay where they are. The return is a short shrink/grow with a soft sound, at the starting pose.
    /// Replaces the old RespawnIfOutOfBounds, which also yanked the flashlight out of the hand 10 m from the towel.
    /// </summary>
    [RequireComponent(typeof(VRGrabbable))]
    public class RecoverableItem : MonoBehaviour
    {
        [Tooltip("Lost when further than this from its home AND from the player (m).")]
        public float maxDistanceFromHome = 7f;
        public float maxDistanceFromPlayer = 6f;
        [Tooltip("Seconds it must stay lost before coming back.")]
        public float lostSeconds = 2.5f;
        public float waterLevel = 0.31f;

        /// <summary>Used, placed or consumed: stays where it is for good.</summary>
        public bool Retired { get; set; }
        public int Recoveries { get; private set; }
        public Vector3 Home => _home;

        VRGrabbable _g;
        Vector3 _home;
        Quaternion _homeRot;
        float _lost;
        float _next;
        bool _returning;
        static Transform _sea;

        void Awake()
        {
            _g = GetComponent<VRGrabbable>();
            _home = transform.position;
            _homeRot = transform.rotation;
        }

        /// <summary>Moves the home (objects handed to the player later, e.g. the phone's pocket).</summary>
        public void SetHome(Vector3 p, Quaternion r) { _home = p; _homeRot = r; }

        void Update()
        {
            if (Time.time < _next || _returning) return;
            _next = Time.time + 0.25f;
            var gm = GameManager.Instance;
            if (Retired || _g.IsHeld || gm == null || gm.Current != GameState.Human) { _lost = 0f; return; }
            string why = LostReason();
            _lost = why != null ? _lost + 0.25f : 0f;
            bool urgent = why == "under the sand";
            if (why != null && (urgent || _lost >= lostSeconds)) StartCoroutine(Return(why));
        }

        /// <summary>Why the object counts as lost right now (null = fine). Public for tests.</summary>
        public string LostReason()
        {
            Vector3 p = transform.position;
            if (p.y < MeshKit.GroundY(p) - 0.35f || p.y < -5f) return "under the sand";
            if (_sea == null) { var s = GameObject.Find("SeaPoint"); if (s != null) _sea = s.transform; }
            if (_sea != null && p.z > _sea.position.z + 0.4f && p.y < waterLevel + 0.12f) return "in the sea";
            Transform head = PlayerRig.Head;
            float fromHome = new Vector2(p.x - _home.x, p.z - _home.z).magnitude;
            float fromPlayer = head != null ? new Vector2(p.x - head.position.x, p.z - head.position.z).magnitude : 0f;
            if (fromHome > maxDistanceFromHome && fromPlayer > maxDistanceFromPlayer) return "too far away";
            return null;
        }

        /// <summary>Immediate return (tests, tools).</summary>
        public void ReturnNow() => StartCoroutine(Return("requested"));

        IEnumerator Return(string why)
        {
            _returning = true;
            Debug.Log($"[SameShore] '{name}' was lost ({why}): back to its place");
            Vector3 s0 = transform.localScale;
            var rb = _g.Body;
            rb.isKinematic = true;
            for (float t = 0; t < 0.25f; t += Time.deltaTime)
            {
                transform.localScale = s0 * (1f - t / 0.25f);
                yield return null;
            }
            transform.SetPositionAndRotation(_home, _homeRot);
            rb.position = _home;
            rb.rotation = _homeRot;
            rb.isKinematic = _kinematicAtHome;
            if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            AudioOneShot.PlayAt(SameShoreAssets.I.Clip("pickup_rustle"), _home, 0.35f, 0.3f, 5f, 1.3f);
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                transform.localScale = s0 * Mathf.SmoothStep(0f, 1f, t / 0.3f);
                yield return null;
            }
            transform.localScale = s0;
            Recoveries++;
            _lost = 0f;
            _returning = false;
        }

        bool _kinematicAtHome;

        void Start() => _kinematicAtHome = _g.Body.isKinematic;
    }
}
