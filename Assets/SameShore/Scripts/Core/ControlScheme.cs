using UnityEngine;

namespace SameShore
{
    public enum ControlMode { Auto, TwoControllers, LeftOnly, RightOnly }

    /// <summary>
    /// Accessibility: the whole experience can be played with one Touch Plus controller (left or right) or with two.
    /// "Auto" (default) uses two controllers when both are tracked and switches to one-controller controls as soon
    /// as only one is connected for a moment (e.g. a player who puts one down). The choice is kept between sessions
    /// and can be changed in the main menu and in the pause menu.
    ///
    /// One controller: stick forward/back = walk, stick left/right = snap turn, grip = grab, trigger = use,
    /// A/X = the held object's button (torch, phone shutter), thumbstick click = objectives, B/Y = controls card,
    /// hold B/Y = pause (the right controller has no Menu button). The hatchling already crawls and turns with one stick.
    /// </summary>
    public static class ControlScheme
    {
        const string PrefKey = "SameShore.ControlMode";
        static ControlMode? _mode;
        static int _frame = -1;
        static ControlMode _effective = ControlMode.TwoControllers;
        static float _onlyLeftSince = -1f, _onlyRightSince = -1f;

        public static ControlMode Mode
        {
            get
            {
                if (!_mode.HasValue) _mode = (ControlMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, 3);
                return _mode.Value;
            }
            set
            {
                _mode = value;
                PlayerPrefs.SetInt(PrefKey, (int)value);
                PlayerPrefs.Save();
                _frame = -1;
            }
        }

        /// <summary>What is actually used this frame (Auto resolved from the connected controllers).</summary>
        public static ControlMode Effective
        {
            get
            {
                if (_frame == Time.frameCount) return _effective;
                _frame = Time.frameCount;
                switch (Mode)
                {
                    case ControlMode.LeftOnly: _effective = ControlMode.LeftOnly; break;
                    case ControlMode.RightOnly: _effective = ControlMode.RightOnly; break;
                    case ControlMode.TwoControllers: _effective = ControlMode.TwoControllers; break;
                    default:
                        bool l = OVRInput.IsControllerConnected(OVRInput.Controller.LTouch);
                        bool r = OVRInput.IsControllerConnected(OVRInput.Controller.RTouch);
                        float now = Time.unscaledTime;
                        _onlyLeftSince = l && !r ? (_onlyLeftSince < 0 ? now : _onlyLeftSince) : -1f;
                        _onlyRightSince = r && !l ? (_onlyRightSince < 0 ? now : _onlyRightSince) : -1f;
                        // debounced: a controller that blinks out for a frame does not change the controls
                        if (_onlyLeftSince >= 0 && now - _onlyLeftSince > 1.5f) _effective = ControlMode.LeftOnly;
                        else if (_onlyRightSince >= 0 && now - _onlyRightSince > 1.5f) _effective = ControlMode.RightOnly;
                        else if (l && r) _effective = ControlMode.TwoControllers;
                        break;
                }
                return _effective;
            }
        }

        public static bool OneHand => Effective == ControlMode.LeftOnly || Effective == ControlMode.RightOnly;
        public static Hand MainHand => Effective == ControlMode.LeftOnly ? Hand.Left : Hand.Right;
        public static bool HandAllowed(Hand h) => !OneHand || h == MainHand;

        public static ControlMode Next(ControlMode m) => (ControlMode)(((int)m + 1) % 4);

        public static string Label(ControlMode m)
        {
            switch (m)
            {
                case ControlMode.TwoControllers: return "Two controllers";
                case ControlMode.LeftOnly: return "Left controller only";
                case ControlMode.RightOnly: return "Right controller only";
                default: return "Automatic";
            }
        }
    }
}
