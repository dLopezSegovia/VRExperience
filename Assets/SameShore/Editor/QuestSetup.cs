using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace SameShore.EditorTools
{
    /// <summary>
    /// Meta Quest 3 setup and builds.
    ///  Same Shore / Quest 3 / Configure Project   -> Player (Android), OpenXR features, quality + URP for the headset
    ///  Same Shore / Quest 3 / Build APK            -> Builds/Quest/SameShore.apk (needs the Android Build Support module)
    ///  Same Shore / Quest 3 / Build Windows PCVR   -> Builds/PCVR/SameShore.exe (Quest Link / Air Link)
    /// Batch: -executeMethod SameShore.EditorTools.QuestSetup.ConfigureBatch | BuildApkBatch | BuildPcvrBatch
    /// </summary>
    public static class QuestSetup
    {
        const string Scene = "Assets/SameShore/Scenes/SameShore.unity";
        const string QuestQuality = "Meta Quest (Build Profile)";

        [MenuItem("Same Shore/Quest 3/Configure Project")]
        public static void Configure()
        {
            var log = new StringBuilder("[SameShore] Quest 3 configuration\n");
            // ---------------------------------------------------------------- player
            PlayerSettings.productName = "Same Shore";
            PlayerSettings.companyName = "CSIM UPF";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.csimupf.sameshore");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android, true);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            log.AppendLine("  Player: IL2CPP ARM64, API 32+, Vulkan, linear, multithreaded rendering, ASTC, id com.csimupf.sameshore");

            // ---------------------------------------------------------------- OpenXR
            foreach (var group in new[] { BuildTargetGroup.Android, BuildTargetGroup.Standalone })
            {
                var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if (settings == null) { log.AppendLine($"  OpenXR settings missing for {group}"); continue; }
                if (group == BuildTargetGroup.Android) settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                foreach (var f in settings.GetFeatures<OpenXRFeature>())
                {
                    string t = f.GetType().Name;
                    // VR, not mixed reality: no AR Foundation camera/planes/mesh/occlusion (and their permissions)
                    bool mr = t.StartsWith("AR") || t.Contains("Colocation") || t.Contains("BoundaryVisibility");
                    bool controllers = t == "MetaQuestTouchPlusControllerProfile" || t == "OculusTouchControllerProfile";
                    if (t.StartsWith("Detached") && f.enabled && t.Contains("TouchPlus")) { f.enabled = false; log.AppendLine($"  {group}: disabled {t} (detached-controller profile, not used)"); }
                    if (group == BuildTargetGroup.Android && mr && f.enabled) { f.enabled = false; log.AppendLine($"  {group}: disabled {t}"); }
                    if (controllers && !f.enabled) { f.enabled = true; log.AppendLine($"  {group}: enabled {t}"); }
                }
                EditorUtility.SetDirty(settings);
                log.AppendLine($"  {group} OpenXR enabled: " + string.Join(", ", settings.GetFeatures<OpenXRFeature>().Where(f => f.enabled).Select(f => f.GetType().Name)));
            }

            // ---------------------------------------------------------------- quality + URP for the headset
            string[] names = QualitySettings.names;
            int q = System.Array.IndexOf(names, QuestQuality);
            if (q < 0) q = System.Array.IndexOf(names, "Mobile");
            if (q >= 0)
            {
                var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
                var perPlatform = so.FindProperty("m_PerPlatformDefaultQuality");
                for (int i = 0; i < perPlatform.arraySize; i++)
                {
                    var e = perPlatform.GetArrayElementAtIndex(i);
                    string key = e.FindPropertyRelative("first").stringValue;
                    if (key == "Android" || key == "AndroidXR") e.FindPropertyRelative("second").intValue = q;
                }
                // the headset level must use a PROJECT pipeline asset (it pointed at the URP package default, read-only)
                var mobileRp = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
                var levels = so.FindProperty("m_QualitySettings");
                if (mobileRp != null && levels != null && q < levels.arraySize)
                {
                    var rpProp = levels.GetArrayElementAtIndex(q).FindPropertyRelative("customRenderPipeline");
                    if (rpProp != null) rpProp.objectReferenceValue = mobileRp;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                var rp = QualitySettings.GetRenderPipelineAssetAt(q);
                if (rp != null && !AssetDatabase.GetAssetPath(rp).StartsWith("Assets/")) rp = mobileRp;
                if (rp != null)
                {
                    var rso = new SerializedObject(rp);
                    void SetI(string n, int v) { var p = rso.FindProperty(n); if (p != null) p.intValue = v; }
                    void SetF(string n, float v) { var p = rso.FindProperty(n); if (p != null) p.floatValue = v; }
                    void SetB(string n, bool v) { var p = rso.FindProperty(n); if (p != null) p.boolValue = v; }
                    SetI("m_MSAA", 4); SetB("m_SupportsHDR", false); SetF("m_RenderScale", 1f);
                    SetB("m_RequireDepthTexture", false); SetB("m_RequireOpaqueTexture", false);
                    SetB("m_MainLightShadowsSupported", true); SetI("m_MainLightShadowmapResolution", 1024);
                    SetF("m_ShadowDistance", 22f); SetI("m_ShadowCascadeCount", 1); SetB("m_SoftShadowsSupported", false);
                    SetI("m_AdditionalLightsRenderingMode", 1); SetI("m_AdditionalLightsPerObjectLimit", 4);
                    SetB("m_AdditionalLightShadowsSupported", false); SetB("m_UseSRPBatcher", true);
                    SetI("m_ColorGradingLutSize", 16); SetB("m_SupportsDynamicBatching", false);
                    rso.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine($"  Quality '{names[q]}' (Android default) -> {AssetDatabase.GetAssetPath(rp)}: MSAA 4x, no HDR, scale 1.0, 1 shadow cascade 22 m, 4 pixel lights/object, SRP batcher");
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        public static void ConfigureBatch() { Configure(); }

        static bool AndroidModuleInstalled()
        {
            string dir = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer");
            return Directory.Exists(dir);
        }

        [MenuItem("Same Shore/Quest 3/Build APK (standalone headset)")]
        public static void BuildApk()
        {
            if (!AndroidModuleInstalled())
            {
                Debug.LogError("[SameShore] Android Build Support is not installed for this Unity version. Install it from Unity Hub " +
                               "(Installs > 6000.6.4f1 > Add modules > Android Build Support + OpenJDK + Android SDK & NDK), then run this again.");
                return;
            }
            Configure();
            Directory.CreateDirectory("Builds/Quest");
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene }, locationPathName = "Builds/Quest/SameShore.apk",
                target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None
            });
            Debug.Log($"[SameShore] APK build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalErrors} errors -> Builds/Quest/SameShore.apk");
        }

        [MenuItem("Same Shore/Quest 3/Build Windows PCVR (Quest Link)")]
        public static void BuildPcvr()
        {
            Directory.CreateDirectory("Builds/PCVR");
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene }, locationPathName = "Builds/PCVR/SameShore.exe",
                target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None
            });
            Debug.Log($"[SameShore] PCVR build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalErrors} errors, {r.summary.totalTime.TotalMinutes:F1} min -> Builds/PCVR/SameShore.exe");
        }

        public static void BuildApkBatch() { BuildApk(); }
        public static void BuildPcvrBatch() { BuildPcvr(); }
    }
}
