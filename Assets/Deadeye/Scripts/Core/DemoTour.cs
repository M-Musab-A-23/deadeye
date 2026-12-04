using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Deadeye
{
    /// <summary>
    /// Scripted one-minute tour of the game (menus, armory, operators, free range, live fire, results),
    /// used to record the showcase video. Drives the UI with a visible pointer and the player through In.
    /// </summary>
    public class DemoTour : MonoBehaviour
    {
        public static Action StartRec, StopRec;
        public static bool Done, Running;
        const float Fps = 30f;

        RectTransform cursor, ring; Image ringImg;
        CanvasGroup capCg; Text capTitle, capSub; int capFrames, capAge;
        CanvasGroup outroCg;

        bool prevUnlock, prevTps, prevToggle; string prevOp; EventSystem es;

        public static void Begin()
        {
            Done = false; Running = true;
            var go = new GameObject("DemoTour"); DontDestroyOnLoad(go);
            go.AddComponent<InDriver>();
            go.AddComponent<DemoTour>();
        }

        // ------------------------------------------------------------ helpers
        static IEnumerator W(float s) { int n = Mathf.Max(1, Mathf.RoundToInt(s * Fps)); for (int i = 0; i < n; i++) yield return null; }

        static Text Find(string s, bool exact = true)
        {
            Text best = null;
            foreach (var t in FindObjectsByType<Text>(FindObjectsSortMode.None))
            {
                if (!t.isActiveAndEnabled || t.GetComponentInParent<Button>() == null) continue;
                string x = t.text.Trim();
                if (x == s) return t;
                if (!exact && best == null && x.Contains(s)) best = t;
            }
            return best;
        }

        static Vector2 ScreenOf(RectTransform rt)
        {
            var c = UIKit.RootCanvas(rt);
            var cam = c && c.renderMode == RenderMode.ScreenSpaceCamera ? c.worldCamera : null;
            return RectTransformUtility.WorldToScreenPoint(cam, rt.TransformPoint(rt.rect.center));
        }

        IEnumerator MoveTo(Vector2 p, float dur)
        {
            Vector2 a = In.pointer; int n = Mathf.Max(1, Mathf.RoundToInt(dur * Fps));
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n; t = t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;
                In.pointer = Vector2.Lerp(a, p, t);
                yield return null;
            }
        }

        IEnumerator Hover(string label, float hold, bool exact = true)
        {
            var t = Find(label, exact); if (!t) { Debug.LogWarning("[Demo] not found: " + label); yield break; }
            var card = t.GetComponentInParent<Card3D>();
            var rt = card ? (RectTransform)card.transform : t.rectTransform;
            yield return MoveTo(ScreenOf(rt) + new Vector2(rt.rect.width * 0.12f, 0), 0.32f);
            if (card) card.FakeOver(true);
            yield return W(hold);
            if (card) card.FakeOver(false);
        }

        IEnumerator Click(string label, bool exact = true, float settle = 0.22f)
        {
            var t = Find(label, exact); if (!t) { Debug.LogWarning("[Demo] not found: " + label); yield break; }
            var card = t.GetComponentInParent<Card3D>();
            var btn = t.GetComponentInParent<Button>();
            var rt = card ? (RectTransform)card.transform : t.rectTransform;
            yield return MoveTo(ScreenOf(rt) + new Vector2(rt.rect.width * 0.08f, 0), 0.36f);
            if (card) card.FakeOver(true);
            yield return W(settle);
            if (card) card.FakePress(true);
            Pulse();
            yield return W(0.1f);
            if (card) { card.FakePress(false); card.FakeOver(false); }
            btn.onClick.Invoke();
            yield return null;
        }

        void Pulse() { ringT = 1f; }
        float ringT;

        void Caption(string title, string sub, float secs)
        {
            capTitle.text = title; capSub.text = sub; capFrames = Mathf.RoundToInt(secs * Fps); capAge = 0;
        }

        // ------------------------------------------------------------ overlay (cursor + captions)
        void BuildOverlay()
        {
            var root = UIKit.Canvas("DemoOverlay", 300);
            root.SetParent(transform, false);
            root.GetComponent<GraphicRaycaster>().enabled = false;

            var cap = UIKit.Rect(root, "caption"); cap.Frac(0.25f, 0.03f, 0.75f, 0.115f);
            capCg = cap.gameObject.AddComponent<CanvasGroup>(); capCg.alpha = 0; capCg.blocksRaycasts = false;
            var sh = UIKit.Sliced(cap, UIKit.ShadowS, new Color(0, 0, 0, 0.7f), "sh"); sh.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(-36, -46), new Vector2(36, 26));
            var bg = UIKit.Sliced(cap, UIKit.RoundS, new Color(0.04f, 0.045f, 0.055f, 0.93f), "bg"); bg.rectTransform.Fill();
            var rim = UIKit.Sliced(cap, UIKit.OutlineS, new Color(1, 1, 1, 0.12f), "rim"); rim.rectTransform.Fill();
            var bar = UIKit.Sliced(cap, UIKit.RoundS, UIKit.Accent, "bar"); bar.pixelsPerUnitMultiplier = 6f; bar.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(14, 16), new Vector2(20, -16));
            capTitle = UIKit.Label(cap, "", 26, UIKit.TextC, TextAnchor.LowerLeft, FontStyle.Bold, true); capTitle.rectTransform.Frac(0, 0.48f, 1, 0.9f); capTitle.rectTransform.offsetMin += new Vector2(36, 0);
            capSub = UIKit.Label(cap, "", 18, UIKit.Silver, TextAnchor.UpperLeft, FontStyle.Normal, true); capSub.rectTransform.Frac(0, 0.1f, 1, 0.48f); capSub.rectTransform.offsetMin += new Vector2(36, 0); capSub.rectTransform.offsetMax -= new Vector2(20, 0);

            ring = UIKit.Rect(root, "ring"); ring.sizeDelta = new Vector2(44, 44);
            ringImg = UIKit.Image(ring, new Color(1, 1, 1, 0), "r"); ringImg.sprite = UIKit.OutlineS; ringImg.type = Image.Type.Sliced; ringImg.pixelsPerUnitMultiplier = 0.75f; ringImg.rectTransform.Fill(); ringImg.raycastTarget = false;
            cursor = UIKit.Rect(root, "cursor"); cursor.sizeDelta = new Vector2(26, 26);
            var o = UIKit.Image(cursor, new Color(0, 0, 0, 0.55f), "o"); o.sprite = UIKit.DiscS; o.rectTransform.Fill(-3); o.raycastTarget = false;
            var d = UIKit.Image(cursor, Color.white, "d"); d.sprite = UIKit.DiscS; d.rectTransform.Fill(3); d.raycastTarget = false;
            var dot = UIKit.Image(cursor, UIKit.Accent, "dot"); dot.sprite = UIKit.DiscS; dot.rectTransform.Fill(9); dot.raycastTarget = false;

            var outro = UIKit.Rect(root, "outro"); outro.Fill();
            outroCg = outro.gameObject.AddComponent<CanvasGroup>(); outroCg.alpha = 0; outroCg.blocksRaycasts = false;
            UIKit.Image(outro, new Color(0.02f, 0.022f, 0.026f, 1), "bg").rectTransform.Fill();
            var glow = UIKit.Image(outro, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.25f), "glow"); glow.sprite = Procedural.Sprite(Procedural.SoftDot()); glow.rectTransform.Frac(0.15f, 0.2f, 0.85f, 0.85f);
            UIKit.Title3D(outro, "DEADEYE", 170, TextAnchor.MiddleCenter, 10, 5f).Frac(0.05f, 0.5f, 0.95f, 0.72f);
            var l1 = UIKit.Label(outro, "PRECISION   ·   FOCUS   ·   MASTERY", 28, UIKit.AccentHi, TextAnchor.MiddleCenter, FontStyle.Bold); l1.rectTransform.Frac(0.1f, 0.43f, 0.9f, 0.49f);
            var l2 = UIKit.Label(outro, $"{Db.Weapons.Count} real guns   ·   12 categories   ·   {Db.Levels.Count} levels   ·   7 environments   ·   real ballistics, wind & recoil", 24, UIKit.Silver, TextAnchor.MiddleCenter); l2.rectTransform.Frac(0.05f, 0.34f, 0.95f, 0.4f);
            var l3 = UIKit.Label(outro, "Jungle  ·  City  ·  Village  ·  Rooftops  ·  Desert  ·  Mountains  ·  Helicopter & vehicle platforms", 20, UIKit.Muted, TextAnchor.MiddleCenter); l3.rectTransform.Frac(0.05f, 0.28f, 0.95f, 0.33f);
        }

        void LateUpdate()
        {
            if (!cursor) return;
            cursor.position = In.pointer; ring.position = In.pointer;
            ringT = Mathf.MoveTowards(ringT, 0, 1f / (0.35f * Fps));
            ring.localScale = Vector3.one * (0.6f + (1 - ringT) * 0.9f);
            ringImg.color = new Color(1, 1, 1, ringT * 0.9f);
            if (capFrames > 0)
            {
                capAge++;
                float fin = Mathf.Clamp01(capAge / 8f), fout = Mathf.Clamp01((capFrames - capAge) / 8f);
                capCg.alpha = Mathf.Min(fin, fout);
                if (capAge >= capFrames) { capFrames = 0; capCg.alpha = 0; }
            }
        }

        // ------------------------------------------------------------ aiming
        static Vector3 Center(Target t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return t.transform.position;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b.center;
        }

        IEnumerator AimAt(Func<Vector3> point, float secs, float rate)
        {
            var pc = PlayerController.I; int n = Mathf.RoundToInt(secs * Fps);
            for (int i = 0; i < n && pc; i++)
            {
                var dir = (point() - pc.head.position).normalized;
                float yd = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, pd = -Mathf.Asin(Mathf.Clamp(dir.y, -1, 1)) * Mathf.Rad2Deg;
                float k = 1 - Mathf.Exp(-rate / Fps);
                In.look = new Vector2(Mathf.DeltaAngle(pc.yaw, yd) * k, -Mathf.DeltaAngle(pc.pitch, pd) * k);
                yield return null;
            }
            In.look = Vector2.zero;
        }

        static Vector3 Holdover(Vector3 p)
        {
            var g = WeaponController.I; var pc = PlayerController.I;
            if (!g || !pc) return p;
            var st = g.stats; float r = Vector3.Distance(pc.head.position, p);
            float za = Ballistics.ZeroAngle(st.muzzleVelocity, st.bc, st.sightHeight, g.zero);
            Ballistics.Simulate(st.muzzleVelocity, st.bc, za, r, out float y, out float tof);
            return p + Vector3.up * (st.sightHeight - y);
        }

        // ------------------------------------------------------------ the tour
        IEnumerator Start()
        {
            float guard = 0;
            while (Find("CAMPAIGN") == null && guard < 60f) { guard += Time.unscaledDeltaTime; yield return null; }
            prevUnlock = Settings.UnlockAll; prevTps = Settings.ThirdPerson; prevToggle = Settings.ToggleAds; prevOp = Settings.Operator;
            Settings.UnlockAll = true; Settings.ThirdPerson = true; Settings.ToggleAds = false; Settings.Operator = "Hawk";
            GameState.D.lastWeapon = "glock17";
            In.Demo = true; In.Reset(); In.pointer = new Vector2(Screen.width * 0.7f, Screen.height * 0.45f);
            es = EventSystem.current; if (es) es.enabled = false;
            BuildOverlay();
            MenuBackdrop.Refresh();
            GameUI.MainMenu();
            yield return W(0.1f);
            StartRec?.Invoke();

            // 1. main menu
            Caption("DEADEYE", "A realistic aim-training shooter: real guns, real ballistics, real recoil", 3.6f);
            yield return W(0.9f);
            yield return Hover("CAMPAIGN", 0.45f);
            yield return Hover("FREE RANGE", 0.4f);
            yield return Hover("ARMORY", 0.4f);
            yield return Hover("OPERATORS", 0.4f);

            // 2. campaign
            yield return Click("CAMPAIGN");
            Caption("CAMPAIGN", $"{Db.Levels.Count} levels across 7 environments  ·  stars for accuracy and speed", 3.4f);
            yield return W(0.5f);
            yield return Hover("CHOPPER INSERT", 0.4f);
            yield return Hover("RUNNING BOAR", 0.4f);
            yield return Hover("MONSOON HUNT", 0.4f);
            yield return Click("ZERO IN");

            // 3. briefing / weapon choice
            Caption("CHOOSE YOUR WEAPON", $"{Db.Weapons.Count} real guns in 12 categories  ·  every category has a starter gun", 3.4f);
            yield return W(0.5f);
            yield return Click("Ruger 10/22");
            yield return W(0.45f);
            yield return Click("Glock 17");
            yield return W(0.45f);
            yield return Click("CUSTOMIZE");

            // 4. armory
            Caption("ARMORY", "Optics, muzzles, barrels, stocks and ammo change velocity, drop, recoil and sound", 4.6f);
            yield return W(0.4f);
            yield return Click("Remington M24");
            yield return W(0.6f);
            yield return Click("OPTIC");
            yield return W(0.55f);
            yield return Click("OPTIC");
            yield return W(0.55f);
            yield return Click("MUZZLE");
            yield return W(0.8f);

            // 5. operators
            GameUI.MainMenu(); yield return W(0.35f);
            yield return Click("OPERATORS");
            Caption("OPERATORS", "Pick who carries the rifle  ·  seen in third person in every level", 3f);
            yield return W(0.35f);
            yield return Click("VIPER"); yield return W(0.7f);
            yield return Click("GHOST"); yield return W(0.7f);

            // 6. settings
            GameUI.MainMenu(); yield return W(0.3f);
            yield return Click("SETTINGS");
            Caption("SETTINGS", "Sensitivity, field of view, and graphics presets tuned for 2 GB laptop GPUs", 2.6f);
            yield return W(0.4f);
            yield return Hover("Third-person camera", 0.4f);
            yield return Hover("Wind readout", 0.4f);
            yield return W(0.2f);

            // 7. free range
            GameUI.MainMenu(); yield return W(0.3f);
            yield return Click("FREE RANGE");
            Caption("FREE RANGE", "Any weapon, environment, target, distance and wind  ·  no clock", 3f);
            yield return W(0.4f);
            yield return Click("DISTANCE");
            yield return W(0.5f);
            yield return Click("START", false);

            // 8. in level
            guard = 0;
            while (Find("BEGIN", false) == null && guard < 900) { guard++; yield return null; }
            yield return W(0.9f);
            yield return Click("BEGIN", false);
            In.pointer = new Vector2(-100, -100);
            yield return W(0.3f);

            Caption("THIRD PERSON", "Your operator holds the gun  ·  press V for first person", 2.6f);
            var pc = PlayerController.I;
            float baseYaw = pc ? pc.yaw : 0;
            for (int i = 0; i < Mathf.RoundToInt(2.4f * Fps) && pc; i++)
            {
                float t = i / (2.4f * Fps);
                float target = baseYaw + Mathf.Sin(t * Mathf.PI * 2f) * 16f;
                In.look = new Vector2(Mathf.DeltaAngle(pc.yaw, target) * 0.12f, (Mathf.Sin(t * Mathf.PI) * 0.06f));
                yield return null;
            }
            In.look = Vector2.zero;

            Caption("REAL BALLISTICS", "Bullet drop, wind drift and time of flight  ·  hold Shift to steady the scope", 5.6f);
            var targets = FindObjectsByType<Target>(FindObjectsSortMode.None).Where(t => t && t.alive && pc && Vector3.Distance(t.transform.position, pc.head.position) > 20f)
                .OrderBy(t => Vector3.Angle(pc.head.forward, t.transform.position - pc.head.position)).Take(3).ToList();
            In.HoldMouse(1, true);
            yield return W(0.5f);
            foreach (var tg in targets)
            {
                if (!tg) continue;
                var tt = tg;
                yield return AimAt(() => Holdover(Center(tt)), 0.9f, 6f);
                In.Hold(KeyCode.LeftShift, true);
                yield return AimAt(() => Holdover(Center(tt)), 0.6f, 14f);
                In.Click(0);
                yield return W(0.15f);
                In.Hold(KeyCode.LeftShift, false);
                yield return W(1.1f);
            }
            In.HoldMouse(1, false);
            yield return W(0.8f);

            // 9. pause + results
            GameUI.Pause();
            yield return W(0.4f);
            In.pointer = new Vector2(Screen.width * 0.5f, Screen.height * 0.3f);
            yield return Hover("RESUME", 0.35f);
            yield return Click("END SESSION");
            guard = 0;
            while (Find("MENU") == null && guard < 300) { guard++; yield return null; }
            Caption("RESULTS", "Score, accuracy and longest hit  ·  clear levels to earn stars and unlock guns", 3.2f);
            yield return W(0.4f);
            yield return Hover("RETRY", 0.4f);
            yield return Hover("MENU", 0.5f);
            yield return W(1.6f);

            // 10. outro
            for (int i = 0; i <= 15; i++) { outroCg.alpha = i / 15f; yield return null; }
            In.pointer = new Vector2(-100, -100);
            yield return W(3.2f);

            StopRec?.Invoke();
            yield return W(0.2f);
            Restore();
            Done = true; Running = false;
        }

        void Restore()
        {
            In.Reset(); In.Demo = false;
            Settings.UnlockAll = prevUnlock; Settings.ThirdPerson = prevTps; Settings.ToggleAds = prevToggle; Settings.Operator = prevOp;
            var m24 = Db.Weapon("m24");
            if (m24 != null)
            {
                var lo = GameState.LoadoutFor(m24); var d = Loadout.Default(m24);
                foreach (AttachSlot q in Enum.GetValues(typeof(AttachSlot))) lo.Set(q, d.Get(q));
                GameState.Save();
            }
            if (es) es.enabled = true;
        }
    }
}
