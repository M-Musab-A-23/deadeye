using System;
using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    /// <summary>
    /// Procedural sound design. Gunshots are built from physically motivated layers
    /// (muzzle blast, supersonic N-wave, action mechanics, environmental reverb & echo)
    /// so every caliber / suppressor / barrel / environment combination sounds different.
    /// </summary>
    public static class SoundSynth
    {
        public const int SR = 44100;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        static System.Random rng = new System.Random(7);

        static float Rand() => (float)(rng.NextDouble() * 2.0 - 1.0);

        public static AudioClip Get(string key, Func<float[]> build, bool loop = false)
        {
            if (cache.TryGetValue(key, out var c) && c) return c;
            var data = build();
            Normalize(data, key.StartsWith("amb_") ? 0.5f : key.StartsWith("music") ? 0.7f : 0.95f);
            if (loop) data = LoopCrossfade(data, SR / 4);
            c = AudioClip.Create(key, data.Length, 1, SR, false);
            c.SetData(data, 0);
            cache[key] = c;
            return c;
        }

        // ---------------------------------------------------------------- DSP helpers
        static void Normalize(float[] d, float peak)
        {
            float m = 1e-6f;
            for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
            float g = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
        }

        static float[] LoopCrossfade(float[] d, int n)
        {
            n = Mathf.Min(n, d.Length / 3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                d[i] = d[i] * t + d[d.Length - n + i] * (1 - t);
            }
            Array.Resize(ref d, d.Length - n);
            return d;
        }

        class OnePole { float z; public float a; public OnePole(float cutoff) { Set(cutoff); } public void Set(float c) { a = Mathf.Exp(-2f * Mathf.PI * c / SR); } public float LP(float x) { z = x * (1 - a) + z * a; return z; } public float HP(float x) { return x - LP(x); } }

        class Biquad
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            public static Biquad BandPass(float f, float q)
            {
                var b = new Biquad(); float w = 2 * Mathf.PI * f / SR, al = Mathf.Sin(w) / (2 * q), cs = Mathf.Cos(w), a0 = 1 + al;
                b.b0 = al / a0; b.b1 = 0; b.b2 = -al / a0; b.a1 = -2 * cs / a0; b.a2 = (1 - al) / a0; return b;
            }
            public static Biquad LowPass(float f, float q = 0.707f)
            {
                var b = new Biquad(); float w = 2 * Mathf.PI * f / SR, al = Mathf.Sin(w) / (2 * q), cs = Mathf.Cos(w), a0 = 1 + al;
                b.b0 = (1 - cs) / 2 / a0; b.b1 = (1 - cs) / a0; b.b2 = b.b0; b.a1 = -2 * cs / a0; b.a2 = (1 - al) / a0; return b;
            }
            public float P(float x) { float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; }
        }

        static float[] Reverb(float[] dry, float room, float wet, float damp)
        {
            int[] combs = { 1557, 1617, 1491, 1422, 1277, 1356 };
            int[] aps = { 225, 556, 441 };
            var outp = new float[dry.Length];
            var cb = new float[combs.Length][]; var ci = new int[combs.Length]; var cf = new float[combs.Length];
            for (int c = 0; c < combs.Length; c++) cb[c] = new float[(int)(combs[c] * (0.6f + room))];
            var ab = new float[aps.Length][]; var ai = new int[aps.Length];
            for (int a = 0; a < aps.Length; a++) ab[a] = new float[aps[a]];
            float fb = 0.7f + room * 0.27f;
            for (int i = 0; i < dry.Length; i++)
            {
                float x = dry[i] * 0.015f, s = 0;
                for (int c = 0; c < combs.Length; c++)
                {
                    float y = cb[c][ci[c]];
                    cf[c] = y * (1 - damp) + cf[c] * damp;
                    cb[c][ci[c]] = x + cf[c] * fb;
                    ci[c] = (ci[c] + 1) % cb[c].Length;
                    s += y;
                }
                for (int a = 0; a < aps.Length; a++)
                {
                    float b = ab[a][ai[a]];
                    ab[a][ai[a]] = s + b * 0.5f;
                    s = b - s;
                    ai[a] = (ai[a] + 1) % ab[a].Length;
                }
                outp[i] = dry[i] + s * wet;
            }
            return outp;
        }

        static void AddEcho(float[] d, float[] src, float delaySec, float gain, float lp)
        {
            int off = (int)(delaySec * SR);
            var f = new OnePole(lp);
            for (int i = 0; i + off < d.Length && i < src.Length; i++) d[i + off] += f.LP(src[i]) * gain;
        }

        // ---------------------------------------------------------------- GUNSHOTS
        public static string EnvAcoustics(EnvironmentId e)
        {
            switch (e)
            {
                case EnvironmentId.City: case EnvironmentId.Meridian: return "urban";
                case EnvironmentId.Desert: case EnvironmentId.Mountain: return "canyon";
                case EnvironmentId.Jungle: return "forest";
                default: return "open";
            }
        }

        public static AudioClip Gunshot(WeaponStats s, string acoustics)
        {
            string sc = s.def.Cal.soundClass;
            bool sup = s.suppressed, sub = s.subsonic || s.muzzleVelocity < 340f;
            bool brake = s.loadout.muzzle == "brake";
            // real recordings first; the synthesised shot is only a fallback if a recording is missing
            var rec = GunshotSamples.For(s.def);
            int rv = rng.Next(2);
            string rkey = $"rec_{s.def.id}_{(sup ? "s" : "u")}{(sub ? "b" : "p")}{(brake ? "k" : "")}_{acoustics}_{rv}";
            if (cache.TryGetValue(rkey, out var hit) && hit) return hit;
            var src = GunshotSamples.Load(rec.sample, rv);
            if (src != null) return Get(rkey, () => BuildRecordedShot(src, rec, s.def, sup, sub, brake, acoustics));

            int variant = rng.Next(3);
            string key = $"shot_{sc}_{s.def.kind}_{(sup ? "s" : "u")}{(sub ? "b" : "p")}{(brake ? "k" : "")}_{acoustics}_{variant}";
            return Get(key, () => BuildShot(sc, s.def, sup, sub, brake, acoustics, variant));
        }

        /// <summary>
        /// A real recorded shot, adapted to the build: pitched for calibre, thickened for very large cartridges,
        /// muffled by a suppressor (the supersonic crack still gets through), punched up by a brake, and placed in
        /// the environment with the same reverb and echoes as before.
        /// </summary>
        static float[] BuildRecordedShot(float[] src, GunshotSamples.Rec rec, WeaponDef w, bool sup, bool subsonic, bool brake, string ac)
        {
            var shot = GunshotSamples.Resample(src, rec.pitch);
            float tail = ac == "canyon" ? 3.0f : ac == "urban" ? 2.2f : ac == "forest" ? 1.4f : 1.6f;
            int n = shot.Length + (int)(SR * tail);
            var blast = new float[n];
            Array.Copy(shot, blast, shot.Length);

            // extra low-end for magnums and anti-materiel rifles
            if (rec.thump > 0)
            {
                for (int i = 0; i < SR * 0.4f && i < n; i++)
                {
                    float t = i / (float)SR;
                    float f = Mathf.Lerp(90f, 32f, Mathf.Clamp01(t / 0.15f));
                    blast[i] += Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t / 0.11f) * rec.thump * 0.9f * (1 - Mathf.Exp(-t / 0.0015f));
                }
            }
            if (brake) for (int i = 0; i < shot.Length; i++) blast[i] *= 1.25f;

            if (sup)
            {
                // a suppressor strips the high-frequency blast and cuts ~25 dB; what remains is a dull "thup"
                var a1 = Biquad.LowPass(1600f); var a2 = Biquad.LowPass(1600f);
                for (int i = 0; i < n; i++) blast[i] = a2.P(a1.P(blast[i])) * 0.45f;
                for (int i = 0; i < SR * 0.25f; i++)
                {
                    float t = i / (float)SR;
                    blast[i] += Rand() * 0.12f * Mathf.Exp(-t / 0.03f) + Mathf.Sin(2 * Mathf.PI * 1850 * t) * 0.04f * Mathf.Exp(-t / 0.02f);
                }
                if (!subsonic)
                {
                    // the bullet's own sonic crack isn't suppressed
                    int w0 = (int)(0.0006f * SR * 1.2f);
                    for (int i = 0; i < w0 * 2; i++) blast[i + 3] += (i < w0 ? 1f : -1f) * (1f - (i % w0) / (float)w0) * 0.6f;
                }
                if (w.action == ActionType.Auto || w.action == ActionType.Semi || w.action == ActionType.Burst)
                {
                    AddClick(blast, 0.012f, 3200f, 0.3f);
                    AddClick(blast, 0.045f, 2400f, 0.25f);
                }
            }

            // environment: the recordings are from an open range, so add each map's own reflections on top
            float[] dry = (float[])blast.Clone();
            switch (ac)
            {
                case "urban":
                    blast = Reverb(blast, 0.75f, sup ? 0.35f : 0.6f, 0.35f);
                    AddEcho(blast, dry, 0.11f, 0.25f, 2500); AddEcho(blast, dry, 0.23f, 0.2f, 1800); AddEcho(blast, dry, 0.41f, 0.14f, 1200); AddEcho(blast, dry, 0.67f, 0.08f, 900);
                    break;
                case "canyon":
                    blast = Reverb(blast, 0.55f, sup ? 0.25f : 0.45f, 0.5f);
                    AddEcho(blast, dry, 0.62f, 0.3f, 900); AddEcho(blast, dry, 1.15f, 0.2f, 600); AddEcho(blast, dry, 1.9f, 0.11f, 450);
                    break;
                case "forest":
                    blast = Reverb(blast, 0.35f, sup ? 0.3f : 0.5f, 0.6f);
                    AddEcho(blast, dry, 0.28f, 0.1f, 1200);
                    break;
                default:
                    blast = Reverb(blast, 0.2f, sup ? 0.15f : 0.25f, 0.55f);
                    AddEcho(blast, dry, 0.48f, 0.12f, 800); AddEcho(blast, dry, 0.95f, 0.05f, 500);
                    break;
            }
            // gentle soft clip so stacked layers never crackle
            for (int i = 0; i < blast.Length; i++) blast[i] = (float)Math.Tanh(blast[i] * 1.3f) / 1.1f;
            return blast;
        }

        static float[] BuildShot(string sc, WeaponDef w, bool sup, bool subsonic, bool brake, string ac, int variant)
        {
            rng = new System.Random(sc.GetHashCode() ^ (variant * 7919) ^ (sup ? 31 : 0));
            float size; // 0 small .. 1 huge
            switch (sc)
            {
                case "rimfire": size = 0.05f; break;
                case "pistol": size = 0.3f; break;
                case "pdw": size = 0.35f; break;
                case "magnum": size = 0.55f; break;
                case "shotgun": size = 0.65f; break;
                case "intermediate": size = 0.55f; break;
                case "fullpower": size = 0.75f; break;
                case "magnumrifle": size = 0.9f; break;
                default: size = 1f; break;
            }
            float tail = ac == "canyon" ? 3.2f : ac == "urban" ? 2.4f : ac == "forest" ? 1.6f : 1.8f;
            int n = (int)(SR * tail);
            var blast = new float[n];

            // Layer 1 — muzzle blast: broadband pressure wave, lower and longer for larger charges.
            float decay = Mathf.Lerp(0.008f, 0.045f, size) * (brake ? 1.3f : 1f);
            var lp = Biquad.LowPass(Mathf.Lerp(9000f, 2600f, size) * (sup ? 0.22f : 1f));
            var lp2 = Biquad.LowPass(Mathf.Lerp(9000f, 2600f, size) * (sup ? 0.22f : 1f));
            for (int i = 0; i < SR * 0.6f && i < n; i++)
            {
                float t = i / (float)SR;
                float env = (1 - Mathf.Exp(-t / 0.00025f)) * Mathf.Exp(-t / decay);
                blast[i] = lp2.P(lp.P(Rand())) * env;
            }
            // Layer 2 — body thump: gas expansion, 40-120 Hz
            float thumpAmp = Mathf.Lerp(0.3f, 1.4f, size) * (sup ? 0.35f : 1f) * (brake ? 1.3f : 1f);
            for (int i = 0; i < SR * 0.35f; i++)
            {
                float t = i / (float)SR;
                float f = Mathf.Lerp(130f, 38f, Mathf.Clamp01(t / 0.12f)) * (1.1f - size * 0.3f);
                blast[i] += Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t / Mathf.Lerp(0.03f, 0.09f, size)) * thumpAmp * (1 - Mathf.Exp(-t / 0.001f));
            }
            if (sup)
            {
                // suppressor: remaining "pfft" + baffle ring
                for (int i = 0; i < SR * 0.25f; i++)
                {
                    float t = i / (float)SR;
                    blast[i] += Rand() * 0.25f * Mathf.Exp(-t / 0.03f) + Mathf.Sin(2 * Mathf.PI * 1850 * t) * 0.05f * Mathf.Exp(-t / 0.02f);
                }
            }
            // Layer 3 — supersonic N-wave crack (heard even when suppressed)
            if (!subsonic)
            {
                float crack = sup ? 0.9f : 0.55f;
                int w0 = (int)(0.0006f * SR * (0.6f + size));
                for (int i = 0; i < w0 * 2; i++) blast[i + 3] += (i < w0 ? 1f : -1f) * (1f - (i % w0) / (float)w0) * crack;
            }
            // Layer 4 — action mechanics
            float mech = sup ? 0.35f : 0.12f;
            if (w.action == ActionType.Auto || w.action == ActionType.Semi || w.action == ActionType.Burst)
            {
                AddClick(blast, 0.012f, 3200f, mech);
                AddClick(blast, 0.045f, 2400f, mech * 0.8f);
            }
            // Layer 5 — environment: reverb + discrete reflections
            float[] dry = (float[])blast.Clone();
            switch (ac)
            {
                case "urban":
                    blast = Reverb(blast, 0.75f, sup ? 0.6f : 1.4f, 0.35f);
                    AddEcho(blast, dry, 0.11f, 0.35f, 2500); AddEcho(blast, dry, 0.23f, 0.3f, 1800); AddEcho(blast, dry, 0.41f, 0.22f, 1200); AddEcho(blast, dry, 0.67f, 0.12f, 900);
                    break;
                case "canyon":
                    blast = Reverb(blast, 0.55f, sup ? 0.4f : 0.9f, 0.5f);
                    AddEcho(blast, dry, 0.62f, 0.4f, 900); AddEcho(blast, dry, 1.15f, 0.28f, 600); AddEcho(blast, dry, 1.9f, 0.16f, 450);
                    break;
                case "forest":
                    blast = Reverb(blast, 0.35f, sup ? 0.5f : 1.0f, 0.6f);
                    AddEcho(blast, dry, 0.28f, 0.14f, 1200);
                    break;
                default:
                    blast = Reverb(blast, 0.2f, sup ? 0.3f : 0.55f, 0.55f);
                    AddEcho(blast, dry, 0.48f, 0.18f, 800); AddEcho(blast, dry, 0.95f, 0.08f, 500);
                    break;
            }
            // Soft clip: real recordings saturate at the peak
            for (int i = 0; i < blast.Length; i++) blast[i] = (float)Math.Tanh(blast[i] * 2.2f) / 1.6f;
            return blast;
        }

        static void AddClick(float[] d, float at, float freq, float amp)
        {
            int s = (int)(at * SR);
            var bp = Biquad.BandPass(freq, 4f);
            for (int i = 0; i < SR * 0.02f && s + i < d.Length; i++)
            {
                float t = i / (float)SR;
                d[s + i] += bp.P(Rand()) * amp * 6f * Mathf.Exp(-t / 0.003f);
            }
        }

        // ---------------------------------------------------------------- MECHANICAL
        public static AudioClip Mech(string kind) => Get("mech_" + kind, () => BuildMech(kind));

        static float[] BuildMech(string kind)
        {
            rng = new System.Random(kind.GetHashCode());
            var d = new float[(int)(SR * 0.9f)];
            switch (kind)
            {
                case "magout": Scrape(d, 0.0f, 0.12f, 1800, 0.4f); AddClick(d, 0.0f, 2600, 0.8f); AddClick(d, 0.14f, 900, 0.5f); break;
                case "magin": Scrape(d, 0.0f, 0.08f, 1500, 0.3f); AddClick(d, 0.09f, 2900, 1f); AddClick(d, 0.11f, 1900, 0.6f); break;
                case "bolt": AddClick(d, 0.0f, 2200, 0.7f); Scrape(d, 0.02f, 0.14f, 2600, 0.5f); AddClick(d, 0.2f, 2000, 0.6f); Scrape(d, 0.24f, 0.12f, 2400, 0.45f); AddClick(d, 0.37f, 3100, 1f); break;
                case "charge": Scrape(d, 0.0f, 0.1f, 2000, 0.5f); AddClick(d, 0.11f, 3300, 1f); AddClick(d, 0.13f, 1500, 0.5f); break;
                case "pump": Scrape(d, 0.0f, 0.12f, 1300, 0.6f); AddClick(d, 0.12f, 1700, 0.9f); Scrape(d, 0.2f, 0.11f, 1400, 0.6f); AddClick(d, 0.32f, 2200, 1f); break;
                case "lever": AddClick(d, 0.0f, 1900, 0.7f); Scrape(d, 0.02f, 0.12f, 1700, 0.5f); AddClick(d, 0.2f, 2600, 1f); break;
                case "shell": AddClick(d, 0.0f, 2500, 0.7f); AddClick(d, 0.06f, 1300, 0.4f); break;
                case "cylinder": for (int i = 0; i < 6; i++) AddClick(d, i * 0.05f, 3500, 0.6f); AddClick(d, 0.4f, 1800, 1f); break;
                case "break": AddClick(d, 0.0f, 1200, 1f); Scrape(d, 0.03f, 0.15f, 1100, 0.4f); break;
                case "dry": AddClick(d, 0.0f, 4200, 1f); break;
                case "select": AddClick(d, 0.0f, 3800, 0.6f); AddClick(d, 0.03f, 2800, 0.4f); break;
                case "zoom": AddClick(d, 0.0f, 5200, 0.25f); break;
                case "brass":
                    for (int k = 0; k < 3; k++) Tinkle(d, 0.05f + k * 0.11f, 0.5f / (k + 1));
                    break;
                case "ping": Modal(d, 0f, new[] { 2900f, 5100f, 7900f }, new[] { 0.6f, 0.4f, 0.25f }, 0.35f); break;
                case "ui":
                    AddClick(d, 0, 2400, 0.9f);
                    for (int i = 0; i < SR * 0.12f; i++) { float t = i / (float)SR; d[i] += Mathf.Sin(2 * Mathf.PI * (140 - t * 300) * t) * Mathf.Exp(-t / 0.035f) * 0.9f; }
                    Modal(d, 0.0f, new[] { 1760f, 2640f }, new[] { 0.05f, 0.03f }, 0.25f);
                    break;
                case "hover": Modal(d, 0f, new[] { 3520f, 5280f }, new[] { 0.02f, 0.012f }, 0.18f); break;
                case "hit": Modal(d, 0f, new[] { 1600f, 2400f }, new[] { 0.06f, 0.04f }, 0.3f); break;
            }
            return d;
        }

        static void Scrape(float[] d, float at, float len, float f, float amp)
        {
            int s = (int)(at * SR); var bp = Biquad.BandPass(f, 1.5f);
            for (int i = 0; i < len * SR && s + i < d.Length; i++)
            {
                float t = i / (len * SR);
                d[s + i] += bp.P(Rand()) * amp * Mathf.Sin(Mathf.PI * t) * (0.6f + 0.4f * Mathf.PerlinNoise(t * 40, 0.3f));
            }
        }

        static void Tinkle(float[] d, float at, float amp)
        {
            Modal(d, at, new[] { 3100f + Rand() * 300, 5400f + Rand() * 500, 8200f }, new[] { 0.05f, 0.04f, 0.03f }, amp);
        }

        static void Modal(float[] d, float at, float[] freqs, float[] decays, float amp)
        {
            int s = (int)(at * SR);
            for (int i = 0; s + i < d.Length; i++)
            {
                float t = i / (float)SR, v = 0;
                for (int m = 0; m < freqs.Length; m++) v += Mathf.Sin(2 * Mathf.PI * freqs[m] * t) * Mathf.Exp(-t / decays[m]) / (m + 1);
                if (t > 2.5f) break;
                d[s + i] += v * amp * (1 - Mathf.Exp(-t / 0.0004f));
            }
        }

        // ---------------------------------------------------------------- IMPACTS
        public static AudioClip Impact(string surface, int variant = 0) => Get($"imp_{surface}_{variant}", () => BuildImpact(surface, variant));

        static float[] BuildImpact(string surf, int v)
        {
            rng = new System.Random(surf.GetHashCode() + v * 17);
            var d = new float[(int)(SR * (surf == "steel" || surf == "gong" ? 2.2f : 0.7f))];
            switch (surf)
            {
                case "steel":
                case "gong":
                {
                    float f0 = surf == "gong" ? 310f + v * 40 : 620f + v * 90;
                    float[] r = { 1f, 2.76f, 5.40f, 8.93f, 13.3f };
                    var fs = new float[r.Length]; var ds = new float[r.Length];
                    for (int i = 0; i < r.Length; i++) { fs[i] = f0 * r[i] * (1 + Rand() * 0.01f); ds[i] = (surf == "gong" ? 1.4f : 0.8f) / (1 + i * 0.7f); }
                    Modal(d, 0, fs, ds, 1f);
                    AddClick(d, 0, 4000, 1.5f);
                    break;
                }
                case "metal": Modal(d, 0, new[] { 1400f + v * 200, 3100f, 5200f }, new[] { 0.12f, 0.08f, 0.05f }, 0.8f); AddClick(d, 0, 3500, 1.2f); break;
                case "wood": { var bp = Biquad.BandPass(260f + v * 40, 2f); for (int i = 0; i < SR * 0.15f; i++) { float t = i / (float)SR; d[i] += bp.P(Rand()) * Mathf.Exp(-t / 0.025f) * 3f + Mathf.Sin(2 * Mathf.PI * 170 * t) * Mathf.Exp(-t / 0.04f) * 0.5f; } break; }
                case "stone": { AddClick(d, 0, 3000, 1.2f); var bp = Biquad.BandPass(1200, 1); for (int i = 0; i < SR * 0.2f; i++) d[i] += bp.P(Rand()) * Mathf.Exp(-i / (float)SR / 0.04f) * 1.2f; break; }
                case "flesh": for (int i = 0; i < SR * 0.18f; i++) { float t = i / (float)SR; d[i] += Mathf.Sin(2 * Mathf.PI * (90 - t * 200) * t) * Mathf.Exp(-t / 0.05f) + Rand() * 0.15f * Mathf.Exp(-t / 0.02f); } break;
                case "paper": AddClick(d, 0, 2200, 0.7f); break;
                case "glass": for (int k = 0; k < 8; k++) Modal(d, k * 0.012f + Mathf.Abs(Rand()) * 0.05f, new[] { 3000f + Rand() * 2000, 6000f + Rand() * 2000 }, new[] { 0.06f, 0.04f }, 0.4f); AddClick(d, 0, 2500, 1); break;
                case "clay": AddClick(d, 0, 1800, 1.4f); for (int k = 0; k < 5; k++) AddClick(d, 0.01f + k * 0.015f, 2500 + k * 300, 0.4f); break;
                case "water": { var lp = new OnePole(900); for (int i = 0; i < SR * 0.4f; i++) { float t = i / (float)SR; d[i] += lp.LP(Rand()) * Mathf.Exp(-t / 0.12f) * 2f; } break; }
                default: { var lp = new OnePole(700); for (int i = 0; i < SR * 0.25f; i++) { float t = i / (float)SR; d[i] += lp.LP(Rand()) * Mathf.Exp(-t / 0.05f) * 3f; } break; }
            }
            return d;
        }

        // ---------------------------------------------------------------- MENU MUSIC (loop)
        /// <summary>Dark cinematic loop: detuned saw pads over A minor, sub bass, a slow heartbeat kick and soft ticks.</summary>
        public static AudioClip MenuMusic() => Get("music_menu", BuildMusic, true);

        static float[] BuildMusic()
        {
            rng = new System.Random(77);
            float bar = 4.8f; int bars = 8; int n = (int)(SR * bar * bars) + SR / 4;
            var d = new float[n];
            // A minor – F – C – G, twice (second pass an octave-shimmer)
            float[][] chords = { new[] { 110f, 130.81f, 164.81f, 220f }, new[] { 87.31f, 110f, 130.81f, 174.61f }, new[] { 65.41f * 2, 82.41f * 2, 98f * 2, 130.81f * 2 }, new[] { 98f, 123.47f, 146.83f, 196f } };
            var lpPad = Biquad.LowPass(900f, 0.6f);
            for (int b = 0; b < bars; b++)
            {
                var ch = chords[b % 4];
                int s0 = (int)(b * bar * SR), len = (int)(bar * SR * 1.15f);
                for (int i = 0; i < len && s0 + i < n; i++)
                {
                    float t = i / (float)SR, env = Mathf.Min(1, t / 1.2f) * Mathf.Min(1, (bar * 1.15f - t) / 1.0f);
                    float v = 0;
                    foreach (var f in ch)
                        for (int k = -1; k <= 1; k++)
                        {
                            float ff = f * (1 + k * 0.004f);
                            v += (2 * ((ff * t) % 1f) - 1) * 0.12f;          // saw
                        }
                    v += Mathf.Sin(2 * Mathf.PI * ch[0] * 0.5f * t) * 0.55f;   // sub bass
                    if (b >= 4) v += Mathf.Sin(2 * Mathf.PI * ch[3] * 2 * t) * 0.06f * (0.5f + 0.5f * Mathf.Sin(t * 3f)); // shimmer
                    d[s0 + i] += v * Mathf.Max(0, env);
                }
            }
            for (int i = 0; i < n; i++) d[i] = lpPad.P(d[i]);
            // heartbeat kick every beat (1.2 s), ticks on off-beats
            float beat = bar / 4f;
            for (float t0 = 0; t0 < bar * bars; t0 += beat)
            {
                int s = (int)(t0 * SR);
                for (int i = 0; i < SR * 0.4f && s + i < n; i++) { float t = i / (float)SR; d[s + i] += Mathf.Sin(2 * Mathf.PI * (60 - 25 * t) * t) * Mathf.Exp(-t / 0.12f) * 0.9f; }
                int s2 = (int)((t0 + beat * 0.5f) * SR);
                var bp = Biquad.BandPass(7000, 2);
                for (int i = 0; i < SR * 0.04f && s2 + i < n; i++) d[s2 + i] += bp.P(Rand()) * Mathf.Exp(-i / (float)SR / 0.01f) * 0.25f;
            }
            return d;
        }

        // ---------------------------------------------------------------- AMBIENCE & ENGINES (loops)
        public static AudioClip Ambience(string kind) => Get("amb_" + kind, () => BuildAmb(kind), true);

        // brown noise: integrated white noise, a deep rumble instead of TV-static hiss
        static float brown;
        static float Brown() { brown = (brown + 0.02f * Rand()) / 1.02f; return brown * 3.5f; }

        static float[] BuildAmb(string kind)
        {
            rng = new System.Random(kind.GetHashCode());
            int n = SR * 12;
            var d = new float[n];
            var lp = new OnePole(400); var lp2 = new OnePole(120);
            switch (kind)
            {
                case "wind":
                {
                    var l1 = new OnePole(160); var l2 = new OnePole(220);
                    for (int i = 0; i < n; i++) { float t = i / (float)SR; float g = Mathf.PerlinNoise(t * 0.25f, 3); l2.Set(140 + 260 * g); d[i] = l2.LP(l1.LP(Brown())) * (0.25f + 0.75f * g * g); }
                    break;
                }
                case "forest":
                    for (int i = 0; i < n; i++) d[i] = lp2.LP(Brown()) * 0.25f;
                    for (int b = 0; b < 26; b++) Chirp(d, Mathf.Abs(Rand()) * 11f, 2500 + Mathf.Abs(Rand()) * 2500, 0.35f);
                    break;
                case "jungle":
                    for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = lp2.LP(Brown()) * 0.2f + Mathf.Sin(2 * Mathf.PI * 4700 * t) * 0.02f * (0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * 22 * t)) * Mathf.PerlinNoise(t * 0.5f, 7); }
                    for (int b = 0; b < 40; b++) Chirp(d, Mathf.Abs(Rand()) * 11f, 1500 + Mathf.Abs(Rand()) * 3500, 0.4f);
                    break;
                case "night":
                    for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = lp2.LP(Brown()) * 0.15f + Mathf.Sin(2 * Mathf.PI * 4200 * t) * 0.05f * Mathf.Max(0, Mathf.Sin(2 * Mathf.PI * 2.4f * t)) * (Mathf.Sin(2 * Mathf.PI * 40 * t) > 0 ? 1 : 0); }
                    break;
                case "city":
                {
                    var lp3 = new OnePole(180);
                    for (int i = 0; i < n; i++) { float t = i / (float)SR; d[i] = lp3.LP(Brown()) * (0.6f + 0.4f * Mathf.PerlinNoise(t * 0.2f, 5)); }
                    for (int c = 0; c < 4; c++) CarPass(d, 1 + c * 2.7f);
                    break;
                }
                case "heli":
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR; float ph = (t * 5.2f) % 1f;
                        d[i] = lp.LP(Rand()) * Mathf.Exp(-ph * 9f) * 1.6f + Mathf.Sin(2 * Mathf.PI * 21 * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 1120 * t) * 0.03f + Rand() * 0.05f;
                    }
                    break;
                case "engine":
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)SR; float f = 38 + 6 * Mathf.PerlinNoise(t * 0.4f, 2);
                        float saw = 2 * ((t * f) % 1f) - 1;
                        d[i] = lp.LP(saw * 0.8f + Rand() * 0.3f) + lp2.LP(Rand()) * 0.4f;
                    }
                    break;
                case "rooftop":
                {
                    var l1 = new OnePole(200);
                    for (int i = 0; i < n; i++) { float t = i / (float)SR; float g = Mathf.PerlinNoise(t * 0.3f, 9); lp.Set(150 + 250 * g); d[i] = lp.LP(l1.LP(Brown())) * (0.4f + 0.6f * g) + lp2.LP(Brown()) * 0.3f; }
                }
                    break;
            }
            return d;
        }

        static void Chirp(float[] d, float at, float f, float amp)
        {
            int s = (int)(at * SR); int len = (int)(SR * (0.05f + Mathf.Abs(Rand()) * 0.12f));
            int reps = 1 + rng.Next(4);
            for (int r = 0; r < reps; r++)
                for (int i = 0; i < len && s + i + r * len * 1.6f < d.Length; i++)
                {
                    float t = i / (float)len;
                    float fr = f * (1 + 0.35f * Mathf.Sin(t * Mathf.PI * (2 + r)));
                    d[s + i + (int)(r * len * 1.6f)] += Mathf.Sin(2 * Mathf.PI * fr * i / SR) * Mathf.Sin(Mathf.PI * t) * amp;
                }
        }

        static void CarPass(float[] d, float at)
        {
            int s = (int)(at * SR); int len = SR * 4; var lp = new OnePole(300);
            for (int i = 0; i < len && s + i < d.Length; i++)
            {
                float t = i / (float)len; float env = Mathf.Exp(-Mathf.Pow((t - 0.5f) * 4f, 2));
                d[s + i] += lp.LP(Brown()) * env * 1.2f;
            }
        }
    }
}
