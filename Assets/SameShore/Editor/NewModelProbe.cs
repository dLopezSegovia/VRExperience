using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SameShore.EditorTools
{
    /// <summary>Prints how the new models import (orientation, size, bones). Batch: -executeMethod SameShore.EditorTools.NewModelProbe.Run</summary>
    public static class NewModelProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/SameShore/Art/Models/New" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var go = (GameObject)Object.Instantiate(asset);
                var rs = go.GetComponentsInChildren<Renderer>();
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                Debug.Log($"[Probe] {path} root rot {go.transform.rotation.eulerAngles} scale {go.transform.localScale} bounds c{b.center:F3} s{b.size:F3} renderers {rs.Length} mats {string.Join(",", rs.SelectMany(r => r.sharedMaterials).Select(m => m ? m.name : "null"))}");
                // top 20 % centre (backrest of the chair / handle of the cooler)
                var verts = go.GetComponentsInChildren<MeshFilter>().SelectMany(mf => mf.sharedMesh.vertices.Select(v => mf.transform.TransformPoint(v))).ToList();
                if (verts.Count > 0)
                {
                    var top = verts.Where(v => v.y > b.max.y - b.size.y * 0.2f).ToList();
                    Vector3 tc = top.Aggregate(Vector3.zero, (a, v) => a + v) / top.Count;
                    Debug.Log($"[Probe]   top20 centre {tc:F3}");
                }
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                    Debug.Log($"[Probe]   skinned {smr.name} bones {smr.bones.Length} root {(smr.rootBone ? smr.rootBone.name : "-")} tris {smr.sharedMesh.triangles.Length / 3}");
                foreach (var t in go.GetComponentsInChildren<Transform>())
                    if (t.name.StartsWith("Head") || t.name.StartsWith("Foot") || t.name.StartsWith("Hips") || t.name.StartsWith("Bone_19") || t.name.StartsWith("Wing01") || t.name.StartsWith("Root_") || t.name.StartsWith("Tail"))
                        Debug.Log($"[Probe]   bone {t.name} pos {t.position:F3} rot {t.rotation.eulerAngles:F0}");
                Object.DestroyImmediate(go);
            }
        }
    }
}
