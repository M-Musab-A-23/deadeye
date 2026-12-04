using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Deadeye
{
    /// <summary>All menus: main, campaign, briefing/loadout, armory, free range, settings, pause, results.
    /// Every screen is laid out in fractions of the screen, so it fills any resolution, and rendered in 3D.</summary>
    public class GameUI : MonoBehaviour
    {
        public static GameUI I;
        public static bool Blocking => I != null && I.screen != null;
        RectTransform canvas, screen;
        AudioSource music; float musicTarget;
        Action backAction; int screenFrame;
        GunPreview preview;

        enum Bd { Scene, Dim, Solid }

        public static void Music(bool on) { if (I) I.musicTarget = on ? 0.38f : 0f; }

        void LateUpdate()
        {
            if (music == null) { music = gameObject.AddComponent<AudioSource>(); music.clip = SoundSynth.MenuMusic(); music.loop = true; music.volume = 0; music.ignoreListenerPause = true; music.Play(); }
            music.volume = Mathf.MoveTowards(music.volume, musicTarget, Time.unscaledDeltaTime * 0.4f);
        }

        public static void Init()
        {
            if (I) return;
            var go = new GameObject("GameUI"); DontDestroyOnLoad(go);
            I = go.AddComponent<GameUI>();
            I.canvas = UIKit.Canvas("MenuCanvas", 50, true); I.canvas.SetParent(go.transform, false);
        }

        public static void SetCursor(bool free)
        {
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        RectTransform NewScreen(Bd bd = Bd.Scene)
        {
            Close();
            UIKit.ResetStagger();
            backAction = null; screenFrame = Time.frameCount;
            screen = UIKit.Rect(canvas, "screen"); screen.Fill();
            var dark = new Color(0.008f, 0.01f, 0.013f, 1f);
            if (bd == Bd.Solid) UIKit.Image(screen, UIKit.Bg, "bg").rectTransform.Fill();
            else
            {
                var tint = UIKit.Image(screen, new Color(dark.r, dark.g, dark.b, bd == Bd.Dim ? 0.74f : 0.38f), "tint"); tint.rectTransform.Fill();
                var left = UIKit.Image(screen, new Color(dark.r, dark.g, dark.b, 0.88f), "gradL"); left.sprite = UIKit.GradH; left.raycastTarget = false; left.rectTransform.Frac(0, 0, 0.72f, 1);
                var bottom = UIKit.Image(screen, new Color(dark.r, dark.g, dark.b, 0.75f), "gradB"); bottom.sprite = UIKit.GradV; bottom.raycastTarget = false; bottom.rectTransform.Frac(0, 0, 1, 0.38f);
                var top = UIKit.Image(screen, new Color(dark.r, dark.g, dark.b, 0.6f), "gradT"); top.sprite = UIKit.GradV; top.raycastTarget = false; top.rectTransform.Frac(0, 0.72f, 1, 1); top.rectTransform.localScale = new Vector3(1, -1, 1);
            }
            var stage = UIKit.Rect(screen, "stage"); stage.Fill();
            stage.gameObject.AddComponent<Stage3D>();
            SetCursor(true);
            return stage;
        }

        public void Close()
        {
            if (preview) { Destroy(preview.gameObject); preview = null; }
            if (screen) Destroy(screen.gameObject);
            screen = null; backAction = null;
        }

        void Update()
        {
            if (screen && Input.GetKeyDown(KeyCode.Escape) && Time.frameCount != screenFrame && backAction != null)
            {
                AudioFX.Play2D(SoundSynth.Mech("ui"), 0.6f);
                var a = backAction; a();
            }
        }

        static RectTransform R(Component c) => (RectTransform)c.transform;

        static void Header(RectTransform s, string title, string sub, Action back)
        {
            var t = UIKit.Title3D(s, title, 66, TextAnchor.LowerLeft, 6, 3.2f); t.Frac(0.035f, 0.852f, 0.8f, 0.97f);
            var line = UIKit.Image(s, UIKit.Accent, "line"); line.sprite = UIKit.GradH; line.raycastTarget = false;
            line.rectTransform.Place(new Vector2(0.035f, 0.846f), new Vector2(0.42f, 0.846f), new Vector2(0, -1.5f), new Vector2(0, 1.5f));
            var st = UIKit.Label(s, sub, 20, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true); st.rectTransform.Frac(0.036f, 0.79f, 0.82f, 0.838f);
            if (back != null)
            {
                var b = UIKit.Button(s, "◄   BACK", back, false, 22); R(b).Frac(0.855f, 0.875f, 0.965f, 0.95f);
                I.backAction = back;
            }
        }

        static Text Caption(Transform p, string s, float x0, float y0, float x1, float y1, int size = 15, Color? c = null, TextAnchor a = TextAnchor.MiddleLeft)
        {
            var t = UIKit.Label(p, s, size, c ?? UIKit.AccentHi, a, FontStyle.Bold, true); t.rectTransform.Frac(x0, y0, x1, y1); return t;
        }

        static string Nice(PlatformType p) => p == PlatformType.Standing ? "On foot" : p == PlatformType.Vehicle ? "Moving vehicle" : p == PlatformType.Bench ? "Bench rest" : p.ToString();

        static Color EnvColor(EnvironmentId e)
        {
            switch (e)
            {
                case EnvironmentId.Range: return new Color(0.75f, 0.77f, 0.8f);
                case EnvironmentId.Meridian: return new Color(0.62f, 0.45f, 0.95f);
                case EnvironmentId.City: return new Color(0.3f, 0.6f, 1f);
                case EnvironmentId.Jungle: return new Color(0.3f, 0.85f, 0.4f);
                case EnvironmentId.Village: return new Color(0.95f, 0.6f, 0.25f);
                case EnvironmentId.Desert: return new Color(0.95f, 0.8f, 0.45f);
                default: return new Color(0.6f, 0.85f, 1f);
            }
        }

        // ============================================================ MAIN MENU
        public static void MainMenu()
        {
            Init();
            Music(true);
            var s = I.NewScreen();
            var d = GameState.D;
            var title = UIKit.Title3D(s, "DEADEYE", 156, TextAnchor.LowerLeft, 9, 5f); title.Frac(0.038f, 0.735f, 0.7f, 0.965f);
            Caption(s, "PRECISION   ·   FOCUS   ·   MASTERY", 0.042f, 0.69f, 0.6f, 0.735f, 24);
            var sub = UIKit.Label(s, $"{Db.Weapons.Count} real-world weapons  ·  {Db.Levels.Count} levels  ·  real ballistics, wind and recoil", 19, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            sub.rectTransform.Frac(0.042f, 0.655f, 0.6f, 0.69f);

            var v = UIKit.VList(s, 14, 0, TextAnchor.UpperLeft, true); v.Frac(0.04f, 0.17f, 0.37f, 0.635f);
            int unlockedW = Db.Weapons.Count(GameState.WeaponUnlocked);
            UIKit.Tile(v, "CAMPAIGN", $"{Db.Levels.Count} missions in 7 environments. Clear them to unlock weapons.", Campaign, true, "01");
            UIKit.Tile(v, "FREE RANGE", "Any weapon, target, distance and wind. No clock.", FreeRange, false, "02");
            UIKit.Tile(v, "ARMORY", $"{unlockedW} of {Db.Weapons.Count} guns ready  ·  parts that change real ballistics", () => Armory(Db.Weapon(d.lastWeapon) ?? Db.Weapons[0], null, MainMenu), false, "03");
            UIKit.Tile(v, "OPERATORS", $"Choose who carries the rifle  ·  {Settings.Operator} selected", Operators, false, "04");
            UIKit.Tile(v, "SETTINGS", "Controls, graphics, audio and practice unlocks", () => SettingsScreen(MainMenu), false, "05");
            UIKit.Tile(v, "QUIT", "Leave the range", Application.Quit, false, "06");

            var hint = UIKit.Label(s, "Every category has a starter gun. Clear levels for more, or switch on <color=#F0F0F0>Unlock all</color> in Settings.", 16, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true);
            hint.rectTransform.Frac(0.042f, 0.06f, 0.37f, 0.15f);

            var opT = Caption(s, "OPERATOR", 0.6f, 0.215f, 0.965f, 0.245f, 15, UIKit.AccentHi, TextAnchor.MiddleRight);
            var opN = UIKit.Title3D(s, Settings.Operator.ToUpper(), 54, TextAnchor.MiddleRight, 5, 3f); opN.Frac(0.6f, 0.16f, 0.965f, 0.22f);

            var row = UIKit.HList(s, 16); row.Frac(0.41f, 0.04f, 0.965f, 0.145f);
            UIKit.StatCard(row, $"{d.unlocked}/{Db.Levels.Count}", "Levels cleared");
            UIKit.StatCard(row, $"{d.stars.Sum()}/{Db.Levels.Count * 3}", "Stars", UIKit.Gold);
            UIKit.StatCard(row, $"{unlockedW}/{Db.Weapons.Count}", "Weapons");
            UIKit.StatCard(row, $"{d.longestHit:0} m", "Longest hit", UIKit.AccentHi);
        }

        // ============================================================ OPERATORS
        public static void Operators()
        {
            var s = I.NewScreen();
            Header(s, "OPERATORS", "Choose who carries the rifle. Your operator appears in third person in every level (press V in game).", MainMenu);
            var v = UIKit.VList(s, 14, 0, TextAnchor.UpperLeft, true); v.Frac(0.035f, 0.05f, 0.42f, 0.77f);
            for (int i = 0; i < CharacterRig.Names.Length; i++)
            {
                string n = CharacterRig.Names[i]; string bio = CharacterRig.Bios[i];
                bool sel = Settings.Operator == n;
                var c = UIKit.Tile(v, n.ToUpper(), bio, () => { Settings.Operator = n; MenuBackdrop.Refresh(); Operators(); }, sel, $"0{i + 1}");
                c.selected = sel;
            }
            UIKit.Switch(v, "Third-person camera", "See your operator in game. Press V to switch any time.", Settings.ThirdPerson, x => Settings.ThirdPerson = x);
            Caption(s, "SELECTED OPERATOR", 0.5f, 0.235f, 0.965f, 0.27f, 16, UIKit.AccentHi, TextAnchor.MiddleRight);
            var nm = UIKit.Title3D(s, Settings.Operator.ToUpper(), 110, TextAnchor.MiddleRight, 8, 4.5f); nm.Frac(0.45f, 0.1f, 0.965f, 0.235f);
        }

        // ============================================================ CAMPAIGN
        public static void Campaign()
        {
            var s = I.NewScreen();
            var d = GameState.D;
            Header(s, "CAMPAIGN", $"{d.unlocked}/{Db.Levels.Count} cleared  ·  {d.stars.Sum()}/{Db.Levels.Count * 3} stars  ·  clear a level to unlock the next one and new weapons.", MainMenu);
            var ua = UIKit.Switch(s, "Practice: unlock all", null, Settings.UnlockAll, b => { Settings.UnlockAll = b; Campaign(); });
            R(ua).Frac(0.635f, 0.875f, 0.84f, 0.95f);
            var grid = UIKit.Area(s, 0.035f, 0.035f, 0.965f, 0.775f);
            int cols = 6, rows = Mathf.CeilToInt(Db.Levels.Count / (float)cols);
            foreach (var l in Db.Levels)
            {
                bool open = GameState.LevelUnlocked(l.index);
                int c = l.index % cols, r = l.index / cols;
                var card = UIKit.Card(grid, open ? UIKit.Panel2 : UIKit.Locked, open, "lvl");
                R(card).Frac(c / (float)cols, 1 - (r + 1) / (float)rows, (c + 1) / (float)cols, 1 - r / (float)rows, 7);
                var lvl = l;
                if (open) { var b = card.gameObject.AddComponent<Button>(); b.targetGraphic = card.fillImg; var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav; b.onClick.AddListener(() => { AudioFX.Play2D(SoundSynth.Mech("ui"), 0.7f); Briefing(lvl); }); }
                var strip = UIKit.Sliced(card.content, UIKit.RoundS, open ? EnvColor(l.environment) : new Color(1, 1, 1, 0.08f), "env"); strip.pixelsPerUnitMultiplier = 6f;
                strip.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(7, 16), new Vector2(12, -16));
                var n = UIKit.Label(card.content, $"{l.index + 1:00}", 34, open ? UIKit.AccentHi : UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Bold, true); n.rectTransform.Frac(0.08f, 0.5f, 0.5f, 0.93f);
                var st = UIKit.StarRow(card.content, d.stars[l.index], 20); st.anchorMin = st.anchorMax = new Vector2(1, 1); st.pivot = new Vector2(1, 1); st.anchoredPosition = new Vector2(-12, -14); st.sizeDelta = new Vector2(72, 20);
                var t = UIKit.Label(card.content, l.name.ToUpper(), 19, open ? UIKit.TextC : UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold, true); t.rectTransform.Frac(0.08f, 0.28f, 0.96f, 0.54f);
                var i = UIKit.Label(card.content, open ? $"{l.environment}  ·  {Nice(l.platform)}  ·  {HUD.ObjText(l)}" : $"LOCKED  ·  clear level {l.index}", 14, UIKit.Muted, TextAnchor.UpperLeft, FontStyle.Normal, true); i.rectTransform.Frac(0.08f, 0.05f, 0.96f, 0.28f);
            }
        }

        // ============================================================ shared weapon widgets
        static Card3D WeaponButton(Transform parent, WeaponDef w, bool unlocked, bool selected, Action onClick, int size = 18)
        {
            var c = UIKit.Card(parent, unlocked ? UIKit.Panel2 : UIKit.Locked, unlocked, "wpn");
            c.selected = selected;
            if (unlocked) { var b = c.gameObject.AddComponent<Button>(); b.targetGraphic = c.fillImg; var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav; b.onClick.AddListener(() => { AudioFX.Play2D(SoundSynth.Mech("ui"), 0.7f); onClick(); }); }
            var t = UIKit.Label(c.content, w.name, size, unlocked ? UIKit.TextC : UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold, true); t.rectTransform.Frac(0, 0, unlocked ? 0.97f : 0.74f, 1); t.rectTransform.offsetMin += new Vector2(16, 0);
            if (!unlocked) { var l = UIKit.Label(c.content, $"LVL {w.unlockLevel}", 13, UIKit.Muted, TextAnchor.MiddleRight, FontStyle.Bold); l.rectTransform.Frac(0.72f, 0, 0.95f, 1); }
            UIKit.Size(c, 46);
            return c;
        }

        static void WeaponGrid(RectTransform list, IEnumerable<WeaponCategory> cats, WeaponDef sel, Action<WeaponDef> onPick, Dictionary<WeaponDef, Card3D> map, int cols = 2)
        {
            foreach (var cat in cats)
            {
                var ws = Db.Weapons.Where(w => w.category == cat).ToList();
                if (ws.Count == 0) continue;
                UIKit.Size(UIKit.Label(list, Db.CategoryNames[cat].ToUpper(), 15, UIKit.AccentHi, TextAnchor.LowerLeft, FontStyle.Bold), 30);
                for (int i = 0; i < ws.Count; i += cols)
                {
                    var row = UIKit.HList(list, 10); UIKit.Size(row, 46);
                    for (int j = 0; j < cols; j++)
                    {
                        if (i + j >= ws.Count) { UIKit.Rect(row, "pad"); continue; }
                        var w = ws[i + j];
                        var c = WeaponButton(row, w, GameState.WeaponUnlocked(w), w == sel, () => onPick(w));
                        if (map != null) map[w] = c;
                    }
                }
            }
        }

        // ============================================================ BRIEFING (pick weapon)
        public static void Briefing(LevelDef l)
        {
            var s = I.NewScreen();
            Header(s, l.name.ToUpper(), $"Level {l.index + 1}  ·  {l.environment}  ·  {l.time}  ·  {Nice(l.platform)}  ·  Wind {l.windMin:0}-{l.windMax:0} m/s", Campaign);

            var mission = UIKit.Card(s, UIKit.Panel, false, "mission"); R(mission).Frac(0.035f, 0.585f, 0.52f, 0.775f);
            Caption(mission.content, "MISSION", 0.04f, 0.74f, 0.96f, 0.92f);
            var bt = UIKit.Label(mission.content, l.briefing, 21, UIKit.TextC, TextAnchor.UpperLeft, FontStyle.Normal, true); bt.rectTransform.Frac(0.04f, 0.3f, 0.96f, 0.74f);
            Caption(mission.content, $"Objective: {HUD.ObjText(l)} in {l.timeLimit:0} s" + (string.IsNullOrEmpty(l.recommended) ? "" : $"   ·   Recommended: {l.recommended}"), 0.04f, 0.07f, 0.96f, 0.3f, 17, UIKit.Gold);

            Caption(s, "CHOOSE YOUR WEAPON" + (l.allowed != null ? "   ·   allowed: " + string.Join(", ", l.allowed.Select(c => Db.CategoryNames[c])) : ""), 0.037f, 0.535f, 0.52f, 0.57f, 16);
            var listCard = UIKit.Card(s, UIKit.Panel, false, "list"); R(listCard).Frac(0.035f, 0.035f, 0.52f, 0.53f);
            var listArea = UIKit.Rect(listCard.content, "la"); listArea.Fill(12);
            var list = UIKit.Scroll(listArea, 8);

            var det = UIKit.Card(s, UIKit.Panel, false, "detail"); R(det).Frac(0.54f, 0.035f, 0.965f, 0.775f);
            var pv = UIKit.Area(det.content, 0, 0.56f, 1, 1, "pv");
            var dyn = UIKit.Area(det.content, 0, 0, 1, 0.56f, "dyn");
            var map = new Dictionary<WeaponDef, Card3D>();
            Action<WeaponDef> select = null;
            select = w =>
            {
                GameState.D.lastWeapon = w.id;
                foreach (var kv in map) kv.Value.selected = kv.Key == w;
                foreach (Transform c in dyn) Destroy(c.gameObject);
                var lo = GameState.LoadoutFor(w); var st = new WeaponStats(w, lo);
                if (!I.preview) I.preview = GunPreview.Create(pv, st); else I.preview.Rebuild(st);
                var nm = UIKit.Label(dyn, w.name.ToUpper(), 36, UIKit.TextC, TextAnchor.MiddleLeft, FontStyle.Bold, true); nm.rectTransform.Frac(0.05f, 0.86f, 0.95f, 1f);
                var meta = UIKit.Label(dyn, $"{Db.CategoryNames[w.category]}  ·  {w.Cal.name}  ·  {w.action}  ·  {w.massKg:0.0} kg", 17, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true); meta.rectTransform.Frac(0.05f, 0.78f, 0.95f, 0.86f);
                var bars = UIKit.VList(dyn, 2); bars.Frac(0.05f, 0.25f, 0.95f, 0.77f);
                foreach (var bar in st.Bars().Take(7)) UIKit.StatBar(bars, bar.Item1, bar.Item2, bar.Item3);
                var row = UIKit.HList(dyn, 14); row.Frac(0.04f, 0.04f, 0.96f, 0.21f);
                UIKit.Button(row, "CUSTOMIZE", () => Armory(w, l, () => Briefing(l)), false, 22);
                UIKit.Button(row, "DEPLOY   ►", () => Launch(l, w, GameState.LoadoutFor(w), false), true, 26);
            };
            var last = Db.Weapon(GameState.D.lastWeapon);
            WeaponDef first = null;
            foreach (var w in Db.Weapons)
                if (l.Allows(w.category) && GameState.WeaponUnlocked(w) && (first == null || w == last || (w.name == l.recommended && first != last))) first = w;
            WeaponGrid(list, Enum.GetValues(typeof(WeaponCategory)).Cast<WeaponCategory>().Where(l.Allows), first, w => select(w), map);
            if (first != null) select(first);
            else { var nt = UIKit.Label(dyn, "No unlocked weapon fits this level yet.", 24, UIKit.AccentHi, TextAnchor.MiddleCenter); nt.rectTransform.Fill(); }
        }

        // ============================================================ ARMORY
        public static void Armory(WeaponDef w, LevelDef forLevel, Action back)
        {
            var s = I.NewScreen();
            Header(s, "ARMORY", "Every part changes how the gun behaves: velocity, drop, recoil, sway, handling and sound.", back);
            if (!GameState.WeaponUnlocked(w)) w = Db.Weapons.First(GameState.WeaponUnlocked);

            var listCard = UIKit.Card(s, UIKit.Panel, false, "list"); R(listCard).Frac(0.035f, 0.035f, 0.245f, 0.775f);
            var la = UIKit.Rect(listCard.content, "la"); la.Fill(10);
            var list = UIKit.Scroll(la, 6);
            var ww = w;
            WeaponGrid(list, Enum.GetValues(typeof(WeaponCategory)).Cast<WeaponCategory>(), w, x => Armory(x, forLevel, back), null, 1);

            var lo = GameState.LoadoutFor(w);
            var baseStats = new WeaponStats(w, Loadout.Default(w));

            var pvCard = UIKit.Card(s, UIKit.Panel, false, "preview"); R(pvCard).Frac(0.26f, 0.37f, 0.715f, 0.775f);
            var pv = UIKit.Area(pvCard.content, 0, 0.12f, 1, 0.86f, "pv");
            I.preview = GunPreview.Create(pv, new WeaponStats(w, lo));
            var nm = UIKit.Label(pvCard.content, w.name.ToUpper(), 34, UIKit.TextC, TextAnchor.MiddleLeft, FontStyle.Bold, true); nm.rectTransform.Frac(0.035f, 0.85f, 0.97f, 0.97f);
            var meta = UIKit.Label(pvCard.content, $"{Db.CategoryNames[w.category]}  ·  {w.Cal.name}  ·  {w.action}  ·  {w.barrelIn:0.#}\" barrel  ·  {w.massKg:0.0} kg", 16, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            meta.rectTransform.Frac(0.035f, 0.02f, 0.97f, 0.12f);

            var statsCard = UIKit.Card(s, UIKit.Panel, false, "stats"); R(statsCard).Frac(0.73f, 0.035f, 0.965f, 0.775f);
            var stv = UIKit.VList(statsCard.content, 2); stv.Frac(0.06f, 0.4f, 0.94f, 0.975f);
            var drop = UIKit.VList(statsCard.content, 1); drop.Frac(0.06f, 0.16f, 0.94f, 0.39f);
            var btns = UIKit.HList(statsCard.content, 10); btns.Frac(0.05f, 0.03f, 0.95f, 0.135f);
            UIKit.Button(btns, "RESET", () => { var d = Loadout.Default(ww); foreach (AttachSlot q in Enum.GetValues(typeof(AttachSlot))) lo.Set(q, d.Get(q)); GameState.Save(); Armory(ww, forLevel, back); }, false, 20);
            if (forLevel != null) UIKit.Button(btns, "DEPLOY  ►", () => Launch(forLevel, ww, lo, false), true, 22);

            Action refresh = () =>
            {
                foreach (Transform c in stv) Destroy(c.gameObject);
                foreach (Transform c in drop) Destroy(c.gameObject);
                var st = new WeaponStats(ww, lo);
                var bars = st.Bars(); var bb = baseStats.Bars();
                UIKit.Size(UIKit.Label(stv, "PERFORMANCE  vs factory", 16, UIKit.AccentHi, TextAnchor.MiddleLeft, FontStyle.Bold), 28);
                for (int i = 0; i < bars.Length; i++) UIKit.StatBar(stv, bars[i].Item1, bars[i].Item2, bars[i].Item3, bb[i].Item2);
                UIKit.Size(UIKit.Label(drop, "BULLET DROP  ·  zero 100 m", 15, UIKit.AccentHi, TextAnchor.MiddleLeft, FontStyle.Bold), 26);
                float za = Ballistics.ZeroAngle(st.muzzleVelocity, st.bc, st.sightHeight, 100);
                DropRow(drop, "RANGE", "DROP", "MIL", "TIME", true);
                foreach (var r in new[] { 100, 200, 300, 500, 800, 1000 })
                {
                    Ballistics.Simulate(st.muzzleVelocity, st.bc, za, r, out float y, out float tof);
                    float dd = st.sightHeight - y;
                    DropRow(drop, $"{r} m", $"{dd * 100:0} cm", $"{dd / r * 1000:0.0}", $"{tof:0.00} s", false);
                }
                if (I.preview) I.preview.Rebuild(st);
            };

            var slots = Enum.GetValues(typeof(AttachSlot)).Cast<AttachSlot>().Where(sl => Db.For(w, sl).Count() > 1).ToList();
            var slotArea = UIKit.Area(s, 0.255f, 0.03f, 0.72f, 0.36f, "slots");
            int n = Mathf.Max(1, slots.Count), cols = n <= 3 ? n : n <= 6 ? 3 : 4, rows = Mathf.CeilToInt(n / (float)cols);
            for (int k = 0; k < slots.Count; k++)
            {
                var slot = slots[k];
                var opts = Db.For(w, slot).ToList();
                int idx = Mathf.Max(0, opts.FindIndex(a => a.id == lo.Get(slot)));
                int c = k % cols, r = k / cols;
                var cyc = UIKit.Cycler(slotArea, slot.ToString(), opts.Select(a => a.name).ToArray(), idx, i =>
                {
                    lo.Set(slot, opts[i].id); meta.text = opts[i].description; GameState.Save(); refresh();
                }, 21);
                R(cyc).Frac(c / (float)cols, 1 - (r + 1) / (float)rows, (c + 1) / (float)cols, 1 - r / (float)rows, 7);
            }
            if (slots.Count == 0) { var nt = UIKit.Label(slotArea, "This weapon has no swappable parts.", 20, UIKit.Muted, TextAnchor.MiddleCenter); nt.rectTransform.Fill(); }
            GameState.D.lastWeapon = w.id; GameState.Save();
            MenuBackdrop.Refresh();
            refresh();
        }

        static void DropRow(Transform p, string a, string b, string c, string d, bool head)
        {
            var row = UIKit.HList(p, 6); UIKit.Size(row, head ? 22 : 21);
            var col = head ? UIKit.Muted : UIKit.Silver; int sz = head ? 12 : 15; var fs = head ? FontStyle.Bold : FontStyle.Normal;
            UIKit.Label(row, a, sz, head ? col : UIKit.TextC, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIKit.Label(row, b, sz, col, TextAnchor.MiddleRight, fs);
            UIKit.Label(row, c, sz, col, TextAnchor.MiddleRight, fs);
            UIKit.Label(row, d, sz, col, TextAnchor.MiddleRight, fs);
        }

        // ============================================================ FREE RANGE
        static int frEnv = 0, frTime = 1, frPlat = 0, frType = 1, frDist = 2, frWind = 1;
        static readonly (string, float, float)[] Distances = { ("10-25 m", 10, 25), ("25-50 m", 25, 50), ("50-100 m", 50, 100), ("100-300 m", 100, 300), ("300-600 m", 300, 600), ("600-1000 m", 600, 1000), ("1000-1500 m", 1000, 1500), ("1500-2000 m", 1500, 2000) };
        static readonly TargetType[] FrTypes = { TargetType.Paper, TargetType.Steel, TargetType.Silhouette, TargetType.Popper, TargetType.Disc, TargetType.Clay, TargetType.Drone, TargetType.Bird, TargetType.Deer, TargetType.Boar, TargetType.Wolf, TargetType.Rabbit, TargetType.Wanted, TargetType.Vehicle };
        static readonly (string, float, float)[] Winds = { ("Calm", 0, 0.5f), ("Light 1-3 m/s", 1, 3), ("Moderate 3-6 m/s", 3, 6), ("Strong 6-10 m/s", 6, 10), ("Storm 10-15 m/s", 10, 15) };

        static string TargetNoun(TargetType t)
        {
            switch (t)
            {
                case TargetType.Paper: return "paper targets";
                case TargetType.Steel: return "steel plates";
                case TargetType.Silhouette: return "IPSC silhouettes";
                case TargetType.Popper: return "steel poppers";
                case TargetType.Disc: return "floating discs";
                case TargetType.Clay: return "clay pigeons";
                case TargetType.Drone: return "drones";
                case TargetType.Bird: return "birds";
                case TargetType.Deer: return "deer";
                case TargetType.Boar: return "wild boar";
                case TargetType.Wolf: return "wolves";
                case TargetType.Rabbit: return "rabbits";
                case TargetType.Wanted: return "wanted suspects in red vests";
                case TargetType.Vehicle: return "moving vehicles";
                default: return "targets";
            }
        }

        /// <summary>Every Free Range session gets a drill to work towards; the session carries on after it.</summary>
        static (ObjectiveType, int) FreeDrill(TargetType t)
        {
            switch (t)
            {
                case TargetType.Paper: return (ObjectiveType.Score, 300);
                case TargetType.Deer: case TargetType.Boar: case TargetType.Wolf: case TargetType.Rabbit: return (ObjectiveType.Hunt, 5);
                case TargetType.Wanted: return (ObjectiveType.Eliminate, 8);
                case TargetType.Vehicle: return (ObjectiveType.Hits, 6);
                case TargetType.Clay: case TargetType.Drone: case TargetType.Bird: return (ObjectiveType.Hits, 10);
                default: return (ObjectiveType.Hits, 15);
            }
        }

        static string FreeBriefing(TargetType t, int count, string band, float maxDist, ObjectiveType obj, int goal)
        {
            string what = t == TargetType.Clay ? "Clays are thrown from the trap on your left. Call for them by waiting a moment, then swing through and fire."
                        : $"{(t == TargetType.Vehicle ? "Two" : count.ToString())} {TargetNoun(t)} are set out {band} straight ahead of you.";
            string marks = Settings.TargetMarkers
                ? " Each one is marked on screen with a red diamond and its distance (gold is the nearest). Arrows at the edge of the screen point to targets you can't see."
                : " Target markers are off (Settings): scan downrange with your optic.";
            string how;
            switch (obj)
            {
                case ObjectiveType.Score: how = $"Drill: score {goal} points. Rings closer to the centre score more."; break;
                case ObjectiveType.Hunt: how = $"Drill: {goal} clean kills. Aim for the heart and lungs, just behind the front leg."; break;
                case ObjectiveType.Eliminate: how = $"Drill: hit {goal} suspects. Civilians walk among them and are never marked: don't shoot them."; break;
                default: how = t == TargetType.Vehicle ? $"Drill: {goal} hits on the marked panels. Lead the vehicle." : $"Drill: {goal} hits."; break;
            }
            string tip = maxDist > 300 ? " Press T for the rangefinder, then dial your zero with Page Up / Page Down or hold over with the reticle."
                       : maxDist <= 25 ? " Fast and close: put two shots on each target." : "";
            return $"{what}{marks} {how}{tip} There is no clock. Keep shooting after the drill, and press Esc to end the session.";
        }

        public static void FreeRange()
        {
            var s = I.NewScreen();
            Header(s, "FREE RANGE", "Practice anything: any unlocked weapon, environment, distance, target and wind. No time limit.", MainMenu);
            var envs = Enum.GetNames(typeof(EnvironmentId)); var times = Enum.GetNames(typeof(TimeOfDay));
            var plats = new[] { PlatformType.Standing, PlatformType.Bench, PlatformType.Prone, PlatformType.Rooftop, PlatformType.Helicopter, PlatformType.Vehicle };
            var grid = UIKit.Area(s, 0.035f, 0.035f, 0.56f, 0.775f, "grid");
            Card3D[] tiles =
            {
                UIKit.Cycler(grid, "Environment", envs, frEnv, i => frEnv = i, 40),
                UIKit.Cycler(grid, "Time of day", times, frTime, i => frTime = i, 40),
                UIKit.Cycler(grid, "Position", plats.Select(Nice).ToArray(), frPlat, i => frPlat = i, 40),
                UIKit.Cycler(grid, "Targets", FrTypes.Select(t => t.ToString()).ToArray(), frType, i => frType = i, 40),
                UIKit.Cycler(grid, "Distance", Distances.Select(d => d.Item1).ToArray(), frDist, i => frDist = i, 40),
                UIKit.Cycler(grid, "Wind", Winds.Select(d => d.Item1).ToArray(), frWind, i => frWind = i, 40),
            };
            for (int k = 0; k < tiles.Length; k++) R(tiles[k]).Frac((k % 2) * 0.5f, 1 - (k / 2 + 1) / 3f, (k % 2 + 1) * 0.5f, 1 - (k / 2) / 3f, 8);

            var w = Db.Weapon(GameState.D.lastWeapon) ?? Db.Weapons[0];
            if (!GameState.WeaponUnlocked(w)) w = Db.Weapons.First(GameState.WeaponUnlocked);
            var card = UIKit.Card(s, UIKit.Panel, false, "weapon"); R(card).Frac(0.58f, 0.035f, 0.965f, 0.775f);
            Caption(card.content, "YOUR WEAPON", 0.06f, 0.9f, 0.94f, 0.97f);
            var pv = UIKit.Area(card.content, 0, 0.43f, 1, 0.9f, "pv");
            I.preview = GunPreview.Create(pv, new WeaponStats(w, GameState.LoadoutFor(w)));
            var nm = UIKit.Label(card.content, w.name.ToUpper(), 36, UIKit.TextC, TextAnchor.MiddleLeft, FontStyle.Bold, true); nm.rectTransform.Frac(0.06f, 0.34f, 0.94f, 0.43f);
            var meta = UIKit.Label(card.content, $"{Db.CategoryNames[w.category]}  ·  {w.Cal.name}  ·  {w.action}", 17, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true); meta.rectTransform.Frac(0.06f, 0.285f, 0.94f, 0.34f);
            var ch = UIKit.Button(card.content, "CHANGE WEAPON  /  PARTS", () => Armory(w, null, FreeRange), false, 20); R(ch).Frac(0.05f, 0.16f, 0.95f, 0.26f);
            var ww = w;
            var go = UIKit.Button(card.content, "START   ►", () =>
            {
                var t = FrTypes[frType]; var d = Distances[frDist];
                var motion = t == TargetType.Clay ? TargetMotion.Thrown : t == TargetType.Drone || t == TargetType.Bird ? TargetMotion.Fly : t == TargetType.Disc ? TargetMotion.Float :
                             t == TargetType.Vehicle ? TargetMotion.Road : t >= TargetType.Deer && t <= TargetType.Civilian ? TargetMotion.Walk : TargetMotion.Static;
                var spawns = new List<TargetSpawn> { new TargetSpawn { type = t, count = t == TargetType.Vehicle ? 2 : 5, distMin = d.Item2, distMax = d.Item3, motion = motion, arcDeg = 50, speed = 1 } };
                if (t == TargetType.Wanted) spawns.Add(new TargetSpawn { type = TargetType.Civilian, count = 4, distMin = d.Item2, distMax = d.Item3, motion = TargetMotion.Walk, arcDeg = 50, speed = 1 });
                var drill = FreeDrill(t);
                var lvl = new LevelDef
                {
                    index = -1, name = "Free Range", environment = (EnvironmentId)frEnv, platform = plats[frPlat], time = (TimeOfDay)frTime,
                    objective = drill.Item1, goal = drill.Item2, timeLimit = 0, windMin = Winds[frWind].Item2, windMax = Winds[frWind].Item3,
                    briefing = FreeBriefing(t, spawns[0].count, d.Item1, d.Item3, drill.Item1, drill.Item2), targets = spawns.ToArray()
                };
                Launch(lvl, ww, GameState.LoadoutFor(ww), true);
            }, true, 32);
            R(go).Frac(0.05f, 0.03f, 0.95f, 0.145f);
        }

        // ============================================================ SETTINGS
        public static void SettingsScreen(Action back)
        {
            var s = I.NewScreen(Paused ? Bd.Dim : Bd.Scene);
            Header(s, "SETTINGS", "Graphics presets are tuned so Medium runs smoothly on 2 GB laptop GPUs.", back);

            var left = UIKit.Card(s, UIKit.Panel, false, "controls"); R(left).Frac(0.035f, 0.035f, 0.49f, 0.775f);
            Caption(left.content, "CONTROLS  &  AUDIO", 0.05f, 0.9f, 0.95f, 0.97f, 16);
            var v = UIKit.VList(left.content, 6, 0, TextAnchor.UpperLeft, true); v.Frac(0.05f, 0.47f, 0.95f, 0.89f);
            UIKit.Slider(v, "Mouse sensitivity", 0.2f, 5f, Settings.Sensitivity, x => Settings.Sensitivity = x);
            UIKit.Slider(v, "Aimed sensitivity", 0.3f, 1.5f, Settings.AdsSensitivity, x => Settings.AdsSensitivity = x);
            UIKit.Slider(v, "Field of view", 55f, 95f, Settings.Fov, x => Settings.Fov = x, x => $"{x:0}°");
            UIKit.Slider(v, "Master volume", 0f, 1f, Settings.Volume, x => Settings.Volume = x, x => $"{x * 100:0}%");
            Caption(left.content, "KEYS", 0.05f, 0.39f, 0.95f, 0.45f, 16);
            var keys = new[]
            {
                ("LMB", "Fire"), ("RMB", "Aim down sights"), ("Shift", "Hold breath / sprint"), ("R", "Reload"), ("B", "Fire mode"), ("Wheel", "Scope zoom"), ("PgUp / PgDn", "Zero the sights"),
                ("T", "Rangefinder"), ("V", "Third / first person"), ("C", "Crouch"), ("Z", "Prone"), ("Space", "Jump"), ("WASD", "Move"), ("Esc", "Pause / back"),
            };
            for (int k = 0; k < keys.Length; k++)
            {
                int c = k / 7, r = k % 7;
                float x0 = 0.05f + c * 0.46f, y1 = 0.38f - r * 0.048f;
                var kk = UIKit.Label(left.content, keys[k].Item1, 15, UIKit.TextC, TextAnchor.MiddleLeft, FontStyle.Bold, true); kk.rectTransform.Frac(x0, y1 - 0.045f, x0 + 0.16f, y1);
                var kd = UIKit.Label(left.content, keys[k].Item2, 15, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true); kd.rectTransform.Frac(x0 + 0.17f, y1 - 0.045f, x0 + 0.45f, y1);
            }

            var grid = UIKit.Area(s, 0.505f, 0.035f, 0.965f, 0.775f, "grid");
            var tiles = new List<Card3D>
            {
                UIKit.Cycler(grid, "Graphics quality", Settings.QualityNames, Settings.Quality, i => Settings.Quality = i, 34),
                UIKit.Switch(grid, "Target markers", "Mark targets and their distance in Free Range", Settings.TargetMarkers, b => Settings.TargetMarkers = b),
                UIKit.Switch(grid, "Unlock everything", "All weapons and levels, for free practice", Settings.UnlockAll, b => Settings.UnlockAll = b),
                UIKit.Switch(grid, "Third-person camera", "Show your operator (V in game)", Settings.ThirdPerson, b => Settings.ThirdPerson = b),
                UIKit.Switch(grid, "Toggle aim", "Click once to aim instead of holding", Settings.ToggleAds, b => Settings.ToggleAds = b),
                UIKit.Switch(grid, "Invert mouse Y", "Flight-style vertical look", Settings.InvertY, b => Settings.InvertY = b),
                UIKit.Switch(grid, "Wind readout", "Wind arrow and speed on the HUD", Settings.ShowWind, b => Settings.ShowWind = b),
                UIKit.Switch(grid, "Hit / miss feedback", "Impact callouts and hit markers", Settings.ShowFeedback, b => Settings.ShowFeedback = b),
                UIKit.Switch(grid, "Fullscreen", "Exclusive full-screen window", Settings.Fullscreen, b => Settings.Fullscreen = b),
            };
            for (int k = 0; k < tiles.Count; k++) R(tiles[k]).Frac((k % 2) * 0.5f, 1 - (k / 2 + 1) / 5f, (k % 2 + 1) * 0.5f, 1 - (k / 2) / 5f, 7);
        }

        // ============================================================ MISSION BRIEFING (in level)
        public static void Mission(LevelDef l, bool free, string weaponLine, Action begin)
        {
            Init();
            var s = I.NewScreen(Bd.Dim);
            var card = UIKit.Card(s, UIKit.Panel, false, "brief"); R(card).Frac(0.1f, 0.07f, 0.9f, 0.93f);
            var c = card.content;
            Caption(c, free ? "FREE RANGE" : $"LEVEL {l.index + 1}", 0.05f, 0.88f, 0.95f, 0.94f, 20);
            var t = UIKit.Title3D(c, l.name.ToUpper(), 64, TextAnchor.MiddleLeft, 6, 3f); t.Frac(0.05f, 0.76f, 0.95f, 0.88f);
            var meta = UIKit.Label(c, $"{l.environment}  ·  {l.time}  ·  {Nice(l.platform)}  ·  Wind {l.windMin:0}-{l.windMax:0} m/s", 20, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true); meta.rectTransform.Frac(0.05f, 0.71f, 0.95f, 0.76f);
            var bt = UIKit.Label(c, l.briefing, 26, UIKit.TextC, TextAnchor.UpperLeft, FontStyle.Normal, true); bt.rectTransform.Frac(0.05f, 0.53f, 0.95f, 0.69f);
            Caption(c, free ? $"Drill: {HUD.ObjText(l)}  ·  no time limit  ·  Esc when you are done" : $"Objective: {HUD.ObjText(l)}   ·   Time limit: {l.timeLimit:0} s" + (l.objective == ObjectiveType.Eliminate ? "   ·   3 civilian strikes = fail" : ""), 0.05f, 0.47f, 0.95f, 0.53f, 21, UIKit.Gold);
            var wl = UIKit.Label(c, weaponLine, 19, UIKit.Silver, TextAnchor.MiddleLeft, FontStyle.Normal, true); wl.rectTransform.Frac(0.05f, 0.42f, 0.95f, 0.47f);
            var keys = UIKit.Card(c, UIKit.Panel2, false, "keys"); R(keys).Frac(0.05f, 0.18f, 0.95f, 0.39f);
            var kt = UIKit.Label(keys.content,
                "<b>LMB</b> fire      <b>RMB</b> aim through the sights      <b>Shift</b> hold breath (aimed) / sprint      <b>R</b> reload      <b>B</b> fire mode\n" +
                "<b>Wheel</b> zoom      <b>PgUp / PgDn</b> zero      <b>T</b> rangefinder      <b>V</b> third / first person      <b>C</b> crouch      <b>Z</b> prone      <b>Esc</b> pause",
                18, UIKit.Silver, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            kt.lineSpacing = 1.4f; kt.rectTransform.Fill(18);
            var go = UIKit.Button(c, "BEGIN   ►", begin, true, 32); R(go).Frac(0.32f, 0.04f, 0.68f, 0.14f);
        }

        // ============================================================ PAUSE / RESULTS
        public static bool Paused;

        public static void Pause()
        {
            Paused = true;
            Time.timeScale = 0f; AudioListener.pause = true;
            var s = I.NewScreen(Bd.Dim);
            I.backAction = Resume;
            var card = UIKit.Card(s, UIKit.Panel, false, "pause"); R(card).Frac(0.34f, 0.12f, 0.66f, 0.88f);
            var t = UIKit.Title3D(card.content, "PAUSED", 72, TextAnchor.MiddleCenter, 7, 3.5f); t.Frac(0.05f, 0.8f, 0.95f, 0.96f);
            var v = UIKit.VList(card.content, 14, 0, TextAnchor.UpperLeft, true); v.Frac(0.09f, 0.06f, 0.91f, 0.78f);
            UIKit.Button(v, "RESUME", Resume, true, 28);
            UIKit.Button(v, "RESTART", () => { Resume(); Restart(); }, false, 24);
            UIKit.Button(v, "SETTINGS", () => SettingsScreen(Pause), false, 24);
            if (LevelRunner.I && LevelRunner.I.freeRange) UIKit.Button(v, "END SESSION", () => { Resume(); LevelRunner.I.End(true, "Session ended"); }, false, 24);
            UIKit.Button(v, "QUIT TO MENU", () => { Resume(); ToMenu(); }, false, 24);
        }

        static void Resume() { Paused = false; Time.timeScale = 1f; AudioListener.pause = false; I.Close(); SetCursor(false); WeaponController.BlockUntil = Time.time + 0.4f; }

        public static void ShowResults(RunResult r)
        {
            I.StartCoroutine(I.ResultsAfter(r));
        }

        IEnumerator ResultsAfter(RunResult r)
        {
            yield return new WaitForSeconds(1.2f);
            var s = NewScreen(Bd.Dim);
            var card = UIKit.Card(s, UIKit.Panel, false, "results"); R(card).Frac(0.13f, 0.07f, 0.87f, 0.93f);
            var c = card.content;
            bool lvl = r.level.index >= 0;
            Caption(c, !lvl ? "SESSION COMPLETE" : r.success ? "LEVEL COMPLETE" : "LEVEL FAILED", 0.05f, 0.88f, 0.7f, 0.95f, 24, r.success || !lvl ? UIKit.Good : UIKit.AccentHi);
            var t = UIKit.Title3D(c, r.level.name.ToUpper(), 66, TextAnchor.MiddleLeft, 7, 3.5f); t.Frac(0.05f, 0.75f, 0.95f, 0.88f);
            var reason = UIKit.Label(c, r.reason, 20, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true); reason.rectTransform.Frac(0.05f, 0.69f, 0.95f, 0.75f);
            if (r.success && lvl) { var st = UIKit.StarRow(c, r.stars, 52); st.anchorMin = st.anchorMax = new Vector2(0.95f, 0.93f); st.pivot = new Vector2(1, 1); st.anchoredPosition = Vector2.zero; st.sizeDelta = new Vector2(170, 52); }
            var row1 = UIKit.HList(c, 16); row1.Frac(0.05f, 0.47f, 0.95f, 0.66f);
            UIKit.StatCard(row1, $"{r.score}", "Score", UIKit.Gold);
            UIKit.StatCard(row1, $"{r.accuracy * 100:0}%", "Accuracy", UIKit.AccentHi);
            UIKit.StatCard(row1, $"{r.hits} / {r.shots}", "Hits / shots");
            UIKit.StatCard(row1, $"{r.longest:0} m", "Longest hit");
            var row2 = UIKit.HList(c, 16); row2.Frac(0.05f, 0.31f, 0.95f, 0.45f);
            UIKit.StatCard(row2, $"{r.time:0.0} s", "Time");
            UIKit.StatCard(row2, r.weapon.name, "Weapon");
            if (r.strikes > 0) UIKit.StatCard(row2, $"{r.strikes}", "Civilian strikes", UIKit.AccentHi);
            if (r.unlocked.Count > 0) Caption(c, "NEW WEAPONS UNLOCKED:  " + string.Join(",  ", r.unlocked), 0.05f, 0.22f, 0.95f, 0.29f, 21, UIKit.Gold);
            if (r.success && lvl) { var rule = UIKit.Label(c, "1 star = clear   ·   2 stars = accuracy 55%+   ·   3 stars = accuracy 75%+ in under 70% of the time limit", 15, UIKit.Muted, TextAnchor.MiddleLeft, FontStyle.Normal, true); rule.rectTransform.Frac(0.05f, 0.16f, 0.95f, 0.21f); }
            var row = UIKit.HList(c, 14); row.Frac(0.05f, 0.03f, 0.95f, 0.14f);
            UIKit.Button(row, "RETRY", Restart, false, 24);
            if (r.success && lvl && r.level.index + 1 < Db.Levels.Count) UIKit.Button(row, "NEXT LEVEL   ►", () => Briefing(Db.Levels[r.level.index + 1]), true, 26);
            UIKit.Button(row, "MENU", ToMenu, false, 24);
        }

        // ============================================================ SCENE FLOW
        static LevelDef current; static WeaponDef currentW; static Loadout currentL; static bool currentFree;

        public static void Launch(LevelDef l, WeaponDef w, Loadout lo, bool free)
        {
            current = l; currentW = w; currentL = lo; currentFree = free;
            Music(false);
            GameState.D.lastWeapon = w.id; GameState.Save();
            I.Close();
            I.StartCoroutine(I.LoadLevel());
        }

        static void Restart() { if (current != null) Launch(current, currentW, GameState.LoadoutFor(currentW), currentFree); }

        IEnumerator LoadLevel()
        {
            var s = NewScreen(Bd.Solid);
            var t = UIKit.Title3D(s, "LOADING", 90, TextAnchor.MiddleCenter, 7, 4f); t.Frac(0.1f, 0.48f, 0.9f, 0.62f);
            Caption(s, current.environment.ToString().ToUpper() + "   ·   " + current.name.ToUpper(), 0.1f, 0.42f, 0.9f, 0.47f, 22, UIKit.AccentHi, TextAnchor.MiddleCenter);
            var track = UIKit.Sliced(s, UIKit.RoundS, new Color(1, 1, 1, 0.08f), "track"); track.pixelsPerUnitMultiplier = 5f; track.rectTransform.Frac(0.35f, 0.37f, 0.65f, 0.38f);
            var fill = UIKit.Sliced(track.transform, UIKit.RoundS, UIKit.Accent, "fill"); fill.pixelsPerUnitMultiplier = 5f; fill.rectTransform.Place(Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            yield return null; yield return null;
            var op = SceneManager.LoadSceneAsync("Env_" + current.environment);
            if (op == null) op = SceneManager.LoadSceneAsync("Env_Range");
            while (!op.isDone) { fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(op.progress / 0.9f), 1); yield return null; }
            Close();
            LevelRunner.Begin(current, currentW, currentL, currentFree);
        }

        public static void ToMenu() { I.StartCoroutine(I.LoadMenu()); }

        IEnumerator LoadMenu()
        {
            Time.timeScale = 1; AudioListener.pause = false;
            ThermalVision.Set(false);
            var op = SceneManager.LoadSceneAsync("Env_Meridian");
            while (op != null && !op.isDone) yield return null;
            MenuBackdrop.Create();
            MainMenu();
        }
    }

    /// <summary>Cinematic main-menu backdrop: your operator on the Meridian rooftop at dusk.</summary>
    public class MenuBackdrop : MonoBehaviour
    {
        static MenuBackdrop inst;
        Camera cam; float t; CharacterRig op; Vector3 c; float yaw;
        public static void Create()
        {
            var go = new GameObject("MenuCam");
            var m = go.AddComponent<MenuBackdrop>(); inst = m;
            m.cam = go.AddComponent<Camera>(); go.tag = "MainCamera"; go.AddComponent<AudioListener>();
            m.cam.farClipPlane = 4000; m.cam.fieldOfView = 38; m.cam.nearClipPlane = 0.05f;
            m.cam.cullingMask &= ~(1 << 5);
            GraphicsQuality.SetupCamera(m.cam);
            EnvController.Setup(EnvironmentId.Meridian, TimeOfDay.Dusk);
            var sp = GameObject.Find("PlayerSpawn");
            m.c = sp ? sp.transform.position : Vector3.zero; m.yaw = sp ? sp.transform.eulerAngles.y : 0;
            m.Spawn();
        }

        public static void Refresh() { if (inst) inst.Spawn(); }

        void Spawn()
        {
            if (op) { if (op.gun) Destroy(op.gun.gameObject); Destroy(op.gameObject); }
            op = CharacterRig.Spawn(Settings.Operator);
            if (op == null) return;
            op.transform.position = c + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, 3f);
            op.transform.rotation = Quaternion.Euler(0, yaw + 155f, 0);
            op.idle = true;
            var w = Db.Weapon(GameState.D.lastWeapon) ?? Db.Weapons[0];
            op.gun = GunRig.Build(new WeaponStats(w, GameState.LoadoutFor(w)), null, false);
        }

        void LateUpdate()
        {
            if (!op) return;
            t += Time.unscaledDeltaTime * 0.12f;
            var focus = op.transform.position + Vector3.up * 1.2f;
            float a = Mathf.Sin(t) * 28f;
            var dir = Quaternion.Euler(0, op.transform.eulerAngles.y + a, 0) * Vector3.forward;
            transform.position = focus + dir * 3.4f + Vector3.up * (0.25f + Mathf.Sin(t * 0.7f) * 0.1f);
            transform.LookAt(focus);
            // shift framing so the operator stands on the right, clear of the menu tiles
            transform.position -= transform.right * 1.1f;
        }
    }

    /// <summary>Renders the assembled gun on a transparent background into a RawImage, floating over its card.</summary>
    public class GunPreview : MonoBehaviour
    {
        Camera cam; RenderTexture rt; GunRig rig; Transform pivot; float spin;
        static Sprite glowS;
        public static GunPreview Create(RectTransform area, WeaponStats s)
        {
            var go = new GameObject("GunPreview"); go.transform.position = new Vector3(0, -2000, 0);
            var p = go.AddComponent<GunPreview>();
            var size = area.rect.size;
            float aspect = size.y > 10 ? Mathf.Clamp(size.x / size.y, 0.5f, 4f) : 2f;
            int h = 720, w = Mathf.Clamp(Mathf.RoundToInt(h * aspect), 256, 2048);
            p.rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var camGO = new GameObject("PreviewCam"); camGO.transform.SetParent(go.transform, false);
            p.cam = camGO.AddComponent<Camera>(); p.cam.targetTexture = p.rt; p.cam.aspect = w / (float)h;
            p.cam.clearFlags = CameraClearFlags.SolidColor; p.cam.backgroundColor = new Color(0.07f, 0.076f, 0.088f, 0f);
            p.cam.fieldOfView = 22; p.cam.nearClipPlane = 0.05f; p.cam.farClipPlane = 20; p.cam.cullingMask = 1 << 31;
            var data = p.cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.renderShadows = false;
            var key = new GameObject("key").AddComponent<Light>(); key.transform.SetParent(go.transform, false); key.type = LightType.Point; key.range = 8; key.intensity = 6; key.transform.localPosition = new Vector3(-1.2f, 1.6f, -1.5f); key.cullingMask = 1 << 31;
            var fillL = new GameObject("fill").AddComponent<Light>(); fillL.transform.SetParent(go.transform, false); fillL.type = LightType.Point; fillL.range = 8; fillL.intensity = 2.2f; fillL.color = new Color(0.75f, 0.85f, 1f); fillL.transform.localPosition = new Vector3(1.4f, -0.4f, -1.6f); fillL.cullingMask = 1 << 31;
            var rim = new GameObject("rim").AddComponent<Light>(); rim.transform.SetParent(go.transform, false); rim.type = LightType.Point; rim.range = 8; rim.intensity = 4; rim.color = new Color(1, 0.45f, 0.45f); rim.transform.localPosition = new Vector3(1.5f, 0.6f, 1.5f); rim.cullingMask = 1 << 31;
            p.pivot = new GameObject("pivot").transform; p.pivot.SetParent(go.transform, false);
            if (!glowS) glowS = Procedural.Sprite(Procedural.SoftDot());
            var glow = UIKit.Image(area, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.22f), "glow"); glow.sprite = glowS; glow.raycastTarget = false; glow.rectTransform.Frac(0.08f, 0.05f, 0.92f, 0.95f);
            var floor = UIKit.Image(area, new Color(0, 0, 0, 0.45f), "floor"); floor.sprite = glowS; floor.raycastTarget = false; floor.rectTransform.Frac(0.18f, 0.0f, 0.82f, 0.14f);
            var raw = UIKit.Rect(area, "raw").gameObject.AddComponent<RawImage>(); raw.texture = p.rt; raw.rectTransform.Fill(); raw.raycastTarget = false;
            p.Rebuild(s);
            return p;
        }
        public void Rebuild(WeaponStats s)
        {
            if (rig) Destroy(rig.gameObject);
            rig = GunRig.Build(s, pivot, false);
            foreach (var t in rig.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
            var keep = pivot.localRotation; pivot.localRotation = Quaternion.identity;
            rig.transform.localPosition = Vector3.zero; rig.transform.localRotation = Quaternion.identity;
            var rs = rig.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                rig.transform.position -= b.center - pivot.position;
                float tv = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), asp = Mathf.Max(0.3f, cam.aspect);
                float dist = Mathf.Max(b.extents.y * 1.5f / tv, b.extents.z * 1.08f / (tv * asp), 0.3f);
                cam.transform.localPosition = new Vector3(0, 0.02f, -dist - b.extents.x);
            }
            cam.transform.localRotation = Quaternion.identity;
            pivot.localRotation = keep;
        }
        void Update() { spin += Time.unscaledDeltaTime * 14f; pivot.localRotation = Quaternion.Euler(8, 90 + Mathf.Sin(spin * Mathf.Deg2Rad) * 32f, 0); }
        void OnDestroy() { if (rt) rt.Release(); }
    }
}
