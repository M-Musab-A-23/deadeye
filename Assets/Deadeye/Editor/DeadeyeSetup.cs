using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Deadeye.EditorTools
{
    /// <summary>One-time project configuration: URP, post FX, template materials, layers, player settings, importers.</summary>
    public static class DeadeyeSetup
    {
        public const string Root = "Assets/Deadeye";
        public const string Res = Root + "/Resources";
        public const string Gen = Root + "/Generated";

        [MenuItem("Deadeye/1. Configure Project (URP, materials, layers)", priority = 1)]
        public static void Configure()
        {
            Dir(Res + "/Mats"); Dir(Res + "/Sky"); Dir(Gen); Dir(Gen + "/Mats"); Dir(Gen + "/Prefabs"); Dir(Gen + "/Textures"); Dir(Gen + "/Terrain"); Dir(Root + "/Scenes"); Dir(Root + "/Settings");
            SetupURP();
            TemplateMaterials();
            PostFX();
            Layers();
            Player();
            AssetDatabase.SaveAssets();
            Debug.Log("[Deadeye] Project configured.");
        }

        public static void Dir(string p) { if (!AssetDatabase.IsValidFolder(p)) { var parent = Path.GetDirectoryName(p).Replace('\\', '/'); Dir(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(p)); } }

        static void SetupURP()
        {
            string rPath = Root + "/Settings/DeadeyeRenderer.asset", aPath = Root + "/Settings/DeadeyeURP.asset";
            // URP's factory saves the renderer as "<name>_Renderer.asset": look there first so an existing renderer is
            // reused instead of being re-created (re-creating it leaves the pipeline asset with no default renderer)
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Root + "/Settings/DeadeyeRenderer_Renderer.asset")
                  ?? AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rPath);
            if (rd == null)
            {
                // URP's own factory fills post-process resources; fall back to plain instance if it is internal in this version
                var m = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                if (m != null)
                {
                    try
                    {
                        var ps = m.GetParameters();
                        var args = new object[ps.Length];
                        args[0] = rPath;
                        for (int i = 1; i < ps.Length; i++) args[i] = ps[i].ParameterType.IsEnum ? Enum.ToObject(ps[i].ParameterType, 1) : (ps[i].HasDefaultValue ? ps[i].DefaultValue : null);
                        rd = m.Invoke(null, args) as UniversalRendererData;
                    }
                    catch (Exception e) { Debug.LogWarning("[Deadeye] CreateRendererAsset failed: " + e.Message); }
                }
                if (rd == null)
                {
                    rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rd, rPath);
                }
                rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rPath) ?? rd;
            }
            // SSAO feature (internal class in some URP versions)
            var ssaoType = typeof(UniversalRendererData).Assembly.GetTypes().FirstOrDefault(t => t.Name == "ScreenSpaceAmbientOcclusion" && typeof(ScriptableRendererFeature).IsAssignableFrom(t));
            ScriptableRendererFeature ssao = rd.rendererFeatures.FirstOrDefault(f => f != null && f.GetType() == ssaoType);
            if (ssao == null && ssaoType != null)
            {
                ssao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(ssaoType);
                ssao.name = "SSAO";
                AssetDatabase.AddObjectToAsset(ssao, rd);
                rd.rendererFeatures.Add(ssao);
                var so = new SerializedObject(rd);
                var map = so.FindProperty("m_RendererFeatureMap");
                if (map != null) { map.arraySize++; AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long id); map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id; so.ApplyModifiedProperties(); }
                EditorUtility.SetDirty(rd);
            }
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(aPath);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(asset, aPath);
            }
            // always point the pipeline at our renderer, in case an earlier run left the list empty
            {
                var lso = new SerializedObject(asset);
                var list = lso.FindProperty("m_RendererDataList");
                if (list != null)
                {
                    if (list.arraySize == 0) list.arraySize = 1;
                    list.GetArrayElementAtIndex(0).objectReferenceValue = rd;
                    var idx = lso.FindProperty("m_DefaultRendererIndex"); if (idx != null) idx.intValue = 0;
                    lso.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            asset.supportsHDR = true;
            asset.renderScale = 1f;
            asset.shadowDistance = 150f;
            asset.shadowCascadeCount = 2;
            asset.msaaSampleCount = 1;
            var aso = new SerializedObject(asset);
            void SetB(string n, bool v) { var p = aso.FindProperty(n); if (p != null) p.boolValue = v; }
            void SetI(string n, int v) { var p = aso.FindProperty(n); if (p != null) p.intValue = v; }
            SetB("m_SupportsSoftShadows", true); SetB("m_MainLightShadowsSupported", true); SetI("m_MainLightShadowmapResolution", 2048);
            SetB("m_RequireDepthTexture", true); SetB("m_AdditionalLightShadowsSupported", false); SetI("m_AdditionalLightsPerObjectLimit", 4);
            aso.ApplyModifiedProperties();
            EditorUtility.SetDirty(asset);
            GraphicsSettings.defaultRenderPipeline = asset;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; }
            var refs = AssetDatabase.LoadAssetAtPath<QualityRefs>(Res + "/QualityRefs.asset");
            if (refs == null) { refs = ScriptableObject.CreateInstance<QualityRefs>(); AssetDatabase.CreateAsset(refs, Res + "/QualityRefs.asset"); }
            refs.ssao = ssao; EditorUtility.SetDirty(refs);
            PlayerSettings.colorSpace = ColorSpace.Linear;
        }

        static void TemplateMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var particle = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Mat("Lit", lit, m => { m.EnableKeyword("_NORMALMAP"); });
            Mat("LitEmissive", lit, m => { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.white); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; });
            Mat("LitTransparent", lit, m => { m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); });
            Mat("Unlit", unlit, m => { });
            Mat("UnlitTransparent", unlit, m => { m.SetFloat("_Surface", 1); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_Cull", 0); });
            Mat("Particle", particle ? particle : unlit, m => { m.SetFloat("_Surface", 1); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetTexture("_BaseMap", SaveTex("SoftDot", Procedural.SoftDot())); });
        }

        static void Mat(string name, Shader sh, Action<Material> cfg)
        {
            string p = Res + "/Mats/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            m.shader = sh; cfg(m); m.enableInstancing = true;
            EditorUtility.SetDirty(m);
        }

        public static Texture2D SaveTex(string name, Texture2D t, bool normal = false, bool alpha = true)
        {
            string p = Gen + "/Textures/" + name + ".png";
            File.WriteAllBytes(p, t.EncodeToPNG());
            AssetDatabase.ImportAsset(p);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.alphaIsTransparency = alpha; ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.wrapMode = TextureWrapMode.Repeat;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        static void PostFX()
        {
            string p = Res + "/PostFX.asset";
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(p);
            if (prof == null) { prof = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(prof, p); }
            T Add<T>() where T : VolumeComponent { if (!prof.TryGet<T>(out var c)) { c = prof.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, prof); } return c; }
            var tm = Add<Tonemapping>(); tm.mode.Override(TonemappingMode.ACES);
            var bl = Add<Bloom>(); bl.intensity.Override(0.55f); bl.threshold.Override(1.05f); bl.scatter.Override(0.65f);
            var ca = Add<ColorAdjustments>(); ca.postExposure.Override(0.1f); ca.contrast.Override(14f); ca.saturation.Override(6f);
            var wb = Add<WhiteBalance>(); wb.temperature.Override(4f);
            var vg = Add<Vignette>(); vg.intensity.Override(0.2f); vg.smoothness.Override(0.4f);
            var fg = Add<FilmGrain>(); fg.type.Override(FilmGrainLookup.Thin1); fg.intensity.Override(0.12f);
            var lg = Add<LiftGammaGain>(); lg.gamma.Override(new Vector4(1f, 1f, 1f, -0.03f));
            var ca2 = Add<ChromaticAberration>(); ca2.intensity.Override(0.04f);
            EditorUtility.SetDirty(prof);
        }

        static void Layers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            void L(int i, string n) { var e = layers.GetArrayElementAtIndex(i); if (string.IsNullOrEmpty(e.stringValue)) e.stringValue = n; }
            L(8, "Targets"); L(9, "Player"); L(31, "Preview");
            tm.ApplyModifiedProperties();
        }

        /// <summary>Built-in shaders used by uGUI/legacy text must be in the build (the project's list was empty → magenta UI).</summary>
        public static void AlwaysIncludedShaders()
        {
            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var arr = gs.FindProperty("m_AlwaysIncludedShaders");
            var names = new[] { "UI/Default", "UI/Default Font", "Sprites/Default", "Hidden/VideoDecode", "Hidden/CubeBlur", "Hidden/CubeCopy", "Hidden/CubeBlend",
                                "Legacy Shaders/Diffuse", "Skybox/Cubemap", "Skybox/Procedural" };
            var have = new System.Collections.Generic.HashSet<Shader>();
            arr.ClearArray();
            foreach (var n in names)
            {
                var sh = Shader.Find(n);
                if (sh == null || have.Contains(sh) || (sh.hideFlags & HideFlags.DontSave) != 0) continue;
                arr.arraySize++;
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
                have.Add(sh);
            }
            gs.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("[Deadeye] Always-included shaders: " + arr.arraySize);
        }

        static void Player()
        {
            AlwaysIncludedShaders();
            PlayerSettings.companyName = "Muhammad Musab Abdullah";
            PlayerSettings.productName = "Deadeye";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.runInBackground = false;
            // DirectX 11 only: Unity's DX12 device filter rejects GPUs under 3.6 GB VRAM, and the fallback had no DX11 shaders.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
            PlayerSettings.visibleInBackground = false;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            var icon = Procedural.Bullseye();
            var iconAsset = SaveTex("Icon", icon, false, false);
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { iconAsset }, IconKind.Any);
            // legacy input manager stays enabled (the game reads Input.*)
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var ih = ps.FindProperty("activeInputHandler"); if (ih != null) { ih.intValue = 0; ps.ApplyModifiedProperties(); }
        }
    }

    /// <summary>Import settings for the Blender models and downloaded textures.</summary>
    public class DeadeyeImport : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("Deadeye") && !assetPath.Contains("Meridian")) return;
            var mi = (ModelImporter)assetImporter;
            mi.importCameras = false; mi.importLights = false; mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.addCollider = false; mi.isReadable = assetPath.Contains("Meridian") || assetPath.Contains("/Props/");
            mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = false;
            mi.importNormals = ModelImporterNormals.Import; mi.meshCompression = ModelImporterMeshCompression.Low;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("Deadeye/Downloaded")) return;
            var ti = (TextureImporter)assetImporter;
            if (assetPath.Contains("_nor_gl")) ti.textureType = TextureImporterType.NormalMap;
            if (assetPath.EndsWith(".hdr") || assetPath.EndsWith(".exr"))
            {
                ti.textureShape = TextureImporterShape.TextureCube;
                ti.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else { ti.maxTextureSize = 1024; ti.anisoLevel = 8; ti.wrapMode = TextureWrapMode.Repeat; }
            if (assetPath.Contains("_rough")) ti.sRGBTexture = false;
        }
    }
}
