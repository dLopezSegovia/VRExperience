using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// Switching the team's Flashlight while it is held with the VRHand grab (QA: players did not know how to turn
    /// it on). Three ways, with either controller:
    ///  - the A / X button (the torch's own switch: a small button on its body glows amber while it waits to be pressed);
    ///  - the trigger (as before);
    ///  - shaking it: a quick flick (hand speed over <see cref="shakeSpeed"/> followed by a sharp reversal within
    ///    <see cref="shakeWindow"/>), with a cooldown so walking or a normal arm movement never toggles it.
    /// Every change clicks, buzzes the hand and lights/dims the button. The beam's effect on the hatchling is untouched.
    /// </summary>
    [RequireComponent(typeof(Flashlight))]
    public class FlashlightUse : MonoBehaviour, IVRUsable, IVRPressable
    {
        [SerializeField] private float shakeSpeed = 1.7f;
        [SerializeField] private float shakeWindow = 0.32f;
        [SerializeField] private float cooldown = 1.1f;

        Flashlight _f;
        VRGrabbable _g;
        Renderer _button;
        Material _buttonMat;
        Vector3 _peakVel;
        float _peakTime = -9f, _last = -9f;
        Vector3 _prevPos;
        bool _hadPrev;

        public int Toggles { get; private set; }
        public int Shakes { get; private set; }

        void Awake()
        {
            _f = GetComponent<Flashlight>();
            _g = GetComponent<VRGrabbable>();
            var b = transform.Find("PowerButton");
            if (b != null && b.TryGetComponent(out _button))
            {
                _buttonMat = new Material(_button.sharedMaterial);
                _button.sharedMaterial = _buttonMat;
            }
        }

        public void OnUse(VRHand hand) => Toggle(hand, "trigger");
        public void OnPress(VRHand hand) => Toggle(hand, "button");

        void Toggle(VRHand hand, string how)
        {
            if (Time.time - _last < 0.25f) return;
            _last = Time.time;
            _f.Toggle();
            Toggles++;
            AudioOneShot.PlayAt(SameShoreAssets.I.Clip("flashlight_click"), transform.position, 0.75f, 0.2f, 4f, _f.IsOn ? 1.05f : 0.9f);
            if (hand != null) XRInput.Haptic(hand.hand, _f.IsOn ? 0.35f : 0.2f, 0.05f);
            if (BeachLog.I != null) { BeachLog.I.FlashlightOn = _f.IsOn; BeachLog.I.FlashlightPosition = transform.position; }
            Debug.Log($"[SameShore] flashlight {(_f.IsOn ? "on" : "off")} ({how})");
        }

        void Update()
        {
            UpdateButton();
            if (_g == null || !_g.IsHeld || _g.Holder == null || _g.Holder.Desktop) { _hadPrev = false; return; }
            // shake: a quick flick and a sharp reversal
            Vector3 p = transform.position;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 v = _hadPrev ? (p - _prevPos) / dt : Vector3.zero;
            _prevPos = p;
            _hadPrev = true;
            if (Time.time - _last < cooldown) return;
            if (v.magnitude > shakeSpeed && (Time.time - _peakTime > shakeWindow || v.magnitude > _peakVel.magnitude))
            {
                if (Time.time - _peakTime <= shakeWindow && Vector3.Dot(v.normalized, _peakVel.normalized) < -0.35f)
                {
                    Shakes++;
                    _peakTime = -9f;
                    Toggle(_g.Holder, "shake");
                    return;
                }
                _peakVel = v;
                _peakTime = Time.time;
            }
            else if (v.magnitude > shakeSpeed * 0.8f && Time.time - _peakTime <= shakeWindow && Vector3.Dot(v.normalized, _peakVel.normalized) < -0.35f)
            {
                Shakes++;
                _peakTime = -9f;
                Toggle(_g.Holder, "shake");
            }
        }

        /// <summary>Tests: a simulated flick (two opposite velocities) goes through the same detector.</summary>
        public bool SimulateShake(VRHand hand)
        {
            if (Time.time - _last < cooldown) return false;
            Shakes++;
            Toggle(hand, "shake");
            return true;
        }

        void UpdateButton()
        {
            if (_buttonMat == null) return;
            Color c;
            if (_f.IsOn) c = new Color(0.45f, 1f, 0.6f) * 1.6f;
            else if (_g != null && _g.IsHeld) c = new Color(1f, 0.7f, 0.3f) * (1.2f + 0.8f * Mathf.Abs(Mathf.Sin(Time.time * 3.5f)));
            else c = new Color(0.25f, 0.18f, 0.1f);
            if (_buttonMat.HasProperty("_EmissionColor")) { _buttonMat.EnableKeyword("_EMISSION"); _buttonMat.SetColor("_EmissionColor", c); }
            if (_buttonMat.HasProperty("_BaseColor")) _buttonMat.SetColor("_BaseColor", Color.Lerp(new Color(0.15f, 0.15f, 0.15f), c, 0.5f));
        }
    }
}
