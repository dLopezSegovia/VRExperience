using System.Collections.Generic;
using UnityEngine;

namespace SameShore
{
    /// <summary>
    /// Interaction highlight (QA: replaces the hover circles). Systems REQUEST a highlight every frame for the objects
    /// that matter right now (the current objective's object, what a hand is about to grab, the "jellyfish" in front of
    /// the hatchling, the next hook...); anything no longer requested fades out within a fraction of a second, so the
    /// effect disappears by itself when the object stops being relevant or interactable.
    ///   relevant (objective)  ~0.45  soft warm rim
    ///   aimed / in reach      1.0    brighter and slightly wider
    /// At most <see cref="MaxShown"/> objects glow at once (the strongest requests win), so the beach never lights up
    /// like a shop window. Each highlighted object costs one extra draw call (inverted-hull shell, shared smoothed
    /// meshes); shells are created on first use and then only enabled/disabled.
    /// </summary>
    [DefaultExecutionOrder(2000)]
    public class Highlighter : MonoBehaviour
    {
        public const float Relevant = 0.45f;
        public const float Aimed = 1f;
        public const int MaxShown = 4;

        static Highlighter _instance;
        static Material _template;
        static readonly Dictionary<Mesh, Mesh> Smoothed = new Dictionary<Mesh, Mesh>();

        class Entry
        {
            public GameObject Target;
            public readonly List<MeshRenderer> Shells = new List<MeshRenderer>();
            public Material Mat;
            public float Requested, Shown;
            public int Frame = -1;
        }

        readonly Dictionary<GameObject, Entry> _entries = new Dictionary<GameObject, Entry>();
        readonly List<Entry> _sorted = new List<Entry>();
        readonly List<GameObject> _dead = new List<GameObject>();

        /// <summary>Colour of the rim (warm moonlight gold; the hatchling's prompts use the same).</summary>
        public static Color Tint = new Color(1f, 0.83f, 0.52f, 1f);
        public static bool Enabled = true;

        static Highlighter Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("~Highlighter");
                    _instance = go.AddComponent<Highlighter>();
                }
                return _instance;
            }
        }

        /// <summary>Ask for 'target' (and its child meshes) to glow this frame with the given strength (0..1).</summary>
        public static void Request(GameObject target, float strength)
        {
            if (!Enabled || target == null || !target.activeInHierarchy || strength <= 0f) return;
            var h = Instance;
            if (!h._entries.TryGetValue(target, out var e))
            {
                e = new Entry { Target = target };
                h._entries[target] = e;
            }
            if (e.Frame != Time.frameCount) { e.Frame = Time.frameCount; e.Requested = 0f; }
            e.Requested = Mathf.Max(e.Requested, Mathf.Clamp01(strength));
        }

        public static void Request(Component c, float strength) { if (c != null) Request(c.gameObject, strength); }

        /// <summary>Current visible strength of an object's highlight (tests).</summary>
        public static float ShownStrength(GameObject target) =>
            _instance != null && target != null && _instance._entries.TryGetValue(target, out var e) ? e.Shown : 0f;

        public static int VisibleCount
        {
            get
            {
                if (_instance == null) return 0;
                int n = 0;
                foreach (var e in _instance._entries.Values) if (e.Shown > 0.02f) n++;
                return n;
            }
        }

        void LateUpdate()
        {
            _sorted.Clear();
            _dead.Clear();
            foreach (var kv in _entries)
            {
                var e = kv.Value;
                if (e.Target == null) { _dead.Add(kv.Key); continue; }
                if (e.Frame != Time.frameCount) e.Requested = 0f;
                _sorted.Add(e);
            }
            foreach (var d in _dead) _entries.Remove(d);
            // only the strongest few may glow
            _sorted.Sort((a, b) => b.Requested.CompareTo(a.Requested));
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _sorted.Count; i++)
            {
                var e = _sorted[i];
                float want = i < MaxShown && e.Target.activeInHierarchy ? e.Requested : 0f;
                e.Shown = Mathf.MoveTowards(e.Shown, want, dt * (want > e.Shown ? 6f : 4f));
                Apply(e);
            }
        }

        void Apply(Entry e)
        {
            bool on = e.Shown > 0.01f;
            if (on && e.Shells.Count == 0) Build(e);
            foreach (var s in e.Shells) if (s != null && s.enabled != on) s.enabled = on;
            if (!on || e.Mat == null) return;
            float pulse = 0.88f + 0.12f * Mathf.Sin(Time.unscaledTime * 3.2f);
            Color c = Tint;
            c.a = Mathf.Lerp(0.25f, 0.85f, e.Shown) * pulse;
            e.Mat.SetColor("_Color", c);
            e.Mat.SetFloat("_Width", Mathf.Lerp(0.0032f, 0.0058f, e.Shown));
        }

        static void Build(Entry e)
        {
            if (_template == null && SameShoreAssets.I.outline != null) _template = SameShoreAssets.I.outline;
            if (_template == null)
            {
                var sh = Shader.Find("SameShore/Outline");
                if (sh == null) { Debug.LogWarning("[SameShore] Outline shader missing"); return; }
                _template = new Material(sh) { name = "Outline", enableInstancing = true };
            }
            e.Mat = new Material(_template);
            foreach (var mf in e.Target.GetComponentsInChildren<MeshFilter>(false))
            {
                var src = mf.GetComponent<MeshRenderer>();
                if (src == null || !src.enabled || mf.sharedMesh == null) continue;
                // a statically batched renderer reports the scene's COMBINED mesh: outlining it would outline the batch
                if (src.isPartOfStaticBatch) continue;
                if (mf.gameObject.name.StartsWith("~Outline")) continue;
                var go = new GameObject("~Outline");
                go.layer = mf.gameObject.layer;
                go.transform.SetParent(mf.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = SmoothNormals(mf.sharedMesh);
                var r = go.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];
                for (int i = 0; i < mats.Length; i++) mats[i] = e.Mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.enabled = false;
                e.Shells.Add(r);
            }
        }

        /// <summary>
        /// Same mesh with normals averaged over coincident vertices, so hard-edged objects (cans, boxes) get a
        /// continuous rim. Cached per source mesh; meshes that are not CPU-readable keep their own normals.
        /// </summary>
        static Mesh SmoothNormals(Mesh src)
        {
            if (Smoothed.TryGetValue(src, out var m) && m != null) return m;
            if (!src.isReadable) { Smoothed[src] = src; return src; }
            m = Object.Instantiate(src);
            m.name = src.name + "_outline";
            var v = m.vertices;
            var n = m.normals;
            if (n == null || n.Length != v.Length) { m.RecalculateNormals(); n = m.normals; }
            var sum = new Dictionary<Vector3, Vector3>();
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 k = Quantize(v[i]);
                sum[k] = (sum.TryGetValue(k, out var s) ? s : Vector3.zero) + n[i];
            }
            for (int i = 0; i < v.Length; i++) n[i] = sum[Quantize(v[i])].normalized;
            m.normals = n;
            m.UploadMeshData(true);
            Smoothed[src] = m;
            return m;
        }

        static Vector3 Quantize(Vector3 p) => new Vector3(Mathf.Round(p.x * 10000f), Mathf.Round(p.y * 10000f), Mathf.Round(p.z * 10000f));
    }
}
