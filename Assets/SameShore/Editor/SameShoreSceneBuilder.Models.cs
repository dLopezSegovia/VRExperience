using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static SameShore.EditorTools.BuilderUtil;

namespace SameShore.EditorTools
{
    /// <summary>
    /// Visual overhaul: the new models (Tools/Blender/process_new_models.py prepares them in Art/Models/New).
    ///  - rigged human (player body + the giant) driven by the existing procedural pivots (SkinnedBodyFollow);
    ///  - hawksbill hatchling (skinned, crawl rest pose) for the player, the nest mates and the photo turtle;
    ///  - rigged seagull; beach kit (chair, umbrella, cooler, boombox, ball).
    /// </summary>
    public static partial class SameShoreSceneBuilder
    {
        const string NewArt = Art + "/Models/New";
        /// <summary>Eye height of the hatchling over the sand (PDF: ~8 cm at the 1:20 perception).</summary>
        const float HatchlingEyeHeight = 0.076f;

        static void ConfigureNewImporters()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { NewArt }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                bool normal = p.Contains("_normal");
                bool data = p.Contains("_metallic") || p.Contains("_roughness") || p.Contains("_tex");
                int max = p.Contains("Human_albedo") ? 2048 : 1024;
                ConfigureTexture(p, normal, !data, max);
                var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                var android = imp.GetPlatformTextureSettings("Android");
                if (!android.overridden || android.format != TextureImporterFormat.ASTC_6x6)
                {
                    android.overridden = true;
                    android.maxTextureSize = max;
                    android.format = TextureImporterFormat.ASTC_6x6;
                    imp.SetPlatformTextureSettings(android);
                    imp.SaveAndReimport();
                }
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { NewArt }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (ModelImporter)AssetImporter.GetAtPath(p);
                bool changed = false;
                if (imp.importAnimation) { imp.importAnimation = false; changed = true; }
                if (imp.importBlendShapes) { imp.importBlendShapes = false; changed = true; }
                if (imp.importCameras || imp.importLights) { imp.importCameras = false; imp.importLights = false; changed = true; }
                if (imp.meshCompression != ModelImporterMeshCompression.Medium) { imp.meshCompression = ModelImporterMeshCompression.Medium; changed = true; }
                if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription) { imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; changed = true; }
                if (changed) imp.SaveAndReimport();
            }
        }

        static void CreateNewModelMaterials(System.Func<string, Color[], int, int, bool, Texture2D> stripes)
        {
            Texture2D T(string n) => Tex($"{NewArt}/{n}");
            M["NewHuman"] = LitMat("Human_Skin", Color.white, 0.32f, T("Human_albedo.jpg"), T("Human_normal.jpg"));
            M["Hawksbill"] = LitMat("Hawksbill", new Color(0.95f, 0.95f, 0.92f), 0.62f, T("Hawksbill_hawksbill_body_albedo.png"), T("Hawksbill_hawksbill_body_normal.png"));
            M["HawksbillEye"] = LitMat("HawksbillEye", new Color(0.05f, 0.04f, 0.035f), 0.92f);
            M["GullNew"] = LitMat("Seagull", Color.white, 0.18f, T("Seagull_Material_001_albedo.png"));
            M["Boombox"] = LitMat("Boombox", Color.white, 0.45f, T("Boombox_diffuse.png"), T("Boombox_normal.png"));
            Color cream = new Color(0.96f, 0.93f, 0.85f), coral = new Color(0.86f, 0.33f, 0.27f), navy = new Color(0.13f, 0.22f, 0.42f);
            var canopy = LitMat("KitUmbrellaCanopy", Color.white, 0.18f, stripes("KitCanopyStripes", new[] { coral, cream }, 64, 8, true));
            canopy.SetTextureScale("_BaseMap", new Vector2(0.5f, 1f));   // 8 alternating panels around the pole
            canopy.SetFloat("_Cull", 0);
            M["KitCanopy"] = canopy;
            var fabric = LitMat("KitChairFabric", Color.white, 0.12f, stripes("KitChairStripes", new[] { navy, cream, navy, cream, new Color(0.15f, 0.5f, 0.55f), cream }, 96, 8, true));
            fabric.SetFloat("_Cull", 0);
            M["KitChairFabric"] = fabric;
            M["KitCoolerBody"] = LitMat("KitCoolerBody", new Color(0.12f, 0.33f, 0.62f), 0.55f);
            M["KitCoolerLid"] = LitMat("KitCoolerLid", new Color(0.93f, 0.93f, 0.9f), 0.5f);
            M["KitCoolerHandle"] = LitMat("KitCoolerHandle", new Color(0.22f, 0.23f, 0.25f), 0.4f);
            M["BeachBall"] = LitMat("BeachBall", Color.white, 0.78f, stripes("BeachBallPanels", new[]
            {
                new Color(0.9f, 0.15f, 0.12f), new Color(0.97f, 0.97f, 0.95f), new Color(0.12f, 0.35f, 0.85f),
                new Color(0.97f, 0.97f, 0.95f), new Color(0.98f, 0.8f, 0.12f), new Color(0.97f, 0.97f, 0.95f)
            }, 96, 8, true));
            foreach (var k in new[] { "NewHuman", "Hawksbill", "GullNew", "Boombox", "KitCanopy", "KitChairFabric", "KitCoolerBody", "KitCoolerLid", "KitCoolerHandle", "BeachBall" })
                M[k].enableInstancing = true;
        }

        static Transform FindPrefix(Transform t, string prefix)
        {
            if (t.name.StartsWith(prefix)) return t;
            foreach (Transform c in t)
            {
                var r = FindPrefix(c, prefix);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>World-space vertices of a model as it is posed now (skinned meshes are baked).</summary>
        static List<Vector3> PosedVertices(GameObject go, System.Func<Renderer, bool> filter = null)
        {
            var list = new List<Vector3>();
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (filter != null && !filter(r)) continue;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    // manual linear-blend skinning (exact world positions whatever the scales in the hierarchy)
                    var mesh = smr.sharedMesh;
                    var bones = smr.bones;
                    var bind = mesh.bindposes;
                    var skin = new Matrix4x4[bones.Length];
                    for (int i = 0; i < bones.Length; i++) skin[i] = bones[i] != null ? bones[i].localToWorldMatrix * bind[i] : smr.transform.localToWorldMatrix;
                    var verts = mesh.vertices;
                    var bw = mesh.boneWeights;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        if (bw.Length != verts.Length) { list.Add(smr.transform.TransformPoint(verts[i])); continue; }
                        var w = bw[i];
                        Vector3 v = verts[i];
                        Vector3 p = skin[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 + skin[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1 +
                                    skin[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 + skin[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                        float sum = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                        list.Add(sum > 1e-5f ? p / sum : smr.transform.TransformPoint(v));
                    }
                }
                else if (r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                    list.AddRange(mf.sharedMesh.vertices.Select(v => mf.transform.TransformPoint(v)));
            }
            return list;
        }

        static Bounds PointBounds(List<Vector3> pts)
        {
            var b = new Bounds(pts[0], Vector3.zero);
            foreach (var p in pts) b.Encapsulate(p);
            return b;
        }

        // ================================================================== hatchling
        /// <summary>
        /// Hawksbill hatchling under 'root' (which sits on the sand and faces +Z): faces forward, neck and head raised to
        /// look at the horizon, scaled so its eyes are HatchlingEyeHeight over the sand. Returns the eye point.
        /// </summary>
        static GameObject HatchlingModel(Transform root, string name, bool hideHead, out Vector3 eyes)
        {
            var model = Model(NewArt + "/Hawksbill_Crawl.fbx", root, name);
            Remap(model, new Dictionary<string, Material> { { "hawksbill.body", M["Hawksbill"] }, { "hawksbill.eyes", M["HawksbillEye"] } }, M["Hawksbill"]);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0, 180, 0);   // imported facing -Z
            model.transform.localScale = Vector3.one;
            Vector3 right = root.right;
            // crawling posture: neck up, head up a little more (looks at the horizon from the sand)
            Transform neck = FindPrefix(model.transform, "Head.003"), mid = FindPrefix(model.transform, "Head.002"), head = FindPrefix(model.transform, "Head.001");
            if (neck != null) neck.RotateAround(neck.position, right, -28f);
            if (mid != null) mid.RotateAround(mid.position, right, -12f);
            if (head != null) head.RotateAround(head.position, right, -6f);
            System.Func<Renderer, bool> isEye = r => r.sharedMaterial == M["HawksbillEye"];
            for (int pass = 0; pass < 4; pass++)
            {
                var body = PosedVertices(model, r => !isEye(r));
                var eye = PosedVertices(model, isEye);
                float ground = body.Min(v => v.y);
                Vector3 e = eye.Count > 0 ? PointBounds(eye).center : PointBounds(body).max;
                float k = HatchlingEyeHeight / Mathf.Max(0.001f, e.y - ground);
                // (baked skinned vertices do not scale linearly with the root in every case: iterate to converge)
                model.transform.localScale *= Mathf.Clamp(k, 0.5f, 2f);
                // plastron on the sand
                body = PosedVertices(model, r => !isEye(r));
                model.transform.position += Vector3.up * (root.position.y - body.Min(v => v.y) - 0.002f);
            }
            var eyePts = PosedVertices(model, isEye);
            eyes = eyePts.Count > 0 ? PointBounds(eyePts).center : root.TransformPoint(0, HatchlingEyeHeight, 0.08f);
            var all = PointBounds(PosedVertices(model));
            Debug.Log($"[SameShore] hatchling '{name}': eyes {eyes.y - root.position.y:F3} m over the sand, length {all.size.z:F3} m, width {all.size.x:F3} m");
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) { smr.updateWhenOffscreen = false; smr.quality = SkinQuality.Bone2; }
            }
            if (hideHead && head != null) head.localScale = Vector3.one * 0.001f;   // the player's own head (the camera is its eyes)
            return model;
        }

        static void WireHawksbill(HatchlingAvatar av, GameObject model)
        {
            av.flipperFL = FindPrefix(model.transform, "Flipper_L.001");
            av.flipperFR = FindPrefix(model.transform, "Flipper_R.001");
            av.flipperBL = FindPrefix(model.transform, "Hind_L.001");
            av.flipperBR = FindPrefix(model.transform, "Hind_R.001");
            av.head = FindPrefix(model.transform, "Head.002");
            av.neck = FindPrefix(model.transform, "Head.003");
            if (av.flipperFL != null && av.flipperFR != null &&
                av.transform.InverseTransformPoint(av.flipperFL.position).x > av.transform.InverseTransformPoint(av.flipperFR.position).x)
            {
                (av.flipperFL, av.flipperFR) = (av.flipperFR, av.flipperFL);
                (av.flipperBL, av.flipperBR) = (av.flipperBR, av.flipperBL);
            }
            EditorUtility.SetDirty(av);
        }

        // ================================================================== seagull
        static GameObject GullModel(Transform bodyPivot)
        {
            var model = Model(NewArt + "/Seagull_Rigged.fbx", bodyPivot, "Model");
            Remap(model, new Dictionary<string, Material>(), M["GullNew"]);
            model.transform.localPosition = Vector3.zero;
            // QA fix (the gull flew backwards): measured on the rig (QAProbe), the head/neck bone chain points to the
            // model's -Z and the tail and trailing feet to +Z, i.e. the FBX already faces +Z after import. The old
            // 180 deg turn put the tail first. Seagull steers its transform's +Z along the velocity.
            model.transform.localRotation = Quaternion.identity;
            var b = PointBounds(PosedVertices(model));
            model.transform.localScale *= 1.3f / Mathf.Max(0.01f, b.size.x);   // herring gull: ~1.3 m wingspan
            b = PointBounds(PosedVertices(model));
            model.transform.position += new Vector3(bodyPivot.position.x - b.center.x, bodyPivot.position.y - b.min.y, bodyPivot.position.z - b.center.z);
            foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>()) { r.quality = SkinQuality.Bone2; r.shadowCastingMode = ShadowCastingMode.On; }
            return model;
        }

        // ================================================================== human
        /// <summary>
        /// The rigged human under 'root' with one empty pivot per segment (the names HumanAvatar / HumanPuppet use).
        /// Returns the pivots; lengths are measured from the rig so the solvers bend the mesh at its joints.
        /// </summary>
        static Dictionary<string, Transform> SkinnedHuman(Transform root, bool firstPerson, out SkinnedBodyFollow follow, out Dictionary<string, float> lengths)
        {
            var model = Model(NewArt + "/Human_Rigged.fbx", root, "HumanSkin");
            Remap(model, new Dictionary<string, Material>(), M["NewHuman"]);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            Transform B(string n) => FindDeep(model.transform, n);
            var pivots = new Dictionary<string, Transform>();
            foreach (var n in new[] { "Torso", "Head", "UpperArmL", "ForearmL", "HandL", "UpperArmR", "ForearmR", "HandR", "ThighL", "ShinL", "FootL", "ThighR", "ShinR", "FootR" })
                pivots[n] = Child(root, n).transform;
            Vector3 D(string a, string b) => model.transform.InverseTransformDirection(B(b).position - B(a).position);
            var links = new List<SkinnedBodyFollow.Link>
            {
                new SkinnedBodyFollow.Link { pivot = pivots["Torso"], bone = B("Hips"), restDir = D("Hips", "Head") },
            };
            if (!firstPerson) links.Add(new SkinnedBodyFollow.Link { pivot = pivots["Head"], bone = B("Head"), restDir = Vector3.up });
            foreach (var s in new[] { "L", "R" })
            {
                links.Add(new SkinnedBodyFollow.Link { pivot = pivots["UpperArm" + s], bone = B("UpperArm." + s), restDir = D("UpperArm." + s, "Forearm." + s) });
                links.Add(new SkinnedBodyFollow.Link { pivot = pivots["Forearm" + s], bone = B("Forearm." + s), restDir = D("Forearm." + s, "Hand." + s) });
                links.Add(new SkinnedBodyFollow.Link { pivot = pivots["Hand" + s], bone = B("Hand." + s), restDir = D("Forearm." + s, "Hand." + s), copyScale = true });
                links.Add(new SkinnedBodyFollow.Link { pivot = pivots["Thigh" + s], bone = B("Thigh." + s), restDir = D("Thigh." + s, "Shin." + s) });
                links.Add(new SkinnedBodyFollow.Link { pivot = pivots["Shin" + s], bone = B("Shin." + s), restDir = D("Shin." + s, "Foot." + s) });
                links.Add(new SkinnedBodyFollow.Link { pivot = pivots["Foot" + s], bone = B("Foot." + s), upright = true });
            }
            follow = model.AddComponent<SkinnedBodyFollow>();
            follow.links = links.ToArray();
            follow.restForward = Vector3.forward;
            // root bone at its pivot, the rest attached to their parents + IK chains on the rig's own lengths (no neck gap)
            follow.followPositions = false;
            if (firstPerson) { follow.hideBone = B("Head"); follow.hideArmNearCamera = 0.2f; SlimFirstPersonTorso(model, B("Hips"), B("Head")); }
            float Len(string a, string b) => (B(b).position - B(a).position).magnitude;
            lengths = new Dictionary<string, float>
            {
                ["torso"] = Len("Hips", "Head"), ["upperArm"] = Len("UpperArm.L", "Forearm.L"), ["forearm"] = Len("Forearm.L", "Hand.L"),
                ["thigh"] = Len("Thigh.L", "Shin.L"), ["shin"] = Len("Shin.L", "Foot.L"),
                ["shoulder"] = Mathf.Abs(model.transform.InverseTransformPoint(B("UpperArm.L").position).x - model.transform.InverseTransformPoint(B("UpperArm.R").position).x) * 0.5f,
                ["hip"] = Mathf.Abs(model.transform.InverseTransformPoint(B("Thigh.L").position).x - model.transform.InverseTransformPoint(B("Thigh.R").position).x) * 0.5f,
                ["hipHeight"] = model.transform.InverseTransformPoint(B("Hips").position).y,
            };
            Debug.Log("[SameShore] human rig lengths: " + string.Join(", ", lengths.Select(kv => $"{kv.Key} {kv.Value:F3}")));
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                smr.quality = SkinQuality.Bone2;
                smr.updateWhenOffscreen = false;
                smr.rootBone = B("Hips");
                smr.shadowCastingMode = ShadowCastingMode.On;
                // the bones move far from the bind pose (the giant walks around): generous local bounds
                smr.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.4f);
            }
            EditorUtility.SetDirty(follow);
            return pivots;
        }

        /// <summary>
        /// QA (the chest/belly filled the view when looking down): the PLAYER's own body gets a slimmer torso (a copy
        /// of the mesh: the giant seen by the hatchling keeps the full model). Vertices skinned mostly to the torso
        /// bone, between the waist and the shoulders, are pulled towards the spine line: depth x0.5, width x0.8,
        /// blended in above the waist and out at the neck, so there are no seams; arms, legs and pelvis are untouched.
        /// </summary>
        static void SlimFirstPersonTorso(GameObject model, Transform hips, Transform head)
        {
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var src = smr.sharedMesh;
                if (src == null) continue;
                var bones = smr.bones;
                int hi = System.Array.IndexOf(bones, hips);
                if (hi < 0) continue;
                var m = Object.Instantiate(src);
                m.name = src.name + "_FirstPerson";
                var v = m.vertices;
                var bw = m.boneWeights;
                // bind space of the mesh = the renderer's space at rest
                Vector3 hipL = smr.transform.InverseTransformPoint(hips.position), neckL = smr.transform.InverseTransformPoint(head.position);
                Vector3 fwdL = smr.transform.InverseTransformDirection(model.transform.forward).normalized;
                Vector3 upL = (neckL - hipL).normalized;
                Vector3 sideL = Vector3.Cross(upL, fwdL).normalized;
                float len = (neckL - hipL).magnitude;
                int moved = 0;
                for (int i = 0; i < v.Length; i++)
                {
                    float w = 0f;
                    var b = bw[i];
                    if (b.boneIndex0 == hi) w += b.weight0; if (b.boneIndex1 == hi) w += b.weight1;
                    if (b.boneIndex2 == hi) w += b.weight2; if (b.boneIndex3 == hi) w += b.weight3;
                    if (w < 0.5f) continue;
                    Vector3 rel = v[i] - hipL;
                    float h = Vector3.Dot(rel, upL) / len;                    // 0 hips .. 1 neck
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.22f, 0.4f, h)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.88f, 1f, h)));
                    k *= Mathf.InverseLerp(0.5f, 0.85f, w);
                    if (k <= 0f) continue;
                    float f = Vector3.Dot(rel, fwdL), sd = Vector3.Dot(rel, sideL);
                    float nf = f * Mathf.Lerp(1f, f > 0f ? 0.5f : 0.8f, k);    // the belly/chest more than the back
                    float ns = sd * Mathf.Lerp(1f, 0.8f, k);
                    v[i] += fwdL * (nf - f) + sideL * (ns - sd);
                    moved++;
                }
                m.vertices = v;
                m.RecalculateBounds();
                // a fresh, uncompressed asset every build (overwriting a compressed skinned mesh in place lost its data)
                MeshUtility.SetMeshCompression(m, ModelImporterMeshCompression.Off);
                string path = $"{Gen}/Meshes/HumanFirstPerson_{src.name}.asset";
                AssetDatabase.DeleteAsset(path);
                EnsureFolder(Gen + "/Meshes");
                AssetDatabase.CreateAsset(m, path);
                smr.sharedMesh = m;
                Debug.Log($"[SameShore] first-person torso slimmed: {moved} vertices on {src.name}");
            }
        }

        // ================================================================== beach kit
        /// <summary>A beach-kit model scaled by 'scale', bottom centre at 'pos' (sunk by 'sink'), facing rot * +Z.</summary>
        static GameObject KitModel(string file, Transform parent, string name, Vector3 pos, Quaternion rot, float scale, float sink, Dictionary<string, Material> mats)
        {
            var go = Model($"{NewArt}/{file}.fbx", parent, name);
            Remap(go, mats);
            go.transform.SetPositionAndRotation(pos - Vector3.up * sink, rot * go.transform.localRotation);
            go.transform.localScale = go.transform.localScale * scale;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true; }
            return go;
        }

        /// <summary>Local-space (relative to 'frame') vertices of a kit model.</summary>
        static List<Vector3> LocalVerts(GameObject go, Transform frame) =>
            PosedVertices(go).Select(v => frame.InverseTransformPoint(v)).ToList();
    }
}
