using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    /// <summary>Procedural gait: swings the Blender leg/arm parts around their joints.</summary>
    public class Gait : MonoBehaviour
    {
        readonly List<(Transform t, Quaternion rest, float phase, float amp)> limbs = new List<(Transform, Quaternion, float, float)>();
        public float speed; float t;
        public void Add(Transform limb, float phase, float amp) { if (limb) limbs.Add((limb, limb.localRotation, phase, amp)); }
        void Update()
        {
            t += Time.deltaTime * Mathf.Lerp(0, 9f, Mathf.Clamp01(speed / 3f)) * (speed > 5 ? 1.5f : 1f);
            foreach (var l in limbs)
            {
                float a = Mathf.Sin(t + l.phase) * l.amp * Mathf.Clamp01(speed / 1.5f);
                var axis = l.t.parent.InverseTransformDirection(transform.right);
                l.t.localRotation = Quaternion.AngleAxis(a, axis) * l.rest;
            }
        }
    }

    // ================================================================== ANIMALS
    public class AnimalTarget : Target
    {
        enum State { Graze, Walk, Flee, Dead, Wounded }
        State state = State.Walk;
        Vector3 dest; float stateTimer, speed, walkSpeed, runSpeed;
        Gait gait; Transform model;
        Collider vital, head;
        static readonly List<AnimalTarget> all = new List<AnimalTarget>();

        public static AnimalTarget Make(TargetType type)
        {
            var root = Assets.Spawn("Creatures/" + type);
            if (root == null) { root = GameObject.CreatePrimitive(PrimitiveType.Capsule); }
            var t = root.AddComponent<AnimalTarget>(); t.type = type;
            t.model = root.transform.childCount > 0 ? root.transform.GetChild(0) : root.transform;
            (float len, float h, float r, float vr, float ws, float rs) d =
                type == TargetType.Deer ? (1.5f, 1.0f, 0.24f, 0.17f, 1.4f, 11f) :
                type == TargetType.Boar ? (1.2f, 0.62f, 0.28f, 0.14f, 1.1f, 8f) :
                type == TargetType.Wolf ? (1.2f, 0.7f, 0.18f, 0.12f, 1.6f, 12f) :
                (0.35f, 0.18f, 0.08f, 0.05f, 0.8f, 9f);
            t.walkSpeed = d.ws; t.runSpeed = d.rs;
            var body = root.AddComponent<CapsuleCollider>(); body.direction = 2; body.height = d.len; body.radius = d.r; body.center = new Vector3(0, d.h, 0);
            var vitalT = Assets.Find(root.transform, "Vital"); var headT = Assets.Find(root.transform, "Head");
            var vgo = new GameObject("Vital"); vgo.transform.SetParent(root.transform, false);
            vgo.transform.position = vitalT ? vitalT.position : root.transform.position + Vector3.up * d.h + root.transform.forward * d.len * 0.2f;
            var vs = vgo.AddComponent<SphereCollider>(); vs.radius = d.vr; t.vital = vs;
            var hgo = new GameObject("HeadZone"); hgo.transform.SetParent(root.transform, false);
            hgo.transform.position = headT ? headT.position : root.transform.position + Vector3.up * d.h * 1.3f + root.transform.forward * d.len * 0.55f;
            var hs = hgo.AddComponent<SphereCollider>(); hs.radius = d.vr * 0.6f; t.head = hs;
            t.gait = root.AddComponent<Gait>();
            t.gait.Add(Assets.Find(root.transform, "LegFL"), 0, 28); t.gait.Add(Assets.Find(root.transform, "LegBR"), 0.2f, 28);
            t.gait.Add(Assets.Find(root.transform, "LegFR"), Mathf.PI, 28); t.gait.Add(Assets.Find(root.transform, "LegBL"), Mathf.PI + 0.2f, 28);
            all.Add(t);
            return t;
        }

        void OnDestroy() { all.Remove(this); }

        void Start() { PickDest(30f); ThermalVision.Changed += OnThermal; }
        void OnDisable() { ThermalVision.Changed -= OnThermal; }
        void OnThermal(bool on) => Thermal.Apply(gameObject, on);

        /// <summary>Gunshots spook animals within hearing range (suppressed guns are heard much closer).</summary>
        public static void Alarm(Vector3 shooter, float loudnessDb)
        {
            float hearing = Mathf.Lerp(40f, 600f, Mathf.InverseLerp(130f, 175f, loudnessDb));
            foreach (var a in all)
                if (a && a.alive && a.state != State.Flee && Vector3.Distance(a.transform.position, shooter) < hearing)
                {
                    a.state = State.Flee; a.stateTimer = Random.Range(5f, 9f);
                    var away = (a.transform.position - shooter); away.y = 0;
                    a.dest = a.transform.position + Quaternion.Euler(0, Random.Range(-50, 50), 0) * away.normalized * 60f;
                }
        }

        void PickDest(float r)
        {
            var c = spawnCentre == Vector3.zero ? transform.position : spawnCentre;
            dest = c + new Vector3(Random.Range(-r, r), 0, Random.Range(-r, r));
        }
        public Vector3 spawnCentre;

        protected override HitResult Evaluate(HitInfo h)
        {
            var r = new HitResult { isAnimal = true };
            AudioFX.PlayAt(SoundSynth.Impact("flesh"), h.point, 0.8f, 10f);
            Impacts.Burst(h.point, -h.velocity.normalized, "fur", 8);
            if (h.collider == vital || h.collider == head)
            {
                bool v = h.collider == vital;
                r.points = v ? 100 : 60; r.counts = true; r.clean = true;
                r.label = v ? "CLEAN KILL · HEART/LUNG" : "CLEAN KILL · HEAD";
                Die();
            }
            else if (h.isPellet && type == TargetType.Rabbit)
            {
                r.points = 50; r.counts = true; r.clean = true; r.label = "CLEAN KILL"; Die();
            }
            else
            {
                r.points = -20; r.wounded = true; r.label = "WOUNDED — poor shot placement";
                state = State.Wounded; stateTimer = 7f; alive = false;
                var away = transform.position - h.shooterPos; away.y = 0;
                dest = transform.position + away.normalized * 120f;
                Gone(7f);
            }
            return r;
        }

        void Die()
        {
            alive = false; state = State.Dead; gait.speed = 0;
            StartCoroutine(Fall());
            Gone(12f);
        }

        IEnumerator Fall()
        {
            Quaternion a = transform.rotation, b = a * Quaternion.Euler(0, 0, 88);
            for (float t = 0; t < 1; t += Time.deltaTime * 2.2f) { transform.rotation = Quaternion.Slerp(a, b, t * t); yield return null; }
            transform.rotation = b;
        }

        void Update()
        {
            if (state == State.Dead) return;
            float dt = Time.deltaTime;
            stateTimer -= dt;
            float target = state == State.Graze ? 0 : state == State.Walk ? walkSpeed : runSpeed * (state == State.Wounded ? 1.1f : 1f);
            target *= spawn != null && spawn.motion == TargetMotion.Run && state == State.Walk ? 3f : 1f;
            speed = Mathf.Lerp(speed, target * speedMul, dt * 3f);
            gait.speed = speed;
            if (stateTimer <= 0 && state != State.Wounded)
            {
                state = state == State.Flee ? State.Walk : Random.value < 0.35f ? State.Graze : State.Walk;
                stateTimer = state == State.Graze ? Random.Range(2f, 6f) : Random.Range(4f, 10f);
                PickDest(state == State.Walk ? 35f : 5f);
            }
            Vector3 to = dest - transform.position; to.y = 0;
            if (to.magnitude < 1.5f && state == State.Walk) PickDest(35f);
            if (speed > 0.05f && to.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 2.5f);
                var p = transform.position + transform.forward * speed * dt;
                p.y = GroundY(p, p.y);
                transform.position = p;
            }
            if (state == State.Graze) model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.Euler(6, 0, 0), dt);
            else model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.identity, dt * 4);
        }
    }

    // ================================================================== HUMAN MANNEQUINS (wanted / civilian)
    public class HumanTarget : Target
    {
        bool civilian; Vector3 dest, centre; float speed, pause; Gait gait; bool popup; float popTimer; float visible = 1;
        Collider headC, chestC;

        public static HumanTarget Make(bool wanted)
        {
            var root = Assets.Spawn(wanted ? "Creatures/Wanted" : "Creatures/Civilian" + Random.Range(0, 3));
            if (root == null) root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            var t = root.AddComponent<HumanTarget>(); t.type = wanted ? TargetType.Wanted : TargetType.Civilian; t.civilian = !wanted;
            var legs = root.AddComponent<CapsuleCollider>(); legs.center = new Vector3(0, 0.5f, 0); legs.height = 1.0f; legs.radius = 0.18f;
            var chest = new GameObject("Chest"); chest.transform.SetParent(root.transform, false); chest.transform.localPosition = new Vector3(0, 1.22f, 0);
            var cb = chest.AddComponent<BoxCollider>(); cb.size = new Vector3(0.42f, 0.6f, 0.26f); t.chestC = cb;
            var head = new GameObject("Head"); head.transform.SetParent(root.transform, false); head.transform.localPosition = new Vector3(0, 1.64f, 0);
            var hs = head.AddComponent<SphereCollider>(); hs.radius = 0.12f; t.headC = hs;
            t.gait = root.AddComponent<Gait>();
            t.gait.Add(Assets.Find(root.transform, "LegL"), 0, 25); t.gait.Add(Assets.Find(root.transform, "LegR"), Mathf.PI, 25);
            t.gait.Add(Assets.Find(root.transform, "ArmL"), Mathf.PI, 18); t.gait.Add(Assets.Find(root.transform, "ArmR"), 0, 18);
            return t;
        }

        void Start()
        {
            centre = transform.position; NewDest(); popup = spawn != null && spawn.motion == TargetMotion.Popup;
            if (popup) { visible = 0; popTimer = Random.Range(0.5f, 5f); }
            ThermalVision.Changed += OnThermal;
        }
        void OnDisable() { ThermalVision.Changed -= OnThermal; }
        void OnThermal(bool on) => Thermal.Apply(gameObject, on);

        void NewDest() { dest = centre + new Vector3(Random.Range(-14f, 14f), 0, Random.Range(-14f, 14f)); pause = Random.Range(0f, 3f); }

        protected override HitResult Evaluate(HitInfo h)
        {
            var r = new HitResult();
            if (popup && visible < 0.5f) return r;
            bool headHit = h.collider == headC, chestHit = h.collider == chestC;
            Impacts.Burst(h.point, -h.velocity.normalized, "fur", 6);
            AudioFX.PlayAt(SoundSynth.Impact("flesh"), h.point, 0.6f, 10f);
            if (civilian)
            {
                r.civilian = true; r.points = -150; r.label = "CIVILIAN HIT — NO-SHOOT";
            }
            else
            {
                r.counts = true; r.clean = headHit || chestHit;
                r.points = headHit ? 120 : chestHit ? 100 : 50;
                r.label = headHit ? "SUSPECT DOWN · HEAD" : chestHit ? "SUSPECT DOWN · CENTER MASS" : "SUSPECT DOWN · LIMB";
            }
            alive = false; gait.speed = 0;
            StartCoroutine(Fall(h.velocity));
            Gone(8f);
            return r;
        }

        IEnumerator Fall(Vector3 v)
        {
            var axis = Vector3.Cross(Vector3.up, new Vector3(v.x, 0, v.z).normalized);
            Quaternion a = transform.rotation, b = Quaternion.AngleAxis(85, axis) * a;
            for (float t = 0; t < 1; t += Time.deltaTime * 2.5f) { transform.rotation = Quaternion.Slerp(a, b, t * t); yield return null; }
        }

        void Update()
        {
            if (!alive) return;
            float dt = Time.deltaTime;
            if (popup)
            {
                popTimer -= dt;
                if (popTimer <= 0) { visible = visible > 0.5f ? 0 : 1; popTimer = visible > 0.5f ? Random.Range(2.5f, 4f) : Random.Range(1.5f, 5f); }
                var p0 = transform.position; float gy = GroundY(p0, p0.y);
                transform.position = Vector3.MoveTowards(p0, new Vector3(p0.x, gy - (1 - visible) * 2.2f, p0.z), dt * 4f);
                if (player) { var d = player.position - transform.position; d.y = 0; transform.rotation = Quaternion.LookRotation(d); }
                return;
            }
            pause -= dt;
            float target = pause > 0 ? 0 : 1.35f * speedMul;
            speed = Mathf.Lerp(speed, target, dt * 3f);
            gait.speed = speed;
            Vector3 to = dest - transform.position; to.y = 0;
            if (to.magnitude < 0.8f) NewDest();
            if (speed > 0.05f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 3f);
                var p = transform.position + transform.forward * speed * dt;
                p.y = GroundY(p, p.y);
                transform.position = p;
            }
        }
    }

    // ================================================================== VEHICLE (moving target panel)
    public class VehicleTarget : Target
    {
        public List<Vector3> path; int idx; float speed = 12f; Transform panel; List<Transform> wheels = new List<Transform>();

        public static VehicleTarget Make(List<Vector3> path)
        {
            var root = Assets.Spawn("Props/Sedan") ?? GameObject.CreatePrimitive(PrimitiveType.Cube);
            var t = root.AddComponent<VehicleTarget>(); t.type = TargetType.Vehicle; t.path = path;
            var bc = root.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.9f, 0); bc.size = new Vector3(1.8f, 1.3f, 4.6f);
            var pg = new GameObject("PanelZone"); pg.transform.SetParent(root.transform, false);
            var pe = Assets.Find(root.transform, "Panel");
            pg.transform.position = pe ? pe.position : root.transform.position + new Vector3(0.93f, 0.9f, -0.3f);
            var pc = pg.AddComponent<BoxCollider>(); pc.size = new Vector3(0.06f, 0.6f, 1.0f);
            t.panel = pg.transform;
            foreach (var n in new[] { "WheelFL", "WheelFR", "WheelBL", "WheelBR" }) { var w = Assets.Find(root.transform, n); if (w) t.wheels.Add(w); }
            var a = root.AddComponent<AudioSource>(); a.clip = SoundSynth.Ambience("engine"); a.loop = true; a.spatialBlend = 1; a.maxDistance = 400; a.volume = 0.6f; a.Play();
            return t;
        }

        protected override HitResult Evaluate(HitInfo h)
        {
            var r = new HitResult();
            if (h.collider.transform == panel)
            {
                Vector3 lp = panel.InverseTransformPoint(h.point);
                bool centre = Mathf.Abs(lp.y) < 0.25f && Mathf.Abs(lp.z) < 0.25f;
                r.points = centre ? 60 : 40; r.counts = true; r.label = centre ? "PANEL · CENTER" : "PANEL HIT";
                AudioFX.PlayAt(SoundSynth.Impact("metal"), h.point, 1f, 15f);
            }
            else { r.label = "Vehicle body"; AudioFX.PlayAt(SoundSynth.Impact("metal", 1), h.point, 0.8f, 10f); }
            return r;
        }

        void Update()
        {
            if (path == null || path.Count < 2) return;
            var target = path[idx];
            var to = target - transform.position; to.y = 0;
            if (to.magnitude < 3f) idx = (idx + 1) % path.Count;
            float sp = speed * speedMul * (spawn != null ? spawn.speed : 1);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 2f);
            var p = transform.position + transform.forward * sp * Time.deltaTime;
            p.y = GroundY(p, p.y);
            transform.position = p;
            foreach (var w in wheels) w.Rotate(sp * Time.deltaTime / 0.33f * Mathf.Rad2Deg, 0, 0, Space.Self);
        }
    }

    /// <summary>Thermal look: warm bodies glow white.</summary>
    public static class Thermal
    {
        static readonly Dictionary<Renderer, Material[]> saved = new Dictionary<Renderer, Material[]>();
        public static void Apply(GameObject g, bool on)
        {
            if (!g) return;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                if (on) { if (!saved.ContainsKey(r)) saved[r] = r.sharedMaterials; var m = new Material[r.sharedMaterials.Length]; for (int i = 0; i < m.Length; i++) m[i] = Assets.Emissive(new Color(1f, 0.97f, 0.9f), 2.5f); r.sharedMaterials = m; }
                else if (saved.TryGetValue(r, out var o)) { r.sharedMaterials = o; saved.Remove(r); }
            }
        }
    }
}
