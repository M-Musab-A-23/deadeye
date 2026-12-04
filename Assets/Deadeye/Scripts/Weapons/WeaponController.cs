using System.Collections;
using UnityEngine;

namespace Deadeye
{
    /// <summary>Handles firing, ballistics launch, recoil, ADS, optics, zeroing, cycling and reloading.</summary>
    public class WeaponController : MonoBehaviour
    {
        public static WeaponController I;
        public WeaponStats stats;
        public GunRig rig, worldRig;
        public static float BlockUntil;
        public Vector3 AimPoint;
        GunRig Active => player != null && player.tpsBlend > 0.35f && worldRig ? worldRig : rig;
        public PlayerController player;
        public int ammo, reserve = 9999;
        public bool chambered = true;
        public FireMode mode;
        public float zero = 100f;
        public float magnification = 1f;
        public float adsT;
        public bool Aiming { get; private set; }
        public bool Scoped => Aiming && adsT > 0.85f && magnification >= 1.4f;
        public bool Reloading { get; private set; }
        public bool Cycling { get; private set; }
        public int ShotsFired;
        public float lastShot = -10f;
        int burstLeft, heatShots;
        float nextShot;
        Light flashLight;
        Transform flashQuad;
        string acoustics = "open";
        Vector3 hipPos, kickPos; Vector3 kickRot;
        GameObject laserDot;
        public System.Action onShot;

        public static WeaponController Equip(PlayerController p, WeaponDef w, Loadout l, EnvironmentId env)
        {
            if (I) Destroy(I.gameObject);
            var go = new GameObject("Weapon");
            go.transform.SetParent(p.weaponHolder, false);
            var wc = go.AddComponent<WeaponController>();
            wc.player = p;
            wc.Setup(new WeaponStats(w, l), env);
            return wc;
        }

        void Awake() { I = this; }

        void Setup(WeaponStats s, EnvironmentId env)
        {
            stats = s;
            rig = GunRig.Build(s, transform, true);
            if (player.character)
            {
                worldRig = GunRig.Build(s, null, false);
                worldRig.gameObject.name = "WorldGun";
                SetLayerAll(worldRig.gameObject, 9);
                player.character.gun = worldRig;
            }
            ammo = s.magazine; chambered = true;
            mode = s.def.modes[s.def.modes.Length - 1];
            if (s.def.category == WeaponCategory.Sniper || s.def.category == WeaponCategory.DMR || s.def.category == WeaponCategory.Hunting) mode = s.def.modes[0];
            magnification = s.magMin;
            zero = DefaultZero();
            acoustics = SoundSynth.EnvAcoustics(env);
            bool handgun = s.def.category == WeaponCategory.Pistol || s.def.category == WeaponCategory.Revolver || s.def.category == WeaponCategory.MachinePistol;
            hipPos = handgun ? new Vector3(0.14f, -0.15f, 0.36f) : new Vector3(0.13f, -0.14f, 0.22f);
            transform.localPosition = hipPos;
            // muzzle flash
            var lgo = new GameObject("FlashLight"); lgo.transform.SetParent(rig.muzzle, false);
            flashLight = lgo.AddComponent<Light>(); flashLight.type = LightType.Point; flashLight.range = 6; flashLight.color = new Color(1f, 0.72f, 0.4f); flashLight.intensity = 0; flashLight.shadows = LightShadows.None;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(rig.muzzle, false); q.transform.localScale = Vector3.zero;
            q.GetComponent<Renderer>().sharedMaterial = Assets.UnlitTex(Procedural.SoftDot(), new Color(1f, 0.75f, 0.35f, 1f));
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flashQuad = q.transform;
            if (s.loadout.under == "laser")
            {
                laserDot = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(laserDot.GetComponent<Collider>());
                laserDot.GetComponent<Renderer>().sharedMaterial = Assets.UnlitTex(Procedural.SoftDot(), new Color(1, 0.05f, 0.05f, 1));
                laserDot.transform.localScale = Vector3.one * 0.05f;
            }
        }

        void OnDestroy() { if (laserDot) Destroy(laserDot); if (worldRig) Destroy(worldRig.gameObject); if (I == this) { I = null; GraphicsQuality.SetScoped(false); ThermalVision.Set(false); } }
        static void SetLayerAll(GameObject g, int l) { g.layer = l; foreach (Transform c in g.transform) SetLayerAll(c.gameObject, l); }
        void Kick(float a) { rig.KickBolt(a); if (worldRig) worldRig.KickBolt(a); }
        void MagAnim(float t) { MagAnim(t); if (worldRig) worldRig.AnimateMag(t); }

        float DefaultZero()
        {
            switch (stats.def.category)
            {
                case WeaponCategory.Pistol: case WeaponCategory.Revolver: case WeaponCategory.MachinePistol: case WeaponCategory.Shotgun: return 25;
                case WeaponCategory.SMG: return 50;
                case WeaponCategory.AntiMateriel: return 300;
                default: return 100;
            }
        }

        public float MaxZero => stats.magMin >= 3 || stats.magMax >= 6 ? 2000 : (stats.def.category == WeaponCategory.Pistol || stats.def.category == WeaponCategory.Revolver || stats.def.category == WeaponCategory.MachinePistol || stats.def.category == WeaponCategory.Shotgun ? 100 : stats.def.category == WeaponCategory.SMG ? 200 : 600);

        void Update()
        {
            if (GameUI.Blocking || player == null) return;
            float dt = Time.deltaTime;
            bool wantAim = Settings.ToggleAds ? (In.MouseDown(1) ? !Aiming : Aiming) : In.Mouse(1);
            if (Reloading && stats.def.action != ActionType.Bolt) wantAim = false;
            Aiming = wantAim;
            adsT = Mathf.MoveTowards(adsT, Aiming ? 1f : 0f, dt / Mathf.Max(0.05f, stats.adsTime));

            // fire mode
            if (In.KeyDown(KeyCode.B) && stats.def.modes.Length > 1)
            {
                int i = System.Array.IndexOf(stats.def.modes, mode);
                mode = stats.def.modes[(i + 1) % stats.def.modes.Length];
                AudioFX.Play2D(SoundSynth.Mech("select"), 0.5f);
                HUD.Toast("Fire mode: " + mode.ToString().ToUpper());
            }
            // zeroing
            if (In.KeyDown(KeyCode.PageUp) || In.KeyDown(KeyCode.Equals)) { zero = Mathf.Min(MaxZero, zero + ZeroStep(true)); AudioFX.Play2D(SoundSynth.Mech("zoom"), 0.6f); }
            if (In.KeyDown(KeyCode.PageDown) || In.KeyDown(KeyCode.Minus)) { zero = Mathf.Max(25, zero - ZeroStep(false)); AudioFX.Play2D(SoundSynth.Mech("zoom"), 0.6f); }
            // magnification
            float wheel = In.Axis("Mouse ScrollWheel");
            if (Aiming && stats.magMax > stats.magMin && Mathf.Abs(wheel) > 0.01f)
            {
                magnification = Mathf.Clamp(magnification * (wheel > 0 ? 1.2f : 1f / 1.2f), stats.magMin, stats.magMax);
                AudioFX.Play2D(SoundSynth.Mech("zoom"), 0.4f);
            }
            // reload
            if (In.KeyDown(KeyCode.R) && !Reloading && ammo < stats.magazine) StartCoroutine(Reload());

            // fire
            bool trigger = mode == FireMode.Auto ? In.Mouse(0) : In.MouseDown(0);
            if (In.MouseDown(0) && mode == FireMode.Burst) burstLeft = 3;
            if (mode == FireMode.Burst) trigger = burstLeft > 0;
            // aim point under the crosshair (third-person shots and the operator's arms use it)
            var camT = player.cam.transform;
            AimPoint = Physics.Raycast(camT.position, camT.forward, out var aimHit, 3000f, Ground.Mask | (1 << LevelRunner.TargetLayer), QueryTriggerInteraction.Ignore) && aimHit.distance > 2.5f
                ? aimHit.point : camT.position + camT.forward * 1500f;
            if (player.character) player.character.aimPoint = AimPoint;
            if (Time.time < BlockUntil) trigger = false;
            if (trigger && Time.time >= nextShot && !Cycling)
            {
                if (Reloading && (stats.def.tubeMag) && ammo > 0) { StopAllCoroutines(); Reloading = false; }
                if (!Reloading)
                {
                    if (ammo <= 0 || !chambered) { if (In.MouseDown(0)) AudioFX.Play2D(SoundSynth.Mech("dry"), 0.8f); burstLeft = 0; }
                    else Fire();
                }
            }
            if (Time.time - lastShot > 0.5f) heatShots = Mathf.Max(0, heatShots - 1);

            UpdateView(dt);
            UpdateFov(dt);
            UpdateLaser();
            if (flashLight.intensity > 0) flashLight.intensity = Mathf.MoveTowards(flashLight.intensity, 0, dt * 120f);
            flashQuad.localScale = Vector3.MoveTowards(flashQuad.localScale, Vector3.zero, dt * 4f);
            ThermalVision.Set(stats.thermal && Scoped);
            GraphicsQuality.SetScoped(Scoped);
        }

        float ZeroStep(bool up) => zero < 100 || (zero == 100 && !up) ? 25 : zero < 500 || (zero == 500 && !up) ? 50 : 100;

        void Fire()
        {
            float now = Time.time;
            ammo--;
            lastShot = now; ShotsFired++; heatShots++;
            if (mode == FireMode.Burst) burstLeft--;
            nextShot = now + (mode == FireMode.Semi && stats.def.action != ActionType.Bolt ? Mathf.Max(stats.cycleTime, 0.075f) : stats.cycleTime);

            var cam = player.cam.transform;
            bool ads = adsT > 0.7f;
            bool tps = player.tpsBlend > 0.35f && worldRig;
            Vector3 eye = player.head.position;   // true eye point, independent of the third-person camera offset
            Vector3 origin = eye - cam.up * stats.sightHeight;
            if (!ads) origin = Vector3.Lerp(origin, rig.muzzle.position, 0.5f);
            float zeroAng = Ballistics.ZeroAngle(stats.muzzleVelocity, stats.bc, stats.sightHeight, zero) * Mathf.Rad2Deg;
            float heat = stats.heatDrift * heatShots / 60f; // MOA → deg
            Vector3 baseDir = Quaternion.AngleAxis(-(zeroAng + heat), cam.right) * cam.forward;
            if (tps)
            {
                origin = worldRig.muzzle.position;
                baseDir = (AimPoint - origin).normalized;
                baseDir = Quaternion.AngleAxis(-heat, cam.right) * baseDir;
            }
            if (!ads)
            {
                float hip = stats.hipSpreadDeg * (player.IsMoving ? 1.8f : 1f) * (player.stance == Stance.Crouched ? 0.8f : 1f);
                baseDir = Cone(baseDir, hip * 0.5f);
            }
            float precDeg = stats.spreadMoa / 60f * 0.5f;
            Vector3 shotDir = Cone(baseDir, precDeg);
            bool tracer = stats.def.category == WeaponCategory.Sniper || stats.def.category == WeaponCategory.AntiMateriel || stats.def.category == WeaponCategory.DMR || (Scoped && magnification >= 4);
            if (stats.pellets > 1)
                for (int i = 0; i < stats.pellets; i++) BulletSystem.I.Fire(stats, origin, Cone(shotDir, stats.patternDeg * 0.5f), true, false);
            else BulletSystem.I.Fire(stats, origin, shotDir, false, tracer);
            BulletSystem.Fired += stats.pellets > 1 ? 1 : 0;

            // sound — distance from the gun is ~0, play 2D with loudness
            float vol = Mathf.InverseLerp(120f, 178f, stats.loudnessDb) * 0.9f + 0.1f;
            AudioFX.Play2D(SoundSynth.Gunshot(stats, acoustics), vol * Settings.Volume, Random.Range(0.97f, 1.03f));

            // flash
            if (!stats.suppressed)
            {
                flashLight.intensity = 6f * stats.flash + 1f;
                flashQuad.localScale = Vector3.one * (0.08f + 0.25f * stats.flash);
                var m = Active.muzzle;
                if (flashLight.transform.parent != m) { flashLight.transform.SetParent(m, false); flashQuad.SetParent(m, false); flashQuad.localPosition = Vector3.zero; }
                flashQuad.rotation = Quaternion.LookRotation(cam.forward) * Quaternion.Euler(0, 0, Random.Range(0, 360));
            }

            // recoil
            float mul = player.StanceRecoilMul;
            bool bipodded = stats.bipod && (player.stance == Stance.Prone || player.rested);
            if (bipodded) mul *= 0.4f;
            float v = stats.kickDeg * mul * Random.Range(0.9f, 1.1f);
            float pattern = (Mathf.PerlinNoise(stats.def.id.GetHashCode() % 100, ShotsFired * 0.37f) - 0.5f) * 2f; // learnable spray pattern
            float h = stats.kickHorizDeg * mul * (pattern + stats.def.horizBias);
            player.ApplyRecoil(v, h);
            if (player.character) player.character.Kick(Mathf.Clamp(stats.freeRecoilVel / 3f, 0.3f, 1.5f) * mul);
            kickPos += new Vector3(0, 0.004f, -0.035f) * Mathf.Clamp(stats.freeRecoilVel / 3f, 0.3f, 2.2f) * mul;
            kickRot += new Vector3(-v * 3f, h, 0);

            // action
            onShot?.Invoke();
            switch (stats.def.action)
            {
                case ActionType.Bolt: case ActionType.Pump: case ActionType.Lever:
                    StartCoroutine(CycleAction()); break;
                case ActionType.Revolver: rig.RotateCylinder(); if (worldRig) worldRig.RotateCylinder(); break;
                case ActionType.Break: break;
                default:
                    Kick(1f);
                    EjectCase();
                    break;
            }
            if (ammo <= 0 && stats.def.action != ActionType.Revolver && stats.def.action != ActionType.Break) chambered = false;
            if (ammo <= 0 && (stats.def.category == WeaponCategory.Pistol || stats.def.category == WeaponCategory.MachinePistol)) Kick(0.5f); // slide lock
            if (ammo == 0 && stats.def.id == "garand") AudioFX.Play2D(SoundSynth.Mech("ping"), 0.7f);
        }

        IEnumerator CycleAction()
        {
            Cycling = true;
            yield return new WaitForSeconds(0.12f);
            if (ammo > 0 || stats.def.action != ActionType.Bolt)
            {
                string snd = stats.def.action == ActionType.Pump ? "pump" : stats.def.action == ActionType.Lever ? "lever" : "bolt";
                AudioFX.Play2D(SoundSynth.Mech(snd), 0.8f);
                Kick(1f);
                yield return new WaitForSeconds(stats.cycleTime * 0.4f);
                EjectCase();
                yield return new WaitForSeconds(stats.cycleTime * 0.6f);
                chambered = ammo > 0;
            }
            Cycling = false;
        }

        void EjectCase()
        {
            var ar = Active;
            if (!ar.eject) return;
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(c.GetComponent<Collider>());
            float len = stats.def.Cal.soundClass == "fifty" ? 0.1f : stats.def.Cal.soundClass == "shotgun" ? 0.07f : stats.def.Cal.massG > 9 ? 0.06f : 0.035f;
            c.transform.localScale = new Vector3(0.012f, len * 0.5f, 0.012f) * (stats.def.Cal.soundClass == "fifty" ? 1.7f : stats.def.Cal.soundClass == "shotgun" ? 1.8f : 1f);
            c.transform.position = ar.eject.position;
            c.transform.rotation = Random.rotation;
            c.GetComponent<Renderer>().sharedMaterial = Assets.Finish(stats.def.Cal.soundClass == "shotgun" ? "Paint_Red" : "Brass");
            c.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var rb = c.AddComponent<Rigidbody>();
            rb.mass = 0.01f;
            var cam = player.cam.transform;
            rb.linearVelocity = cam.right * Random.Range(2.5f, 4f) + cam.up * Random.Range(1.5f, 3f) - cam.forward * 0.5f + player.velocity;
            rb.angularVelocity = Random.insideUnitSphere * 30f;
            c.AddComponent<SphereCollider>().radius = 0.5f;
            Destroy(c, 2.5f);
            AudioFX.PlayAt(SoundSynth.Mech(stats.def.Cal.soundClass == "shotgun" ? "shell" : "brass"), player.transform.position, 0.35f, 1f, Random.Range(0.9f, 1.15f), false);
        }

        IEnumerator Reload()
        {
            Reloading = true;
            bool empty = ammo == 0;
            var w = stats.def;
            if (w.tubeMag)
            {
                // shell by shell — interruptible by pulling the trigger
                yield return new WaitForSeconds(0.25f);
                while (ammo < stats.magazine)
                {
                    yield return new WaitForSeconds(Mathf.Max(0.3f, stats.reloadTime / Mathf.Max(4, w.magSize)));
                    ammo++;
                    AudioFX.Play2D(SoundSynth.Mech("shell"), 0.7f);
                }
                if (!chambered) { AudioFX.Play2D(SoundSynth.Mech(w.action == ActionType.Lever ? "lever" : "pump"), 0.8f); Kick(1f); yield return new WaitForSeconds(0.4f); }
            }
            else if (w.action == ActionType.Revolver || w.action == ActionType.Break || w.magType == "internal")
            {
                AudioFX.Play2D(SoundSynth.Mech(w.action == ActionType.Break ? "break" : w.action == ActionType.Revolver ? "cylinder" : "bolt"), 0.8f);
                yield return new WaitForSeconds(stats.reloadTime * 0.85f);
                AudioFX.Play2D(SoundSynth.Mech(w.action == ActionType.Break ? "break" : "magin"), 0.8f);
                ammo = stats.magazine;
                yield return new WaitForSeconds(stats.reloadTime * 0.15f);
            }
            else
            {
                float T = empty ? stats.reloadEmptyTime : stats.reloadTime;
                float t = 0;
                bool outPlayed = false, inPlayed = false, chargePlayed = false;
                while (t < T)
                {
                    t += Time.deltaTime;
                    float f = t / T;
                    if (!outPlayed && f > 0.1f) { outPlayed = true; AudioFX.Play2D(SoundSynth.Mech("magout"), 0.8f); }
                    if (!inPlayed && f > 0.6f) { inPlayed = true; AudioFX.Play2D(SoundSynth.Mech("magin"), 0.9f); }
                    if (empty && !chargePlayed && f > 0.85f) { chargePlayed = true; AudioFX.Play2D(SoundSynth.Mech(w.magType == "belt" ? "bolt" : "charge"), 0.9f); Kick(1f); }
                    MagAnim(f < 0.15f ? 0 : f < 0.35f ? (f - 0.15f) / 0.2f : f < 0.5f ? 1 : f < 0.65f ? 1 - (f - 0.5f) / 0.15f : 0);
                    yield return null;
                }
                MagAnim(0);
                ammo = stats.magazine + (!empty && w.action != ActionType.Auto ? 0 : 0);
            }
            chambered = true;
            Reloading = false;
        }

        void UpdateView(float dt)
        {
            // viewmodel position: lerp hip → ADS where the sight line meets the eye
            float relief = Scoped ? 0.09f : (rig.opticGO ? 0.12f : (stats.def.category == WeaponCategory.Pistol || stats.def.category == WeaponCategory.Revolver || stats.def.category == WeaponCategory.MachinePistol ? 0.42f : 0.075f));
            Vector3 adsPos = new Vector3(0, 0, relief) - rig.eyeLocal;
            Vector3 recoilBack = new Vector3(0, 0, 0);
            float e = Mathf.SmoothStep(0, 1, adsT);
            Vector3 target = Vector3.Lerp(hipPos, adsPos, e);
            // walking bob
            if (player.IsMoving && player.mover == null)
            {
                float tb = Time.time * (player.velocity.magnitude > 5 ? 11f : 7f);
                target += new Vector3(Mathf.Sin(tb * 0.5f) * 0.008f, Mathf.Abs(Mathf.Sin(tb * 0.5f)) * 0.008f, 0) * (1 - e * 0.8f);
            }
            if (Reloading && stats.def.action != ActionType.Bolt) target += new Vector3(-0.04f, -0.05f, 0) ;
            kickPos = Vector3.Lerp(kickPos, Vector3.zero, dt * 14f);
            kickRot = Vector3.Lerp(kickRot, Vector3.zero, dt * 12f);
            transform.localPosition = target + kickPos;
            transform.localRotation = Quaternion.Euler(kickRot) * Quaternion.Euler(0, 0, Reloading ? -12f : 0);
            // hide viewmodel behind a magnified scope
            bool hide = (Scoped && magnification >= 1.4f) || (player.tpsBlend > 0.35f && worldRig);
            if (rig.gameObject.activeSelf == hide) rig.gameObject.SetActive(!hide);
            if (worldRig) worldRig.gameObject.SetActive(!(Scoped && magnification >= 1.4f));
        }

        void UpdateFov(float dt)
        {
            float baseF = Settings.Fov;
            float target = baseF;
            if (Aiming)
            {
                if (magnification >= 1.4f && adsT > 0.85f)
                    target = 2f * Mathf.Atan(Mathf.Tan(baseF * 0.5f * Mathf.Deg2Rad) / magnification) * Mathf.Rad2Deg;
                else target = Mathf.Lerp(baseF, baseF * 0.82f, adsT);
            }
            var cam = player.cam;
            cam.fieldOfView = magnification >= 1.4f && Scoped ? target : Mathf.Lerp(cam.fieldOfView, target, dt * 14f);
            player.baseFov = baseF;
        }

        void UpdateLaser()
        {
            if (!laserDot) return;
            bool on = !Scoped;
            laserDot.SetActive(on);
            if (!on) return;
            var o = Active.muzzle.position; var d = (AimPoint - o).normalized;
            if (Physics.Raycast(o, d, out var hit, 300f, ~0, QueryTriggerInteraction.Ignore))
            {
                laserDot.transform.position = hit.point + hit.normal * 0.01f;
                laserDot.transform.rotation = Quaternion.LookRotation(-hit.normal);
                laserDot.transform.localScale = Vector3.one * Mathf.Clamp(hit.distance * 0.004f, 0.015f, 0.3f);
            }
            else laserDot.SetActive(false);
        }

        static Vector3 Cone(Vector3 dir, float halfAngleDeg)
        {
            if (halfAngleDeg <= 0) return dir;
            // gaussian-ish distribution inside the cone
            float r = Mathf.Abs(Gauss() * 0.5f) * halfAngleDeg;
            float a = Random.Range(0f, 360f);
            var q = Quaternion.LookRotation(dir);
            return q * Quaternion.Euler(Mathf.Sin(a * Mathf.Deg2Rad) * r, Mathf.Cos(a * Mathf.Deg2Rad) * r, 0) * Vector3.forward;
        }

        static float Gauss()
        {
            float u1 = 1f - Random.value, u2 = Random.value;
            return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Sin(2f * Mathf.PI * u2);
        }

        /// <summary>Milliradians per screen pixel at the current magnification (for FFP reticles and holdovers).</summary>
        public float PixelsPerMil(float screenHeight)
        {
            float fovRad = player.cam.fieldOfView * Mathf.Deg2Rad;
            return screenHeight / (fovRad * 1000f);
        }
    }
}
