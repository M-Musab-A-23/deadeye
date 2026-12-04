using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    /// <summary>
    /// Real recorded gunshots (The Free Firearm Sound Library, CC0) and which recording each weapon uses.
    /// Calibres the library doesn't cover are matched to the closest recording and pitched or thickened:
    /// a lower pitch and extra low-end read as a bigger cartridge.
    /// </summary>
    public static class GunshotSamples
    {
        public struct Rec
        {
            public string sample;   // Resources/Audio/Gunshots/{sample}_a|b
            public float pitch;     // playback rate: < 1 sounds bigger, > 1 sounds smaller and snappier
            public float thump;     // extra synthesised low-end for magnum and anti-materiel calibres (0..1)
            public Rec(string s, float p = 1f, float t = 0f) { sample = s; pitch = p; thump = t; }
        }

        static readonly Dictionary<string, Rec> byWeapon = new Dictionary<string, Rec>
        {
            // pistols
            ["glock17"] = new Rec("ppq9"), ["m9"] = new Rec("ppq9", 0.98f), ["m17"] = new Rec("ppq9", 1.01f), ["cz75"] = new Rec("ppq9", 0.99f),
            ["m1911"] = new Rec("colt1911"), ["usp45"] = new Rec("colt1911", 1.02f),
            ["fiveseven"] = new Rec("ppq9", 1.1f), ["ppk"] = new Rec("bersa380"),
            ["deagle"] = new Rec("sw642", 0.84f, 0.45f),
            // revolvers
            ["python"] = new Rec("sw642", 0.95f, 0.15f), ["rhino"] = new Rec("sw642", 0.97f, 0.1f), ["model29"] = new Rec("sw642", 0.87f, 0.4f),
            // machine pistols
            ["glock18"] = new Rec("ppq9", 1.02f), ["93r"] = new Rec("ppq9", 0.99f),
            // SMGs
            ["mp5"] = new Rec("m45smg"), ["uzi"] = new Rec("m45smg", 0.98f), ["mp7"] = new Rec("m45smg", 1.12f), ["p90"] = new Rec("m45smg", 1.1f),
            ["ump45"] = new Rec("m45smg", 0.92f), ["vector"] = new Rec("m45smg", 0.93f), ["thompson"] = new Rec("m45smg", 0.9f, 0.1f),
            ["ppsh"] = new Rec("ppsh"),
            // shotguns
            ["rem870"] = new Rec("model12"), ["m590"] = new Rec("nova12"), ["benellim4"] = new Rec("charlesdaly12"),
            ["spas12"] = new Rec("nova12", 0.97f), ["saiga12"] = new Rec("mossberg190"), ["coachgun"] = new Rec("charlesdaly12", 0.96f),
            // assault rifles
            ["m4a1"] = new Rec("ar15"), ["m16a4"] = new Rec("ar15", 0.98f), ["hk416"] = new Rec("ar15", 1.01f), ["scarl"] = new Rec("ar15", 0.99f),
            ["aug"] = new Rec("ar15", 1.02f), ["famas"] = new Rec("ar15", 1.03f), ["g36c"] = new Rec("ar15", 1.04f),
            ["ak47"] = new Rec("ak47"), ["galil"] = new Rec("sks"), ["ak74m"] = new Rec("ak47", 1.07f),
            // battle rifles
            ["fal"] = new Rec("springfield1917", 1.04f), ["g3"] = new Rec("springfield1917", 1.05f), ["m14"] = new Rec("springfield1917", 1.03f),
            ["scarh"] = new Rec("springfield1917", 1.04f), ["garand"] = new Rec("springfield1917"),
            // DMRs
            ["svd"] = new Rec("mosin", 1.02f), ["mk14"] = new Rec("tikka3006", 1.04f), ["m110"] = new Rec("tikka3006", 1.05f), ["g28"] = new Rec("tikka3006", 1.04f),
            // sniper rifles
            ["m24"] = new Rec("tikka3006", 1.03f), ["mosin"] = new Rec("mosin"), ["kar98k"] = new Rec("arisaka", 0.97f), ["enfield"] = new Rec("arisaka", 1.0f),
            ["awm"] = new Rec("tikka3006", 0.9f, 0.3f), ["trg42"] = new Rec("tikka3006", 0.9f, 0.3f), ["mrad"] = new Rec("tikka3006", 0.91f, 0.3f),
            ["m200"] = new Rec("mosin", 0.85f, 0.55f),
            // anti-materiel
            ["m82"] = new Rec("mosin", 0.78f, 0.9f), ["m95"] = new Rec("mosin", 0.77f, 0.95f), ["tac50"] = new Rec("mosin", 0.78f, 0.95f),
            // LMGs
            ["m249"] = new Rec("ar15", 0.99f), ["pkm"] = new Rec("mosin", 1.03f), ["m60"] = new Rec("springfield1917", 1.04f), ["rpk"] = new Rec("ak47", 1.06f),
            // hunting & rimfire
            ["1022"] = new Rec("rugermk3", 0.97f), ["marlin336"] = new Rec("marlin336"), ["model70"] = new Rec("tikka3006"), ["mini14"] = new Rec("ar15", 1.02f),
        };

        /// <summary>Fallback by sound class for weapons added later without a mapping.</summary>
        static Rec ByClass(string soundClass)
        {
            switch (soundClass)
            {
                case "rimfire": return new Rec("rugermk3");
                case "pistol": return new Rec("ppq9");
                case "pdw": return new Rec("m45smg", 1.1f);
                case "magnum": return new Rec("sw642", 0.9f, 0.3f);
                case "shotgun": return new Rec("nova12");
                case "intermediate": return new Rec("ar15");
                case "fullpower": return new Rec("tikka3006");
                case "magnumrifle": return new Rec("tikka3006", 0.9f, 0.3f);
                default: return new Rec("mosin", 0.78f, 0.9f);
            }
        }

        public static Rec For(WeaponDef w) => byWeapon.TryGetValue(w.id, out var r) ? r : ByClass(w.Cal.soundClass);

        static readonly Dictionary<string, float[]> pcm = new Dictionary<string, float[]>();

        /// <summary>Mono samples at SoundSynth.SR, or null if the recording isn't in the build.</summary>
        public static float[] Load(string sample, int variant)
        {
            string key = sample + (variant == 0 ? "_a" : "_b");
            if (pcm.TryGetValue(key, out var d)) return d;
            var clip = Resources.Load<AudioClip>("Audio/Gunshots/" + key);
            if (clip == null && variant != 0) return Load(sample, 0);
            if (clip == null) { pcm[key] = null; return null; }
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            var raw = new float[clip.samples * clip.channels];
            if (!clip.GetData(raw, 0)) { pcm[key] = null; return null; }
            var mono = new float[clip.samples];
            for (int i = 0; i < clip.samples; i++)
            {
                float s = 0; for (int c = 0; c < clip.channels; c++) s += raw[i * clip.channels + c];
                mono[i] = s / clip.channels;
            }
            d = clip.frequency == SoundSynth.SR ? mono : Resample(mono, clip.frequency / (float)SoundSynth.SR);
            pcm[key] = d;
            return d;
        }

        /// <summary>Linear resample: rate > 1 shortens (higher pitch), rate < 1 lengthens (lower pitch).</summary>
        public static float[] Resample(float[] src, float rate)
        {
            if (Mathf.Abs(rate - 1f) < 0.001f) return (float[])src.Clone();
            int n = Mathf.Max(1, (int)(src.Length / rate));
            var o = new float[n];
            for (int i = 0; i < n; i++)
            {
                float p = i * rate; int a = (int)p; float f = p - a;
                float x0 = a < src.Length ? src[a] : 0f, x1 = a + 1 < src.Length ? src[a + 1] : 0f;
                o[i] = x0 + (x1 - x0) * f;
            }
            return o;
        }
    }
}
