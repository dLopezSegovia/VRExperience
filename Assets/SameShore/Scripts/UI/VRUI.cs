using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SameShore
{
    /// <summary>
    /// Visual language of every world-space panel (QA redesign for Quest 3). Sizes are in metres for a panel at
    /// 1 m; TextMeshPro measures ~0.12 m of line height per font-size unit, so a size is chosen from the angle it
    /// must subtend (body text ~1.6-1.9 deg, titles 4-6 deg, never under 1 deg).
    /// </summary>
    public static class UITheme
    {
        public static readonly Color Panel = new Color(0.035f, 0.05f, 0.075f, 0.86f);
        public static readonly Color PanelSoft = new Color(0.035f, 0.05f, 0.075f, 0.62f);
        public static readonly Color Border = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color Title = new Color(0.97f, 0.95f, 0.90f);
        public static readonly Color Body = new Color(0.90f, 0.92f, 0.94f);
        public static readonly Color Muted = new Color(0.66f, 0.71f, 0.77f);
        public static readonly Color Accent = new Color(0.98f, 0.72f, 0.45f);        // warm sand / sunset
        public static readonly Color AccentNight = new Color(0.55f, 0.82f, 0.92f);   // moonlit sea (hatchling)
        public static readonly Color Good = new Color(0.55f, 0.92f, 0.70f);
        public static readonly Color Warn = new Color(0.93f, 0.62f, 0.38f);
        public static readonly Color Button = new Color(0.11f, 0.16f, 0.23f, 0.96f);
        public static readonly Color ButtonHover = new Color(0.86f, 0.56f, 0.32f, 1f);

        /// <summary>Line height (m) of a TMP font size unit.</summary>
        public const float LinePerUnit = 0.12f;

        /// <summary>Font size that subtends 'degrees' of line height at 'distance' metres.</summary>
        public static float FontFor(float degrees, float distance) =>
            2f * distance * Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad) / LinePerUnit;

        public static Color AccentFor(bool hatchling) => hatchling ? AccentNight : Accent;
        public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }

    /// <summary>
    /// Keeps a world-space panel comfortably placed for the player WITHOUT copying the head's roll or pitch:
    ///  - yaw only: it re-centres smoothly when the head turns past <see cref="followAngle"/> (lazy follow);
    ///  - height comes from the (smoothed) eye height, never from where the player looks up or down;
    ///  - it always faces the eyes with the world's up (zero roll), so text is never tilted sideways;
    ///  - translation follows the body smoothly (walking), with a small dead zone so leaning does not drag it;
    ///  - scales with the player (human 1, hatchling 0.05).
    /// Static panels (menus, end screen) only re-centre if they are lost from view for a couple of seconds.
    /// </summary>
    public class LazyFollow : MonoBehaviour
    {
        public float distance = 1.6f;
        [Tooltip("Metres above (+) / below (-) eye height, at the panel's distance.")]
        public float heightOffset = -0.1f;
        [Tooltip("Degrees left (-) / right (+) of the gaze yaw.")]
        public float yawOffset;
        public float followAngle = 28f;
        public float smoothTime = 0.35f;
        public float baseScale = 1f;
        public bool follow = true;
        [Tooltip("Static panels: re-centre when out of view this long (s). 0 = never.")]
        public float recenterWhenLost = 2.5f;

        float _yaw, _yawVel;
        float _height, _heightVel;
        Vector3 _anchor, _anchorVel;
        bool _turning, _init;
        float _lostTime;

        void OnEnable() => Snap();

        public void Snap()
        {
            Transform head = PlayerRig.Head;
            if (head == null) return;
            _yaw = Yaw(PlayerRig.FlatForward);
            _height = head.position.y;
            _anchor = head.position;
            _yawVel = _heightVel = 0f;
            _anchorVel = Vector3.zero;
            _init = true;
            Place(head, PlayerRig.Scale);
        }

        static float Yaw(Vector3 f) => Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;

        void LateUpdate()
        {
            Transform head = PlayerRig.Head;
            if (head == null) return;
            if (!_init) Snap();
            float s = PlayerRig.Scale;
            float dt = Time.unscaledDeltaTime;
            float headYaw = Yaw(PlayerRig.FlatForward);
            float off = Mathf.Abs(Mathf.DeltaAngle(_yaw, headYaw));

            if (follow)
            {
                if (off > followAngle) _turning = true;
                if (_turning)
                {
                    _yaw = Mathf.SmoothDampAngle(_yaw, headYaw, ref _yawVel, smoothTime, Mathf.Infinity, dt);
                    if (Mathf.Abs(Mathf.DeltaAngle(_yaw, headYaw)) < 2f) _turning = false;
                }
            }
            else if (recenterWhenLost > 0f)
            {
                _lostTime = off > 65f ? _lostTime + dt : 0f;
                if (_lostTime > recenterWhenLost) { _turning = true; _lostTime = 0f; }
                if (_turning)
                {
                    _yaw = Mathf.SmoothDampAngle(_yaw, headYaw, ref _yawVel, 0.5f, Mathf.Infinity, dt);
                    if (Mathf.Abs(Mathf.DeltaAngle(_yaw, headYaw)) < 2f) _turning = false;
                }
            }

            // eye height: only real changes (sitting down, standing up), not nods
            if (Mathf.Abs(head.position.y - _height) > 0.12f * s || Mathf.Abs(_heightVel) > 1e-4f)
                _height = Mathf.SmoothDamp(_height, head.position.y, ref _heightVel, 0.5f, Mathf.Infinity, dt);
            // body translation (walking, crawling): follows, small dead zone so leaning does not drag the text
            Vector3 hp = head.position;
            if ((new Vector2(hp.x - _anchor.x, hp.z - _anchor.z)).magnitude > 0.08f * s || _anchorVel.sqrMagnitude > 1e-6f * s * s)
                _anchor = Vector3.SmoothDamp(_anchor, hp, ref _anchorVel, 0.18f, Mathf.Infinity, dt);
            Place(head, s);
        }

        void Place(Transform head, float s)
        {
            transform.localScale = Vector3.one * baseScale * s;
            Quaternion yaw = Quaternion.Euler(0f, _yaw + yawOffset, 0f);
            Vector3 eye = new Vector3(_anchor.x, _height, _anchor.z);
            Vector3 pos = eye + yaw * Vector3.forward * distance * s + Vector3.up * heightOffset * s;
            transform.position = pos;
            // face the eyes (pitch towards them) with the world's up: no roll, ever
            Vector3 d = pos - head.position;
            if (d.sqrMagnitude > 1e-10f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }
    }

    /// <summary>Procedural rounded rectangle (centred, in the XY plane, facing -Z like a Quad).</summary>
    public static class UIMesh
    {
        static readonly Dictionary<long, Mesh> Cache = new Dictionary<long, Mesh>();

        public static Mesh RoundedRect(Vector2 size, float radius, int cornerSteps = 6)
        {
            radius = Mathf.Min(radius, size.x * 0.5f, size.y * 0.5f);
            long key = ((long)Mathf.RoundToInt(size.x * 1000) << 40) ^ ((long)Mathf.RoundToInt(size.y * 1000) << 20) ^ Mathf.RoundToInt(radius * 1000);
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var verts = new List<Vector3> { Vector3.zero };
            float hx = size.x * 0.5f - radius, hy = size.y * 0.5f - radius;
            Vector2[] centres = { new Vector2(hx, hy), new Vector2(-hx, hy), new Vector2(-hx, -hy), new Vector2(hx, -hy) };
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= cornerSteps; i++)
                {
                    float a = (c * 90f + i * 90f / cornerSteps) * Mathf.Deg2Rad;
                    verts.Add(new Vector3(centres[c].x + Mathf.Cos(a) * radius, centres[c].y + Mathf.Sin(a) * radius, 0f));
                }
            var tris = new List<int>();
            int n = verts.Count - 1;
            for (int i = 1; i <= n; i++)
            {
                int j = i == n ? 1 : i + 1;
                // counter-clockwise seen from -Z (towards the viewer), like Unity's Quad
                tris.Add(0); tris.Add(j); tris.Add(i);
            }
            var uv = new List<Vector2>();
            foreach (var v in verts) uv.Add(new Vector2(v.x / size.x + 0.5f, v.y / size.y + 0.5f));
            var m = new Mesh { name = "UIRoundedRect" };
            m.SetVertices(verts);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            Cache[key] = m;
            return m;
        }
    }

    /// <summary>World-space panel built from code (rounded background + TextMeshPro + buttons).</summary>
    public class UIPanel : MonoBehaviour
    {
        public static readonly List<UIPanel> Visible = new List<UIPanel>();
        static readonly List<Material> AllMaterials = new List<Material>();
        static Material _textMat;
        static bool _worldDepth = true;

        public LazyFollow Follow { get; private set; }
        public Vector2 Size { get; private set; }
        readonly List<UIButton> _buttons = new List<UIButton>();
        GameObject _bg, _border;

        /// <summary>Panel with buttons (menu, end screen): the desktop cursor is freed while one is open.</summary>
        public bool Interactive => _buttons.Count > 0;
        public IReadOnlyList<UIButton> Buttons => _buttons;

        public static bool AnyInteractiveVisible
        {
            get
            {
                foreach (var p in Visible) if (p != null && p.Interactive) return true;
                return false;
            }
        }

        /// <summary>
        /// Human phase: panels are depth-tested against the world (a hand in front of the text hides it, as it
        /// should: drawing text over a closer hand is a stereo conflict that reads as "wrong" in the headset).
        /// Hatchling phase (no hands, the sand is centimetres away): drawn on top.
        /// </summary>
        public static void SetWorldDepthTest(bool on)
        {
            _worldDepth = on;
            float z = on ? (float)UnityEngine.Rendering.CompareFunction.LessEqual : (float)UnityEngine.Rendering.CompareFunction.Always;
            AllMaterials.RemoveAll(m => m == null);
            foreach (var m in AllMaterials) m.SetFloat("_ZTest", z);
            if (_textMat != null) _textMat.SetFloat("unity_GUIZTestMode", z);
        }

        public static bool WorldDepthTest => _worldDepth;

        public static Material NewMaterial(Material template, Color color, int queueOffset)
        {
            var m = new Material(template) { color = color };
            m.renderQueue = template.renderQueue + queueOffset;
            m.SetFloat("_ZTest", _worldDepth ? (float)UnityEngine.Rendering.CompareFunction.LessEqual : (float)UnityEngine.Rendering.CompareFunction.Always);
            AllMaterials.Add(m);
            return m;
        }

        public static UIPanel Create(string name, Vector2 size, float distance = 1.6f, Color? background = null, bool border = true)
        {
            var go = new GameObject(name);
            var panel = go.AddComponent<UIPanel>();
            panel.Size = size;
            panel.Follow = go.AddComponent<LazyFollow>();
            panel.Follow.distance = distance;
            float r = Mathf.Min(size.x, size.y) * 0.12f;
            if (border)
                panel._border = Shape("Border", go.transform, new Vector3(0, 0, 0.003f), UIMesh.RoundedRect(size + Vector2.one * 0.012f, r + 0.006f), UITheme.Border, 0);
            panel._bg = Shape("Background", go.transform, new Vector3(0, 0, 0.002f), UIMesh.RoundedRect(size, r), background ?? UITheme.Panel, 1);
            // the background writes depth: world text further away (labels, signs) can never draw over a panel
            panel._bg.GetComponent<MeshRenderer>().sharedMaterial.SetFloat("_ZWrite", 1f);
            go.SetActive(false);
            return panel;
        }

        public void SetBackground(Color c)
        {
            if (_bg != null) _bg.GetComponent<MeshRenderer>().sharedMaterial.color = c;
        }

        /// <summary>Resizes the background (panels whose content changes, e.g. the objectives list).</summary>
        public void SetSize(Vector2 size)
        {
            Size = size;
            float r = Mathf.Min(Mathf.Min(size.x, size.y) * 0.12f, 0.035f);
            if (_bg != null) _bg.GetComponent<MeshFilter>().sharedMesh = UIMesh.RoundedRect(size, r);
            if (_border != null) _border.GetComponent<MeshFilter>().sharedMesh = UIMesh.RoundedRect(size + Vector2.one * 0.012f, r + 0.006f);
        }

        public IEnumerable<Renderer> BackgroundRenderers()
        {
            if (_bg != null) yield return _bg.GetComponent<MeshRenderer>();
            if (_border != null) yield return _border.GetComponent<MeshRenderer>();
        }

        void OnEnable() { if (!Visible.Contains(this)) Visible.Add(this); }
        void OnDisable() => Visible.Remove(this);

        public void Show() => gameObject.SetActive(true);
        public void Hide() => gameObject.SetActive(false);

        /// <summary>Flat mesh shape on the panel (background, accent bars, icons).</summary>
        public static GameObject Shape(string name, Transform parent, Vector3 localPos, Mesh mesh, Color color, int queueOffset, Texture tex = null)
        {
            var q = new GameObject(name);
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            q.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = q.AddComponent<MeshRenderer>();
            var m = NewMaterial(SameShoreAssets.I.uiPanel, color, queueOffset);
            m.SetTexture("_MainTex", tex != null ? tex : Texture2D.whiteTexture);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return q;
        }

        public static GameObject Quad(string name, Transform parent, Vector3 localPos, Vector2 size, Material mat, Color color, int queueOffset)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            q.transform.localScale = new Vector3(size.x, size.y, 1);
            // the quad (and TMP text) face -Z, i.e. towards the head, because LazyFollow points +Z away from it
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = NewMaterial(mat, color, queueOffset);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return q;
        }

        /// <summary>A thin horizontal accent line (section separators, title underline).</summary>
        public GameObject AddRule(Vector2 pos, float width, Color color, float thickness = 0.004f)
        {
            return Shape("Rule", transform, new Vector3(pos.x, pos.y, -0.0005f), UIMesh.RoundedRect(new Vector2(width, thickness), thickness * 0.5f, 2), color, 3);
        }

        public TextMeshPro AddText(string text, float size, Vector2 pos, Vector2 box, Color color,
                                   FontStyles style = FontStyles.Normal, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, -0.001f);
            var t = go.AddComponent<TextMeshPro>();
            if (SameShoreAssets.I.font != null) t.font = SameShoreAssets.I.font;
            t.fontSharedMaterial = TextMaterial(t.font);
            t.rectTransform.sizeDelta = box;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = style;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.lineSpacing = 4f;
            t.text = text;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) { mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; }
            return t;
        }

        public static Material TextMaterial(TMP_FontAsset font)
        {
            if (_textMat == null && font != null)
            {
                _textMat = new Material(font.material);
                _textMat.renderQueue = 4300;
                // a faint dark outline keeps the glyph edges crisp over the moonlit sea and the bright sand
                if (_textMat.HasProperty("_OutlineWidth")) { _textMat.EnableKeyword("OUTLINE_ON"); _textMat.SetFloat("_OutlineWidth", 0.08f); _textMat.SetColor("_OutlineColor", new Color(0, 0, 0, 0.6f)); }
                if (_textMat.HasProperty("_FaceDilate")) _textMat.SetFloat("_FaceDilate", 0.05f);
            }
            if (_textMat != null)
                _textMat.SetFloat("unity_GUIZTestMode", _worldDepth ? (float)UnityEngine.Rendering.CompareFunction.LessEqual : (float)UnityEngine.Rendering.CompareFunction.Always);
            return _textMat;
        }

        public UIButton AddButton(string label, string subLabel, Vector2 pos, Vector2 size, Action onClick,
                                  XRInput.KeyId? hotkey = null)
        {
            var go = new GameObject("Button_" + label);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, -0.004f);
            var b = go.AddComponent<UIButton>();
            b.Build(this, label, subLabel, size, onClick, hotkey);
            _buttons.Add(b);
            return b;
        }

        public void ClearButtons()
        {
            foreach (var b in _buttons) if (b != null) Destroy(b.gameObject);
            _buttons.Clear();
        }
    }

    /// <summary>
    /// World-space button. Clicked by the XR controller laser (VRPointer) or, in Desktop Testing mode,
    /// by the mouse through the EventSystem (PhysicsRaycaster + Input System UI module).
    /// </summary>
    public class UIButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public static int UILayer => LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 5;
        public string Label { get; private set; }
        public bool IsHovered => Time.unscaledTime < _hoverUntil || _pointerOver;
        bool _pointerOver;

        public void OnPointerEnter(PointerEventData e) => _pointerOver = true;
        public void OnPointerExit(PointerEventData e) => _pointerOver = false;

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Click();
        }

        void OnDisable() => _pointerOver = false;

        Action _onClick;
        XRInput.KeyId? _hotkey;
        Material _mat, _ringMat;
        TextMeshPro _labelText;
        float _hoverUntil;
        Vector3 _baseScale;
        bool _wasHovered;

        public void SetLabel(string label)
        {
            Label = label;
            if (_labelText != null) _labelText.text = label;
        }

        public void Build(UIPanel panel, string label, string sub, Vector2 size, Action onClick, XRInput.KeyId? hotkey)
        {
            _onClick = onClick;
            _hotkey = hotkey;
            Label = label;
            // built-in "UI" layer: the desktop PhysicsRaycaster only looks at buttons, so world triggers
            // in front of a panel (e.g. the sea goal at hatchling scale) never steal the pointer
            gameObject.layer = UILayer;
            float r = Mathf.Min(size.x, size.y) * 0.3f;
            var ring = UIPanel.Shape("Focus", transform, new Vector3(0, 0, 0.0005f), UIMesh.RoundedRect(size + Vector2.one * 0.016f, r + 0.008f), new Color(1, 1, 1, 0f), 8);
            _ringMat = ring.GetComponent<MeshRenderer>().sharedMaterial;
            var bg = UIPanel.Shape("Bg", transform, Vector3.zero, UIMesh.RoundedRect(size, r), UITheme.Button, 10);
            _mat = bg.GetComponent<MeshRenderer>().sharedMaterial;
            var col = gameObject.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(size.x, size.y, 0.02f);
            bool hasSub = !string.IsNullOrEmpty(sub);
            float y = hasSub ? size.y * 0.15f : 0f;
            float labelSize = Mathf.Min(size.y * 0.4f / UITheme.LinePerUnit, 0.62f);
            _labelText = panel.AddText(label, labelSize, Vector2.zero, new Vector2(size.x * 0.92f, size.y * 0.5f), Color.white, FontStyles.Bold);
            _labelText.textWrappingMode = TextWrappingModes.NoWrap;
            _labelText.enableAutoSizing = true;
            _labelText.fontSizeMax = labelSize;
            _labelText.fontSizeMin = labelSize * 0.6f;
            _labelText.transform.SetParent(transform, false);
            _labelText.transform.localPosition = new Vector3(0, y, -0.002f);
            if (hasSub)
            {
                var s = panel.AddText(sub, labelSize * 0.68f, Vector2.zero, new Vector2(size.x * 0.92f, size.y * 0.4f), UITheme.Muted);
                s.enableAutoSizing = true;
                s.fontSizeMax = labelSize * 0.68f;
                s.fontSizeMin = labelSize * 0.5f;
                s.transform.SetParent(transform, false);
                s.transform.localPosition = new Vector3(0, -size.y * 0.21f, -0.002f);
            }
            _baseScale = transform.localScale;
        }

        public void SetHover() => _hoverUntil = Time.unscaledTime + 0.05f;

        void Update()
        {
            bool hover = IsHovered;
            float k = Time.unscaledDeltaTime * 14f;
            _mat.color = Color.Lerp(_mat.color, hover ? UITheme.ButtonHover : UITheme.Button, k);
            _ringMat.color = Color.Lerp(_ringMat.color, hover ? new Color(1f, 0.85f, 0.65f, 0.55f) : new Color(1, 1, 1, 0f), k);
            transform.localScale = Vector3.Lerp(transform.localScale, _baseScale * (hover ? 1.03f : 1f), k);
            if (hover && !_wasHovered) AudioOneShot.Play2D(SameShoreAssets.I.Clip("ui_tick"), 0.18f);
            _wasHovered = hover;
            if (_hotkey.HasValue && XRInput.KeyDown(_hotkey.Value)) Click();
        }

        public void Click()
        {
            AudioOneShot.Play2D(SameShoreAssets.I.click, 0.6f);
            _onClick?.Invoke();
        }
    }

    /// <summary>
    /// Controller laser for the world-space menus. Trigger = click. Only shown while a panel WITH BUTTONS is open
    /// (hints and subtitles never bring it up), from every controller allowed by the control mode.
    /// </summary>
    public class VRPointerImpl : MonoBehaviour
    {
        public Hand hand = Hand.Right;
        public float maxDistance = 6f;
        LineRenderer _line;
        Transform _dot;

        protected void Awake()
        {
            _line = gameObject.AddComponent<LineRenderer>();
            _line.positionCount = 2;
            _line.useWorldSpace = true;
            _line.sharedMaterial = SameShoreAssets.I.uiLine;
            _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _line.receiveShadows = false;
            _line.numCapVertices = 2;
            _line.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(1f, 0.9f, 0.78f), 0), new GradientColorKey(new Color(1f, 0.9f, 0.78f), 1) },
                alphaKeys = new[] { new GradientAlphaKey(0.85f, 0), new GradientAlphaKey(0.0f, 1) }
            };
            _line.enabled = false;
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(dot.GetComponent<Collider>());
            dot.GetComponent<MeshRenderer>().sharedMaterial = SameShoreAssets.I.uiLine;
            _dot = dot.transform;
            _dot.SetParent(transform, false);
            _dot.gameObject.SetActive(false);
        }

        protected void Update()
        {
            Transform anchor = PlayerRig.Hand(hand);
            bool active = anchor != null && UIPanel.AnyInteractiveVisible && ControlScheme.HandAllowed(hand) && OVRInput.IsControllerConnected(
                hand == Hand.Left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch);
            _line.enabled = active;
            _dot.gameObject.SetActive(false);
            if (!active) return;

            float s = PlayerRig.Scale;
            Vector3 o = anchor.position;
            Vector3 d = anchor.forward;
            float len = maxDistance * s;
            UIButton best = null;
            RaycastHit[] hits = Physics.RaycastAll(o, d, len, ~0, QueryTriggerInteraction.Collide);
            float bestDist = len;
            foreach (var h in hits)
            {
                var b = h.collider.GetComponent<UIButton>();
                if (b != null && h.distance < bestDist) { best = b; bestDist = h.distance; }
            }
            _line.widthMultiplier = 0.003f * s;
            _line.SetPosition(0, o);
            _line.SetPosition(1, o + d * (best != null ? bestDist : len * 0.3f));
            if (best != null)
            {
                best.SetHover();
                _dot.gameObject.SetActive(true);
                _dot.position = o + d * bestDist;
                _dot.localScale = Vector3.one * 0.012f * s / Mathf.Max(transform.lossyScale.x, 1e-5f);
                if (XRInput.TriggerDown(hand) || XRInput.PrimaryDown(hand))
                {
                    XRInput.Haptic(hand, 0.4f, 0.05f);
                    best.Click();
                }
            }
        }
    }

    /// <summary>Fire-and-forget audio helpers (pooled: no GameObject is created per sound after warm-up).</summary>
    public static class AudioOneShot
    {
        static readonly Stack<AudioSource> Pool = new Stack<AudioSource>();
        static Transform _root;

        class Returner : MonoBehaviour
        {
            public AudioSource Src;
            public float Until;
            void Update()
            {
                if (Time.unscaledTime < Until && Src.isPlaying) return;
                Src.Stop();
                Src.clip = null;
                gameObject.SetActive(false);
                Pool.Push(Src);
            }
        }

        static AudioSource Get()
        {
            if (_root == null)
            {
                _root = new GameObject("~SfxPool").transform;
                Pool.Clear();
            }
            AudioSource a = null;
            while (Pool.Count > 0 && a == null) a = Pool.Pop();
            if (a == null)
            {
                var go = new GameObject("~sfx");
                go.transform.SetParent(_root, false);
                a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                go.AddComponent<Returner>().Src = a;
            }
            a.gameObject.SetActive(true);
            a.dopplerLevel = 0;
            a.ignoreListenerVolume = false;
            return a;
        }

        static void Start(AudioSource a, AudioClip clip, float pitch)
        {
            a.clip = clip;
            a.pitch = pitch;
            a.Play();
            a.GetComponent<Returner>().Until = Time.unscaledTime + clip.length / Mathf.Max(0.1f, Mathf.Abs(pitch)) + 0.1f;
        }

        public static void Play2D(AudioClip clip, float volume = 1f)
        {
            if (clip == null) return;
            var a = Get();
            a.volume = volume;
            a.spatialBlend = 0;
            Start(a, clip, 1f);
        }

        public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f, float minDistance = 1f, float maxDistance = 30f, float pitch = 1f)
        {
            if (clip == null) return;
            var a = Get();
            a.transform.position = pos;
            a.volume = volume;
            a.spatialBlend = 1;
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            a.minDistance = minDistance;
            a.maxDistance = maxDistance;
            a.spread = 0;
            Start(a, clip, pitch);
        }
    }
}
