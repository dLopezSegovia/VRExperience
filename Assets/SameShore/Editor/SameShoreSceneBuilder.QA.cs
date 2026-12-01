using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static SameShore.EditorTools.BuilderUtil;

namespace SameShore.EditorTools
{
    /// <summary>
    /// QA (Quest 3 tests): level-design cues for the hatchling's way to the sea, so players understand where to go
    /// without arrows or messages and stop drifting sideways.
    ///  - Nest-mates' trails: three faint flipper trails left by the hatchlings that already made it, running from the
    ///    nest down the corridor and into the swash. Real hatchlings follow the slope and the light; players read
    ///    tracks instantly ("others went this way"). Ground-hugging ribbons (3 draw calls, static).
    ///  - Horizon glow: a wide, soft brightening of the sky just over the sea in front of the corridor (night only),
    ///    the natural light hatchlings use to find the water, now unmistakable from 8 cm over the sand.
    /// </summary>
    public static partial class SameShoreSceneBuilder
    {
        static void BuildHatchlingGuides()
        {
            var root = Child(_env, "HatchlingGuides").transform;
            var tex = SavePng("SiblingTrack", ProceduralArt.TurtleTrack(), true, true, TextureWrapMode.Repeat);
            var mat = MatCopy("SiblingTrack", M["GroundDecal"]);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", new Color(0.05f, 0.04f, 0.03f, 0.42f));
            mat.renderQueue = (int)RenderQueue.Transparent - 10;
            // lateral offset of each trail from the route (m), meander amplitude, phase
            var trails = new[] { new Vector3(-0.32f, 0.16f, 0.3f), new Vector3(0.18f, 0.12f, 2.1f), new Vector3(0.5f, 0.2f, 4.0f) };
            int n = 0;
            foreach (var tr in trails)
            {
                var pts = new List<Vector3>();
                for (int i = 0; i < RouteXY.Length - 1; i++)
                {
                    Vector2 a = RouteXY[i], b = RouteXY[i + 1];
                    float len = (b - a).magnitude;
                    int steps = Mathf.Max(2, Mathf.CeilToInt(len / 0.1f));
                    for (int k = 0; k < steps; k++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, k / (float)steps);
                        if (p.y > 16.6f) continue;   // starts just out of the nest
                        float meander = Mathf.Sin(p.y * 1.3f + tr.z) * tr.y + Mathf.Sin(p.y * 3.7f + tr.z * 2f) * 0.04f;
                        pts.Add(new Vector3(p.x + tr.x + meander, 0f, p.y));
                    }
                }
                // into the swash
                for (float d = 0.3f; d > -0.6f; d -= 0.1f) pts.Add(new Vector3(0.9f + tr.x + Mathf.Sin(d * 1.3f + tr.z) * tr.y, 0f, d));
                var mesh = TrailRibbon(pts, 0.095f, 0.13f);
                var go = new GameObject("NestMateTrail" + (n++));
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = SaveMesh("NestMateTrail" + n, mesh);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }

            // the horizon glow over the sea in front of the corridor (perceptual cue, night only)
            var glowTex = SavePng("HorizonGlow", HorizonGlowTexture(), true, true);
            var gm = SaveMat("HorizonGlow", Shader.Find("SameShore/SkyBillboard"));
            gm.SetTexture("_MainTex", glowTex);
            gm.SetColor("_Color", new Color(0.55f, 0.68f, 0.95f, 1f));
            // close enough not to vanish in the hatchling's night fog (density 0.03), wide enough to fill the horizon
            var glow = Prim(PrimitiveType.Quad, "HorizonGlow", root, new Vector3(cx + 1f, WaterLevel + 2.6f, zs + 34f), new Vector3(70f, 8f, 1f), gm, false);
            glow.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            glow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var night = Child(root, "HorizonGlowNight");
            glow.transform.SetParent(night.transform, true);
            night.AddComponent<NightOnly>();
            Debug.Log($"[SameShore] hatchling guides: {trails.Length} nest-mate trails, horizon glow");
        }

        /// <summary>Ribbon on the sand along layout points (dx, d): world positions from the sculpted terrain.</summary>
        static Mesh TrailRibbon(List<Vector3> layout, float width, float tile)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            float acc = 0f;
            Vector3 prevW = Vector3.zero;
            for (int i = 0; i < layout.Count; i++)
            {
                Vector2 w = WXZ(new Vector2(layout[i].x, layout[i].z));
                Vector3 p = new Vector3(w.x, 0f, w.y);
                Vector3 next = i < layout.Count - 1 ? (Vector3)new Vector3(WXZ(new Vector2(layout[i + 1].x, layout[i + 1].z)).x, 0, WXZ(new Vector2(layout[i + 1].x, layout[i + 1].z)).y) : p + (p - prevW);
                Vector3 dir = (next - (i > 0 ? prevW : p));
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * width * 0.5f;
                if (i > 0) acc += (p - prevW).magnitude;
                prevW = p;
                Vector3 a = p - side, b = p + side;
                a.y = Mathf.Max(Ground(a.x, a.z), WaterLevel - 0.02f) + 0.004f;
                b.y = Mathf.Max(Ground(b.x, b.z), WaterLevel - 0.02f) + 0.004f;
                v.Add(a); v.Add(b);
                uv.Add(new Vector2(0f, acc / tile)); uv.Add(new Vector2(1f, acc / tile));
                if (i > 0)
                {
                    int k = v.Count - 4;
                    tris.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                }
            }
            var m = new Mesh { name = "TrailRibbon" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Texture2D HorizonGlowTexture(int w = 256, int h = 64)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h;
                float horiz = Mathf.Exp(-u * u * 2.2f);
                float vert = Mathf.Exp(-v * 4.5f) * Mathf.SmoothStep(0f, 0.08f, v);   // brightest just above the water line
                float k = horiz * vert;
                t.SetPixel(x, y, new Color(k, k, k, k));
            }
            t.Apply();
            return t;
        }
    }
}
