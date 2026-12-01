using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace SameShore.EditorTools
{
    /// <summary>
    /// QA builds for the next Quest 3 test session (new folders: the previous builds are never overwritten).
    ///  Same Shore / QA / Configure PCVR           -> Windows: Direct3D 11 only, OpenXR without the XR Simulation loader and
    ///                                                without the Meta "operator" API layer DLL, single pass instanced,
    ///                                                Touch Plus + Touch profiles, a stereo-friendly PC URP asset
    ///  Same Shore / QA / Build PCVR               -> Builds/PCVR_Skip/SameShore.exe (Meta Horizon Link / Air Link, OpenXR)
    ///  Same Shore / QA / Build Quest 3 APK        -> Builds/Quest3_Skip/SameShore.apk
    /// Batch: -executeMethod SameShore.EditorTools.QABuild.BuildPcvrBatch | BuildApkBatch | ConfigurePcvrBatch
    ///
    /// Why (earlier crashes when starting executables): the Windows build had no explicit graphics API (Unity 6 may pick
    /// D3D12, with less mature OpenXR/Link support than D3D11), the XR Simulation (AR Foundation) loader listed after
    /// OpenXR for Standalone (if OpenXR fails to start it would try to boot a simulated AR environment) and an OpenXR
    /// API-layer DLL from the Meta XR Simulator injected into the runtime. All three are removed for Windows.
    /// </summary>
    public static class QABuild
    {
        const string Scene = "Assets/SameShore/Scenes/SameShore.unity";
        public const string PcvrDir = "Builds/PCVR_Skip";      // previous: Builds/PCVR_QA_Final (kept)
        public const string ApkDir = "Builds/Quest3_Skip";     // previous: Builds/Quest3_QA_Final (kept)

        [MenuItem("Same Shore/QA/Configure PCVR (Windows, D3D11, OpenXR)")]
        public static void ConfigurePcvr()
        {
            var log = new StringBuilder("[SameShore] PCVR configuration\n");
            // ---------------------------------------------------------------- player
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.runInBackground = true;          // Link: the window loses focus to the Oculus app
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            log.AppendLine("  Player: Direct3D 11 only, Mono, linear, run/visible in background, 1280x720 window (mirror)");

            // ---------------------------------------------------------------- XR loaders (Standalone)
            var perTarget = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (perTarget != null && perTarget.Manager != null)
            {
                perTarget.InitManagerOnStart = true;
                var mgr = perTarget.Manager;
                foreach (var l in mgr.activeLoaders.ToArray())
                {
                    if (l == null) continue;
                    string n = l.GetType().FullName;
                    if (n.Contains("Simulation"))
                    {
                        bool ok = mgr.TryRemoveLoader(l);
                        log.AppendLine($"  Standalone loaders: removed {n} ({(ok ? "ok" : "failed")})");
                    }
                }
                EditorUtility.SetDirty(mgr);
                EditorUtility.SetDirty(perTarget);
                log.AppendLine("  Standalone loaders now: " + string.Join(", ", mgr.activeLoaders.Where(l => l != null).Select(l => l.GetType().Name)));
            }
            else log.AppendLine("  WARNING: no XR settings for Standalone");

            // ---------------------------------------------------------------- OpenXR features (Standalone)
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            if (settings != null)
            {
                settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                foreach (var f in settings.GetFeatures<OpenXRFeature>())
                {
                    string t = f.GetType().Name;
                    bool controllers = t == "MetaQuestTouchPlusControllerProfile" || t == "OculusTouchControllerProfile";
                    if (t == "ApiLayersFeature" && f.enabled) { f.enabled = false; log.AppendLine("  Standalone: disabled ApiLayersFeature (Meta XR Simulator operator layer DLL)"); }
                    if (controllers && !f.enabled) { f.enabled = true; log.AppendLine($"  Standalone: enabled {t}"); }
                }
                EditorUtility.SetDirty(settings);
                log.AppendLine("  Standalone OpenXR: " + string.Join(", ", settings.GetFeatures<OpenXRFeature>().Where(f => f.enabled).Select(f => f.GetType().Name)));
            }

            // ---------------------------------------------------------------- PC URP asset (stereo cost)
            var pc = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (pc != null)
            {
                var rso = new SerializedObject(pc);
                void SetI(string n, int v) { var p = rso.FindProperty(n); if (p != null) p.intValue = v; }
                void SetF(string n, float v) { var p = rso.FindProperty(n); if (p != null) p.floatValue = v; }
                void SetB(string n, bool v) { var p = rso.FindProperty(n); if (p != null) p.boolValue = v; }
                // no shader samples the depth / opaque textures: copying them twice per frame (stereo) was pure cost
                SetB("m_RequireDepthTexture", false); SetB("m_RequireOpaqueTexture", false);
                SetB("m_SupportsHDR", false);           // HDR targets double the bandwidth at Quest 3 resolution
                SetI("m_MSAA", 4);                      // VR needs AA: 4x MSAA instead of none
                SetF("m_RenderScale", 1f);
                SetI("m_MainLightShadowmapResolution", 2048); SetF("m_ShadowDistance", 35f); SetI("m_ShadowCascadeCount", 2);
                SetB("m_AdditionalLightShadowsSupported", false);   // the string lights / torch do not need shadows
                SetI("m_AdditionalLightsPerObjectLimit", 4);
                SetB("m_UseSRPBatcher", true); SetB("m_SupportsDynamicBatching", false);
                rso.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine("  PC_RPAsset: no depth/opaque copies, no HDR, MSAA 4x, 2 cascades 35 m, no additional light shadows, SRP batcher");
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        public static void ConfigurePcvrBatch() => ConfigurePcvr();

        [MenuItem("Same Shore/QA/Build PCVR (Quest Link, new folder)")]
        public static void BuildPcvr()
        {
            ConfigurePcvr();
            Directory.CreateDirectory(PcvrDir);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene }, locationPathName = PcvrDir + "/SameShore.exe",
                target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None
            });
            string msg = $"[SameShore] QA PCVR build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalErrors} errors, {r.summary.totalWarnings} warnings, {r.summary.totalTime.TotalMinutes:F1} min -> {PcvrDir}/SameShore.exe";
            Debug.Log(msg);
            File.WriteAllText("Logs/QA_BuildPCVR.txt", msg);
        }

        [MenuItem("Same Shore/QA/Build Quest 3 APK (new folder)")]
        public static void BuildApk()
        {
            string dir = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer");
            if (!Directory.Exists(dir)) { Debug.LogError("[SameShore] Android Build Support missing"); File.WriteAllText("Logs/QA_BuildAPK.txt", "Android module missing"); return; }
            QuestSetup.Configure();
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Directory.CreateDirectory(ApkDir);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene }, locationPathName = ApkDir + "/SameShore.apk",
                target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None
            });
            string msg = $"[SameShore] QA APK build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalErrors} errors, {r.summary.totalTime.TotalMinutes:F1} min -> {ApkDir}/SameShore.apk";
            foreach (var step in r.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception) msg += "\n  " + m.content;
            Debug.Log(msg);
            File.WriteAllText("Logs/QA_BuildAPK.txt", msg);
        }

        public static void BuildPcvrBatch() => BuildPcvr();
        public static void BuildApkBatch() => BuildApk();
    }
}
