using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    public struct HitResult
    {
        public Target target;
        public int points;
        public string label;
        public bool counts, civilian, clean, wounded, isAnimal;
        public float distance;
        public HitInfo hit;
    }

    public abstract class Target : MonoBehaviour, IHittable
    {
        public TargetType type;
        public TargetSpawn spawn;
        public bool alive = true;
        public float speedMul = 1f;
        public System.Action<HitResult> onHit;
        public System.Action<Target> onGone;
        protected Transform player => PlayerController.I ? PlayerController.I.transform : null;

        public virtual void OnBulletHit(HitInfo h)
        {
            if (!alive) return;
            var r = Evaluate(h);
            r.target = this; r.distance = h.distance; r.hit = h;
            onHit?.Invoke(r);
        }

        protected abstract HitResult Evaluate(HitInfo h);

        protected void Gone(float delay = 0) { StartCoroutine(GoneAfter(delay)); }
        IEnumerator GoneAfter(float d) { yield return new WaitForSeconds(d); onGone?.Invoke(this); Destroy(gameObject); }

        /// <summary>Height of open terrain at p, or fallback if a building/roof/tree covers the spot.</summary>
        public static float TerrainY(Vector3 p, float fallback)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 600f, p.z), Vector3.down, out var hit, 3000f, Ground.Mask, QueryTriggerInteraction.Ignore))
                return hit.collider is TerrainCollider || hit.collider.name.StartsWith("Walkable") ? hit.point.y : fallback;
            return fallback;
        }

        public static float GroundY(Vector3 p, float fallback = 0)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 400f, p.z), Vector3.down, out var hit, 2000f, Ground.Mask, QueryTriggerInteraction.Ignore)) return hit.point.y;
            return fallback;
        }
    }

    public static class Ground
    {
        public static int Mask = ~0;
        public const int TargetLayer = 2; // IgnoreRaycast is used only for helper volumes; targets use Default
    }

    // ================================================================== PAPER
    public class PaperTarget : Target
    {
        public float radius = 0.25f;
        Transform face;

        public static PaperTarget Make(float distance)
        {
            var go = new GameObject("Paper");
            var t = go.AddComponent<PaperTarget>(); t.type = TargetType.Paper;
            t.radius = distance <= 30 ? 0.17f : distance <= 60 ? 0.25f : distance <= 150 ? 0.4f : distance <= 400 ? 0.6f : 0.9f;
            float s = t.radius * 2f;
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "wood"; frame.transform.SetParent(go.transform, false);
            frame.transform.localScale = new Vector3(s * 1.25f, s * 1.35f, 0.03f); frame.transform.localPosition = new Vector3(0, s * 0.68f + 0.6f, 0.02f);
            frame.GetComponent<Renderer>().sharedMaterial = Assets.Lit(new Color(0.45f, 0.32f, 0.2f), 0, 0.2f);
            frame.AddComponent<Penetrable>().resistance = 0.05f;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "paper"; q.transform.SetParent(go.transform, false);
            q.transform.localScale = new Vector3(s, s, 1); q.transform.localPosition = new Vector3(0, s * 0.68f + 0.6f, -0.001f);
            q.transform.localRotation = Quaternion.identity;
            var m = new Material(Assets.Lit(Color.white, 0, 0.1f)); m.SetTexture("_BaseMap", Procedural.Bullseye()); m.mainTexture = Procedural.Bullseye();
            q.GetComponent<Renderer>().sharedMaterial = m;
            Object.Destroy(q.GetComponent<MeshCollider>());
            var bc = q.AddComponent<BoxCollider>(); bc.size = new Vector3(1, 1, 0.02f);
            t.face = q.transform;
            foreach (var x in new[] { -1, 1 })
            {
                var leg = GameObject.CreatePrimitive(PrimitiveType.Cube); leg.name = "wood";
                leg.transform.SetParent(go.transform, false); leg.transform.localScale = new Vector3(0.05f, 0.7f + s * 0.4f, 0.05f);
                leg.transform.localPosition = new Vector3(x * s * 0.55f, (0.7f + s * 0.4f) / 2f, 0.04f);
                leg.GetComponent<Renderer>().sharedMaterial = frame.GetComponent<Renderer>().sharedMaterial;
            }
            return t;
        }

        protected override HitResult Evaluate(HitInfo h)
        {
            var r = new HitResult();
            if (h.collider.transform != face) { r.label = "Frame"; return r; }
            Vector3 lp = face.InverseTransformPoint(h.point);
            float d = new Vector2(lp.x, lp.y).magnitude * 2f; // 0..1 of radius
            int ring = Mathf.Clamp(10 - Mathf.FloorToInt(d * 10f), 0, 10);
            r.points = ring * (h.isPellet ? 1 : 10);
            r.counts = ring > 0;
            r.label = ring >= 10 ? "BULLSEYE" : ring > 0 ? $"Ring {ring}" : "Paper edge";
            AudioFX.PlayAt(SoundSynth.Impact("paper"), h.point, 0.4f, 2f);
            return r;
        }
    }

    // ================================================================== STEEL GONG
    public class SteelTarget : Target
    {
        float swing, swingVel, radius;
        Transform plate, pivot;

        public static SteelTarget Make(float distance)
        {
            var go = new GameObject("Steel");
            var t = go.AddComponent<SteelTarget>(); t.type = TargetType.Steel;
            t.radius = distance <= 30 ? 0.1f : distance <= 100 ? 0.15f : distance <= 300 ? 0.25f : distance <= 600 ? 0.4f : distance <= 1100 ? 0.6f : 0.85f;
            float scale = Mathf.Max(1f, t.radius / 0.25f);
            var stand = Assets.Spawn("Props/GongStand", go.transform);
            if (stand) stand.transform.localScale = Vector3.one * scale;
            t.pivot = new GameObject("pivot").transform; t.pivot.SetParent(go.transform, false); t.pivot.localPosition = new Vector3(0, 1.55f * scale, 0);
            var p = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            p.name = "steel"; p.transform.SetParent(t.pivot, false);
            p.transform.localRotation = Quaternion.Euler(90, 0, 0);
            p.transform.localScale = new Vector3(t.radius * 2, 0.006f, t.radius * 2);
            p.transform.localPosition = new Vector3(0, -0.35f * scale - t.radius, 0);
            p.GetComponent<Renderer>().sharedMaterial = Assets.Lit(new Color(0.92f, 0.92f, 0.9f), 0.2f, 0.35f);
            Object.Destroy(p.GetComponent<Collider>());
            var c = p.AddComponent<MeshCollider>(); c.convex = true;
            t.plate = p.transform;
            return t;
        }

        protected override HitResult Evaluate(HitInfo h)
        {
            var r = new HitResult();
            Vector3 lp = plate.InverseTransformPoint(h.point);
            float d = new Vector2(lp.x, lp.z).magnitude * 2f;
            bool centre = d < 0.35f;
            r.points = centre ? 15 : 10;
            r.counts = true;
            r.label = centre ? "CENTER STEEL" : "STEEL";
            float e = Mathf.Clamp(h.energy / 1500f, 0.3f, 4f);
            swingVel += e * 120f;
            AudioFX.PlayAt(SoundSynth.Impact(radius > 0.3f ? "gong" : "steel", Random.Range(0, 3)), h.point, 1f, 30f);
            // paint mark
            var mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(mark.GetComponent<Collider>());
            mark.transform.SetParent(plate, true);
            mark.transform.position = h.point - h.velocity.normalized * 0.003f;
            mark.transform.rotation = Quaternion.LookRotation(h.velocity.normalized);
            mark.transform.localScale = Vector3.one; mark.transform.localScale = new Vector3(1f / plate.lossyScale.x, 1f / plate.lossyScale.y, 1f / plate.lossyScale.z) * 0.06f * Mathf.Clamp(h.energy / 2000f, 0.6f, 2f);
            mark.GetComponent<Renderer>().sharedMaterial = Assets.UnlitTex(Procedural.Circle(), new Color(0.35f, 0.35f, 0.38f, 0.9f));
            return r;
        }

        void Update()
        {
            swingVel += -swing * 18f * Time.deltaTime - swingVel * 0.9f * Time.deltaTime;
            swing += swingVel * Time.deltaTime;
            pivot.localRotation = Quaternion.Euler(swing, 0, 0);
        }
    }

    // ================================================================== IPSC SILHOUETTE / POPPER
    public class SilhouetteTarget : Target
    {
        Transform body; float up = 1, upTarget = 1, timer, baseX, slidePhase;
        public bool popper;

        public static SilhouetteTarget Make(TargetType type)
        {
            var go = new GameObject(type.ToString());
            var t = go.AddComponent<SilhouetteTarget>(); t.type = type; t.popper = type == TargetType.Popper;
            t.body = new GameObject("hinge").transform; t.body.SetParent(go.transform, false);
            var mesh = MeshUtil.Extrude(IpscOutline(), 0.012f);
            var m = new GameObject("steel"); m.transform.SetParent(t.body, false);
            m.AddComponent<MeshFilter>().sharedMesh = mesh;
            m.AddComponent<MeshRenderer>().sharedMaterial = Assets.Lit(new Color(0.75f, 0.68f, 0.52f), 0f, 0.2f);
            var mc = m.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true;
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube); post.name = "wood";
            post.transform.SetParent(go.transform, false); post.transform.localScale = new Vector3(0.05f, 0.5f, 0.05f); post.transform.localPosition = new Vector3(0, 0.25f, 0.03f);
            post.GetComponent<Renderer>().sharedMaterial = Assets.Lit(new Color(0.4f, 0.3f, 0.2f));
            t.body.localPosition = new Vector3(0, 0.5f, 0);
            return t;
        }

        static Vector2[] IpscOutline()
        {
            // classic IPSC metric target (m): 45 x 75 body with head
            return new[] { new Vector2(-0.075f, 0), new Vector2(0.075f, 0), new Vector2(0.225f, 0.15f), new Vector2(0.225f, 0.45f), new Vector2(0.15f, 0.58f),
                           new Vector2(0.075f, 0.58f), new Vector2(0.075f, 0.73f), new Vector2(-0.075f, 0.73f), new Vector2(-0.075f, 0.58f),
                           new Vector2(-0.15f, 0.58f), new Vector2(-0.225f, 0.45f), new Vector2(-0.225f, 0.15f) };
        }

        void Start() { baseX = transform.position.x; timer = Random.Range(0.5f, 3f); if (spawn != null && spawn.motion == TargetMotion.Popup) { up = upTarget = 0; } slidePhase = Random.value * 10; }

        protected override HitResult Evaluate(HitInfo h)
        {
            var r = new HitResult();
            if (up < 0.6f) { r.label = "Down"; return r; }
            Vector3 lp = body.InverseTransformPoint(h.point);
            bool head = lp.y > 0.58f;
            bool alpha = head ? Mathf.Abs(lp.x) < 0.04f && lp.y > 0.62f : Mathf.Abs(lp.x) < 0.075f && lp.y > 0.2f && lp.y < 0.5f;
            bool charlie = !alpha && (head || Mathf.Abs(lp.x) < 0.15f);
            r.points = alpha ? 5 : charlie ? 3 : 1;
            r.counts = true;
            r.label = alpha ? (head ? "HEAD · A-ZONE" : "A-ZONE") : charlie ? "C-ZONE" : "D-ZONE";
            AudioFX.PlayAt(SoundSynth.Impact("steel", 2), h.point, 0.7f, 15f);
            if (popper || (spawn != null && spawn.motion == TargetMotion.Popup)) { upTarget = 0; timer = Random.Range(1.2f, 3f); }
            return r;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (spawn != null && spawn.motion == TargetMotion.Popup)
            {
                timer -= dt;
                if (timer <= 0) { upTarget = upTarget > 0.5f ? 0 : 1; timer = upTarget > 0.5f ? 2.5f / Mathf.Max(0.5f, speedMul) : Random.Range(0.8f, 3f); }
            }
            else if (popper && upTarget < 0.5f) { timer -= dt; if (timer <= 0) upTarget = 1; }
            up = Mathf.MoveTowards(up, upTarget, dt * 6f);
            body.localRotation = Quaternion.Euler((1 - up) * 88f, 0, 0);
            if (spawn != null && spawn.motion == TargetMotion.Slide)
            {
                slidePhase += dt * spawn.speed * speedMul;
                var p = transform.position;
                float span = 8f;
                transform.position = transform.position + transform.right * (Mathf.Sin(slidePhase * 0.4f) * span - lastSlide);
                lastSlide = Mathf.Sin(slidePhase * 0.4f) * span;
                transform.position = new Vector3(transform.position.x, GroundY(transform.position, p.y), transform.position.z);
            }
        }
        float lastSlide;
    }

    // ================================================================== MERIDIAN DISC (floating)
    public class DiscTarget : Target
    {
        Vector3 home, dest; float bob;
        Renderer glow;

        public static DiscTarget Make()
        {
            var go = new GameObject("Disc");
            var t = go.AddComponent<DiscTarget>(); t.type = TargetType.Disc;
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder); rim.transform.SetParent(go.transform, false);
            rim.transform.localRotation = Quaternion.Euler(90, 0, 0); rim.transform.localScale = new Vector3(0.6f, 0.03f, 0.6f);
            rim.GetComponent<Renderer>().sharedMaterial = Assets.Lit(new Color(0.75f, 0.76f, 0.8f), 1f, 0.8f);
            var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder); core.transform.SetParent(go.transform, false);
            core.transform.localRotation = Quaternion.Euler(90, 0, 0); core.transform.localScale = new Vector3(0.42f, 0.035f, 0.42f);
            core.GetComponent<Renderer>().sharedMaterial = Assets.Emissive(new Color(0.85f, 0.1f, 0.12f), 3f);
            var eye = GameObject.CreatePrimitive(PrimitiveType.Cylinder); eye.transform.SetParent(go.transform, false);
            eye.transform.localRotation = Quaternion.Euler(90, 0, 0); eye.transform.localScale = new Vector3(0.14f, 0.04f, 0.14f);
            eye.GetComponent<Renderer>().sharedMaterial = Assets.Emissive(new Color(1f, 0.95f, 0.9f), 4f);
            t.glow = core.GetComponent<Renderer>();
            return t;
        }

        void Start() { home = transform.position; dest = home; }

        protected override HitResult Evaluate(HitInfo h)
        {
            var r = new HitResult();
            float d = Vector3.Distance(h.point, transform.position) / 0.3f;
            r.points = d < 0.25f ? 25 : 10; r.counts = true; r.label = d < 0.25f ? "DEAD CENTER" : "DISC";
            AudioFX.PlayAt(SoundSynth.Impact("metal", 1), h.point, 0.8f, 10f);
            var off = Random.insideUnitSphere * 12f; off.y = Mathf.Abs(off.y) * 0.4f;
            dest = home + off;
            return r;
        }

        void Update()
        {
            bob += Time.deltaTime;
            transform.position = Vector3.MoveTowards(transform.position, dest + Vector3.up * Mathf.Sin(bob * 1.7f) * 0.25f, Time.deltaTime * 6f * speedMul * (spawn != null ? spawn.speed : 1));
            if (player) transform.rotation = Quaternion.LookRotation(transform.position - player.position);
            if (Random.value < 0.004f * speedMul) { var off = Random.insideUnitSphere * 10f; off.y = Mathf.Abs(off.y) * 0.4f; dest = home + off; }
        }
    }

    // ================================================================== CLAY PIGEON
    public class ClayTarget : Target
    {
        public Vector3 vel;
        public static ClayTarget Launch(Vector3 from, Vector3 velocity)
        {
            var go = Assets.Spawn("Props/Clay") ?? GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.transform.position = from;
            var t = go.AddComponent<ClayTarget>(); t.type = TargetType.Clay; t.vel = velocity;
            var sc = go.AddComponent<SphereCollider>(); sc.radius = 0.07f;
            return t;
        }

        protected override HitResult Evaluate(HitInfo h)
        {
            var r = new HitResult { points = 10, counts = true, label = "CLAY BREAK" };
            alive = false;
            AudioFX.PlayAt(SoundSynth.Impact("clay"), transform.position, 1f, 10f);
            Impacts.Burst(transform.position, Vector3.up, "clay", 30);
            Gone();
            return r;
        }

        void Update()
        {
            vel += Physics.gravity * 0.35f * Time.deltaTime;   // lift from the spinning disc
            vel *= 1f - 0.08f * Time.deltaTime;
            transform.position += vel * Time.deltaTime;
            transform.Rotate(0, 900 * Time.deltaTime, 0, Space.Self);
            if (transform.position.y < GroundY(transform.position, -100) + 0.05f) { alive = false; Gone(); }
        }
    }

    // ================================================================== FLYERS (drone, bird)
    public class FlyerTarget : Target
    {
        Vector3 centre; float radius, height, phase, dir; bool falling; Vector3 fallVel;
        List<Transform> spinners = new List<Transform>(); Transform wingL, wingR;

        public static FlyerTarget Make(TargetType type, Vector3 centre, float radius, float height)
        {
            var go = Assets.Spawn(type == TargetType.Drone ? "Props/Drone" : "Creatures/Bird");
            if (go == null) { go = GameObject.CreatePrimitive(PrimitiveType.Sphere); go.transform.localScale = Vector3.one * 0.3f; }
            var t = go.AddComponent<FlyerTarget>(); t.type = type;
            t.centre = centre; t.radius = radius; t.height = height; t.phase = Random.value * 10f; t.dir = Random.value > 0.5f ? 1 : -1;
            var sc = go.AddComponent<SphereCollider>(); sc.radius = type == TargetType.Drone ? 0.22f : 0.16f;
            for (int i = 0; i < 4; i++) { var p = Assets.Find(go.transform, "Prop" + i); if (p) t.spinners.Add(p); }
            t.wingL = Assets.Find(go.transform, "WingL"); t.wingR = Assets.Find(go.transform, "WingR");
            if (type == TargetType.Drone) go.AddComponent<AudioSource>().Also(a => { a.clip = SoundSynth.Ambience("heli"); a.loop = true; a.pitch = 4.5f; a.volume = 0.15f; a.spatialBlend = 1; a.maxDistance = 120; a.Play(); });
            return t;
        }

        protected override HitResult Evaluate(HitInfo h)
        {
            alive = false; falling = true;
            fallVel = h.velocity.normalized * 3f + Vector3.up * 1.5f;
            var a = GetComponent<AudioSource>(); if (a) a.Stop();
            AudioFX.PlayAt(SoundSynth.Impact(type == TargetType.Drone ? "glass" : "flesh"), transform.position, 0.9f, 8f);
            Gone(3f);
            return new HitResult { points = type == TargetType.Drone ? 20 : 15, counts = true, label = type == TargetType.Drone ? "DRONE DOWN" : "BIRD", isAnimal = type == TargetType.Bird, clean = true };
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (falling)
            {
                fallVel += Physics.gravity * dt;
                transform.position += fallVel * dt;
                transform.Rotate(300 * dt, 500 * dt, 0);
                float g = GroundY(transform.position, -100);
                if (transform.position.y < g + 0.1f) { transform.position = new Vector3(transform.position.x, g + 0.1f, transform.position.z); fallVel = Vector3.zero; }
                return;
            }
            float sp = (type == TargetType.Drone ? 9f : 11f) * speedMul * (spawn != null ? spawn.speed : 1f);
            phase += dt * sp / Mathf.Max(5f, radius) * dir;
            float wob = Mathf.PerlinNoise(phase * 0.5f, 3.3f) - 0.5f;
            Vector3 target = centre + new Vector3(Mathf.Cos(phase), 0, Mathf.Sin(phase)) * radius * (1 + wob * 0.5f);
            target.y = Mathf.Max(GroundY(target, centre.y) + 4f, centre.y + height + Mathf.Sin(phase * 2.3f) * 3f + wob * 4f);
            Vector3 v = (target - transform.position);
            transform.position = Vector3.MoveTowards(transform.position, target, sp * dt * 1.3f);
            if (v.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(v.x, v.y * 0.3f, v.z)) * Quaternion.Euler(type == TargetType.Drone ? 12 : 0, 0, 0), dt * 3f);
            foreach (var s in spinners) s.Rotate(0, 0, 3000 * dt, Space.Self);
            if (wingL && wingR)
            {
                float f = Mathf.Sin(Time.time * 14f + phase) * 40f;
                wingL.localRotation = Quaternion.AngleAxis(f, transform.InverseTransformDirection(transform.forward));
                wingR.localRotation = Quaternion.AngleAxis(-f, transform.InverseTransformDirection(transform.forward));
            }
        }
    }

    static class Ext { public static T Also<T>(this T o, System.Action<T> a) { a(o); return o; } }
}
