using TMPro;
using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// Touch Plus control reference for the current phase, on a small card above the LEFT controller.
    /// Shown for the first seconds of each phase, whenever the player raises the left controller in front of the
    /// face (like checking a watch), and toggled with the left stick click (with the objectives). In Desktop
    /// Testing mode it shows the keyboard/mouse equivalents in the lower-left of the view.
    /// </summary>
    public class ControlsHint : MonoBehaviour
    {
        [SerializeField] private float showOnPhaseStart = 25f;

        UIPanel _panel;
        TextMeshPro _title, _body;
        GameState _shownFor = (GameState)(-1);
        bool _desktopShown;
        float _until;
        bool _toggled;

        const string HumanVR =
            "<b>Left stick</b>  walk\n<b>Right stick</b>  turn (30° steps)\n<b>Grip</b>  grab / hold - release while moving to throw\n" +
            "<b>Trigger</b>  use what you hold (torch, phone, shovel...)\n<b>Buttons</b>  touch them, or aim the ray + trigger\n" +
            "<b>Left stick click</b>  objectives\n<b>Menu ≡</b>  pause - skip activity / restart / main menu";
        const string TurtleVR =
            "<b>Stick forward</b>  crawl (back = reverse)\n<b>Stick left / right</b>  turn slowly\n<b>Both sticks</b>  crawl with one, turn with the other\n" +
            "<b>A / X</b>  sudden burst (optional)\n<b>Trigger</b>  bite, when close\n<b>Left stick click</b>  objectives\n<b>Menu ≡</b>  pause - checkpoint / restart / main menu";
        const string HumanDesk =
            "<b>WASD</b> walk   <b>Mouse</b> look\n<b>E / left click</b> grab, press, throw\n<b>F / right click</b> use\n<b>H</b> objectives   <b>Esc / P</b> pause";
        const string TurtleDesk =
            "<b>W / S</b> crawl   <b>A / D</b> turn\n<b>Space</b> burst   <b>E</b> bite\n<b>H</b> objectives   <b>Esc / P</b> pause";

        void Build()
        {
            _panel = UIPanel.Create("ControlsHint", new Vector2(0.36f, 0.27f), 0.6f, new Color(0.03f, 0.05f, 0.09f, 0.78f));
            if (_panel.Follow != null) _panel.Follow.enabled = false;
            _title = _panel.AddText("CONTROLS", 0.19f, new Vector2(0, 0.112f), new Vector2(0.34f, 0.04f), new Color(0.75f, 0.92f, 1f), FontStyles.Bold);
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            _body = _panel.AddText("", 0.135f, new Vector2(0, -0.02f), new Vector2(0.33f, 0.2f), new Color(0.95f, 0.95f, 0.92f), FontStyles.Normal, TextAlignmentOptions.TopLeft);
            _body.lineSpacing = 6f;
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
            if (s != _shownFor || desk != _desktopShown)
            {
                _shownFor = s;
                _desktopShown = desk;
                _until = Time.time + showOnPhaseStart;
                _toggled = false;
                bool turtle = s == GameState.Hatchling;
                _title.text = turtle ? "CONTROLS  ·  HATCHLING" : "CONTROLS  ·  HUMAN";
                _body.text = desk ? (turtle ? TurtleDesk : HumanDesk) : (turtle ? TurtleVR : HumanVR);
            }
            if (OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick) || XRInput.KeyDown(XRInput.KeyId.H)) _toggled = !_toggled;

            Transform head = PlayerRig.Head;
            Transform hand = PlayerRig.Hand(Hand.Left);
            float k = PlayerRig.Scale;      // the hatchling's rig is scaled 1:20: the card keeps its perceived size
            bool watch = false;
            if (!desk && hand != null)
            {
                Vector3 to = hand.position - head.position;
                watch = to.magnitude < 0.5f * k && Vector3.Dot(head.forward, to.normalized) > 0.82f;
            }
            bool show = _toggled || Time.time < _until || watch;
            if (!show) { Hide(); return; }
            if (!_panel.gameObject.activeSelf) _panel.Show();
            Transform t = _panel.transform;
            t.localScale = Vector3.one * k;
            if (desk || hand == null)
                t.position = head.position + head.rotation * new Vector3(0.52f, -0.36f, 0.85f) * k;   // lower right corner, clear of the objectives and subtitles
            else
                t.position = hand.position + (Vector3.up * 0.15f + head.right * -0.02f) * k;
            Vector3 away = t.position - head.position;
            if (away.sqrMagnitude > 1e-8f) t.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        void Hide()
        {
            if (_panel != null && _panel.gameObject.activeSelf) _panel.Hide();
        }
    }
}
