using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Deadeye
{
    /// <summary>In-level heads-up display, optic overlays and briefing.</summary>
    public class HUD : MonoBehaviour
    {
        public static HUD I;
        LevelRunner run;
        RectTransform root, scopeRoot, dotRoot, crossRoot, briefing;
        Text objective, timer, scoreT, ammoT, weaponT, zeroT, windT, toastT, feedT, rangeT, stanceT, strikesT;
        RectTransform windArrow, hitMarker, breathBar, breathFill, scopeMask;
        ReticleGraphic scopeReticle, dotReticle;
        Image vignette;
        float hitMarkerT, toastT_, rangeTimer;
        readonly Queue<(string, Color)> feed = new Queue<(string, Color)>();
        float feedTimer;
        public bool briefingOpen;
        string lastBdcKey;

        public static void Create(LevelRunner r)
        {
            var go = new GameObject("HUD");
            I = go.AddComponent<HUD>(); I.run = r; I.Build();
        }

        void OnDestroy() { if (I == this) I = null; }

        void Build()
        {
            root = UIKit.Canvas("HUDCanvas", 10); root.SetParent(transform, false);
            // vignette
            vignette = UIKit.Image(root, new Color(0, 0, 0, 0.55f), "vig"); vignette.sprite = Procedural.Sprite(Procedural.Vignette()); vignette.rectTransform.Fill(); vignette.raycastTarget = false;

            // --- optics
            dotRoot = UIKit.Rect(root, "dot"); dotRoot.Fill();
            dotReticle = new GameObject("dotReticle", typeof(RectTransform)).AddComponent<ReticleGraphic>(); dotReticle.transform.SetParent(dotRoot, false);
            dotReticle.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero); dotReticle.raycastTarget = false;
            scopeRoot = UIKit.Rect(root, "scope"); scopeRoot.Fill();
            scopeReticle = new GameObject("scopeReticle", typeof(RectTransform)).AddComponent<ReticleGraphic>(); scopeReticle.transform.SetParent(scopeRoot, false);
            scopeReticle.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero); scopeReticle.raycastTarget = false;
            var maskImg = UIKit.Image(scopeRoot, Color.white, "mask"); maskImg.sprite = Procedural.Sprite(Procedural.ScopeMask()); maskImg.raycastTarget = false;
            scopeMask = maskImg.rectTransform; scopeMask.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 1000));
            // black side bars around the round mask
            foreach (var side in new[] { -1, 1 })
            {
                var bar = UIKit.Image(scopeMask, Color.black, "bar"); bar.raycastTarget = false;
                bar.rectTransform.Place(new Vector2(side < 0 ? -3 : 1, -1), new Vector2(side < 0 ? 0 : 4, 2), Vector2.zero, Vector2.zero);
            }
            foreach (var side in new[] { -1, 1 })
            {
                var bar = UIKit.Image(scopeMask, Color.black, "barv"); bar.raycastTarget = false;
                bar.rectTransform.Place(new Vector2(-3, side < 0 ? -3 : 1), new Vector2(4, side < 0 ? 0 : 4), Vector2.zero, Vector2.zero);
            }

            // --- hip crosshair
            crossRoot = UIKit.Rect(root, "cross"); crossRoot.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 60));
            var cdot = UIKit.Image(crossRoot, new Color(1, 1, 1, 0.8f), "c"); cdot.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4, 4));
            hitMarker = UIKit.Rect(root, "hit"); hitMarker.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            for (int i = 0; i < 4; i++)
            {
                var l = UIKit.Image(hitMarker, Color.white, "hm"); l.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3, 14));
                l.rectTransform.localRotation = Quaternion.Euler(0, 0, 45 + i * 90); l.rectTransform.anchoredPosition = Quaternion.Euler(0, 0, 45 + i * 90) * new Vector2(0, 14);
            }
            hitMarker.gameObject.SetActive(false);

            // --- top bar
            var top = UIKit.Box(root, new Color(0, 0, 0, 0.45f), "top"); top.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -64), Vector2.zero);
            objective = UIKit.Label(top, "", 24, UIKit.TextC); objective.rectTransform.Place(Vector2.zero, new Vector2(0.45f, 1), new Vector2(28, 0), Vector2.zero);
            timer = UIKit.Label(top, "", 34, UIKit.TextC, TextAnchor.MiddleCenter, FontStyle.Bold); timer.rectTransform.Fill();
            scoreT = UIKit.Label(top, "", 24, UIKit.Silver, TextAnchor.MiddleRight); scoreT.rectTransform.Place(new Vector2(0.55f, 0), Vector2.one, Vector2.zero, new Vector2(-28, 0));
            strikesT = UIKit.Label(root, "", 22, UIKit.AccentHi, TextAnchor.UpperRight, FontStyle.Bold); strikesT.rectTransform.Place(new Vector2(0.6f, 1), new Vector2(1, 1), new Vector2(0, -110), new Vector2(-28, -70));

            // --- weapon panel
            var wp = UIKit.Box(root, new Color(0, 0, 0, 0.5f), "weapon"); wp.At(new Vector2(1, 0), new Vector2(-24, 24), new Vector2(420, 150));
            weaponT = UIKit.Label(wp, "", 20, UIKit.Muted); weaponT.rectTransform.Place(new Vector2(0, 0.7f), Vector2.one, new Vector2(18, 0), new Vector2(-18, -6));
            ammoT = UIKit.Label(wp, "", 46, UIKit.TextC, TextAnchor.MiddleLeft, FontStyle.Bold); ammoT.rectTransform.Place(new Vector2(0, 0.25f), new Vector2(0.6f, 0.75f), new Vector2(18, 0), Vector2.zero);
            zeroT = UIKit.Label(wp, "", 18, UIKit.Silver, TextAnchor.MiddleRight); zeroT.rectTransform.Place(new Vector2(0.45f, 0.25f), new Vector2(1, 0.75f), Vector2.zero, new Vector2(-18, 0));
            stanceT = UIKit.Label(wp, "", 16, UIKit.Muted); stanceT.rectTransform.Place(Vector2.zero, new Vector2(1, 0.27f), new Vector2(18, 6), new Vector2(-18, 0));

            // --- wind & breath
            var wd = UIKit.Box(root, new Color(0, 0, 0, 0.5f), "wind"); wd.At(new Vector2(0, 0), new Vector2(24, 24), new Vector2(260, 150));
            var circle = UIKit.Image(wd, new Color(1, 1, 1, 0.12f), "circ"); circle.sprite = Procedural.Sprite(Procedural.Circle()); circle.rectTransform.At(new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(100, 100));
            windArrow = UIKit.Rect(circle.rectTransform, "arrow"); windArrow.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 80));
            var shaft = UIKit.Image(windArrow, UIKit.AccentHi, "shaft"); shaft.rectTransform.Place(new Vector2(0.3f, 0), new Vector2(0.7f, 0.8f), Vector2.zero, Vector2.zero);
            var head = UIKit.Image(windArrow, UIKit.AccentHi, "head"); head.rectTransform.Place(new Vector2(-0.6f, 0.72f), new Vector2(1.6f, 1f), Vector2.zero, Vector2.zero);
            windT = UIKit.Label(wd, "", 18, UIKit.TextC); windT.rectTransform.Place(new Vector2(0.48f, 0), Vector2.one, Vector2.zero, new Vector2(-10, 0));
            breathBar = UIKit.Box(root, new Color(1, 1, 1, 0.15f), "breath"); breathBar.At(new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(240, 6));
            breathFill = UIKit.Box(breathBar, UIKit.Silver, "fill"); breathFill.Fill();

            // --- text feeds
            feedT = UIKit.Label(root, "", 24, UIKit.TextC, TextAnchor.UpperCenter, FontStyle.Bold); feedT.rectTransform.Place(new Vector2(0.2f, 0.25f), new Vector2(0.8f, 0.42f), Vector2.zero, Vector2.zero);
            toastT = UIKit.Label(root, "", 22, UIKit.Silver, TextAnchor.MiddleCenter); toastT.rectTransform.Place(new Vector2(0.3f, 0.8f), new Vector2(0.7f, 0.86f), Vector2.zero, Vector2.zero);
            TargetMarkers.Create(root, run);
            rangeT = UIKit.Label(root, "", 22, UIKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold); rangeT.rectTransform.Place(new Vector2(0.35f, 0.56f), new Vector2(0.65f, 0.6f), Vector2.zero, Vector2.zero);
        }

        public void Briefing(LevelDef l, bool free)
        {
            briefingOpen = true;
            GameUI.Mission(l, free, $"Weapon: {run.weapon.name}  ({run.weapon.Cal.name})   ·   Muzzle velocity {run.gun.stats.muzzleVelocity:0} m/s   ·   Zero {run.gun.zero:0} m", () =>
            {
                briefingOpen = false; WeaponController.BlockUntil = Time.time + 0.5f;
                GameUI.I.Close(); GameUI.SetCursor(false);
            });
        }

        static string Nice(PlatformType p) => p == PlatformType.Standing ? "On foot" : p == PlatformType.Vehicle ? "Moving vehicle" : p.ToString();

        public static string ObjText(LevelDef l)
        {
            switch (l.objective)
            {
                case ObjectiveType.Hits: return $"{l.goal} hits";
                case ObjectiveType.Score: return $"{l.goal} points";
                case ObjectiveType.Hunt: return $"{l.goal} clean kills";
                default: return $"{l.goal} suspects";
            }
        }

        Canvas rootCanvas;
        void Update()
        {
            if (!rootCanvas && root) rootCanvas = root.GetComponent<Canvas>();
            if (rootCanvas) rootCanvas.enabled = !GameUI.Blocking;
            if (run == null || run.gun == null) return;
            var g = run.gun; var s = g.stats; var p = run.player;
            bool scoped = g.Scoped;
            // objective
            string unit = run.level.objective == ObjectiveType.Score ? $"{run.score} / {run.level.goal} pts" : $"{run.progress} / {run.level.goal}";
            string noun = run.level.objective == ObjectiveType.Hunt ? " clean kills" : run.level.objective == ObjectiveType.Eliminate ? " suspects" : run.level.objective == ObjectiveType.Hits ? " hits" : "";
            string free = run.drillDone ? $"DRILL COMPLETE  ·  {run.hits} hits" : $"DRILL {unit}{noun}";
            objective.text = (run.freeRange ? "FREE RANGE" : run.level.name.ToUpper()) + "   <color=#C9CDD2>" + (run.freeRange ? free : unit) + "</color>";
            objective.supportRichText = true;
            timer.text = run.level.timeLimit > 0 ? $"{Mathf.CeilToInt(Mathf.Max(0, run.timeLeft)) / 60}:{Mathf.CeilToInt(Mathf.Max(0, run.timeLeft)) % 60:00}" : $"{(int)run.elapsed / 60}:{(int)run.elapsed % 60:00}";
            timer.color = run.level.timeLimit > 0 && run.timeLeft < 15 ? UIKit.AccentHi : UIKit.TextC;
            int shots = Mathf.Max(1, run.Shots);
            scoreT.text = $"SCORE {run.score}    ACC {(run.Shots > 0 ? run.Landed * 100f / shots : 0):0}%";
            // weapon
            weaponT.text = $"{s.def.name.ToUpper()}  ·  {Db.Attachment(AttachSlot.Optic, s.loadout.optic)?.name}";
            ammoT.text = g.Reloading ? "RELOAD" : $"{g.ammo}<size=26><color=#8A9099> / {s.magazine}</color></size>";
            ammoT.supportRichText = true;
            zeroT.text = $"{g.mode.ToString().ToUpper()}\nZERO {g.zero:0} m" + (s.magMax > 1.01f || s.magMin > 1.01f ? $"\n{g.magnification:0.0}x" : "");
            stanceT.text = $"{p.stance.ToString().ToUpper()}{(s.bipod && (p.stance == Stance.Prone || p.rested) ? " · BIPOD" : "")}{(p.rested ? " · RESTED" : "")}{(s.suppressed ? " · SUPPRESSED" : "")}";
            // wind relative to view: arrow points where the wind is blowing TO
            if (Settings.ShowWind)
            {
                float rel = Wind.DirectionDeg - p.cam.transform.eulerAngles.y;
                windArrow.localRotation = Quaternion.Euler(0, 0, -rel);
                int clock = Mathf.RoundToInt(Mathf.Repeat(rel + 180f, 360f) / 30f); if (clock == 0) clock = 12;
                float cross = Wind.Speed * Mathf.Abs(Mathf.Sin(rel * Mathf.Deg2Rad));
                windT.text = $"WIND\n{Wind.Speed:0.0} m/s\nfrom {clock} o'clock\ncross {cross:0.0}";
            }
            else windT.text = "WIND\n(read the flags)";
            // breath
            breathBar.gameObject.SetActive(g.Aiming && p.breath < 0.999f);
            breathFill.anchorMax = new Vector2(p.breath, 1);
            // optics overlays
            var opt = Db.Attachment(AttachSlot.Optic, s.loadout.optic);
            float canvasH = root.rect.height;
            float pxPerMil = canvasH / (p.cam.fieldOfView * Mathf.Deg2Rad * 1000f);
            scopeRoot.gameObject.SetActive(scoped);
            crossRoot.gameObject.SetActive(!g.Aiming && g.adsT < 0.3f);
            bool dotOpt = g.Aiming && g.adsT > 0.85f && !scoped && (s.reticle == "dot" || s.reticle == "holo" || s.reticle == "lpvo" || s.reticle == "ring");
            dotRoot.gameObject.SetActive(dotOpt);
            if (dotOpt) { dotReticle.kind = s.reticle; dotReticle.pxPerMil = pxPerMil; dotReticle.mag = g.magnification; dotReticle.Refresh(); }
            if (scoped)
            {
                scopeReticle.kind = s.reticle;
                bool ffp = s.reticle == "mil" || s.reticle == "lpvo" || s.reticle == "acog" || s.reticle == "pso" || s.reticle == "thermal";
                scopeReticle.pxPerMil = ffp ? pxPerMil : canvasH / (Settings.Fov / Mathf.Max(1, s.magMax) * Mathf.Deg2Rad * 1000f) * 0.35f;
                scopeReticle.maxMag = s.magMax; scopeReticle.mag = g.magnification;
                scopeReticle.lit = RenderSettings.ambientIntensity < 0.5f || ThermalVision.On ? new Color(1, 0.15f, 0.1f) : new Color(0.9f, 0.1f, 0.08f);
                if (s.reticle == "acog" || s.reticle == "pso") UpdateBdc(g);
                scopeReticle.Refresh();
                float size = canvasH * 0.98f;
                scopeMask.sizeDelta = new Vector2(size, size);
                // eyebox: recoil and sway shift the exit pupil
                // tiny eyebox shift only under recoil; the reticle and tube stay centred while you aim
                Vector2 shift = p.recoilOffset * -6f;
                scopeMask.anchoredPosition = Vector2.Lerp(scopeMask.anchoredPosition, Vector2.ClampMagnitude(shift, 25f), Time.deltaTime * 12f);
            }
            vignette.color = new Color(0, 0, 0, scoped ? 0 : 0.5f);
            // range finder
            if (In.KeyDown(KeyCode.T))
            {
                if (Physics.Raycast(p.cam.transform.position, p.cam.transform.forward, out var hit, 4000f, ~(1 << LevelRunner.PlayerLayer), QueryTriggerInteraction.Ignore))
                {
                    float horiz = Vector3.Distance(new Vector3(hit.point.x, 0, hit.point.z), new Vector3(p.cam.transform.position.x, 0, p.cam.transform.position.z));
                    float angle = Mathf.Asin(Mathf.Clamp((hit.point.y - p.cam.transform.position.y) / Mathf.Max(0.1f, hit.distance), -1, 1)) * Mathf.Rad2Deg;
                    rangeT.text = $"RANGE {hit.distance:0} m   (horizontal {horiz:0} m, {angle:+0;-0}°)";
                }
                else rangeT.text = "RANGE ----";
                rangeTimer = 3f;
            }
            rangeTimer -= Time.deltaTime; rangeT.gameObject.SetActive(rangeTimer > 0);
            // markers & feeds
            hitMarkerT -= Time.deltaTime; hitMarker.gameObject.SetActive(hitMarkerT > 0);
            toastT_ -= Time.deltaTime; toastT.gameObject.SetActive(toastT_ > 0);
            feedTimer -= Time.deltaTime;
            if (feedTimer <= 0 && feed.Count > 0) { var f = feed.Dequeue(); feedT.text = f.Item1; feedT.color = f.Item2; feedTimer = 2.2f; }
            if (feedTimer <= -0.5f) feedT.text = "";
        }

        void UpdateBdc(WeaponController g)
        {
            string key = g.stats.def.id + g.zero + g.stats.muzzleVelocity;
            if (key == lastBdcKey) return;
            lastBdcKey = key;
            scopeReticle.bdc.Clear();
            var s = g.stats;
            float zeroAng = Ballistics.ZeroAngle(s.muzzleVelocity, s.bc, s.sightHeight, g.zero);
            for (int r = 300; r <= 1000; r += 100)
            {
                if (r <= g.zero) continue;
                Ballistics.Simulate(s.muzzleVelocity, s.bc, zeroAng, r, out float y, out _);
                float dropBelowLos = s.sightHeight - y;
                float mil = dropBelowLos / r * 1000f;
                if (mil > 0.2f && mil < 18f) scopeReticle.bdc.Add((mil, (r / 100).ToString()));
            }
        }

        public void HitFeedback(HitResult r, float tof)
        {
            hitMarkerT = 0.18f;
            foreach (var im in hitMarker.GetComponentsInChildren<Image>()) im.color = r.civilian ? UIKit.AccentHi : r.wounded ? UIKit.Gold : Color.white;
            AudioFX.Play2D(SoundSynth.Mech("hit"), 0.35f);
            var col = r.civilian ? UIKit.AccentHi : r.wounded ? UIKit.Gold : r.points > 0 ? UIKit.TextC : UIKit.Muted;
            string pts = r.points == 0 ? "" : (r.points > 0 ? $"  +{r.points}" : $"  {r.points}");
            feed.Enqueue(($"{r.label}{pts}\n<size=18>{r.distance:0} m  ·  time of flight {tof:0.00} s  ·  impact {r.hit.velocity.magnitude:0} m/s  ·  {r.hit.energy:0} J</size>", col));
            feedT.supportRichText = true;
            if (feedTimer > 0.6f) feedTimer = 0.6f;
        }

        public void MissFeedback(string s, Vector3 at)
        {
            feed.Enqueue(($"<size=20>{s}</size>", UIKit.Muted));
            feedT.supportRichText = true;
            if (feedTimer > 0.8f) feedTimer = 0.8f;
        }

        public void Strike(int n)
        {
            strikesT.text = "CIVILIAN STRIKES  " + new string('X', n) + new string('-', Mathf.Max(0, 3 - n));
            AudioFX.Play2D(SoundSynth.Mech("dry"), 1f, 0.5f);
        }

        public static void Toast(string s, float seconds = 1.6f) { if (I) { I.toastT.text = s; I.toastT_ = seconds; } }
    }
}
