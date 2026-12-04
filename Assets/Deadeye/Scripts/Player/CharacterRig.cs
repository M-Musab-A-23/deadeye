using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    /// <summary>
    /// Procedurally animated operator: walk cycle, crouch, prone, seated, torso/head aim and
    /// two-bone IK arms that grip whatever weapon is equipped.
    /// </summary>
    public class CharacterRig : MonoBehaviour
    {
        public static readonly string[] Names = { "Hawk", "Viper", "Ghost", "Frost" };
        public static readonly string[] Bios =
        {
            "Desert recon marksman. Tan multicam, ballistic goggles.",
            "Jungle hunter-scout. Woodland camo, light kit.",
            "Urban counter-terror operator. Black gear, night ops.",
            "Mountain long-range specialist. Snow camo."
        };

        Transform model, hips, torso, head, uaL, faL, uaR, faR, thL, shL, thR, shR;
        Vector3 elbowL, elbowR, handL, handR, hipsRestPos;
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
        public GunRig gun;
        public PlayerController player;
        public Vector3 aimPoint;
        public bool idle;            // menu / preview pose
        public float idlePitch = 4f;
        float phase, speed, crouchW, proneW, seatW, kick;
        Renderer[] renderers;
        bool hidden;

        public static CharacterRig Spawn(string name, Transform parent = null)
        {
            var root = Assets.Spawn("Characters/Op_" + name, parent);
            if (root == null) return null;
            var c = root.AddComponent<CharacterRig>();
            c.Setup();
            return c;
        }

        void Setup()
        {
            model = transform.childCount > 0 ? transform.GetChild(0) : transform;
            Transform F(string n) => Assets.Find(model, n);
            hips = F("Hips"); torso = F("Torso"); head = F("Head");
            uaL = F("UpperArmL"); faL = F("ForearmL"); uaR = F("UpperArmR"); faR = F("ForearmR");
            thL = F("ThighL"); shL = F("ShinL"); thR = F("ThighR"); shR = F("ShinR");
            // record joint points before re-parenting
            Vector3 eL = F("ElbowL")?.position ?? faL.position, eR = F("ElbowR")?.position ?? faR.position;
            Vector3 hL = F("HandL")?.position ?? faL.position + Vector3.down * 0.3f, hR = F("HandR")?.position ?? faR.position + Vector3.down * 0.3f;
            torso.SetParent(hips, true); head.SetParent(torso, true);
            uaL.SetParent(torso, true); uaR.SetParent(torso, true); faL.SetParent(uaL, true); faR.SetParent(uaR, true);
            thL.SetParent(hips, true); thR.SetParent(hips, true); shL.SetParent(thL, true); shR.SetParent(thR, true);
            elbowL = uaL.InverseTransformPoint(eL); elbowR = uaR.InverseTransformPoint(eR);
            handL = faL.InverseTransformPoint(hL); handR = faR.InverseTransformPoint(hR);
            foreach (var t in new[] { hips, torso, head, uaL, faL, uaR, faR, thL, shL, thR, shR }) rest[t] = t.localRotation;
            hipsRestPos = hips.localPosition;
            renderers = GetComponentsInChildren<Renderer>();
            foreach (var r in renderers) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
        }

        public void SetHidden(bool h)
        {
            if (h == hidden) return;
            hidden = h;
            foreach (var r in renderers) r.shadowCastingMode = h ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            if (gun) foreach (var r in gun.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = h ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }

        public void Kick(float amount) { kick = Mathf.Min(1.5f, kick + amount); }

        Quaternion Bend(Transform t, float deg)
        {
            var axis = t.parent.InverseTransformDirection(transform.right);
            return Quaternion.AngleAxis(deg, axis) * rest[t];
        }

        void LateUpdate()
        {
            if (hips == null) return;
            float dt = Time.deltaTime;
            float pitch = idlePitch;
            Stance st = Stance.Standing;
            if (player != null)
            {
                transform.position = player.transform.position;
                transform.rotation = Quaternion.Euler(0, player.yaw, 0);
                speed = Mathf.Lerp(speed, new Vector2(player.velocity.x, player.velocity.z).magnitude, dt * 8f);
                pitch = player.pitch;
                st = player.stance;
            }
            crouchW = Mathf.MoveTowards(crouchW, st == Stance.Crouched ? 1 : 0, dt * 4f);
            proneW = Mathf.MoveTowards(proneW, st == Stance.Prone ? 1 : 0, dt * 2.5f);
            seatW = Mathf.MoveTowards(seatW, st == Stance.Seated ? 1 : 0, dt * 4f);
            kick = Mathf.MoveTowards(kick, 0, dt * 8f);

            // --- legs
            phase += dt * Mathf.Lerp(0, 9.5f, Mathf.Clamp01(speed / 4f)) * (speed > 5 ? 1.25f : 1f);
            float stride = Mathf.Clamp01(speed / 3.5f) * (speed > 5 ? 38f : 28f) * (1 - proneW) * (1 - seatW);
            float sL = Mathf.Sin(phase), sR = Mathf.Sin(phase + Mathf.PI);
            float thighC = -78f * crouchW - 92f * seatW, shinC = 112f * crouchW + 92f * seatW;
            thL.localRotation = Bend(thL, -sL * stride + thighC);
            thR.localRotation = Bend(thR, -sR * stride + thighC + crouchW * 25f);   // one knee down when crouched
            shL.localRotation = Bend(shL, Mathf.Max(0, Mathf.Cos(phase)) * stride * 1.4f + shinC);
            shR.localRotation = Bend(shR, Mathf.Max(0, Mathf.Cos(phase + Mathf.PI)) * stride * 1.4f + shinC - crouchW * 20f);

            // --- body height / prone
            float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.03f * Mathf.Clamp01(speed / 3f);
            hips.localPosition = hipsRestPos + new Vector3(0, -0.42f * crouchW - 0.5f * seatW - 0.78f * proneW + bob, -0.15f * proneW);
            hips.localRotation = Bend(hips, 86f * proneW);
            // --- torso & head aim (prone counter-rotates so the shooter looks forward)
            float torsoAim = Mathf.Clamp(pitch, -60, 60) * 0.55f;
            torso.localRotation = Bend(torso, torsoAim * (1 - proneW) + 12f * crouchW - 6f * kick - 10f * proneW);
            head.localRotation = Bend(head, Mathf.Clamp(pitch, -60, 60) * 0.35f - 70f * proneW);

            // --- weapon placement
            if (gun)
            {
                var w = gun.stats.def;
                bool handgun = w.category == WeaponCategory.Pistol || w.category == WeaponCategory.Revolver || w.category == WeaponCategory.MachinePistol;
                Vector3 shoulder = uaR.position;
                Vector3 target = player != null ? aimPoint : transform.position + transform.forward * 50f + Vector3.up * 1.3f;
                Vector3 chest = torso.position + transform.up * 0.38f;
                Vector3 fwd = (target - (handgun ? chest : shoulder)).normalized;
                if (fwd.sqrMagnitude < 0.01f) fwd = transform.forward;
                // keep the gun pointing ahead of the body
                fwd = Vector3.RotateTowards(transform.forward, fwd, 75f * Mathf.Deg2Rad, 0);
                var rot = Quaternion.LookRotation(fwd, Vector3.up);
                if (idle) rot = Quaternion.LookRotation(transform.forward + Vector3.down * 0.25f, Vector3.up);
                Vector3 pos = handgun
                    ? chest + rot * new Vector3(0.02f, 0.02f, 0.46f)
                    : shoulder + rot * new Vector3(-0.07f, -0.06f, 0.34f);
                pos += rot * new Vector3(0, 0, -0.04f * kick);
                gun.transform.SetPositionAndRotation(pos, rot * Quaternion.Euler(-8f * kick, 0, 0));
                // --- arms (two-bone IK)
                Vector3 grip = gun.transform.TransformPoint(new Vector3(0, -0.055f, -0.035f));
                Vector3 support = handgun ? gun.transform.TransformPoint(new Vector3(-0.025f, -0.06f, -0.01f)) : gun.SupportPoint();
                IK(uaR, faR, elbowR, handR, grip, uaR.position + transform.right * 0.35f - transform.up * 0.5f - transform.forward * 0.2f);
                IK(uaL, faL, elbowL, handL, support, uaL.position - transform.right * 0.45f - transform.up * 0.6f);
            }
            else
            {
                uaL.localRotation = rest[uaL]; uaR.localRotation = rest[uaR]; faL.localRotation = rest[faL]; faR.localRotation = rest[faR];
            }
        }

        static void IK(Transform upper, Transform lower, Vector3 elbowLocal, Vector3 handLocal, Vector3 target, Vector3 pole)
        {
            Vector3 S = upper.position;
            float a = Vector3.Distance(S, upper.TransformPoint(elbowLocal));
            float b = Vector3.Distance(upper.TransformPoint(elbowLocal), lower.TransformPoint(handLocal));
            Vector3 toT = target - S;
            float d = Mathf.Clamp(toT.magnitude, 0.02f, a + b - 0.001f);
            Vector3 dir = toT.normalized;
            float cosA = Mathf.Clamp((a * a + d * d - b * b) / (2 * a * d), -1f, 1f);
            float A = Mathf.Acos(cosA);
            Vector3 bend = Vector3.ProjectOnPlane(pole - S, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(dir, Vector3.right);
            bend.Normalize();
            Vector3 E = S + (dir * Mathf.Cos(A) + bend * Mathf.Sin(A)) * a;
            Vector3 curE = upper.TransformPoint(elbowLocal);
            upper.rotation = Quaternion.FromToRotation(curE - S, E - S) * upper.rotation;
            Vector3 curH = lower.TransformPoint(handLocal);
            lower.rotation = Quaternion.FromToRotation(curH - lower.position, target - lower.position) * lower.rotation;
        }
    }
}
