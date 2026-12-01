using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SameShore
{
    public enum Hand { Left, Right }

    /// <summary>
    /// Single entry point for controller input (Meta OVRInput) with a keyboard fallback so the
    /// experience can be exercised in the Editor without a headset.
    /// Keyboard: WASD = left stick, Q/E or arrows = right stick, Space = A (burst),
    /// Enter = B (hold to finish the human phase), F = trigger, G = grip.
    /// </summary>
    public static class XRInput
    {
        public static Vector2 LeftStick => Max(OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick), KeyStick(true));
        public static Vector2 RightStick => Max(OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick), KeyStick(false));

        /// <summary>Whichever stick is pushed further (the hatchling can be driven with either hand).</summary>
        public static Vector2 AnyStick
        {
            get
            {
                Vector2 l = LeftStick, r = RightStick;
                return l.sqrMagnitude >= r.sqrMagnitude ? l : r;
            }
        }

        /// <summary>
        /// The hatchling: each axis from whichever stick pushes it more, so one stick can crawl while the other
        /// turns (AnyStick would pick a single stick and drop the other's input).
        /// </summary>
        public static Vector2 TurtleStick
        {
            get
            {
                Vector2 l = LeftStick, r = RightStick;
                return new Vector2(Mathf.Abs(l.x) >= Mathf.Abs(r.x) ? l.x : r.x, Mathf.Abs(l.y) >= Mathf.Abs(r.y) ? l.y : r.y);
            }
        }

        /// <summary>
        /// Human walking stick. Two controllers: left stick (walk + strafe). One controller: that controller's stick,
        /// forward/back only (left/right is the turn), so the whole day can be played with either hand.
        /// </summary>
        public static Vector2 MoveStick
        {
            get
            {
                if (!ControlScheme.OneHand) return LeftStick;
                Vector2 s = HandStick(ControlScheme.MainHand);
                Vector2 k = KeyStick(true);
                if (k.sqrMagnitude > s.sqrMagnitude) return k;
                // axis dominance: a diagonal push either walks or turns, never both
                return Mathf.Abs(s.y) >= Mathf.Abs(s.x) * 0.8f ? new Vector2(0f, s.y) : Vector2.zero;
            }
        }

        /// <summary>Human turning stick (snap turns). One controller: the same stick pushed left/right.</summary>
        public static Vector2 TurnStick
        {
            get
            {
                if (!ControlScheme.OneHand) return RightStick;
                Vector2 s = HandStick(ControlScheme.MainHand);
                Vector2 k = KeyStick(false);
                if (k.sqrMagnitude > s.sqrMagnitude) return k;
                return Mathf.Abs(s.x) > Mathf.Abs(s.y) * 1.25f ? new Vector2(s.x, 0f) : Vector2.zero;
            }
        }

        public static Vector2 HandStick(Hand h) =>
            OVRInput.Get(h == Hand.Left ? OVRInput.Axis2D.PrimaryThumbstick : OVRInput.Axis2D.SecondaryThumbstick);

        public static bool TriggerDown(Hand h) =>
            OVRInput.GetDown(h == Hand.Left ? OVRInput.Button.PrimaryIndexTrigger : OVRInput.Button.SecondaryIndexTrigger)
            || (h == Hand.Right && KeyDown(KeyId.F));

        public static bool AnyTriggerDown => TriggerDown(Hand.Left) || TriggerDown(Hand.Right);

        /// <summary>A (right) / X (left): the lower face button of that controller.</summary>
        public static bool PrimaryDown(Hand h) =>
            OVRInput.GetDown(h == Hand.Left ? OVRInput.Button.Three : OVRInput.Button.One);

        /// <summary>B (right) / Y (left) pressed this frame.</summary>
        public static bool SecondaryDown(Hand h) =>
            OVRInput.GetDown(h == Hand.Left ? OVRInput.Button.Four : OVRInput.Button.Two);

        public static bool SecondaryHeld(Hand h) =>
            OVRInput.Get(h == Hand.Left ? OVRInput.Button.Four : OVRInput.Button.Two);

        public static bool SecondaryUp(Hand h) =>
            OVRInput.GetUp(h == Hand.Left ? OVRInput.Button.Four : OVRInput.Button.Two);

        /// <summary>
        /// Objectives panel: click either thumbstick (works with one controller) or H. The stick click toggles on
        /// RELEASE of a short click (under <see cref="StickTapMax"/> s), because holding the same click is the
        /// "Skip Objective" gesture: a long hold never toggles the panel.
        /// </summary>
        public static bool ObjectivesToggleDown { get { UpdateStick(); return _stickTap || KeyDown(KeyId.H); } }

        /// <summary>A stick click shorter than this is a tap (objectives panel); longer, it is the skip hold.</summary>
        public const float StickTapMax = 0.45f;
        /// <summary>While a clicked stick is pushed further than this, the skip hold does not count (crawling/walking
        /// with a hard push can click the stick by accident; a deliberate click is made with the stick centred).</summary>
        public const float SkipStickDeadzone = 0.6f;

        static int _stickFrame = -1;
        static float _stickSince = -1f, _skipHeld;
        static bool _stickTap;

        static void UpdateStick()
        {
            if (_stickFrame == Time.frameCount) return;
            _stickFrame = Time.frameCount;
            _stickTap = false;
            bool l = OVRInput.Get(OVRInput.Button.PrimaryThumbstick), r = OVRInput.Get(OVRInput.Button.SecondaryThumbstick);
            bool held = l || r;
            if (held)
            {
                if (_stickSince < 0f) _stickSince = Time.unscaledTime;
            }
            else if (_stickSince >= 0f)
            {
                if (Time.unscaledTime - _stickSince < StickTapMax) _stickTap = true;
                _stickSince = -1f;
            }
            // the skip hold: a centred stick click (either hand) or K on the keyboard
            bool deflected = (l && HandStick(Hand.Left).magnitude > SkipStickDeadzone) || (r && HandStick(Hand.Right).magnitude > SkipStickDeadzone);
            bool skip = (held && !deflected) || KeyHeld(KeyId.K);
            _skipHeld = skip ? _skipHeld + Time.unscaledDeltaTime : 0f;
        }

        /// <summary>
        /// "Skip Objective" gesture: seconds the skip input has been held continuously (a centred thumbstick click on
        /// either controller, or K in Desktop Testing). 0 when released. ObjectiveSkip turns 4 s of it into a skip.
        /// </summary>
        public static float SkipHoldSeconds { get { UpdateStick(); return _skipHeld; } }

        static float _bHeldSince = -1f;
        static int _bFrame = -1;
        static bool _bLongFired, _bShortFired, _bLongNow;

        static void UpdateB()
        {
            if (_bFrame == Time.frameCount) return;
            _bFrame = Time.frameCount;
            _bShortFired = _bLongNow = false;
            bool held = SecondaryHeld(Hand.Left) || SecondaryHeld(Hand.Right);
            if (held)
            {
                if (_bHeldSince < 0f) { _bHeldSince = Time.unscaledTime; _bLongFired = false; }
                if (!_bLongFired && Time.unscaledTime - _bHeldSince > 0.8f) { _bLongFired = true; _bLongNow = true; }
            }
            else if (_bHeldSince >= 0f)
            {
                if (!_bLongFired) _bShortFired = true;
                _bHeldSince = -1f;
            }
        }

        /// <summary>B / Y tapped (released before the long press): the controls card.</summary>
        public static bool ControlsCardDown { get { UpdateB(); return _bShortFired; } }

        /// <summary>
        /// Pause: the Menu button (left controller) or, so the right controller alone can pause too, holding B / Y.
        /// </summary>
        public static bool PauseDown
        {
            get
            {
                UpdateB();
                return OVRInput.GetDown(OVRInput.Button.Start) || _bLongNow;
            }
        }

        /// <summary>A or X (face button, lower).</summary>
        public static bool BurstDown =>
            OVRInput.GetDown(OVRInput.Button.One) || OVRInput.GetDown(OVRInput.Button.Three) || KeyDown(KeyId.Space);

        /// <summary>B or Y (face button, upper) held.</summary>
        public static bool FinishHeld =>
            OVRInput.Get(OVRInput.Button.Two) || OVRInput.Get(OVRInput.Button.Four) || KeyHeld(KeyId.Enter);

        public static bool KeyDown(KeyId k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && Key(kb, k).wasPressedThisFrame;
#else
            return false;
#endif
        }

        public static bool KeyHeld(KeyId k)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            return kb != null && Key(kb, k).isPressed;
#else
            return false;
#endif
        }

        public enum KeyId { Space, Enter, F, G, R, M, E, H, P, Escape, Digit1, Digit2, Digit3, K }

#if ENABLE_INPUT_SYSTEM
        static UnityEngine.InputSystem.Controls.KeyControl Key(Keyboard kb, KeyId k)
        {
            switch (k)
            {
                case KeyId.Space: return kb.spaceKey;
                case KeyId.Enter: return kb.enterKey;
                case KeyId.F: return kb.fKey;
                case KeyId.G: return kb.gKey;
                case KeyId.R: return kb.rKey;
                case KeyId.M: return kb.mKey;
                case KeyId.E: return kb.eKey;
                case KeyId.H: return kb.hKey;
                case KeyId.P: return kb.pKey;
                case KeyId.Escape: return kb.escapeKey;
                case KeyId.Digit1: return kb.digit1Key;
                case KeyId.Digit2: return kb.digit2Key;
                case KeyId.K: return kb.kKey;
                default: return kb.digit3Key;
            }
        }
#endif

        static Vector2 KeyStick(bool left)
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return Vector2.zero;
            Vector2 v = Vector2.zero;
            if (left)
            {
                if (kb.wKey.isPressed) v.y += 1;
                if (kb.sKey.isPressed) v.y -= 1;
                if (kb.dKey.isPressed) v.x += 1;
                if (kb.aKey.isPressed) v.x -= 1;
            }
            else
            {
                // in Desktop Testing mode the mouse turns and E is "interact", so Q/E are not used for turning
                bool qe = !DesktopTestingMode.Active;
                if ((qe && kb.eKey.isPressed) || kb.rightArrowKey.isPressed) v.x += 1;
                if ((qe && kb.qKey.isPressed) || kb.leftArrowKey.isPressed) v.x -= 1;
                if (kb.upArrowKey.isPressed) v.y += 1;
                if (kb.downArrowKey.isPressed) v.y -= 1;
            }
            return v;
#else
            return Vector2.zero;
#endif
        }

        static Vector2 Max(Vector2 a, Vector2 b) => a.sqrMagnitude >= b.sqrMagnitude ? a : b;

        /// <summary>Text for a button of the main hand ("A" / "X").</summary>
        public static string PrimaryName(Hand h) => h == Hand.Left ? "X" : "A";
        public static string SecondaryName(Hand h) => h == Hand.Left ? "Y" : "B";

        // ------------------------------------------------------------------ haptics
        public static void Haptic(Hand h, float amplitude, float seconds, float frequency = 0.5f)
        {
            HapticsRunner.Instance.Pulse(h == Hand.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch,
                                         amplitude, seconds, frequency);
        }

        public static void HapticBoth(float amplitude, float seconds, float frequency = 0.5f)
        {
            Haptic(Hand.Left, amplitude, seconds, frequency);
            Haptic(Hand.Right, amplitude, seconds, frequency);
        }

        class HapticsRunner : MonoBehaviour
        {
            static HapticsRunner _instance;

            public static HapticsRunner Instance
            {
                get
                {
                    if (_instance == null)
                    {
                        var go = new GameObject("~Haptics") { hideFlags = HideFlags.HideAndDontSave };
                        _instance = go.AddComponent<HapticsRunner>();
                    }
                    return _instance;
                }
            }

            public void Pulse(OVRInput.Controller c, float amp, float seconds, float freq) =>
                StartCoroutine(Run(c, amp, seconds, freq));

            IEnumerator Run(OVRInput.Controller c, float amp, float seconds, float freq)
            {
                OVRInput.SetControllerVibration(freq, Mathf.Clamp01(amp), c);
                yield return new WaitForSecondsRealtime(seconds);
                OVRInput.SetControllerVibration(0, 0, c);
            }
        }
    }
}
