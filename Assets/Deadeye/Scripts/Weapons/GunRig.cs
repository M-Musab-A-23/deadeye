using UnityEngine;

namespace Deadeye
{
    /// <summary>Assembles the visual gun from its Blender model + attachment models, and exposes the key points.</summary>
    public class GunRig : MonoBehaviour
    {
        public WeaponStats stats;
        public Transform model, barrel, mag, bolt, cylinder, muzzle, eye, eject, magWell;
        public float sightHeight = 0.05f;   // line of sight above bore (m)
        public Vector3 eyeLocal;            // eye point (line of sight) in rig space
        public Vector3 muzzleLocal;
        public GameObject opticGO, muzzleGO, underGO, magGO;
        Vector3 boltRest, magRest; Quaternion boltRestRot, cylRestRot;
        public bool hasIrons;
        public Vector3 supportLocal;
        public Vector3 SupportPoint() => transform.TransformPoint(supportLocal);

        public static GunRig Build(WeaponStats s, Transform parent, bool viewModel)
        {
            var go = new GameObject("Gun_" + s.def.id);
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<GunRig>();
            rig.stats = s;
            rig.Assemble(viewModel);
            return rig;
        }

        void Assemble(bool viewModel)
        {
            var root = Assets.Spawn("Guns/" + stats.def.id, transform);
            if (root == null) { root = Fallback(); }
            model = root.transform;
            // normalise scale to the real overall length (Front empty distance handles orientation)
            barrel = Assets.Find(model, "Barrel"); mag = Assets.Find(model, "Mag"); bolt = Assets.Find(model, "Bolt"); cylinder = Assets.Find(model, "Cylinder");
            var mz = Assets.Find(model, "Muzzle"); var bs = Assets.Find(model, "BarrelStart");
            var sr = Assets.Find(model, "SightRear"); eject = Assets.Find(model, "Eject"); magWell = Assets.Find(model, "MagWell");
            hasIrons = sr != null;

            // --- Barrel length (attachment) ---
            float factor = stats.barrelIn / Mathf.Max(0.1f, stats.def.barrelIn);
            Vector3 bsL = bs ? transform.InverseTransformPoint(bs.position) : Vector3.zero;
            Vector3 mzL = mz ? transform.InverseTransformPoint(mz.position) : new Vector3(0, 0, stats.def.lengthM * 0.6f);
            if (barrel && Mathf.Abs(factor - 1f) > 0.01f)
            {
                // scale along whichever local axis points down the bore
                Vector3 dirInBarrel = barrel.InverseTransformDirection(transform.TransformDirection(Vector3.forward));
                Vector3 a = new Vector3(Mathf.Abs(dirInBarrel.x), Mathf.Abs(dirInBarrel.y), Mathf.Abs(dirInBarrel.z));
                Vector3 sc = barrel.localScale;
                if (a.x > a.y && a.x > a.z) sc.x *= factor; else if (a.y > a.z) sc.y *= factor; else sc.z *= factor;
                barrel.localScale = sc;
                float bareLen = (stats.def.barrelIn * 0.0254f);
                mzL += Vector3.forward * bareLen * (factor - 1f);
            }
            muzzle = new GameObject("MuzzlePoint").transform;
            muzzle.SetParent(transform, false); muzzle.localPosition = mzL;

            // --- Muzzle device ---
            var md = Db.Attachment(AttachSlot.Muzzle, stats.loadout.muzzle);
            if (md != null && !string.IsNullOrEmpty(md.mesh))
            {
                muzzleGO = Assets.Spawn("Attachments/" + md.mesh, transform);
                if (muzzleGO)
                {
                    muzzleGO.transform.localPosition = mzL;
                    var tip = Assets.Find(muzzleGO.transform, "Muzzle");
                    if (tip) muzzle.localPosition = transform.InverseTransformPoint(tip.position);
                }
            }
            muzzleLocal = muzzle.localPosition;

            // --- Optic ---
            var op = Db.Attachment(AttachSlot.Optic, stats.loadout.optic);
            var om = Assets.Find(model, "OpticMount");
            if (op != null && !string.IsNullOrEmpty(op.mesh) && om != null)
            {
                opticGO = Assets.Spawn("Attachments/" + op.mesh, transform);
                if (opticGO)
                {
                    opticGO.transform.localPosition = transform.InverseTransformPoint(om.position);
                    var e = Assets.Find(opticGO.transform, "Eye");
                    eyeLocal = e ? transform.InverseTransformPoint(e.position) : opticGO.transform.localPosition + Vector3.up * 0.04f;
                    // irons fold away under optics
                    if (sr) HideIrons();
                }
            }
            else if (op != null && (op.id == "aug" || op.id == "reddot" && stats.def.id == "p90"))
            {
                eyeLocal = om ? transform.InverseTransformPoint(om.position) + new Vector3(0, op.id == "aug" ? 0.035f : 0.045f, -0.06f) : new Vector3(0, 0.06f, -0.1f);
            }
            else if (sr)
            {
                eyeLocal = transform.InverseTransformPoint(sr.position);
            }
            else
            {
                eyeLocal = new Vector3(0, 0.05f, 0);
            }
            sightHeight = Mathf.Max(0.012f, eyeLocal.y);
            stats.sightHeight = sightHeight;

            // --- Underbarrel ---
            var ub = Db.Attachment(AttachSlot.Under, stats.loadout.under);
            var um = Assets.Find(model, "UnderMount");
            supportLocal = um ? transform.InverseTransformPoint(um.position) + new Vector3(0, -0.01f, 0) : new Vector3(0, -0.03f, Mathf.Min(0.3f, muzzleLocal.z * 0.6f));
            if (supportLocal.z > 0.42f) supportLocal.z = 0.42f;
            if (supportLocal.z < 0.12f && stats.def.category != WeaponCategory.Pistol && stats.def.category != WeaponCategory.Revolver) supportLocal.z = Mathf.Max(0.14f, muzzleLocal.z * 0.5f);
            if (ub != null && !string.IsNullOrEmpty(ub.mesh) && um)
            {
                underGO = Assets.Spawn("Attachments/" + ub.mesh, transform);
                if (underGO) underGO.transform.localPosition = transform.InverseTransformPoint(um.position);
            }

            // --- Magazine variants ---
            if (mag)
            {
                if (stats.loadout.mag == "drum" && magWell)
                {
                    mag.gameObject.SetActive(false);
                    magGO = Assets.Spawn("Attachments/Mag_Drum", transform);
                    if (magGO) { magGO.transform.localPosition = transform.InverseTransformPoint(magWell.position); mag = magGO.transform; }
                }
                else if (stats.loadout.mag == "ext")
                {
                    var sc = mag.localScale; mag.localScale = new Vector3(sc.x, sc.y, sc.z) * 1f;
                    StretchDown(mag, 1.35f);
                }
            }

            if (bolt) { boltRest = bolt.localPosition; boltRestRot = bolt.localRotation; }
            if (mag) magRest = mag.localPosition;
            if (cylinder) cylRestRot = cylinder.localRotation;

            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = viewModel ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            if (viewModel) SetLayer(gameObject, 0);
        }

        void StretchDown(Transform t, float f)
        {
            Vector3 down = t.InverseTransformDirection(transform.TransformDirection(Vector3.down));
            Vector3 a = new Vector3(Mathf.Abs(down.x), Mathf.Abs(down.y), Mathf.Abs(down.z));
            var sc = t.localScale;
            if (a.x > a.y && a.x > a.z) sc.x *= f; else if (a.y > a.z) sc.y *= f; else sc.z *= f;
            t.localScale = sc;
        }

        void HideIrons()
        {
            // nothing to fold on the procedural models; optics sit above them.
        }

        GameObject Fallback()
        {
            // primitive stand-in if the model failed to import
            var g = new GameObject("fallback");
            g.transform.SetParent(transform, false);
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(g.transform, false);
            b.transform.localScale = new Vector3(0.04f, 0.08f, stats.def.lengthM);
            b.transform.localPosition = new Vector3(0, -0.02f, stats.def.lengthM * 0.25f);
            b.GetComponent<Renderer>().sharedMaterial = Assets.Finish("Gunmetal");
            return g;
        }

        static void SetLayer(GameObject g, int l) { g.layer = l; foreach (Transform c in g.transform) SetLayer(c.gameObject, l); }

        // ---------------------------------------------------------- animation hooks
        float boltAnim, magAnim, cylAnim;
        public void KickBolt(float amount = 1f) { boltAnim = amount; }
        public void AnimateMag(float t) { magAnim = t; }       // 0 = seated, 1 = removed
        public void RotateCylinder() { cylAnim += 60f; }

        void LateUpdate()
        {
            if (bolt)
            {
                boltAnim = Mathf.MoveTowards(boltAnim, 0, Time.deltaTime * 9f);
                float travel = stats.def.category == WeaponCategory.Pistol || stats.def.category == WeaponCategory.MachinePistol ? 0.035f :
                               stats.def.action == ActionType.Pump ? 0.09f : stats.def.action == ActionType.Bolt ? 0.09f : 0.06f;
                var back = transform.TransformDirection(Vector3.back);
                bolt.position = bolt.parent.TransformPoint(boltRest) + back * travel * Curve(boltAnim);
                if (stats.def.action == ActionType.Bolt)
                    bolt.localRotation = boltRestRot * Quaternion.AngleAxis(Curve(Mathf.Clamp01(boltAnim * 1.6f)) * 70f, bolt.InverseTransformDirection(transform.forward));
            }
            if (mag)
            {
                var down = transform.TransformDirection(Vector3.down);
                mag.position = mag.parent.TransformPoint(magRest) + down * magAnim * 0.25f;
                mag.gameObject.SetActive(magAnim < 0.98f);
            }
            if (cylinder)
            {
                cylinder.localRotation = Quaternion.Slerp(cylinder.localRotation, cylRestRot * Quaternion.AngleAxis(cylAnim, cylinder.InverseTransformDirection(transform.forward)), Time.deltaTime * 20f);
            }
        }

        static float Curve(float t) => t <= 0 ? 0 : Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
    }
}
