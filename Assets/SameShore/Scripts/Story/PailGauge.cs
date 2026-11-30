using TMPro;
using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// Fill indicator for the sand pail (QA: players could not tell how much sand was missing). A small upright
    /// label above the pail, facing the player (yaw only, never tilted): one segment per shovelful, "EMPTY" ·
    /// "1 / 3" · "FULL". Shown while the shovel or the pail is in a hand, or when the player is close; when the
    /// pail fills up it turns green, chimes and the sand inside sparkles once. Hidden when the castle is finished.
    /// </summary>
    public class PailGauge : MonoBehaviour
    {
        [SerializeField] private SandPail pail;
        [SerializeField] private VRGrabbable shovel;
        [SerializeField] private float showDistance = 2.2f;

        Transform _root;
        MeshRenderer[] _segments = new MeshRenderer[0];
        TextMeshPro _label;
        int _shown = -1, _segCount = -1;
        bool _wasFull;
        float _alpha, _pulse;

        public bool Showing => _root != null && _root.gameObject.activeSelf;
        public string Text => _label != null ? _label.text : "";

        public void Setup(SandPail p, VRGrabbable s) { pail = p; shovel = s; }

        void Build()
        {
            _root = new GameObject("PailGauge").transform;
            _root.SetParent(transform, false);
            var bg = UIPanel.Shape("Bg", _root, new Vector3(0, 0.0f, 0.001f), UIMesh.RoundedRect(new Vector2(0.2f, 0.085f), 0.02f), new Color(0.03f, 0.05f, 0.07f, 0.7f), 0);
            _label = new GameObject("Label").AddComponent<TextMeshPro>();
            _label.transform.SetParent(_root, false);
            _label.transform.localPosition = new Vector3(0, 0.018f, -0.001f);
            if (SameShoreAssets.I.font != null) _label.font = SameShoreAssets.I.font;
            _label.fontSharedMaterial = UIPanel.TextMaterial(_label.font);
            _label.fontSize = 0.2f;
            _label.fontStyle = FontStyles.Bold;
            _label.alignment = TextAlignmentOptions.Center;
            _label.rectTransform.sizeDelta = new Vector2(0.19f, 0.04f);
            _label.textWrappingMode = TextWrappingModes.NoWrap;
        }

        void BuildSegments(int n)
        {
            foreach (var s in _segments) if (s != null) Destroy(s.gameObject);
            _segments = new MeshRenderer[n];
            float w = 0.16f, gap = 0.008f, sw = (w - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                float x = -w * 0.5f + sw * 0.5f + i * (sw + gap);
                _segments[i] = UIPanel.Shape("Seg" + i, _root, new Vector3(x, -0.018f, -0.0005f), UIMesh.RoundedRect(new Vector2(sw, 0.018f), 0.006f, 3), Color.white, 2).GetComponent<MeshRenderer>();
            }
            _segCount = n;
            _shown = -1;
        }

        void LateUpdate()
        {
            if (pail == null) return;
            if (_root == null) Build();
            var site = SandcastleSite.Instance;
            Transform head = PlayerRig.Head;
            bool human = GameManager.Instance != null && GameManager.Instance.Current == GameState.Human;
            bool done = site != null && site.Finished;
            bool near = head != null && (head.position - pail.transform.position).magnitude < showDistance;
            bool tools = (shovel != null && shovel.IsHeld) || (pail.Grab != null && pail.Grab.IsHeld);
            bool want = human && !done && !pail.UpsideDown && (tools || near) && (shovel == null || shovel.WasEverGrabbed);
            _alpha = Mathf.MoveTowards(_alpha, want ? 1f : 0f, Time.deltaTime * 4f);
            if (_root.gameObject.activeSelf != _alpha > 0.01f) _root.gameObject.SetActive(_alpha > 0.01f);
            if (_alpha <= 0.01f || head == null) return;

            if (_segCount != pail.ScoopsToFill) BuildSegments(pail.ScoopsToFill);
            bool full = pail.Full;
            if (full && !_wasFull)
            {
                _pulse = 1f;
                AudioOneShot.PlayAt(SameShoreAssets.I.success, pail.transform.position, 0.55f, 0.4f, 6f, 1.1f);
                XRInput.HapticBoth(0.35f, 0.12f);
            }
            _wasFull = full;
            _pulse = Mathf.MoveTowards(_pulse, 0f, Time.deltaTime * 1.5f);
            if (_shown != pail.Scoops)
            {
                _shown = pail.Scoops;
                _label.text = full ? "BUCKET FULL" : pail.Scoops == 0 ? "EMPTY  ·  0 / " + pail.ScoopsToFill : $"SAND  {pail.Scoops} / {pail.ScoopsToFill}";
            }
            Color on = full ? UITheme.Good : UITheme.Accent;
            for (int i = 0; i < _segments.Length; i++)
            {
                Color c = i < pail.Scoops ? on : new Color(1f, 1f, 1f, 0.18f);
                c.a *= _alpha;
                _segments[i].sharedMaterial.color = c;
            }
            _label.color = new Color(full ? UITheme.Good.r : 1f, full ? UITheme.Good.g : 0.96f, full ? UITheme.Good.b : 0.9f, _alpha);

            // above the pail, upright, turned towards the player (yaw only)
            Vector3 p = pail.transform.position + Vector3.up * 0.36f;
            _root.position = p;
            Vector3 d = p - head.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-6f) _root.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
            float dist = (p - head.position).magnitude;
            _root.localScale = Vector3.one * Mathf.Clamp(dist / 1.1f, 0.8f, 1.8f) * (1f + 0.15f * _pulse);
        }
    }
}
