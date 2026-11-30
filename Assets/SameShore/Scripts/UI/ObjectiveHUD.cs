using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// The objectives list (QA redesign): a world-space panel to the left of the view, at 1.6 m, slightly under eye
    /// height. It follows the head lazily in YAW only (never pitch or roll: the text is always upright), keeps its
    /// height from the eye height, scales with the player and is depth-tested in the human phase so it never draws
    /// over the hands. After a few quiet seconds it collapses to the current objective only, and expands again when
    /// the player looks at it or something changes. Texts are only rebuilt when they change (no per-frame garbage).
    /// Toggle: click either thumbstick (Quest) or H (desktop).
    /// </summary>
    public class ObjectiveHUD : MonoBehaviour
    {
        const float Distance = 1.6f;
        const float Width = 0.66f;
        const float RowH = 0.07f;
        const float HeaderH = 0.085f;
        const float FooterH = 0.045f;
        const float Pad = 0.03f;

        public float yawOffset = -27f;
        public float heightOffset = -0.04f;
        [Tooltip("Seconds without changes before the list collapses to the current objective.")]
        public float collapseAfter = 12f;

        public bool Visible
        {
            get => _visible;
            set { _visible = value; ApplyVisibility(); }
        }

        /// <summary>Temporarily hidden by cinematics/menus without changing the player's choice.</summary>
        public bool Suppressed
        {
            get => _suppressed;
            set { _suppressed = value; ApplyVisibility(); }
        }

        /// <summary>True while only the current objective is shown.</summary>
        public bool Collapsed { get; private set; }

        class Row
        {
            public Objective O;
            public GameObject Root, Pill, Arrow;
            public MeshRenderer Icon;
            public TextMeshPro Label, Progress;
            public string LastLabel, LastProgress;
            public ObjectiveState LastState = (ObjectiveState)(-1);
            public bool LastCurrent;
        }

        UIPanel _panel;
        TextMeshPro _title, _footer;
        GameObject _rule;
        readonly List<Row> _rows = new List<Row>();
        bool _visible = true, _suppressed;
        float _alpha = -1f;
        Objective _current;
        Vector3? _currentTarget;
        float _lastChange;
        bool _hatchling;
        readonly Dictionary<Material, Color> _base = new Dictionary<Material, Color>();
        readonly List<(TextMeshPro t, float a)> _texts = new List<(TextMeshPro, float)>();

        static Texture2D _check, _cross, _dot, _ring, _arrow;

        public GameObject PanelObject => _panel != null ? _panel.gameObject : null;

        void Awake()
        {
            BuildTextures();
            _panel = UIPanel.Create("ObjectivesPanel", new Vector2(Width, 0.3f), Distance, UITheme.PanelSoft);
            _panel.transform.SetParent(transform, false);
            _panel.Follow.followAngle = 34f;
            _panel.Follow.yawOffset = yawOffset;
            _panel.Follow.heightOffset = heightOffset;
            _panel.Follow.smoothTime = 0.45f;
            _title = _panel.AddText("", UITheme.FontFor(1.45f, Distance), Vector2.zero, new Vector2(Width - 2 * Pad, HeaderH), UITheme.Accent, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _title.characterSpacing = 6f;
            _title.textWrappingMode = TextWrappingModes.NoWrap;
            _rule = _panel.AddRule(Vector2.zero, Width - 2 * Pad, new Color(1f, 1f, 1f, 0.16f), 0.003f);
            _footer = _panel.AddText("", UITheme.FontFor(1.05f, Distance), Vector2.zero, new Vector2(Width - 2 * Pad, FooterH), UITheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            gameObject.SetActive(true);
            _panel.Hide();
        }

        public void Build(string title, IReadOnlyList<Objective> list)
        {
            foreach (var r in _rows) if (r.Root != null) Destroy(r.Root);
            _rows.Clear();
            _hatchling = GameManager.Instance != null && GameManager.Instance.Current == GameState.Hatchling;
            Color accent = UITheme.AccentFor(_hatchling);
            _title.text = title;
            _title.color = accent;
            for (int i = 0; i < list.Count; i++) _rows.Add(MakeRow(list[i], accent));
            _lastChange = Time.time;
            Collapsed = false;
            CollectMaterials();
            Refresh(list);
            Layout();
            _panel.Follow.Snap();
        }

        Row MakeRow(Objective o, Color accent)
        {
            var row = new Row { O = o };
            row.Root = new GameObject("Row_" + o.Id);
            row.Root.transform.SetParent(_panel.transform, false);
            row.Pill = UIPanel.Shape("Current", row.Root.transform, new Vector3(0, 0, 0.0008f), UIMesh.RoundedRect(new Vector2(Width - 2 * Pad + 0.016f, RowH - 0.008f), 0.02f),
                                     new Color(accent.r, accent.g, accent.b, 0.16f), 2);
            row.Icon = UIPanel.Shape("Icon", row.Root.transform, new Vector3(-Width * 0.5f + Pad + 0.018f, 0, -0.0005f), UIMesh.RoundedRect(Vector2.one * 0.032f, 0f, 1), Color.white, 4, _ring).GetComponent<MeshRenderer>();
            float labelX = -Width * 0.5f + Pad + 0.05f;
            row.Label = _panel.AddText("", UITheme.FontFor(1.7f, Distance), Vector2.zero, new Vector2(Width - 2 * Pad - 0.05f - 0.13f, RowH), UITheme.Body, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            row.Label.textWrappingMode = TextWrappingModes.NoWrap;
            row.Label.overflowMode = TextOverflowModes.Ellipsis;
            row.Label.transform.SetParent(row.Root.transform, false);
            row.Label.rectTransform.pivot = new Vector2(0f, 0.5f);
            row.Label.transform.localPosition = new Vector3(labelX, 0, -0.001f);
            row.Progress = _panel.AddText("", UITheme.FontFor(1.4f, Distance), Vector2.zero, new Vector2(0.15f, RowH), UITheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineRight);
            row.Progress.textWrappingMode = TextWrappingModes.NoWrap;
            row.Progress.transform.SetParent(row.Root.transform, false);
            row.Progress.rectTransform.pivot = new Vector2(1f, 0.5f);
            row.Progress.transform.localPosition = new Vector3(Width * 0.5f - Pad - 0.04f, 0, -0.001f);
            row.Arrow = UIPanel.Shape("Arrow", row.Root.transform, new Vector3(Width * 0.5f - Pad - 0.015f, 0, -0.0005f), UIMesh.RoundedRect(Vector2.one * 0.028f, 0f, 1), accent, 4, _arrow);
            return row;
        }

        void Layout()
        {
            int shown = 0;
            foreach (var r in _rows) if (!Collapsed || r.O == _current) shown++;
            float h = Pad + HeaderH + 0.012f + shown * RowH + FooterH + Pad * 0.5f;
            _panel.SetSize(new Vector2(Width, h));
            float top = h * 0.5f;
            _title.transform.localPosition = new Vector3(0, top - Pad - HeaderH * 0.5f, -0.001f);
            _rule.transform.localPosition = new Vector3(0, top - Pad - HeaderH - 0.004f, -0.0005f);
            float y = top - Pad - HeaderH - 0.012f - RowH * 0.5f;
            foreach (var r in _rows)
            {
                bool show = !Collapsed || r.O == _current;
                r.Root.SetActive(show);
                if (!show) continue;
                r.Root.transform.localPosition = new Vector3(0, y, 0);
                y -= RowH;
            }
            _footer.transform.localPosition = new Vector3(0, -h * 0.5f + Pad * 0.5f + FooterH * 0.5f, -0.001f);
            _footer.text = DesktopTestingMode.Active ? "H  hide / show" : "Click a thumbstick  ·  hide / show";
        }

        public void SetCurrent(Objective current, Vector3? target)
        {
            if (current != _current) { _current = current; _lastChange = Time.time; if (Collapsed) { Collapsed = false; Layout(); } }
            _currentTarget = target;
        }

        public void Refresh(IReadOnlyList<Objective> list)
        {
            bool relayout = false;
            foreach (var r in _rows)
            {
                var o = r.O;
                bool isCurrent = o == _current;
                if (o.State != r.LastState || isCurrent != r.LastCurrent)
                {
                    if (r.LastState != (ObjectiveState)(-1)) { _lastChange = Time.time; if (Collapsed) { Collapsed = false; relayout = true; } }
                    r.LastState = o.State;
                    r.LastCurrent = isCurrent;
                    Color accent = UITheme.AccentFor(_hatchling);
                    r.Pill.SetActive(isCurrent && o.State == ObjectiveState.Pending);
                    var iconMat = r.Icon.sharedMaterial;
                    switch (o.State)
                    {
                        case ObjectiveState.Done:
                            iconMat.SetTexture("_MainTex", _check);
                            SetBase(iconMat, UITheme.Good);
                            r.LastLabel = null;
                            SetLabel(r, $"<color={UITheme.Hex(UITheme.Muted)}>{o.Title}</color>");
                            break;
                        case ObjectiveState.Left:
                            iconMat.SetTexture("_MainTex", _cross);
                            SetBase(iconMat, UITheme.Warn);
                            SetLabel(r, $"<color={UITheme.Hex(UITheme.Warn)}>{o.Title}</color>  <size=75%><color=#b88a5c>left behind</color></size>");
                            break;
                        default:
                            iconMat.SetTexture("_MainTex", isCurrent ? _dot : _ring);
                            SetBase(iconMat, isCurrent ? accent : new Color(1, 1, 1, 0.55f));
                            SetLabel(r, isCurrent ? $"<b>{o.Title}</b>" : $"<color={UITheme.Hex(UITheme.Muted)}>{o.Title}</color>");
                            break;
                    }
                }
                string progress = o.Progress != null && o.State != ObjectiveState.Done ? SafeProgress(o) : "";
                if (progress != r.LastProgress) { r.LastProgress = progress; r.Progress.text = progress; }
                bool arrow = isCurrent && _currentTarget.HasValue && o.State == ObjectiveState.Pending;
                if (r.Arrow.activeSelf != arrow) r.Arrow.SetActive(arrow);
                if (arrow && PlayerRig.Head != null)
                {
                    Vector3 d = _currentTarget.Value - PlayerRig.Head.position;
                    d.y = 0;
                    float a = Vector3.SignedAngle(PlayerRig.FlatForward, d, Vector3.up);
                    r.Arrow.transform.localRotation = Quaternion.Euler(0, 0, -a);
                }
                // confirmation pulse on the icon
                float k = Mathf.Clamp01((Time.time - o.StateChangedAt) / 0.6f);
                float s = o.State == ObjectiveState.Pending ? 1f : 1f + 0.45f * Mathf.Sin(k * Mathf.PI) * (1 - k);
                r.Icon.transform.localScale = Vector3.one * s;
            }
            if (relayout) Layout();
        }

        static string SafeProgress(Objective o)
        {
            try { return o.Progress() ?? ""; } catch { return ""; }
        }

        void SetLabel(Row r, string s)
        {
            if (s == r.LastLabel) return;
            r.LastLabel = s;
            r.Label.text = s;
        }

        void SetBase(Material m, Color c)
        {
            _base[m] = c;
            Color a = c;
            a.a *= Mathf.Max(0f, _alpha);
            m.color = a;
        }

        public void Animate(Objective o)
        {
            // the pulse is computed in Refresh from Objective.StateChangedAt
        }

        void Update()
        {
            if (XRInput.ObjectivesToggleDown) Visible = !Visible;
        }

        void LateUpdate()
        {
            if (_rows.Count == 0) return;
            // collapse after a quiet while, expand when looked at
            Transform head = PlayerRig.Head;
            if (head != null && _panel.gameObject.activeSelf)
            {
                Vector3 to = _panel.transform.position - head.position;
                bool looked = Vector3.Angle(head.forward, to) < 20f;
                if (looked) _lastChange = Mathf.Max(_lastChange, Time.time - collapseAfter + 3f);
                bool collapse = Time.time - _lastChange > collapseAfter && _current != null;
                if (collapse != Collapsed) { Collapsed = collapse; Layout(); }
            }
            float target = _visible && !_suppressed ? 1f : 0f;
            float a = Mathf.MoveTowards(Mathf.Max(0f, _alpha), target, Time.unscaledDeltaTime * 3f);
            if (!Mathf.Approximately(a, _alpha)) ApplyAlpha(a);
            bool on = a > 0.001f;
            if (_panel.gameObject.activeSelf != on)
            {
                if (on) { _panel.Show(); _panel.Follow.Snap(); }
                else _panel.Hide();
            }
        }

        void CollectMaterials()
        {
            _texts.Clear();
            var keep = new Dictionary<Material, Color>();
            foreach (var r in _panel.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponent<TextMeshPro>() != null) continue;
                var m = r.sharedMaterial;
                if (m == null) continue;
                // first time seen: its creation colour is the base (alpha not applied yet)
                keep[m] = _base.TryGetValue(m, out var c) ? c : m.color;
            }
            _base.Clear();
            foreach (var kv in keep) _base[kv.Key] = kv.Value;
            foreach (var t in _panel.GetComponentsInChildren<TextMeshPro>(true)) _texts.Add((t, 1f));
            float a = _alpha;
            _alpha = -1f;
            ApplyAlpha(Mathf.Max(0f, a));
        }

        void ApplyAlpha(float a)
        {
            _alpha = a;
            foreach (var kv in _base) if (kv.Key != null) { var x = kv.Value; x.a *= a; kv.Key.color = x; }
            foreach (var (t, ta) in _texts) if (t != null) t.alpha = ta * a;
        }

        void ApplyVisibility()
        {
            if (_rows.Count > 0 && _visible && !_suppressed && !_panel.gameObject.activeSelf) { _panel.Show(); _panel.Follow.Snap(); }
        }

        // ------------------------------------------------------------------ icons
        static void BuildTextures()
        {
            if (_check != null) return;
            _check = Draw(64, (x, y) =>
            {
                float d1 = DistSeg(x, y, 12, 33, 26, 18), d2 = DistSeg(x, y, 26, 18, 53, 48);
                return Mathf.Clamp01(1 - (Mathf.Min(d1, d2) - 4f) / 1.5f);
            });
            _cross = Draw(64, (x, y) =>
            {
                float d = DistSeg(x, y, 16, 32, 48, 32);
                return Mathf.Clamp01(1 - (d - 4f) / 1.5f);
            });
            _ring = Draw(64, (x, y) =>
            {
                float r = new Vector2(x - 31.5f, y - 31.5f).magnitude;
                return Mathf.Clamp01(1 - Mathf.Abs(r - 22f) / 3.2f);
            });
            _dot = Draw(64, (x, y) =>
            {
                float r = new Vector2(x - 31.5f, y - 31.5f).magnitude;
                return Mathf.Clamp01(1 - Mathf.Abs(r - 22f) / 3.2f) + Mathf.Clamp01(1 - (r - 11f) / 1.5f);
            });
            _arrow = Draw(64, (x, y) =>
            {
                float d1 = DistSeg(x, y, 14, 22, 32, 46), d2 = DistSeg(x, y, 32, 46, 50, 22);
                return Mathf.Clamp01(1 - (Mathf.Min(d1, d2) - 4.5f) / 1.5f);
            });
        }

        static float DistSeg(float px, float py, float ax, float ay, float bx, float by)
        {
            Vector2 p = new Vector2(px, py), a = new Vector2(ax, ay), b = new Vector2(bx, by);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        static Texture2D Draw(int size, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(alpha(x, y)));
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
