using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    /// <summary>Plays 3D sounds with real speed-of-sound delay (343 m/s): at 800 m the steel ring arrives 2.3 s after impact.</summary>
    public class AudioFX : MonoBehaviour
    {
        public static AudioFX I;
        readonly List<AudioSource> pool = new List<AudioSource>();
        public float master = 1f;
        public const float SpeedOfSound = 343f;

        void Awake() { I = this; }

        AudioSource Get()
        {
            foreach (var s in pool) if (!s.isPlaying) return s;
            var go = new GameObject("sfx");
            go.transform.SetParent(transform);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            pool.Add(a);
            return a;
        }

        public static void Play2D(AudioClip c, float vol = 1f, float pitch = 1f)
        {
            if (!I || !c) return;
            var s = I.Get();
            s.transform.position = Vector3.zero;
            s.spatialBlend = 0; s.clip = c; s.volume = vol * I.master; s.pitch = pitch; s.Play();
        }

        public static void PlayAt(AudioClip c, Vector3 pos, float vol = 1f, float minDist = 5f, float pitch = 1f, bool delayed = true)
        {
            if (!I || !c) return;
            float delay = 0;
            var lis = Camera.main ? Camera.main.transform.position : Vector3.zero;
            if (delayed) delay = Vector3.Distance(lis, pos) / SpeedOfSound;
            I.StartCoroutine(I.PlayLater(c, pos, vol, minDist, pitch, delay));
        }

        IEnumerator PlayLater(AudioClip c, Vector3 pos, float vol, float minDist, float pitch, float delay)
        {
            if (delay > 0.01f) yield return new WaitForSeconds(delay);
            var s = Get();
            s.transform.position = pos;
            s.spatialBlend = 1; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = minDist; s.maxDistance = 3000;
            s.dopplerLevel = 0; s.clip = c; s.volume = vol * master; s.pitch = pitch; s.Play();
        }
    }

    /// <summary>Impact visuals: dust/sparks/splinters + bullet-hole decals.</summary>
    public static class Impacts
    {
        static readonly Dictionary<string, ParticleSystem> systems = new Dictionary<string, ParticleSystem>();
        static readonly Queue<GameObject> decals = new Queue<GameObject>();
        static Transform root;

        public static void Reset() { systems.Clear(); decals.Clear(); root = null; }

        static ParticleSystem Sys(string surface)
        {
            if (systems.TryGetValue(surface, out var ps) && ps) return ps;
            if (!root) root = new GameObject("Impacts").transform;
            var go = new GameObject("fx_" + surface);
            go.transform.SetParent(root);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.maxParticles = 2000; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 25; shape.radius = 0.02f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = Assets.ParticleMaterial;
            var col = ps.colorOverLifetime; col.enabled = true;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.5f, 1, 1.6f));
            Gradient g = new Gradient();
            Color c; float life, speed, size, grav;
            switch (surface)
            {
                case "metal": case "steel": c = new Color(1f, 0.75f, 0.35f); life = 0.25f; speed = 9; size = 0.04f; grav = 1.2f; break;
                case "wood": c = new Color(0.55f, 0.4f, 0.25f); life = 0.8f; speed = 4; size = 0.06f; grav = 1.5f; break;
                case "stone": c = new Color(0.6f, 0.58f, 0.55f); life = 1.0f; speed = 3; size = 0.18f; grav = 0.4f; break;
                case "snow": c = new Color(0.95f, 0.97f, 1f); life = 1.2f; speed = 3; size = 0.25f; grav = 0.3f; break;
                case "water": c = new Color(0.8f, 0.88f, 0.95f); life = 0.8f; speed = 5; size = 0.12f; grav = 2f; break;
                case "foliage": c = new Color(0.2f, 0.35f, 0.1f); life = 1.2f; speed = 2; size = 0.07f; grav = 0.5f; break;
                case "flesh": case "fur": c = new Color(0.45f, 0.36f, 0.28f); life = 0.5f; speed = 1.5f; size = 0.1f; grav = 0.2f; break;
                case "paper": c = new Color(0.9f, 0.88f, 0.82f); life = 0.6f; speed = 2; size = 0.03f; grav = 0.6f; break;
                case "clay": c = new Color(0.95f, 0.45f, 0.1f); life = 1.4f; speed = 4; size = 0.08f; grav = 1.6f; break;
                default: c = new Color(0.55f, 0.47f, 0.37f); life = 1.4f; speed = 2.5f; size = 0.35f; grav = 0.25f; break;
            }
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c * 0.8f, 1) }, new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0, 1) });
            col.color = g;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.gravityModifier = grav;
            main.startColor = c;
            systems[surface] = ps;
            return ps;
        }

        public static void Spawn(RaycastHit hit, string surface, bool pellet)
        {
            var ps = Sys(surface);
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = true };
            ps.transform.position = hit.point + hit.normal * 0.02f;
            ps.transform.rotation = Quaternion.LookRotation(hit.normal);
            ps.Emit(ep, pellet ? 4 : (surface == "dirt" || surface == "snow" ? 18 : 12));
            if (surface == "metal" || surface == "steel" || surface == "stone" || surface == "wood" || surface == "paper") Decal(hit);
            string snd = surface == "steel" ? null : surface == "foliage" ? null : surface;
            if (snd != null && !pellet) AudioFX.PlayAt(SoundSynth.Impact(snd == "snow" ? "dirt" : snd, Random.Range(0, 2)), hit.point, 0.6f, 3f);
        }

        public static void Burst(Vector3 pos, Vector3 normal, string surface, int count)
        {
            var ps = Sys(surface);
            ps.transform.position = pos; ps.transform.rotation = Quaternion.LookRotation(normal);
            ps.Emit(new ParticleSystem.EmitParams { applyShapeToPosition = true }, count);
        }

        static void Decal(RaycastHit hit)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = "hole";
            q.transform.position = hit.point + hit.normal * 0.004f;
            q.transform.rotation = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0, 0, Random.Range(0, 360));
            q.transform.localScale = Vector3.one * 0.05f;
            q.transform.SetParent(hit.collider.transform, true);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = Assets.DecalMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            decals.Enqueue(q);
            while (decals.Count > 250) { var d = decals.Dequeue(); if (d) Object.Destroy(d); }
        }
    }
}
