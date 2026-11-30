using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace SameShore
{
    /// <summary>
    /// QA, issue "the hatchling does not feel small". Investigation: the hatchling's perception is built by scaling the
    /// whole player rig to 1:20 (PlayerPhaseSwitcher), so the eyes sit 7.6 cm over the sand and head tracking stays
    /// 1:1 at that scale. That only reads as "the world is 20 times bigger" if the distance between the two eye
    /// cameras (the IPD) shrinks with the rig too: stereo disparity is the strongest absolute size cue at arm's length.
    /// If the runtime keeps the real IPD (~63 mm) while the eyes are 7.6 cm high, the brain sees a normal-sized beach
    /// from a person lying on the sand, which is exactly what the testers described (a normal-sized human).
    /// Whether URP + OpenXR apply the rig's scale to the eye offsets cannot be checked without the headset, so this
    /// guard measures it every frame from the actual per-eye view matrices URP is about to render with and, only if
    /// they are NOT scaled, moves both eyes towards their midpoint by the rig scale (through SRP Core's XR layout
    /// override hook). Head tracking, the centre eye, projection and culling are untouched; the human (scale 1) is
    /// never affected. The measurement is logged (Player.log) so the headset test can confirm which case applies.
    /// </summary>
    public static class StereoWorldScale
    {
        public static bool Enabled = true;
        /// <summary>Last measured distance between the eye cameras, world metres.</summary>
        public static float MeasuredIpd { get; private set; }
        /// <summary>Factor applied to the eye separation this frame (1 = nothing done).</summary>
        public static float AppliedFactor { get; private set; } = 1f;
        public static string Status { get; private set; } = "not active (no XR display)";
        public static bool Hooked { get; private set; }

        static FieldInfo _views, _vView, _vPrev, _vPrevValid, _vProj, _vViewport, _vOcc, _vVis, _vSlice;
        static MethodInfo _assign;
        static ConstructorInfo _ctor;
        static readonly object[] _assignArgs = new object[2];
        static readonly object[] _ctorArgs = new object[8];
        static float _lastLog = -99f;
        static int _case = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Hooked) return;
            try
            {
                const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                Type viewT = typeof(XRPass).Assembly.GetType("UnityEngine.Experimental.Rendering.XRView");
                _views = typeof(XRPass).GetField("m_Views", I);
                _assign = typeof(XRPass).GetMethod("AssignView", I);
                _vView = viewT.GetField("viewMatrix", I);
                _vPrev = viewT.GetField("prevViewMatrix", I);
                _vPrevValid = viewT.GetField("isPrevViewMatrixValid", I);
                _vProj = viewT.GetField("projMatrix", I);
                _vViewport = viewT.GetField("viewport", I);
                _vOcc = viewT.GetField("occlusionMesh", I);
                _vVis = viewT.GetField("visibleMesh", I);
                _vSlice = viewT.GetField("textureArraySlice", I);
                _ctor = viewT.GetConstructor(I, null, new[] { typeof(Matrix4x4), typeof(Matrix4x4), typeof(Matrix4x4), typeof(bool), typeof(Rect), typeof(Mesh), typeof(Mesh), typeof(int) }, null);
                var set = typeof(XRSystem).GetMethod("SetLayoutOverride", BindingFlags.Static | BindingFlags.NonPublic);
                if (_views == null || _assign == null || _vView == null || _ctor == null || set == null)
                {
                    Status = "SRP XR internals not found: guard disabled";
                    Debug.LogWarning("[SameShore] StereoWorldScale: " + Status);
                    return;
                }
                set.Invoke(null, new object[] { (Action<XRLayout, Camera>)Override });
                Hooked = true;
                Debug.Log("[SameShore] StereoWorldScale: XR layout guard installed");
            }
            catch (Exception e)
            {
                Status = "install failed: " + e.Message;
                Debug.LogWarning("[SameShore] StereoWorldScale: " + Status);
            }
        }

        static void Override(XRLayout layout, Camera camera)
        {
            AppliedFactor = 1f;
            if (layout == null) return;
            Transform head = PlayerRig.Head;
            float s = PlayerRig.Scale;
            try
            {
                foreach (var (cam, pass) in layout.GetActivePasses())
                {
                    if (pass == null || pass.viewCount < 2) continue;
                    if (head != null && cam != null && cam.transform != head) continue;
                    var list = (IList)_views.GetValue(pass);
                    object v0 = list[0], v1 = list[1];
                    Matrix4x4 m0 = (Matrix4x4)_vView.GetValue(v0), m1 = (Matrix4x4)_vView.GetValue(v1);
                    Vector3 p0 = m0.inverse.GetColumn(3), p1 = m1.inverse.GetColumn(3);
                    float ipd = (p0 - p1).magnitude;
                    MeasuredIpd = ipd;
                    // the rig is small but the eyes are as far apart as a person's: shrink the separation by the scale
                    bool unscaled = s < 0.5f && ipd > 0.02f;
                    int kase = s >= 0.5f ? 0 : unscaled ? 1 : 2;
                    if (kase != _case || Time.unscaledTime - _lastLog > 30f)
                    {
                        _case = kase;
                        Log(kase == 0 ? "human scale" : kase == 1 ? $"eye separation NOT scaled by the runtime ({ipd * 1000f:F1} mm at rig scale {s:F3}): corrected x{s:F3}"
                                                                  : $"eye separation already scaled by the runtime ({ipd * 1000f:F2} mm)");
                    }
                    if (!Enabled || !unscaled) return;
                    Vector3 c = (p0 + p1) * 0.5f;
                    for (int i = 0; i < 2; i++)
                    {
                        object v = list[i];
                        Matrix4x4 view = (Matrix4x4)_vView.GetValue(v);
                        Matrix4x4 prev = (Matrix4x4)_vPrev.GetValue(v);
                        _ctorArgs[0] = _vProj.GetValue(v);
                        _ctorArgs[1] = Shrink(view, c, s);
                        _ctorArgs[2] = Shrink(prev, c, s);
                        _ctorArgs[3] = _vPrevValid.GetValue(v);
                        _ctorArgs[4] = _vViewport.GetValue(v);
                        _ctorArgs[5] = _vOcc.GetValue(v);
                        _ctorArgs[6] = _vVis.GetValue(v);
                        _ctorArgs[7] = _vSlice.GetValue(v);
                        _assignArgs[0] = i;
                        _assignArgs[1] = _ctor.Invoke(_ctorArgs);
                        _assign.Invoke(pass, _assignArgs);
                    }
                    AppliedFactor = s;
                }
            }
            catch (Exception e)
            {
                Status = "error: " + e.Message;
                Enabled = false;
                Debug.LogWarning("[SameShore] StereoWorldScale disabled: " + e);
            }
        }

        /// <summary>The same eye orientation, its position pulled towards the centre between the eyes.</summary>
        static Matrix4x4 Shrink(Matrix4x4 view, Vector3 centre, float k)
        {
            Matrix4x4 camToWorld = view.inverse;
            Vector3 p = camToWorld.GetColumn(3);
            Vector3 np = centre + (p - centre) * k;
            camToWorld.SetColumn(3, new Vector4(np.x, np.y, np.z, 1f));
            return camToWorld.inverse;
        }

        static void Log(string status)
        {
            Status = status;
            _lastLog = Time.unscaledTime;
            Debug.Log("[SameShore] StereoWorldScale: " + status);
        }
    }
}
