using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SameShore
{
    /// <summary>
    /// Comfort tunnelling: a soft dark vignette that narrows the peripheral view while the player is moved
    /// artificially (stick walking, the hatchling's crawl and slow turns), and fades as soon as the motion stops.
    /// Driven by the rig ROOT motion only (real head motion never triggers it). Part of the same post-processing
    /// uber pass as the colour grading, so it adds no render pass on Quest. Disabled in Desktop Testing mode.
    /// </summary>
    public class ComfortVignette : MonoBehaviour
    {
        [SerializeField, Range(0f, 0.6f)] private float maxIntensity = 0.38f;
        [Tooltip("Linear speed (perceived m/s) that gives the full vignette.")]
        [SerializeField] private float fullAtSpeed = 1.6f;
        [Tooltip("Turn rate (deg/s) that gives the full vignette.")]
        [SerializeField] private float fullAtTurn = 45f;
        public static bool Enabled { get; set; } = true;

        Volume _volume;
        Vignette _vig;
        Vector3 _lastPos;
        float _lastYaw;
        bool _init;
        float _k;

        void Start()
        {
            var go = new GameObject("~ComfortVignette");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 25;
            _volume.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _vig = profile.Add<Vignette>(true);
            _vig.color.Override(Color.black);
            _vig.intensity.Override(maxIntensity);
            _vig.smoothness.Override(0.6f);
            _vig.rounded.Override(true);
            _volume.sharedProfile = profile;
        }

        void LateUpdate()
        {
            Transform root = PlayerRig.Root;
            if (root == null || _volume == null) return;
            float dt = Mathf.Max(1e-4f, Time.deltaTime);
            if (!_init) { _lastPos = root.position; _lastYaw = root.eulerAngles.y; _init = true; }
            float scale = Mathf.Max(0.01f, PlayerRig.Scale);
            // perceived speed: the hatchling's rig is scaled 1:20, so its slow crawl feels as fast as a walk
            float speed = new Vector2(root.position.x - _lastPos.x, root.position.z - _lastPos.z).magnitude / dt / scale;
            float turn = Mathf.Abs(Mathf.DeltaAngle(_lastYaw, root.eulerAngles.y)) / dt;
            _lastPos = root.position;
            _lastYaw = root.eulerAngles.y;
            // snap turns and teleports (large single-frame jumps) are instant: no tunnelling for them
            if (turn > 400f) turn = 0f;
            if (speed > 12f) speed = 0f;
            float target = Enabled && !DesktopTestingMode.Active
                ? Mathf.Clamp01(Mathf.Max(Mathf.InverseLerp(0.15f, scale < 0.5f ? fullAtSpeed * 4f : fullAtSpeed, speed), Mathf.InverseLerp(6f, fullAtTurn, turn)))
                : 0f;
            _k = Mathf.MoveTowards(_k, target, dt * (target > _k ? 2.5f : 1.5f));
            _volume.weight = _k;
        }
    }
}
