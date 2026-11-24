using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SameShore
{
    /// <summary>
    /// Meta Quest 3 runtime settings, applied once at start on the headset (Android) and, where they make sense,
    /// over Quest Link:
    ///  - 90 Hz display when the runtime offers it (falls back to the default 72/80 Hz otherwise);
    ///  - fixed foveated rendering (high, dynamic) and sustained-high CPU/GPU levels;
    ///  - no bloom on the standalone headset (a costly multi-pass effect on mobile GPUs): the festoon keeps its glow
    ///    through the additive halos; the colour grading (hatchling vision) stays, it is part of the single uber pass.
    /// </summary>
    public class QuestPerformance : MonoBehaviour
    {
        [SerializeField] private float preferredRefreshRate = 90f;
        [SerializeField] private bool disableBloomOnDevice = true;

        public static float AppliedRefreshRate { get; private set; }

        [Tooltip("Cull distance (m) of the SmallDetail layer (shells, pebbles, seaweed, grass tufts).")]
        [SerializeField] private float smallDetailCullDistance = 35f;
        const int SmallDetailLayer = 20;

        void Start()
        {
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var d = new float[32];
                d[SmallDetailLayer] = smallDetailCullDistance;
                cam.layerCullDistances = d;
                cam.layerCullSpherical = true;
            }
            if (DesktopTestingMode.Active) return;
            try
            {
                var rates = OVRPlugin.systemDisplayFrequenciesAvailable;
                if (rates != null)
                {
                    float best = 0f;
                    foreach (float r in rates) if (r <= preferredRefreshRate + 0.5f && r > best) best = r;
                    if (best > 0f) OVRPlugin.systemDisplayFrequency = best;
                    AppliedRefreshRate = best;
                    Debug.Log($"[SameShore] display refresh: {best} Hz (available: {string.Join(", ", rates)})");
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[SameShore] refresh rate not set: " + e.Message); }

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                OVRManager.foveatedRenderingLevel = OVRManager.FoveatedRenderingLevel.High;
                OVRManager.useDynamicFoveatedRendering = true;
                OVRManager.suggestedCpuPerfLevel = OVRManager.ProcessorPerformanceLevel.SustainedHigh;
                OVRManager.suggestedGpuPerfLevel = OVRManager.ProcessorPerformanceLevel.SustainedHigh;
            }
            catch (System.Exception e) { Debug.LogWarning("[SameShore] OVR performance settings: " + e.Message); }
            if (disableBloomOnDevice) DisableBloom();
#endif
        }

        static void DisableBloom()
        {
            foreach (var v in FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var p = v.sharedProfile;
                if (p != null && p.TryGet(out Bloom bloom)) bloom.active = false;
            }
        }
    }
}
