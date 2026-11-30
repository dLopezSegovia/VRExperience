using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SameShore.EditorTools
{
    /// <summary>
    /// QA diagnostics (batch): facts the fixes depend on, measured on the built scene instead of assumed.
    /// -executeMethod SameShore.EditorTools.QAProbe.Run  -> Logs/QAProbe.txt
    /// </summary>
    public static class QAProbe
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            EditorSceneManager.OpenScene("Assets/SameShore/Scenes/SameShore.unity");

            // 1) seagulls: where is the head relative to the flight frame (+Z = the direction it flies)?
            foreach (var g in Object.FindObjectsByType<Seagull>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var bones = g.GetComponentsInChildren<Transform>(true);
                var head = bones.FirstOrDefault(b => b.name.ToLower().Contains("head")) ?? bones.FirstOrDefault(b => b.name.ToLower().Contains("neck"));
                var tail = bones.FirstOrDefault(b => b.name.ToLower().Contains("tail"));
                sb.AppendLine($"GULL {g.name}: head '{(head ? head.name : "-")}' local {(head ? g.transform.InverseTransformPoint(head.position).ToString("F3") : "-")}, " +
                              $"tail '{(tail ? tail.name : "-")}' local {(tail ? g.transform.InverseTransformPoint(tail.position).ToString("F3") : "-")}");
                foreach (var b in bones) sb.AppendLine($"   {b.name} parent {(b.parent ? b.parent.name : "-")} local {g.transform.InverseTransformPoint(b.position).ToString("F3")}");
                var pts = g.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => { var m = new Mesh(); r.BakeMesh(m, true); return m.vertices.Select(v => g.transform.InverseTransformPoint(r.transform.TransformPoint(v))); }).ToList();
                if (pts.Count > 0) { float zmax = pts.Max(v => v.z), zmin = pts.Min(v => v.z); var front = pts.Where(v => v.z > zmax - 0.08f).ToList(); var back = pts.Where(v => v.z < zmin + 0.08f).ToList();
                    sb.AppendLine($"   mesh z [{zmin:F3},{zmax:F3}]  +Z end: {front.Count} verts, mean y {front.Average(v => v.y):F3}, x-spread {front.Max(v => v.x) - front.Min(v => v.x):F3}  |  -Z end: {back.Count} verts, mean y {back.Average(v => v.y):F3}, x-spread {back.Max(v => v.x) - back.Min(v => v.x):F3}"); }
                break;
            }

            // 2) TextMeshPro: world height of a line per fontSize unit
            var go = new GameObject("~tmp");
            var t = go.AddComponent<TextMeshPro>();
            t.fontSize = 1f;
            t.text = "Hg";
            t.ForceMeshUpdate();
            sb.AppendLine($"TMP fontSize 1: bounds height {t.textBounds.size.y:F4} m, preferred {t.preferredHeight:F4} m");
            Object.DestroyImmediate(go);

            // 3) human rig hierarchy (player body + giant)
            foreach (var f in Object.FindObjectsByType<SkinnedBodyFollow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                sb.AppendLine($"RIG {f.transform.parent.name}/{f.name}: hide {(f.hideBone ? f.hideBone.name : "-")}");
                foreach (var l in f.links)
                    if (l != null && l.bone != null)
                        sb.AppendLine($"   {l.bone.name} parent {(l.bone.parent ? l.bone.parent.name : "-")} pivot {(l.pivot ? l.pivot.name : "-")}");
            }

            // 4) cameras
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                sb.AppendLine($"CAMERA {c.name}: near {c.nearClipPlane} far {c.farClipPlane} stereo {c.stereoTargetEye}");

            // 5) grabbables and their recovery components
            foreach (var g in Object.FindObjectsByType<VRGrabbable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                sb.AppendLine($"GRAB {g.name} '{g.Label}' at {g.transform.position:F2} kinematic {g.GetComponent<Rigidbody>().isKinematic} respawn {g.GetComponent<RespawnIfOutOfBounds>() != null}");

            System.IO.Directory.CreateDirectory("Logs");
            System.IO.File.WriteAllText("Logs/QAProbe.txt", sb.ToString());
            Debug.Log("[QAProbe]\n" + sb);
        }
    }
}
