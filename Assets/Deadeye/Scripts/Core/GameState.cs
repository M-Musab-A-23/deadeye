using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Deadeye
{
    /// <summary>Saved progress: unlocked levels, stars, best scores, per-weapon loadouts.</summary>
    [Serializable]
    public class SaveData
    {
        public int unlocked = 0;                 // highest level index playable
        public List<int> stars = new List<int>();
        public List<int> best = new List<int>();
        public List<Loadout> loadouts = new List<Loadout>();
        public string lastWeapon = "glock17";
        public float longestHit;
        public int totalHits, totalShots;
    }

    public static class GameState
    {
        const string Key = "DeadeyeSave_v1";
        static SaveData data;
        public static SaveData D { get { if (data == null) Load(); return data; } }

        public static void Load()
        {
            Db.Init();
            var j = PlayerPrefs.GetString(Key, "");
            data = string.IsNullOrEmpty(j) ? new SaveData() : JsonUtility.FromJson<SaveData>(j) ?? new SaveData();
            while (data.stars.Count < Db.Levels.Count) data.stars.Add(0);
            while (data.best.Count < Db.Levels.Count) data.best.Add(0);
        }

        public static void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(D)); PlayerPrefs.Save(); }

        public static bool WeaponUnlocked(WeaponDef w) => w.unlockLevel <= D.unlocked || Settings.UnlockAll;
        public static bool LevelUnlocked(int i) => i <= D.unlocked || Settings.UnlockAll;

        public static Loadout LoadoutFor(WeaponDef w)
        {
            var l = D.loadouts.FirstOrDefault(x => x.weaponId == w.id);
            if (l == null) { l = Loadout.Default(w); D.loadouts.Add(l); }
            // sanitize against compatibility changes
            foreach (AttachSlot s in Enum.GetValues(typeof(AttachSlot)))
            {
                var a = Db.Attachment(s, l.Get(s));
                if (a == null || !Db.For(w, s).Contains(a)) l.Set(s, Loadout.Default(w).Get(s));
            }
            return l;
        }

        /// <summary>Returns names of newly unlocked weapons.</summary>
        public static List<string> CompleteLevel(int index, int stars, int score)
        {
            var newly = new List<string>();
            if (stars > D.stars[index]) D.stars[index] = stars;
            if (score > D.best[index]) D.best[index] = score;
            if (index + 1 > D.unlocked && index + 1 < Db.Levels.Count)
            {
                int before = D.unlocked;
                D.unlocked = index + 1;
                newly.AddRange(Db.Weapons.Where(w => w.unlockLevel > before && w.unlockLevel <= D.unlocked).Select(w => w.name));
            }
            Save();
            return newly;
        }
    }

    public static class Settings
    {
        public static float Sensitivity { get => PlayerPrefs.GetFloat("sens", 1.6f); set => PlayerPrefs.SetFloat("sens", value); }
        public static float AdsSensitivity { get => PlayerPrefs.GetFloat("adssens", 0.7f); set => PlayerPrefs.SetFloat("adssens", value); }
        public static float Fov { get => PlayerPrefs.GetFloat("fov", 72f); set => PlayerPrefs.SetFloat("fov", value); }
        public static bool InvertY { get => PlayerPrefs.GetInt("inv", 0) == 1; set => PlayerPrefs.SetInt("inv", value ? 1 : 0); }
        public static bool ToggleAds { get => PlayerPrefs.GetInt("tads", 0) == 1; set => PlayerPrefs.SetInt("tads", value ? 1 : 0); }
        public static float Volume { get => PlayerPrefs.GetFloat("vol", 0.9f); set { PlayerPrefs.SetFloat("vol", value); AudioListener.volume = value; } }
        public static int Quality { get => PlayerPrefs.GetInt("q", 1); set { PlayerPrefs.SetInt("q", value); GraphicsQuality.Apply(); } }
        public static bool ShowWind { get => PlayerPrefs.GetInt("wind", 1) == 1; set => PlayerPrefs.SetInt("wind", value ? 1 : 0); }
        public static bool TargetMarkers { get => PlayerPrefs.GetInt("markers", 1) == 1; set => PlayerPrefs.SetInt("markers", value ? 1 : 0); }
        public static bool ShowFeedback { get => PlayerPrefs.GetInt("fb", 1) == 1; set => PlayerPrefs.SetInt("fb", value ? 1 : 0); }
        public static bool UnlockAll { get => PlayerPrefs.GetInt("unlockall", 0) == 1; set => PlayerPrefs.SetInt("unlockall", value ? 1 : 0); }
        public static bool Fullscreen { get => Screen.fullScreen; set => Screen.fullScreen = value; }
        public static bool ThirdPerson { get => PlayerPrefs.GetInt("tps", 1) == 1; set => PlayerPrefs.SetInt("tps", value ? 1 : 0); }
        public static string Operator { get => PlayerPrefs.GetString("op", "Hawk"); set => PlayerPrefs.SetString("op", value); }
        public static readonly string[] QualityNames = { "Low", "Medium", "High", "Ultra" };
    }

    /// <summary>Applies quality presets to the URP asset (tuned so Medium runs on a 2 GB laptop GPU).</summary>
    public static class GraphicsQuality
    {
        public static Volume volume;
        public static VolumeProfile profile;

        public static void Apply()
        {
            int q = Settings.Quality;
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                // renderScale stays 1: other values need URP upscaling shader variants that the build strips (magenta screen)
                urp.renderScale = 1f;
                urp.shadowDistance = q == 0 ? 60f : q == 1 ? 120f : q == 2 ? 200f : 300f;
                urp.shadowCascadeCount = q <= 1 ? 2 : 4;
                urp.msaaSampleCount = q >= 3 ? 4 : q == 2 ? 2 : 1;
            }
            var refs = Resources.Load<QualityRefs>("QualityRefs");
            if (refs != null && refs.ssao != null) refs.ssao.SetActive(q >= 2);
            QualitySettings.lodBias = q == 0 ? 0.6f : q == 1 ? 1f : 1.6f;
            Terrain.activeTerrains.ToList().ForEach(t => { t.detailObjectDistance = q == 0 ? 40 : q == 1 ? 70 : 120; t.treeBillboardDistance = 3000; t.treeDistance = q == 0 ? 500 : q == 1 ? 900 : 1600; t.heightmapPixelError = q == 0 ? 12 : q == 1 ? 6 : 3; });
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 120;
        }

        static bool scoped;
        /// <summary>Magnified optics: screen-space AO is meaningless at narrow FOV (it over-darkens everything), so it is
        /// switched off while looking through a scope and restored to the quality preset afterwards.</summary>
        public static void SetScoped(bool on)
        {
            if (on == scoped) return;
            scoped = on;
            var refs = Resources.Load<QualityRefs>("QualityRefs");
            if (refs != null && refs.ssao != null) refs.ssao.SetActive(!on && Settings.Quality >= 2);
            var v = Get<Vignette>(); v.active = !on;
        }

        public static void SetupCamera(Camera cam)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; // SMAA runs before the UI overlay camera, so menu text stays sharp
            data.antialiasingQuality = AntialiasingQuality.Medium;
        }

        public static void EnsureVolume()
        {
            if (volume) return;
            var go = new GameObject("PostFX");
            UnityEngine.Object.DontDestroyOnLoad(go);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            var src = Resources.Load<VolumeProfile>("PostFX");
            profile = src ? UnityEngine.Object.Instantiate(src) : ScriptableObject.CreateInstance<VolumeProfile>();
            if (!src)
            {
                var t = profile.Add<Tonemapping>(true); t.mode.Override(TonemappingMode.ACES);
                var b = profile.Add<Bloom>(true); b.intensity.Override(0.6f); b.threshold.Override(1.1f);
                var c = profile.Add<ColorAdjustments>(true); c.postExposure.Override(0.1f); c.contrast.Override(12f); c.saturation.Override(4f);
                var v = profile.Add<Vignette>(true); v.intensity.Override(0.22f);
            }
            volume.profile = profile;
        }

        public static T Get<T>() where T : VolumeComponent
        {
            EnsureVolume();
            if (!profile.TryGet<T>(out var c)) c = profile.Add<T>(true);
            return c;
        }
    }

    /// <summary>Thermal optic: whitens warm bodies and desaturates the world.</summary>
    public static class ThermalVision
    {
        public static bool On { get; private set; }
        public static event Action<bool> Changed;
        static float savedExposure, savedSat, savedContrast;
        public static void Set(bool on)
        {
            if (on == On) return;
            On = on;
            var ca = GraphicsQuality.Get<ColorAdjustments>();
            if (on)
            {
                savedExposure = ca.postExposure.value; savedSat = ca.saturation.value; savedContrast = ca.contrast.value;
                ca.postExposure.Override(-0.4f); ca.saturation.Override(-100f); ca.contrast.Override(30f);
            }
            else { ca.postExposure.Override(savedExposure); ca.saturation.Override(savedSat); ca.contrast.Override(savedContrast); }
            Changed?.Invoke(on);
        }
    }
}
