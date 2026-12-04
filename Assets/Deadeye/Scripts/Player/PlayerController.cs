using UnityEngine;

namespace Deadeye
{
    public enum Stance { Standing, Crouched, Prone, Seated }

    /// <summary>First-person shooter body: look, move, stance, breathing, sway and recoil state.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController I;
        public Camera cam;
        public Transform head, weaponHolder;
        public CharacterController cc;
        public Stance stance = Stance.Standing;
        public PlatformType platform = PlatformType.Standing;
        public bool canMove = true, canChangeStance = true, rested; // rested = bench bags / sandbags
        public Transform attachTo;   // moving platforms (helicopter seat, truck bed)
        public float yaw, pitch;
        public float yawLimit = 999f; float yawCenter;
        public Vector3 velocity;
        public bool IsMoving => new Vector2(velocity.x, velocity.z).magnitude > 0.4f || (mover != null && mover.Shake > 0.2f);
        public IPlatformMotion mover;

        // aim perturbations (degrees)
        public Vector2 swayOffset, recoilOffset, recoilVel;
        public float breath = 1f;          // stamina for holding breath (0..1)
        public bool holdingBreath;
        float breathShake, swayT;
        public float baseFov = 70f;
        public CharacterRig character;
        public float tpsBlend = 1f;
        float heightTarget = 1.62f, height = 1.62f;
        public float lookSensitivity = 2f;
        float lastAttachYaw;

        public void AttachFacing(float relativeYaw, float limit)
        {
            lastAttachYaw = attachTo ? attachTo.eulerAngles.y : 0;
            yaw = lastAttachYaw + relativeYaw; yawCenter = yaw; yawLimit = limit; pitch = 8f;
            if (cc) cc.enabled = false;
        }

        void Awake()
        {
            I = this;
            cc = GetComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.9f, 0);
            head = new GameObject("Head").transform; head.SetParent(transform, false); head.localPosition = new Vector3(0, 1.62f, 0);
            var camGO = new GameObject("PlayerCamera");
            camGO.tag = "MainCamera";
            camGO.transform.SetParent(head, false);
            cam = camGO.AddComponent<Camera>();
            cam.nearClipPlane = 0.015f; cam.farClipPlane = 4000f;
            camGO.AddComponent<AudioListener>();
            weaponHolder = new GameObject("WeaponHolder").transform; weaponHolder.SetParent(camGO.transform, false);
            GraphicsQuality.SetupCamera(cam);
        }

        public void Place(Transform spawn, PlatformType p)
        {
            platform = p;
            cc.enabled = false;
            transform.position = spawn.position; transform.rotation = Quaternion.identity;
            yaw = spawn.eulerAngles.y; yawCenter = yaw; pitch = 0;
            canMove = p == PlatformType.Standing || p == PlatformType.Rooftop;
            canChangeStance = p == PlatformType.Standing || p == PlatformType.Rooftop || p == PlatformType.Prone;
            rested = p == PlatformType.Bench;
            stance = p == PlatformType.Prone ? Stance.Prone : (p == PlatformType.Bench || p == PlatformType.Helicopter) ? Stance.Seated : Stance.Standing;
            yawLimit = p == PlatformType.Helicopter ? 100f : (p == PlatformType.Bench || p == PlatformType.Prone ? 70f : 999f);
            cc.enabled = attachTo == null;
            height = heightTarget = StanceHeight();
        }

        float StanceHeight()
        {
            switch (stance)
            {
                case Stance.Crouched: return 1.05f;
                case Stance.Prone: return 0.32f;
                case Stance.Seated: return platform == PlatformType.Bench ? 1.15f : 1.2f;
                default: return 1.62f;
            }
        }

        public float StanceSwayMul
        {
            get
            {
                float m = stance == Stance.Prone ? 0.3f : stance == Stance.Crouched ? 0.62f : stance == Stance.Seated ? 0.7f : 1f;
                if (rested) m *= 0.28f;
                if (mover != null) m *= 1.2f;
                if (IsMoving && mover == null) m *= 3f;
                return m;
            }
        }

        public float StanceRecoilMul => stance == Stance.Prone ? 0.7f : stance == Stance.Crouched ? 0.88f : rested ? 0.75f : 1f;

        void Update()
        {
            if (GameUI.Blocking) return;
            float dt = Time.deltaTime;
            var wc = WeaponController.I;
            float fovScale = cam.fieldOfView / baseFov;
            float sens = Settings.Sensitivity * (wc != null && wc.Aiming ? Settings.AdsSensitivity : 1f) * fovScale;
            if (In.Demo) { yaw += In.look.x; pitch -= In.look.y; }
            else
            {
                yaw += Input.GetAxisRaw("Mouse X") * sens;
                pitch -= Input.GetAxisRaw("Mouse Y") * sens * (Settings.InvertY ? -1 : 1);
            }
            pitch = Mathf.Clamp(pitch, stance == Stance.Prone ? -25f : -85f, stance == Stance.Prone ? 30f : 85f);
            if (yawLimit < 360f) yaw = yawCenter + Mathf.Clamp(Mathf.DeltaAngle(yawCenter, yaw), -yawLimit, yawLimit);

            // stance
            if (canChangeStance)
            {
                if (In.KeyDown(KeyCode.C)) stance = stance == Stance.Crouched ? Stance.Standing : Stance.Crouched;
                if (In.KeyDown(KeyCode.Z)) stance = stance == Stance.Prone ? Stance.Standing : Stance.Prone;
                if (platform == PlatformType.Prone && stance == Stance.Standing) stance = Stance.Crouched;
            }
            heightTarget = StanceHeight();
            height = Mathf.Lerp(height, heightTarget, dt * 8f);
            head.localPosition = new Vector3(0, height, 0);

            // breathing
            bool aiming = wc != null && wc.Aiming;
            holdingBreath = aiming && In.Key(KeyCode.LeftShift) && breath > 0.02f && breathShake <= 0;
            if (holdingBreath) { breath -= dt / 7f; if (breath <= 0.02f) breathShake = 3f; }
            else breath = Mathf.Min(1f, breath + dt / (breathShake > 0 ? 6f : 3.5f));
            breathShake = Mathf.Max(0, breathShake - dt);

            // movement
            if (attachTo != null)
            {
                float ay = attachTo.eulerAngles.y;
                float dy = Mathf.DeltaAngle(lastAttachYaw, ay);
                yaw += dy; yawCenter += dy; lastAttachYaw = ay;
                transform.position = attachTo.position; transform.rotation = Quaternion.identity;
                velocity = Vector3.zero;
            }
            else if (canMove && cc.enabled)
            {
                Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward, right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
                Vector2 inp = new Vector2(In.AxisRaw("Horizontal"), In.AxisRaw("Vertical"));
                if (inp.sqrMagnitude > 1) inp.Normalize();
                bool sprint = In.Key(KeyCode.LeftShift) && !aiming && stance == Stance.Standing;
                float speed = (stance == Stance.Prone ? 0.8f : stance == Stance.Crouched ? 2.2f : sprint ? 6.2f : 4f) * (aiming ? 0.55f : 1f) * (wc ? wc.stats.moveMul : 1f);
                Vector3 target = (fwd * inp.y + right * inp.x) * speed;
                velocity.x = Mathf.Lerp(velocity.x, target.x, dt * 10f); velocity.z = Mathf.Lerp(velocity.z, target.z, dt * 10f);
                if (cc.isGrounded) { velocity.y = -1f; if (In.KeyDown(KeyCode.Space) && stance == Stance.Standing) velocity.y = 4.5f; }
                else velocity.y += Physics.gravity.y * dt;
                cc.Move(velocity * dt);
            }
            else velocity = Vector3.zero;

            // sway: figure-of-eight + breathing cycle
            float sway = (wc != null ? wc.stats.swayDeg : 0.5f) * StanceSwayMul;
            if (!aiming) sway *= 1.6f;
            if (holdingBreath) sway *= 0.08f;
            if (breathShake > 0) sway *= 2.3f;
            swayT += dt;
            float breathCycle = holdingBreath ? 0 : Mathf.Sin(swayT * Mathf.PI * 2f / 4.2f) * sway * 0.6f;
            Vector2 target2 = new Vector2(
                (Mathf.PerlinNoise(swayT * 0.22f, 1.7f) - 0.5f) * 2f * sway + Mathf.Sin(swayT * 0.6f) * sway * 0.3f,
                (Mathf.PerlinNoise(4.1f, swayT * 0.22f) - 0.5f) * 2f * sway + Mathf.Sin(swayT * 1.2f) * sway * 0.15f + breathCycle);
            if (mover != null) target2 += mover.AimJitter;
            swayOffset = Vector2.Lerp(swayOffset, target2, dt * 4f);

            // recoil spring: offset returns towards zero, most of the climb is permanent (pitch)
            recoilOffset += recoilVel * dt;
            recoilVel = Vector2.Lerp(recoilVel, Vector2.zero, dt * 18f);
            float rec = wc != null ? wc.stats.recoveryRate : 8f;
            recoilOffset = Vector2.Lerp(recoilOffset, Vector2.zero, dt * rec);

            if (In.KeyDown(KeyCode.V)) Settings.ThirdPerson = !Settings.ThirdPerson;
            Vector2 total = swayOffset + recoilOffset;
            head.localRotation = Quaternion.Euler(pitch - total.y, 0, 0);
            transform.rotation = Quaternion.Euler(0, yaw + total.x, 0);
            if (mover != null) cam.transform.localRotation = Quaternion.Euler(mover.CameraTilt);
            else cam.transform.localRotation = Quaternion.identity;
            UpdateThirdPerson(dt);
        }

        void UpdateThirdPerson(float dt)
        {
            var wc = WeaponController.I;
            // any aiming = first-person eye position, so the sight line, reticle and bullet origin coincide
            bool aiming = wc != null && (wc.Aiming || wc.adsT > 0.02f);
            float target = character != null && Settings.ThirdPerson && !aiming ? 1f : 0f;
            tpsBlend = Mathf.MoveTowards(tpsBlend, target, dt * (target < tpsBlend ? 14f : 5f));
            Vector3 off = stance == Stance.Prone ? new Vector3(0.45f, 0.45f, -1.5f) : stance == Stance.Crouched ? new Vector3(0.5f, 0.25f, -1.8f) : new Vector3(0.55f, 0.18f, -2.1f);
            if (attachTo != null) off = new Vector3(0.6f, 0.25f, -1.9f);
            Vector3 local = off * Mathf.SmoothStep(0, 1, tpsBlend);
            if (local.sqrMagnitude > 0.0001f)
            {
                Vector3 desired = head.TransformPoint(local);
                Vector3 from = head.position; Vector3 d = desired - from;
                if (Physics.SphereCast(from, 0.18f, d.normalized, out var hit, d.magnitude, Ground.Mask & ~(1 << LevelRunner.TargetLayer), QueryTriggerInteraction.Ignore))
                    local = head.InverseTransformPoint(from + d.normalized * Mathf.Max(0.05f, hit.distance - 0.05f));
            }
            cam.transform.localPosition = local;
            if (character) character.SetHidden(tpsBlend < 0.35f);
        }

        public void SetCharacter(string name)
        {
            if (character) Destroy(character.gameObject);
            character = CharacterRig.Spawn(name);
            if (character == null) return;
            character.player = this;
            SetLayer(character.gameObject, LevelRunner.PlayerLayer);
        }

        static void SetLayer(GameObject g, int l) { g.layer = l; foreach (Transform c in g.transform) SetLayer(c.gameObject, l); }

        /// <summary>Apply a shot's recoil. vertical/horizontal in degrees.</summary>
        public void ApplyRecoil(float vertical, float horizontal)
        {
            // ~65% of muzzle climb is transient (shooter's natural point of aim recovery), the rest moves the aim permanently.
            pitch -= vertical * 0.25f;
            yaw += horizontal * 0.25f;
            recoilVel += new Vector2(horizontal * 0.75f, vertical * 0.75f) * 22f;
        }

        public Vector3 AimDirection => cam.transform.forward;
    }

    public interface IPlatformMotion
    {
        float Shake { get; }
        Vector2 AimJitter { get; }
        Vector3 CameraTilt { get; }
    }
}
