using TMPro;
using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// Touch Plus control reference for the current phase and control scheme (two controllers, left only, right
    /// only). A world-space card to the lower right of the view at 1.6 m (never on the controller in front of the
    /// eyes): shown for the first seconds of each phase, when the player glances at the back of the left/main
    /// controller like a watch, or with B / Y (tap). In Desktop Testing mode it lists the keyboard/mouse keys.
    /// </summary>
    public class ControlsHint : MonoBehaviour
    {
        [SerializeField] private float showOnPhaseStart = 20f;
        const float Distance = 1.6f;

        UIPanel _panel;
        TextMeshPro _title, _body;
        GameState _shownFor = (GameState)(-1);
        ControlMode _shownMode = (ControlMode)(-1);
        bool _desktopShown;
        float _until;
        bool _toggled;

        public bool Showing => _panel != null && _panel.gameObject.activeSelf;

        static string HumanVR(bool one, Hand h)
        {
            string a = XRInput.PrimaryName(h), b = XRInput.SecondaryName(h);
            if (one)
                return $"<b>Stick up / down</b>   walk\n<b>Stick left / right</b>   turn\n<b>Grip</b>   grab · aim at far objects and grip\n" +
                       $"<b>Trigger</b>   use what you hold\n<b>{a}</b>   torch on/off · take the photo\n<b>Stick click</b>   objectives\n<b>Hold stick click 4 s</b>   skip objective\n<b>Hold {b}</b>   pause";
            return "<b>Left stick</b>   walk\n<b>Right stick</b>   turn (30° steps)\n<b>Grip</b>   grab · aim at far objects and grip\n" +
                   "<b>Trigger</b>   use what you hold\n<b>A / X</b>   torch on/off · take the photo\n<b>Stick click</b>   objectives\n<b>Hold stick click 4 s</b>   skip objective\n<b>Menu ≡</b>  or  <b>hold B / Y</b>   pause";
        }

        static string TurtleVR(bool one, Hand h)
        {
            string a = XRInput.PrimaryName(h), b = XRInput.SecondaryName(h);
            if (one)
                return $"<b>Stick forward</b>   crawl  ·  <b>back</b>   reverse\n<b>Stick left / right</b>   turn slowly\n<b>{a}</b>   sudden burst\n" +
                       $"<b>Trigger</b>   bite, when close\n<b>Stick click</b>   objectives\n<b>Hold stick click 4 s</b>   skip objective\n<b>Hold {b}</b>   pause";
            return "<b>Stick forward</b>   crawl  ·  <b>back</b>   reverse\n<b>Stick left / right</b>   turn slowly\n<b>A / X</b>   sudden burst\n" +
                   "<b>Trigger</b>   bite, when close\n<b>Stick click</b>   objectives\n<b>Hold stick click 4 s</b>   skip objective\n<b>Menu ≡</b>  or  <b>hold B / Y</b>   pause";
        }

        const string HumanDesk =
            "<b>WASD</b>  walk   <b>Mouse</b>  look\n<b>E / left click</b>  grab, press, throw\n<b>F / right click</b>  use\n<b>H</b>  objectives   <b>Esc / P</b>  pause\n<b>Hold K 4 s</b>  skip objective";
        const string TurtleDesk =
            "<b>W / S</b>  crawl   <b>A / D</b>  turn\n<b>Space</b>  burst   <b>E</b>  bite\n<b>H</b>  objectives   <b>Esc / P</b>  pause\n<b>Hold K 4 s</b>  skip objective";

        void Build()
        {
            _panel = UIPanel.Create("ControlsHint", new Vector2(0.62f, 0.5f), Distance, UITheme.PanelSoft);
            _panel.Follow.yawOffset = 35f;
            _panel.Follow.heightOffset = -0.12f;
            _panel.Follow.followAngle = 34f;
            _title = _panel.AddText("CONTROLS", UITheme.FontFor(1.4f, Distance), new Vector2(0, 0.205f), new Vector2(0.56f, 0.05f), UITheme.Accent, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _title.characterSpacing = 4f;
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            _title.enableAutoSizing = true;
            _title.fontSizeMax = UITheme.FontFor(1.4f, Distance);
            _title.fontSizeMin = UITheme.FontFor(1.0f, Distance);
            _panel.AddRule(new Vector2(0, 0.175f), 0.56f, new Color(1, 1, 1, 0.16f), 0.003f);
            _body = _panel.AddText("", UITheme.FontFor(1.55f, Distance), new Vector2(0, -0.035f), new Vector2(0.56f, 0.4f), UITheme.Body, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            _body.lineSpacing = 10f;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || PlayerRig.Head == null) return;
            GameState s = gm.Current;
            bool phase = s == GameState.Human || s == GameState.Hatchling;
            if (!phase) { Hide(); _shownFor = s; return; }
            if (_panel == null) Build();
            bool desk = DesktopTestingMode.Active;
            ControlMode mode = ControlScheme.Effective;
            if (s != _shownFor || desk != _desktopShown || mode != _shownMode)
            {
                if (s != _shownFor || mode != _shownMode) _until = Time.time + showOnPhaseStart;
                _shownFor = s;
                _desktopShown = desk;
                _shownMode = mode;
                _toggled = false;
                bool turtle = s == GameState.Hatchling;
                bool one = ControlScheme.OneHand;
                Hand h = ControlScheme.MainHand;
                string scheme = desk ? "KEYBOARD" : one ? (h == Hand.Left ? "LEFT CONTROLLER" : "RIGHT CONTROLLER") : "TWO CONTROLLERS";
                _title.text = $"CONTROLS  ·  {(turtle ? "HATCHLING" : "HUMAN")}  ·  <size=80%>{scheme}</size>";
                _title.color = UITheme.AccentFor(turtle);
                _body.text = desk ? (turtle ? TurtleDesk : HumanDesk) : (turtle ? TurtleVR(one, h) : HumanVR(one, h));
            }
            if (XRInput.ControlsCardDown) _toggled = !_toggled;

            // the "watch" glance: the main controller raised in front of the face, back of the hand up
            bool watch = false;
            Transform head = PlayerRig.Head;
            Transform hand = PlayerRig.Hand(ControlScheme.OneHand ? ControlScheme.MainHand : Hand.Left);
            if (!desk && hand != null)
            {
                float k = PlayerRig.Scale;
                Vector3 to = hand.position - head.position;
                watch = to.magnitude < 0.5f * k && Vector3.Dot(head.forward, to.normalized) > 0.85f && Vector3.Dot(hand.up, -to.normalized) > 0.4f;
            }
            bool show = _toggled || Time.time < _until || watch;
            if (!show) { Hide(); return; }
            if (!_panel.gameObject.activeSelf) { _panel.Show(); _panel.Follow.Snap(); }
        }

        /// <summary>Hides the card for now (e.g. a menu opened over it).</summary>
        public void Dismiss() { _until = 0f; _toggled = false; Hide(); }

        void Hide()
        {
            if (_panel != null && _panel.gameObject.activeSelf) _panel.Hide();
        }
    }
}
