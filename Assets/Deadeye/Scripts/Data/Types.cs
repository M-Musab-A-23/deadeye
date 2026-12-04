using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Deadeye
{
    public enum WeaponCategory { Pistol, Revolver, MachinePistol, SMG, Shotgun, AssaultRifle, BattleRifle, DMR, Sniper, AntiMateriel, LMG, Hunting }
    public enum ActionType { Semi, Auto, Burst, Bolt, Pump, Lever, Revolver, Break }
    public enum FireMode { Semi, Burst, Auto }
    public enum AttachSlot { Optic, Muzzle, Barrel, Under, Stock, Mag, Ammo }
    public enum TargetType { Paper, Steel, Popper, Silhouette, Clay, Disc, Drone, Bird, Deer, Boar, Wolf, Rabbit, Wanted, Civilian, Vehicle }
    public enum TargetMotion { Static, Slide, Popup, Walk, Run, Fly, Thrown, Road, Float }
    public enum EnvironmentId { Range, Meridian, City, Jungle, Village, Desert, Mountain }
    public enum PlatformType { Standing, Bench, Prone, Rooftop, Tower, Helicopter, Vehicle }
    public enum TimeOfDay { Dawn, Day, Dusk, Night, Overcast }
    public enum ObjectiveType { Hits, Score, Hunt, Eliminate }

    public class CaliberDef
    {
        public string id, name, soundClass;
        public float massG, bc, refVel, refBarrelIn, k, powderG;
        public int pellets;
    }

    public class WeaponDef
    {
        public string id, name, caliber, kind, sights, furniture, stock, magType, guard, defaultOptic, description;
        public WeaponCategory category;
        public ActionType action;
        public FireMode[] modes;
        public int rpm, magSize, unlockLevel;
        public float reloadTime, reloadEmptyTime, massKg, lengthM, barrelIn, precisionMoa, adsTime, recoilMul, horizBias;
        public bool rail, threaded, under, bipodBuiltIn, tubeMag;
        public CaliberDef Cal => Db.Calibers[caliber];
        public bool IsScopedOnly => sights == "none";
    }

    public class AttachmentDef
    {
        public AttachSlot slot;
        public string id, name, reticle, mesh, description;
        public WeaponCategory[] appliesTo; // null = all
        public Dictionary<string, float> mods;
        public float M(string key, float def = 1f) => mods != null && mods.TryGetValue(key, out var v) ? v : def;
        public bool Has(string key) => mods != null && mods.ContainsKey(key);
    }

    public class TargetSpawn
    {
        public TargetType type;
        public int count;
        public float distMin, distMax, arcDeg, speed, height;
        public TargetMotion motion;
    }

    public class LevelDef
    {
        public int index, goal;
        public string name, briefing, recommended;
        public EnvironmentId environment;
        public PlatformType platform;
        public TimeOfDay time;
        public ObjectiveType objective;
        public float timeLimit, windMin, windMax;
        public WeaponCategory[] allowed;
        public TargetSpawn[] targets;
        public bool Allows(WeaponCategory c) => allowed == null || allowed.Contains(c);
    }

    public static partial class Db
    {
        public static readonly Dictionary<string, CaliberDef> Calibers = new Dictionary<string, CaliberDef>();
        public static readonly Dictionary<WeaponCategory, string> CategoryNames = new Dictionary<WeaponCategory, string>();
        public static readonly List<WeaponDef> Weapons = new List<WeaponDef>();
        public static readonly List<AttachmentDef> Attachments = new List<AttachmentDef>();
        public static readonly List<LevelDef> Levels = new List<LevelDef>();
        static bool filled;

        public static void Init()
        {
            if (filled) return;
            filled = true;
            FillGenerated();
        }

        public static WeaponDef Weapon(string id) { Init(); return Weapons.FirstOrDefault(w => w.id == id); }
        public static AttachmentDef Attachment(AttachSlot slot, string id) { Init(); return Attachments.FirstOrDefault(a => a.slot == slot && a.id == id); }

        public static IEnumerable<AttachmentDef> For(WeaponDef w, AttachSlot slot)
        {
            Init();
            foreach (var a in Attachments)
            {
                if (a.slot != slot) continue;
                if (a.appliesTo != null && !a.appliesTo.Contains(w.category)) continue;
                if (!Compatible(w, a)) continue;
                yield return a;
            }
        }

        // Physical compatibility rules (rails, threads, magazine type ...)
        public static bool Compatible(WeaponDef w, AttachmentDef a)
        {
            switch (a.slot)
            {
                case AttachSlot.Optic:
                    if (a.id == "iron") return !w.IsScopedOnly;
                    if (a.id == w.defaultOptic) return true;
                    if (a.id == "aug" || a.id == "pso1" || a.id == "pu") return false; // integrated optics only on their host
                    if (!w.rail) return false;
                    if (w.category == WeaponCategory.Pistol || w.category == WeaponCategory.Revolver || w.category == WeaponCategory.MachinePistol)
                        return a.id == "reddot" || a.id == "holo";
                    return true;
                case AttachSlot.Muzzle:
                    if (a.id == "none") return true;
                    if (w.category == WeaponCategory.Shotgun) return a.id.StartsWith("choke") || (a.id == "brake" && w.id == "saiga12");
                    if (a.id.StartsWith("choke")) return false;
                    return w.threaded;
                case AttachSlot.Under:
                    if (a.id == "none") return true;
                    if (a.id == "bipod" && w.bipodBuiltIn) return false;
                    if (!w.under) return false;
                    if ((w.category == WeaponCategory.Pistol || w.category == WeaponCategory.Revolver || w.category == WeaponCategory.MachinePistol) && a.id != "laser") return false;
                    return true;
                case AttachSlot.Mag:
                    if (a.id == "std") return true;
                    if (w.magType == "belt" || w.magType == "internal" || w.magType == "cylinder" || w.magType == "none" || w.magType == "top") return false;
                    if (w.tubeMag) return a.id == "ext";
                    return true;
                case AttachSlot.Stock:
                    if (a.id == "std") return true;
                    if (w.stock == "none" && a.id != "brace") return false;
                    if (a.id == "folded") return w.stock == "fold_skeleton" || w.stock == "tube" || w.stock == "wire";
                    return true;
                case AttachSlot.Ammo:
                    if (a.id == "subsonic") return w.Cal.refVel > 330f && w.Cal.pellets == 1 && w.caliber != "50bmg";
                    return true;
            }
            return true;
        }
    }

    /// <summary>A weapon + its chosen attachments, saved per weapon.</summary>
    [Serializable]
    public class Loadout
    {
        public string weaponId;
        public string optic = "iron", muzzle = "none", barrel = "std", under = "none", stock = "std", mag = "std", ammo = "fmj";

        public string Get(AttachSlot s)
        {
            switch (s)
            {
                case AttachSlot.Optic: return optic;
                case AttachSlot.Muzzle: return muzzle;
                case AttachSlot.Barrel: return barrel;
                case AttachSlot.Under: return under;
                case AttachSlot.Stock: return stock;
                case AttachSlot.Mag: return mag;
                default: return ammo;
            }
        }

        public void Set(AttachSlot s, string id)
        {
            switch (s)
            {
                case AttachSlot.Optic: optic = id; break;
                case AttachSlot.Muzzle: muzzle = id; break;
                case AttachSlot.Barrel: barrel = id; break;
                case AttachSlot.Under: under = id; break;
                case AttachSlot.Stock: stock = id; break;
                case AttachSlot.Mag: mag = id; break;
                default: ammo = id; break;
            }
        }

        public static Loadout Default(WeaponDef w)
        {
            var l = new Loadout { weaponId = w.id, optic = w.defaultOptic };
            if (w.category == WeaponCategory.Shotgun) l.muzzle = "choke_mod";
            if (Db.Attachment(AttachSlot.Optic, l.optic) == null || !Db.Compatible(w, Db.Attachment(AttachSlot.Optic, l.optic)))
                l.optic = w.IsScopedOnly ? "scope39" : "iron";
            return l;
        }

        public IEnumerable<AttachmentDef> All()
        {
            foreach (AttachSlot s in Enum.GetValues(typeof(AttachSlot)))
            {
                var a = Db.Attachment(s, Get(s));
                if (a != null) yield return a;
            }
        }
    }
}
