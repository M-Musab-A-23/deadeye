using System;
using UnityEngine;

namespace Deadeye
{
    /// <summary>
    /// Final, physically-derived performance of a weapon + loadout.
    /// Every attachment changes real quantities (barrel length → velocity, mass → recoil & sway, ...).
    /// </summary>
    public class WeaponStats
    {
        public WeaponDef def;
        public Loadout loadout;

        public float barrelIn, muzzleVelocity, bulletMassKg, bc, massKg, lengthM;
        public int pellets, magazine;
        public float spreadMoa, patternDeg, hipSpreadDeg;
        public float recoilImpulse, freeRecoilVel, kickDeg, kickHorizDeg, recoveryRate;
        public float adsTime, swayDeg, moveMul;
        public float reloadTime, reloadEmptyTime, cycleTime;
        public float loudnessDb, flash, heatDrift, penetration;
        public bool suppressed, subsonic, slug, bipod, thermal;
        public float magMin = 1f, magMax = 1f;
        public string reticle = "iron";
        public float sightHeight;

        public const float DragK = 3.2e-4f; // calibrated against G1 tables (see Ballistics)

        public WeaponStats(WeaponDef w, Loadout l)
        {
            def = w; loadout = l ?? Loadout.Default(w);
            var cal = w.Cal;
            var mods = loadout.All();

            float barrelMul = 1, vel = 1, spread = 1, choke = 1, recoil = 1, recV = 1, recH = 1, ads = 1, sway = 1, move = 1,
                  sound = 0, fl = 1, magCap = 1, rel = 1, bcm = 1, heat = 1, hip = 1, pen = 1, extraMass = 0, extraLen = 0;
            int pelletOverride = 0;
            foreach (var a in mods)
            {
                barrelMul *= a.M("barrelMul"); vel *= a.M("vel"); spread *= a.M("spread"); choke *= a.M("choke");
                recoil *= a.M("recoil"); recV *= a.M("recoilV"); recH *= a.M("recoilH"); ads *= a.M("ads");
                sway *= a.M("sway"); move *= a.M("move"); sound += a.M("sound", 0); fl *= a.M("flash");
                rel *= a.M("reload"); bcm *= a.M("bc"); heat *= a.M("heat"); hip *= a.M("hipSpread"); pen *= a.M("penetration");
                extraMass += a.M("weight", 0); extraLen += a.M("length", 0);
                if (a.Has("magCap")) magCap *= a.M("magCap");
                if (a.Has("pellets")) pelletOverride = (int)a.M("pellets");
                if (a.Has("subsonic")) subsonic = true;
                if (a.Has("slug")) slug = true;
                if (a.Has("bipod")) bipod = true;
                if (a.Has("thermal")) thermal = true;
                if (a.slot == AttachSlot.Muzzle && a.id.StartsWith("supp")) suppressed = true;
                if (a.slot == AttachSlot.Optic)
                {
                    reticle = string.IsNullOrEmpty(a.reticle) ? "iron" : a.reticle;
                    magMin = a.M("mag", 1f); magMax = Mathf.Max(magMin, a.M("magMax", magMin));
                }
            }
            if (w.bipodBuiltIn) bipod = true;

            // --- Barrel & interior ballistics ---
            barrelIn = w.barrelIn * barrelMul;
            float v = cal.refVel * Mathf.Pow(Mathf.Max(1f, barrelIn) / cal.refBarrelIn, cal.k) * vel;
            bulletMassKg = cal.massG / 1000f;
            bc = cal.bc * bcm;
            pellets = cal.pellets;
            if (slug) { pellets = 1; bulletMassKg = 0.028f; bc = 0.10f; v *= 1.1f; }
            if (pelletOverride > 0) { pellets = pelletOverride; bulletMassKg = 0.00008f * 9f; }
            if (subsonic) { v = Mathf.Min(v, 310f); bulletMassKg *= cal.refVel > 600 ? 1.8f : 1.25f; bc *= 1.25f; }
            muzzleVelocity = v;
            penetration = pen * (bulletMassKg * v * v * 0.5f) / 1500f;

            // --- Mass & length ---
            massKg = Mathf.Max(0.4f, w.massKg + extraMass + (barrelMul - 1f) * 0.9f * Mathf.Clamp(w.barrelIn / 20f, 0.2f, 1.5f));
            lengthM = w.lengthM + extraLen + (barrelIn - w.barrelIn) * 0.0254f;

            // --- Precision ---
            float heatBase = 1f;
            spreadMoa = w.precisionMoa * spread * heatBase;
            if (barrelIn < w.barrelIn) spreadMoa *= 1f + (w.barrelIn - barrelIn) / w.barrelIn * 0.4f; // shorter sight radius & harmonics
            patternDeg = (pellets > 1 || w.category == WeaponCategory.Shotgun) && !slug ? 1.4f * choke : 0f;
            heatDrift = 0.04f * heat; // MOA per shot fired in quick succession

            hipSpreadDeg = HipBase(w.category) * hip;

            // --- Recoil: momentum conservation, powder gas jet ~1750 m/s ---
            float powder = cal.powderG / 1000f * (slug ? 1.15f : 1f) * (subsonic ? 0.6f : 1f);
            recoilImpulse = bulletMassKg * pellets * v + powder * 1750f;
            freeRecoilVel = recoilImpulse / massKg;
            float stockFactor = (w.stock == "none" && (w.category == WeaponCategory.Pistol || w.category == WeaponCategory.Revolver || w.category == WeaponCategory.MachinePistol)) ? 0.9f : 1f;
            kickDeg = 0.55f * freeRecoilVel * w.recoilMul * recoil * recV * stockFactor;
            kickHorizDeg = kickDeg * (0.18f + w.horizBias * 0.5f) * recH / Mathf.Max(0.3f, recV);
            recoveryRate = Mathf.Lerp(6f, 12f, Mathf.InverseLerp(1f, 8f, massKg));

            // --- Handling ---
            adsTime = w.adsTime * ads * Mathf.Lerp(0.95f, 1.08f, Mathf.InverseLerp(w.massKg, w.massKg + 1.5f, massKg));
            float massSteady = Mathf.Lerp(1.15f, 0.55f, Mathf.InverseLerp(0.6f, 12f, massKg));
            swayDeg = 0.32f * massSteady * sway * CategorySway(w.category);
            moveMul = move * Mathf.Lerp(1.05f, 0.82f, Mathf.InverseLerp(1f, 14f, massKg));

            // --- Feeding & cycling ---
            magazine = Mathf.Max(1, Mathf.RoundToInt(w.magSize * Mathf.Min(magCap, w.tubeMag ? 1.5f : 4f)));
            if (w.magType == "drum" && magCap > 1) magazine = Mathf.Min(magazine, 100);
            reloadTime = w.reloadTime * rel;
            reloadEmptyTime = w.reloadEmptyTime * rel;
            cycleTime = CycleTime(w);

            // --- Signature ---
            loudnessDb = BaseLoudness(cal.soundClass) + sound + (barrelIn < w.barrelIn ? 2f : 0f) - (subsonic ? 6f : 0f);
            flash = Mathf.Clamp01(0.6f * fl * (barrelIn < cal.refBarrelIn ? 1.3f : 1f));

            // Sight height above bore — optics sit higher than irons.
            sightHeight = SightHeight(w, reticle);
        }

        static float HipBase(WeaponCategory c)
        {
            switch (c)
            {
                case WeaponCategory.Pistol: case WeaponCategory.Revolver: return 1.6f;
                case WeaponCategory.MachinePistol: return 2.0f;
                case WeaponCategory.SMG: return 2.2f;
                case WeaponCategory.Shotgun: return 2.6f;
                case WeaponCategory.LMG: return 4.5f;
                case WeaponCategory.Sniper: case WeaponCategory.AntiMateriel: return 6f;
                default: return 3.2f;
            }
        }

        static float CategorySway(WeaponCategory c)
        {
            switch (c)
            {
                case WeaponCategory.Pistol: case WeaponCategory.Revolver: case WeaponCategory.MachinePistol: return 1.35f;
                case WeaponCategory.Sniper: case WeaponCategory.AntiMateriel: return 0.9f;
                default: return 1f;
            }
        }

        static float CycleTime(WeaponDef w)
        {
            switch (w.action)
            {
                case ActionType.Bolt: return w.category == WeaponCategory.AntiMateriel ? 1.5f : (w.id == "enfield" ? 0.75f : 1.05f);
                case ActionType.Pump: return 0.55f;
                case ActionType.Lever: return 0.6f;
                case ActionType.Revolver: return 0.28f;
                case ActionType.Break: return 0.18f;
                default: return w.rpm > 0 ? 60f / w.rpm : 0.12f;
            }
        }

        static float BaseLoudness(string sc)
        {
            switch (sc)
            {
                case "rimfire": return 140f;
                case "pistol": return 158f;
                case "pdw": return 160f;
                case "magnum": return 165f;
                case "shotgun": return 160f;
                case "intermediate": return 162f;
                case "fullpower": return 166f;
                case "magnumrifle": return 170f;
                default: return 175f;
            }
        }

        static float SightHeight(WeaponDef w, string reticle)
        {
            bool handgun = w.category == WeaponCategory.Pistol || w.category == WeaponCategory.Revolver || w.category == WeaponCategory.MachinePistol;
            if (handgun) return reticle == "iron" ? 0.018f : 0.035f;
            if (reticle == "iron") return w.sights == "ak" || w.sights == "bead" || w.sights == "peep" ? 0.035f : 0.065f;
            if (reticle == "dot" || reticle == "holo" || reticle == "ring") return 0.065f;
            return 0.055f;
        }

        // ---------------- Derived display metrics (0..1) ----------------
        public float EnergyAt(float meters)
        {
            float v = Ballistics.VelocityAt(muzzleVelocity, bc, meters);
            return 0.5f * bulletMassKg * pellets * v * v;
        }

        public float EffectiveRange()
        {
            // distance where energy falls under a humane-hunting/steel threshold or drop exceeds 2.5 m
            float thr = pellets > 1 ? 90f : 300f;
            float r = 25;
            for (; r < 2500; r += 25)
            {
                if (EnergyAt(r) < thr) break;
                if (pellets > 1 && r > 55) break;
                if (Ballistics.DropAt(muzzleVelocity, bc, r) > 2.5f + spreadMoa * 0.05f) break;
                if (r > 120 && (def.category == WeaponCategory.Pistol || def.category == WeaponCategory.Revolver || def.category == WeaponCategory.MachinePistol)) break;
                if (r > 250 && (def.category == WeaponCategory.SMG)) break;
            }
            return r;
        }

        public float Rate => def.action == ActionType.Auto || def.action == ActionType.Burst ? def.rpm : 60f / Mathf.Max(0.1f, Mathf.Max(cycleTime, 0.16f));

        public (string, float, string)[] Bars()
        {
            return new (string, float, string)[]
            {
                ("Muzzle velocity", Mathf.InverseLerp(200, 1000, muzzleVelocity), $"{muzzleVelocity:0} m/s"),
                ("Energy @100 m", Mathf.Clamp01(Mathf.Log10(Mathf.Max(10, EnergyAt(100))) / 4.3f), $"{EnergyAt(100):0} J"),
                ("Effective range", Mathf.InverseLerp(0, 2000, EffectiveRange()), $"{EffectiveRange():0} m"),
                ("Precision", 1f - Mathf.InverseLerp(0.3f, 6f, pellets > 1 && !slug ? 6f : spreadMoa), pellets > 1 && !slug ? $"pattern {patternDeg * 17.45f:0} cm @10m" : $"{spreadMoa:0.0} MOA"),
                ("Recoil control", 1f - Mathf.InverseLerp(0.2f, 4.5f, kickDeg), $"{kickDeg:0.00}° / shot"),
                ("Stability", 1f - Mathf.InverseLerp(0.15f, 1.0f, swayDeg), $"{swayDeg:0.00}° sway"),
                ("Handling (ADS)", 1f - Mathf.InverseLerp(0.15f, 0.6f, adsTime), $"{adsTime:0.00} s"),
                ("Mobility", Mathf.InverseLerp(0.75f, 1.08f, moveMul), $"{massKg:0.0} kg"),
                ("Fire rate", Mathf.InverseLerp(0, 1200, Rate), $"{Rate:0} rpm"),
                ("Capacity", Mathf.InverseLerp(1, 100, magazine), $"{magazine} rds"),
                ("Loudness", Mathf.InverseLerp(120, 180, loudnessDb), $"{loudnessDb:0} dB"),
            };
        }
    }
}
