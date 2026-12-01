using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static SameShore.EditorTools.BuilderUtil;

namespace SameShore.EditorTools
{
    /// <summary>
    /// Visual overhaul - the beach itself (all cheap on Quest: one 4-layer terrain pass, instanced small meshes,
    /// a handful of transparent contact blobs, no extra real-time lights):
    ///  - sand: dry sand, wind-rippled dune sand, dark glossy wet sand by the water and a coarse wrack line where the
    ///    tide leaves its debris, painted from the height over the sea + noise (breaks the 2 m tiling of the old layers);
    ///  - wrack line: seaweed strands, pebbles and shell grit along the high-tide mark;
    ///  - contact shadows under the camp objects (they sit IN the sand, not on it);
    ///  - night depth: distant boat lights on the horizon and a lighthouse far along the coast.
    /// </summary>
    public static partial class SameShoreSceneBuilder
    {
        static float _hWet = 0.15f, _hWrackLo = 0.25f, _hWrackHi = 0.38f;

        static TerrainLayer MakeLayer(string name, Texture2D diff, Texture2D normal, float tile, float smooth, Vector2 offset)
        {
            EnsureFolder(Gen + "/Terrain");
            string path = $"{Gen}/Terrain/{name}.terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (l == null) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
            l.diffuseTexture = diff;
            l.normalMapTexture = normal;
            l.normalScale = 1f;
            l.tileSize = new Vector2(tile, tile);
            l.tileOffset = offset;
            l.smoothness = smooth;
            l.metallic = 0f;
            EditorUtility.SetDirty(l);
            return l;
        }

        static Texture2D Graded(string name, Texture2D src, Color mul, float contrast)
        {
            var r = ReadableCopy(src);
            var px = r.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                // the readable copy is linear: grade in gamma space
                c = c.gamma;
                c = new Color((c.r - 0.5f) * contrast + 0.5f, (c.g - 0.5f) * contrast + 0.5f, (c.b - 0.5f) * contrast + 0.5f);
                px[i] = new Color(Mathf.Clamp01(c.r * mul.r), Mathf.Clamp01(c.g * mul.g), Mathf.Clamp01(c.b * mul.b), 1f);
            }
            r.SetPixels(px);
            r.Apply();
            var t = new Texture2D(r.width, r.height, TextureFormat.RGBA32, true);
            t.SetPixels(r.GetPixels());
            t.Apply();
            var saved = SavePng(name, t, true, false, TextureWrapMode.Repeat);
            ConfigureTexture(AssetDatabase.GetAssetPath(saved), false, true, 1024);
            return saved;
        }

        /// <summary>New sand layers and a procedural splat over every terrain (generated copies; team assets untouched).</summary>
        static void PaintBeach()
        {
            Texture2D sandD = Tex("Assets/Textures/Sand2/sand_03_diff_1k.jpg");
            Texture2D sandN = Tex("Assets/Textures/Sand2/sand_03_nor_gl_1k.exr");
            Texture2D aerD = Tex("Assets/Textures/Sand1/aerial_beach_01_diff_1k.jpg");
            Texture2D aerN = Tex("Assets/Textures/Sand1/aerial_beach_01_nor_gl_1k.exr");
            var dryTex = Graded("SandDry", sandD, new Color(1.04f, 1.0f, 0.93f), 0.92f);
            var dry = MakeLayer("SS_DrySand", dryTex, sandN, 3.3f, 0.04f, Vector2.zero);
            // dug / heaped sand (nest mound, pail fill) uses the same sand, a touch moister, so it melts into the beach
            M["SandFill"].SetTexture("_BaseMap", dryTex);
            M["SandFill"].SetColor("_BaseColor", new Color(0.97f, 0.95f, 0.91f));
            M["SandFill"].SetTexture("_BumpMap", sandN);
            M["SandFill"].EnableKeyword("_NORMALMAP");
            var ripple = MakeLayer("SS_RippleSand", Graded("SandRipple", aerD, new Color(1.0f, 0.97f, 0.9f), 0.85f), aerN, 7.5f, 0.03f, new Vector2(1.3f, 0.7f));
            var wet = MakeLayer("SS_WetSand", Graded("SandWet", sandD, new Color(0.7f, 0.69f, 0.67f), 1.05f), sandN, 3.3f, 0.58f, new Vector2(0.4f, 1.1f));
            // one layer for both shingle (the pebble band at the high-tide mark) and the rock of the steep cove walls
            var wrack = MakeLayer("SS_ShingleRock", Graded("ShingleRock", Tex($"{PH}/coast_rocks_01/coast_rocks_01_diff_1k.jpg"), new Color(0.86f, 0.82f, 0.76f), 1.1f),
                                  Tex($"{PH}/coast_rocks_01/coast_rocks_01_nor_gl_1k.png"), 2.6f, 0.15f, new Vector2(0.2f, 0.5f));
            var layers = new[] { dry, ripple, wet, wrack };

            // height thresholds from the beach profile at the corridor (wet band ~2.6 m, as the swash shader)
            float H(float d) => Ground(cx, zs - d) - WaterLevel;
            _hWet = Mathf.Max(0.06f, H(2.0f));
            _hWrackLo = Mathf.Max(_hWet + 0.04f, H(3.1f));
            _hWrackHi = Mathf.Max(_hWrackLo + 0.05f, H(4.3f));
            Debug.Log($"[SameShore] sand bands: wet < {_hWet:F2} m, wrack {_hWrackLo:F2}-{_hWrackHi:F2} m over the sea");

            EnsureFolder(Gen + "/Terrain");
            int ti = 10;
            foreach (Terrain t in _terrains)
            {
                var data = t.terrainData;
                if (!AssetDatabase.GetAssetPath(data).StartsWith(Gen))
                {
                    string path = $"{Gen}/Terrain/SameShoreTerrain_{ti++}.asset";
                    AssetDatabase.DeleteAsset(path);
                    data = Object.Instantiate(data);
                    AssetDatabase.CreateAsset(data, path);
                    t.terrainData = data;
                    var tc = t.GetComponent<TerrainCollider>();
                    if (tc != null) tc.terrainData = data;
                }
                data.terrainLayers = layers;
                int res = data.alphamapResolution;
                var a = new float[res, res, 4];
                Vector3 tp = t.transform.position, size = data.size;
                for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    float x = tp.x + (i + 0.5f) / res * size.x, z = tp.z + (j + 0.5f) / res * size.z;
                    float h = data.GetInterpolatedHeight((i + 0.5f) / res, (j + 0.5f) / res) + tp.y - WaterLevel;
                    float steep = data.GetSteepness((i + 0.5f) / res, (j + 0.5f) / res);
                    float n1 = Mathf.PerlinNoise(x * 0.23f + 11f, z * 0.23f + 5f);
                    float n2 = Mathf.PerlinNoise(x * 1.9f + 31f, z * 1.9f + 7f);
                    float n3 = Mathf.PerlinNoise(x * 0.7f - 3f, z * 0.7f + 19f);
                    // wet: under the run-up, with a ragged, noisy upper edge
                    float wetW = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(_hWet - 0.03f, _hWet + 0.05f, h + (n2 - 0.5f) * 0.05f + (n3 - 0.5f) * 0.05f));
                    // the wrack line: a patchy dark band at the last high tide
                    float band = Mathf.InverseLerp(_hWrackLo, (_hWrackLo + _hWrackHi) * 0.5f, h) * Mathf.InverseLerp(_hWrackHi, (_hWrackLo + _hWrackHi) * 0.5f, h);
                    float wrackW = Mathf.Clamp01(band * 1.6f) * Mathf.Clamp01(n2 * 1.8f - 0.35f) * (1f - wetW) * 0.6f;
                    // rock where the cove walls get steep (sand cannot hold that slope), patchy at the transition
                    float rock = Mathf.Clamp01(Mathf.InverseLerp(30f, 42f, steep + (n3 - 0.5f) * 10f)) * (1f - wetW);
                    wrackW = Mathf.Max(wrackW, rock);
                    // wind ripples on the upper beach and dune faces, broken up by large-scale noise
                    float upper = Mathf.InverseLerp(_hWrackHi, _hWrackHi + 0.6f, h);
                    float rippleW = Mathf.Clamp01((n1 - 0.4f) * 2.4f + Mathf.InverseLerp(12f, 28f, steep) * 0.6f) * upper * (1f - wetW) * 0.9f;
                    float dryW = Mathf.Max(0f, 1f - wetW - wrackW - rippleW);
                    float sum = dryW + rippleW + wetW + wrackW;
                    a[j, i, 0] = dryW / sum; a[j, i, 1] = rippleW / sum; a[j, i, 2] = wetW / sum; a[j, i, 3] = wrackW / sum;
                }
                data.SetAlphamaps(0, 0, a);
                EditorUtility.SetDirty(data);
                // Quest: coarser terrain LOD far away, instanced terrain draw, base map beyond 70 m
                t.heightmapPixelError = 6f;
                t.basemapDistance = 70f;
                t.drawInstanced = true;
                t.shadowCastingMode = ShadowCastingMode.Off;   // the dunes self-shadow from the moon only through receive
                Debug.Log($"[SameShore] sand painted on {AssetDatabase.GetAssetPath(data)} ({res}x{res})");
            }
            AssetDatabase.SaveAssets();
        }

        // ================================================================== wrack line, pebbles, contact shadows
        static void BuildShoreDetails()
        {
            var root = Child(_env, "ShoreDetails").transform;
            // seaweed strands: dark olive, lying in loose tangles along the high-tide mark (static, no colliders)
            var weed = LitMat("Seaweed", new Color(0.13f, 0.14f, 0.07f), 0.55f);
            weed.enableInstancing = true;
            var weedDry = LitMat("SeaweedDry", new Color(0.2f, 0.17f, 0.11f), 0.2f);
            weedDry.enableInstancing = true;
            var strandMeshes = new List<Mesh>();
            for (int k = 0; k < 4; k++)
            {
                int kk = k;
                strandMeshes.Add(Saved("Seaweed" + k, () =>
                {
                    var parts = new List<(Mesh, Matrix4x4, int)>();
                    var rnd = new System.Random(100 + kk);
                    for (int s = 0; s < 6; s++)
                    {
                        var pts = new List<Vector3>();
                        float a = (float)rnd.NextDouble() * Mathf.PI * 2f, len = 0.25f + (float)rnd.NextDouble() * 0.45f;
                        Vector3 p = new Vector3((float)rnd.NextDouble() * 0.2f - 0.1f, 0.006f, (float)rnd.NextDouble() * 0.2f - 0.1f);
                        for (int q = 0; q < 7; q++)
                        {
                            pts.Add(p);
                            a += ((float)rnd.NextDouble() - 0.5f) * 1.1f;
                            p += new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (len / 6f);
                            p.y = 0.004f + (float)rnd.NextDouble() * 0.008f;
                        }
                        var tube = MeshKit.Tube("w", pts.ToArray(), 0.006f + (float)rnd.NextDouble() * 0.006f, 4, false);
                        parts.Add((tube, Matrix4x4.Scale(new Vector3(1f, 0.45f, 1f)), 0));
                    }
                    return MeshKit.Combine("Seaweed" + kk, parts, 1);
                }));
            }
            var pebbleMeshes = AssetDatabase.LoadAllAssetsAtPath(Art + "/Models/Pebbles.fbx").OfType<Mesh>().ToArray();
            int placed = 0;
            for (float dx = -14f; dx <= 22f; dx += Rand(0.5f, 1.3f))
            {
                // follow the wrack height across the cove: search d for the band at this dx
                float d = 3.6f;
                for (float dd = 1.5f; dd < 9f; dd += 0.1f)
                {
                    float h = Ground(cx + dx, zs - dd) - WaterLevel;
                    if (h >= (_hWrackLo + _hWrackHi) * 0.5f) { d = dd; break; }
                }
                // keep the corridor's middle clear for the hatchling (the band crosses it, but no strands under its nose)
                bool corridor = dx > -1.2f && dx < 2.4f;
                Vector3 p = L(dx + Rand(-0.2f, 0.2f), d + Rand(-0.45f, 0.45f));
                if (!corridor && Rng.NextDouble() < 0.7)
                {
                    var w = MeshObj("Seaweed", root, strandMeshes[Rng.Next(strandMeshes.Count)], Rng.NextDouble() < 0.6 ? weed : weedDry,
                                    p, OnGround(p, Rand(0, 360)), false);
                    w.transform.localScale = Vector3.one * Rand(0.7f, 1.3f);
                    w.isStatic = true;
                }
                // pebbles and shell grit in little drifts
                if (pebbleMeshes.Length > 0)
                {
                    int n = corridor ? 2 : 6;
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 q = G(p.x + Rand(-0.4f, 0.4f), p.z + Rand(-0.3f, 0.3f), -0.004f);
                        var pb = MeshObj("Pebble", root, pebbleMeshes[Rng.Next(pebbleMeshes.Length)], M["Pebble"], q,
                                         Quaternion.Euler(Rand(-20, 20), Rand(0, 360), Rand(-20, 20)), false);
                        // the pebble meshes are not authored in metres: normalise to 1.5-5 cm stones
                        float msz = Mathf.Max(1e-4f, pb.GetComponent<MeshFilter>().sharedMesh.bounds.size.magnitude);
                        pb.transform.localScale = Vector3.one * (Rand(0.015f, 0.05f) / msz);
                        pb.isStatic = true;
                        placed++;
                    }
                }
            }
            Debug.Log($"[SameShore] wrack line: {placed} pebbles + seaweed");
        }

        static void ContactBlob(Transform target, float sizeX, float sizeZ, float alpha = 0.55f)
        {
            if (target == null) return;
            if (!M.ContainsKey("ContactBlob"))
            {
                var m = MatCopy("ContactBlob", M["GroundDecal"]);
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/Textures/SoftDot.png"));
                m.SetColor("_BaseColor", new Color(0, 0, 0, 1));
                m.renderQueue = (int)RenderQueue.Transparent - 60;
                m.enableInstancing = true;
                M["ContactBlob"] = m;
            }
            Vector3 p = MeshKit.OnGround(target.position, 0.006f);
            var blob = Prim(PrimitiveType.Quad, "ContactShadow", _env.Find("BeachCamp") ?? _env, p, new Vector3(sizeX, sizeZ, 1f), M["ContactBlob"], false,
                            Quaternion.FromToRotation(Vector3.forward, -Normal(p.x, p.z)) * Quaternion.Euler(0, 0, target.eulerAngles.y));
            blob.transform.rotation = Quaternion.LookRotation(-Normal(p.x, p.z), Quaternion.Euler(0, target.eulerAngles.y, 0) * Vector3.forward);
            var r = blob.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", new Color(0, 0, 0, alpha));
            r.SetPropertyBlock(mpb);
        }

        static void AddContactShadows()
        {
            var camp = _env.Find("BeachCamp");
            if (camp == null) return;
            void B(string name, float x, float z, float a = 0.55f) { var t = camp.Find(name); if (t != null) ContactBlob(t, x, z, a); }
            B("BeachChair", 0.85f, 1.25f, 0.45f);
            B("Cooler", 0.62f, 0.55f);
            B("SideTable", 0.6f, 0.55f, 0.4f);
            B("BeachBag", 0.5f, 0.35f);
            B("Umbrella", 0.22f, 0.22f, 0.6f);
            B("BeachBall", 0.42f, 0.42f, 0.5f);
            var bin = _env.Find("LitterBin");
            if (bin != null) ContactBlob(bin, 0.7f, 0.7f, 0.5f);
            var fw = _env.Find("FireworksZone/Battery");
            if (fw != null) ContactBlob(fw, 0.5f, 0.5f, 0.5f);
        }

        // ================================================================== Quest optimisation pass
        public const int SmallDetailLayer = 20;

        static void EnsureLayer(int index, string name)
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            var e = layers.GetArrayElementAtIndex(index);
            if (e.stringValue != name) { e.stringValue = name; tm.ApplyModifiedPropertiesWithoutUndo(); }
        }

        /// <summary>
        /// Everything that never moves is batched statically (fewer draw calls on Quest); small dressing (shells,
        /// pebbles, seaweed, grass tufts) goes to the SmallDetail layer, culled beyond ~35 m at runtime
        /// (QuestPerformance), so the far side of the cove does not draw hundreds of tiny meshes.
        /// </summary>
        static void OptimizeStatic()
        {
            EnsureLayer(SmallDetailLayer, "SmallDetail");
            int statics = 0, small = 0;
            void Static(Transform root, bool recurse = true)
            {
                if (root == null) return;
                foreach (var t in recurse ? root.GetComponentsInChildren<Transform>(true) : new[] { root })
                {
                    if (t.GetComponent<Rigidbody>() != null) continue;
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                    statics++;
                }
            }
            foreach (var n in new[] { "Decor", "TurtleCorridor", "ShoreDetails", "DistantHotel" }) Static(_env.Find(n));
            var ls = _env.Find("LightString");
            if (ls != null)
                foreach (Transform c in ls)
                    if (c.name == "Lashing" || c.name == "PoleCap") Static(c, false);   // (QA: the posts themselves stay unbatched: they get the hook outline)
            foreach (var r in _env.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (n == "Shell" || n == "Pebble" || n == "Seaweed" || n.StartsWith("DuneGrass") || r.transform.parent != null && r.transform.parent.name.StartsWith("DuneGrass"))
                {
                    r.gameObject.layer = SmallDetailLayer;
                    small++;
                }
            }
            Debug.Log($"[SameShore] optimisation: {statics} static-batched objects, {small} small details on layer {SmallDetailLayer}");
        }

        // ================================================================== night depth
        static void BuildNightHorizon()
        {
            var root = Child(_env, "NightHorizon").transform;
            var mat = SaveMat("DistantLight", Shader.Find("SameShore/SkyBillboard"));
            mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/Textures/SoftDot.png"));
            mat.SetColor("_Color", new Color(1.6f, 1.25f, 0.85f, 1f));
            var green = SaveMat("DistantLightGreen", Shader.Find("SameShore/SkyBillboard"));
            green.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/Textures/SoftDot.png"));
            green.SetColor("_Color", new Color(0.5f, 1.4f, 0.7f, 1f));
            // fishing boats far out (two lights each: mast + cabin), and a lighthouse on a headland far along the coast
            (float x, float z, float s)[] boats = { (-140f, 420f, 3.2f), (75f, 610f, 4f), (230f, 360f, 2.8f) };
            foreach (var b in boats)
            {
                Vector3 p = new Vector3(cx + b.x, WaterLevel + 2.5f, zs + b.z);
                var q1 = Prim(PrimitiveType.Quad, "BoatLight", root, p, Vector3.one * b.s, mat, false, Quaternion.LookRotation(p - new Vector3(cx, 1.6f, zs)));
                var q2 = Prim(PrimitiveType.Quad, "BoatMast", root, p + Vector3.up * b.s * 2.2f + Vector3.right * b.s * 0.6f, Vector3.one * b.s * 0.7f, green, false, q1.transform.rotation);
                foreach (var q in new[] { q1, q2 }) { var r = q.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            }
            root.gameObject.AddComponent<NightOnly>();
        }
    }
}
