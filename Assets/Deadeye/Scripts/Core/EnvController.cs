using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadeye
{
    /// <summary>Time of day, sky, fog, ambience and wind flags for the loaded environment scene.</summary>
    public class EnvController : MonoBehaviour
    {
        public static EnvController I;
        public EnvironmentId env; public TimeOfDay time;
        Light sun; readonly List<Transform> flags = new List<Transform>();
        AudioSource amb, amb2;

        public static void Setup(EnvironmentId e, TimeOfDay t)
        {
            var go = new GameObject("EnvController");
            var c = go.AddComponent<EnvController>();
            c.env = e; c.time = t;
            c.Apply();
        }

        void Awake() { I = this; }

        void Apply()
        {
            sun = FindSun();
            GraphicsQuality.EnsureVolume();
            GraphicsQuality.Apply();
            // --- sun
            (float elev, float azim, Color col, float inten, Color amb, Color fog, float fogD) p;
            switch (time)
            {
                case TimeOfDay.Dawn: p = (8f, 95f, new Color(1f, 0.62f, 0.4f), 1.1f, new Color(0.42f, 0.38f, 0.42f), new Color(0.75f, 0.62f, 0.55f), 0.0016f); break;
                case TimeOfDay.Dusk: p = (6f, 260f, new Color(1f, 0.5f, 0.28f), 1.0f, new Color(0.38f, 0.3f, 0.32f), new Color(0.7f, 0.48f, 0.38f), 0.0014f); break;
                case TimeOfDay.Night: p = (35f, 200f, new Color(0.5f, 0.6f, 0.95f), 0.12f, new Color(0.04f, 0.05f, 0.08f), new Color(0.02f, 0.025f, 0.04f), 0.002f); break;
                case TimeOfDay.Overcast: p = (55f, 150f, new Color(0.85f, 0.88f, 0.92f), 0.7f, new Color(0.5f, 0.52f, 0.55f), new Color(0.6f, 0.63f, 0.66f), 0.0035f); break;
                default: p = (48f, 140f, new Color(1f, 0.95f, 0.86f), 1.45f, new Color(0.5f, 0.55f, 0.62f), new Color(0.68f, 0.75f, 0.84f), 0.0009f); break;
            }
            if (env == EnvironmentId.Jungle) { p.fogD *= 2.2f; p.fog = Color.Lerp(p.fog, new Color(0.55f, 0.65f, 0.55f), 0.4f); }
            if (env == EnvironmentId.Desert) { p.fog = Color.Lerp(p.fog, new Color(0.85f, 0.75f, 0.6f), 0.35f); p.fogD *= 0.7f; }
            if (env == EnvironmentId.Mountain) { p.fogD *= 0.5f; }
            if (env == EnvironmentId.Range || env == EnvironmentId.Mountain || env == EnvironmentId.Desert) p.fogD *= 0.45f; // long sightlines
            sun.transform.rotation = Quaternion.Euler(p.elev, p.azim, 0);
            sun.color = p.col; sun.intensity = p.inten;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = time == TimeOfDay.Overcast ? 0.45f : 0.9f;
            RenderSettings.sun = sun;

            var sky = Resources.Load<Material>("Sky/" + time);
            if (sky) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = time == TimeOfDay.Night ? 0.35f : 1f;
            if (!sky) { RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = p.amb; }
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = p.fogD * 0.6f; RenderSettings.fogColor = p.fog;
            DynamicGI.UpdateEnvironment();

            // night lights in the scene
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l != sun && l.name.StartsWith("NightLight")) l.enabled = time == TimeOfDay.Night || time == TimeOfDay.Dusk;

            // post FX per time
            var ca = GraphicsQuality.Get<UnityEngine.Rendering.Universal.ColorAdjustments>();
            ca.postExposure.Override(time == TimeOfDay.Night ? 0.6f : time == TimeOfDay.Overcast ? 0.25f : 0.1f);
            ca.colorFilter.Override(time == TimeOfDay.Dawn ? new Color(1f, 0.93f, 0.88f) : time == TimeOfDay.Dusk ? new Color(1f, 0.88f, 0.8f) : time == TimeOfDay.Night ? new Color(0.8f, 0.88f, 1f) : Color.white);
            var bloom = GraphicsQuality.Get<UnityEngine.Rendering.Universal.Bloom>();
            bloom.intensity.Override(time == TimeOfDay.Night ? 1.4f : 0.55f);

            // ambience
            string a1 = env == EnvironmentId.Jungle ? "jungle" : env == EnvironmentId.City ? "city" : env == EnvironmentId.Meridian ? "rooftop" : env == EnvironmentId.Village ? "forest" : "wind";
            if (time == TimeOfDay.Night && env != EnvironmentId.City && env != EnvironmentId.Meridian) a1 = "night";
            amb = gameObject.AddComponent<AudioSource>(); amb.clip = SoundSynth.Ambience(a1); amb.loop = true; amb.volume = 0.22f; amb.Play();
            amb2 = gameObject.AddComponent<AudioSource>(); amb2.clip = SoundSynth.Ambience("wind"); amb2.loop = true; amb2.volume = 0.06f; amb2.Play();

            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)) if (t.name == "Flag") flags.Add(t);
            foreach (var w in FindObjectsByType<WindZone>(FindObjectsSortMode.None)) Destroy(w.gameObject);
            var tw = Terrain.activeTerrain;
            if (tw) WaterLevel.Y = GameObject.Find("Water") ? GameObject.Find("Water").transform.position.y : -9999f;
        }

        static Light FindSun()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) return l;
            var g = new GameObject("Sun"); var s = g.AddComponent<Light>(); s.type = LightType.Directional; return s;
        }

        void Update()
        {
            // flags stream downwind and flutter harder in gusts — the shooter's best wind indicator
            float spd = Wind.Speed;
            var dir = Quaternion.Euler(0, Wind.DirectionDeg, 0) * Vector3.forward;
            foreach (var f in flags)
            {
                if (!f) continue;
                float droop = Mathf.Lerp(80f, 0f, Mathf.Clamp01(spd / 7f));
                var look = Quaternion.LookRotation(-dir);
                float flutter = Mathf.Sin(Time.time * (4f + spd) + f.position.x) * (3f + spd * 1.5f);
                f.rotation = Quaternion.Slerp(f.rotation, look * Quaternion.Euler(-droop, flutter, 0), Time.deltaTime * 3f);
            }
            if (amb2) amb2.volume = Mathf.Lerp(0.03f, 0.25f, Mathf.InverseLerp(0, 12, spd));
            var t = Terrain.activeTerrain;
            if (t) { t.terrainData.wavingGrassStrength = Mathf.Lerp(0.1f, 0.8f, spd / 10f); t.terrainData.wavingGrassSpeed = Mathf.Lerp(0.2f, 0.9f, spd / 10f); }
        }
    }
}
