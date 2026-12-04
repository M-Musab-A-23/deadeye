using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    public struct HitInfo
    {
        public Vector3 point, normal, velocity, shooterPos;
        public Collider collider;
        public float distance, energy, timeOfFlight;
        public WeaponStats stats;
        public bool isPellet;
    }

    public interface IHittable { void OnBulletHit(HitInfo hit); }

    /// <summary>Material that bullets can punch through (foliage, thin wood, glass).</summary>
    public class Penetrable : MonoBehaviour
    {
        public float resistance = 0.2f;   // compared with WeaponStats.penetration
        public float velocityRetained = 0.75f;
        public string surface = "foliage";
    }

    /// <summary>Exterior ballistics: point-mass model with G1-style v² drag, gravity and wind.</summary>
    public static class Ballistics
    {
        public const float G = 9.81f;
        static readonly Dictionary<long, float> zeroCache = new Dictionary<long, float>();

        public static float VelocityAt(float v0, float bc, float meters) =>
            v0 * Mathf.Exp(-WeaponStats.DragK * meters / Mathf.Max(0.01f, bc));

        public static float TimeOfFlight(float v0, float bc, float meters)
        {
            float k = WeaponStats.DragK / Mathf.Max(0.01f, bc);
            // integrate dt = dx / v(x) analytically for v = v0 e^{-kx}
            return (Mathf.Exp(k * meters) - 1f) / (k * v0);
        }

        /// <summary>Drop (m) below the bore line at range for a horizontal shot.</summary>
        public static float DropAt(float v0, float bc, float meters)
        {
            Simulate(v0, bc, 0f, meters, out float y, out _);
            return -y;
        }

        /// <summary>2D simulation, returns height at x = range for launch angle (rad).</summary>
        public static void Simulate(float v0, float bc, float angle, float range, out float yAtRange, out float tof)
        {
            float k = WeaponStats.DragK / Mathf.Max(0.01f, bc);
            float vx = v0 * Mathf.Cos(angle), vy = v0 * Mathf.Sin(angle), x = 0, y = 0, t = 0;
            const float dt = 0.0025f;
            while (x < range && t < 12f)
            {
                float v = Mathf.Sqrt(vx * vx + vy * vy);
                float ax = -k * v * vx, ay = -k * v * vy - G;
                vx += ax * dt; vy += ay * dt;
                float nx = x + vx * dt, ny = y + vy * dt;
                if (nx >= range) { float f = (range - x) / Mathf.Max(1e-5f, nx - x); y = Mathf.Lerp(y, ny, f); x = range; t += dt * f; break; }
                x = nx; y = ny; t += dt;
            }
            yAtRange = y; tof = t;
        }

        /// <summary>Launch angle (rad, relative to sight line) so the bullet crosses the line of sight at zeroRange.</summary>
        public static float ZeroAngle(float v0, float bc, float sightHeight, float zeroRange)
        {
            long key = ((long)(v0 * 10) << 40) ^ ((long)(bc * 1000) << 24) ^ ((long)(sightHeight * 1000) << 12) ^ (long)zeroRange;
            if (zeroCache.TryGetValue(key, out var a)) return a;
            float lo = -0.02f, hi = 0.08f;
            for (int i = 0; i < 40; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Simulate(v0, bc, mid, zeroRange, out float y, out _);
                if (y - sightHeight > 0) hi = mid; else lo = mid; // bore is sightHeight below the line of sight
            }
            a = (lo + hi) * 0.5f;
            zeroCache[key] = a;
            return a;
        }
    }

    /// <summary>Runs every projectile in flight; sub-stepped raycasts so nothing tunnels at 900 m/s.</summary>
    public class BulletSystem : MonoBehaviour
    {
        class Bullet
        {
            public Vector3 pos, vel, origin;
            public float t, bc, mass, pen;
            public WeaponStats stats;
            public bool pellet;
            public LineRenderer trace;
            public int bounces;
        }

        public static BulletSystem I;
        readonly List<Bullet> live = new List<Bullet>();
        public LayerMask mask = ~0;
        public System.Action<HitInfo> onAnyHit;
        public System.Action<Vector3, Vector3, float> onMiss; // pos, origin, tof
        public static int Fired, Landed;

        void Awake() { I = this; }

        public void Fire(WeaponStats s, Vector3 origin, Vector3 dir, bool pellet, bool tracer)
        {
            var b = new Bullet
            {
                pos = origin, origin = origin, vel = dir.normalized * s.muzzleVelocity * (pellet ? Random.Range(0.96f, 1.03f) : Random.Range(0.995f, 1.005f)),
                bc = s.bc, mass = s.bulletMassKg, pen = s.penetration, stats = s, pellet = pellet
            };
            if (tracer)
            {
                var go = new GameObject("Trace");
                b.trace = go.AddComponent<LineRenderer>();
                b.trace.positionCount = 2;
                b.trace.widthMultiplier = 0.035f;
                b.trace.material = Assets.TraceMaterial;
                b.trace.startColor = new Color(1, 1, 1, 0.0f);
                b.trace.endColor = new Color(0.9f, 0.95f, 1f, 0.35f);
                b.trace.SetPosition(0, origin); b.trace.SetPosition(1, origin);
            }
            live.Add(b);
            if (!pellet) Fired++;
        }

        void FixedUpdate()
        {
            float dtTotal = Time.fixedDeltaTime;
            const int sub = 4;
            float dt = dtTotal / sub;
            Vector3 wind = Wind.Vector;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var b = live[i];
                bool dead = false;
                for (int s = 0; s < sub && !dead; s++)
                {
                    Vector3 rel = b.vel - wind;
                    float k = WeaponStats.DragK / Mathf.Max(0.01f, b.bc);
                    Vector3 acc = -k * rel.magnitude * rel + Physics.gravity;
                    Vector3 nv = b.vel + acc * dt;
                    Vector3 np = b.pos + (b.vel + nv) * 0.5f * dt;
                    Vector3 seg = np - b.pos;
                    float len = seg.magnitude;
                    if (len > 1e-5f && Physics.Raycast(b.pos, seg / len, out var hit, len, mask, QueryTriggerInteraction.Ignore))
                    {
                        var pen = hit.collider.GetComponentInParent<Penetrable>();
                        var info = new HitInfo
                        {
                            point = hit.point, normal = hit.normal, velocity = nv, collider = hit.collider, shooterPos = b.origin,
                            distance = Vector3.Distance(new Vector3(b.origin.x, 0, b.origin.z), new Vector3(hit.point.x, 0, hit.point.z)),
                            energy = 0.5f * b.mass * nv.sqrMagnitude, timeOfFlight = b.t, stats = b.stats, isPellet = b.pellet
                        };
                        Impacts.Spawn(hit, pen != null ? pen.surface : SurfaceOf(hit.collider), b.pellet);
                        var h = hit.collider.GetComponentInParent<IHittable>();
                        if (pen != null && b.pen * (b.vel.magnitude / Mathf.Max(1f, b.stats.muzzleVelocity)) > pen.resistance)
                        {
                            h?.OnBulletHit(info);
                            b.vel = nv * pen.velocityRetained;
                            b.pos = hit.point + seg / len * 0.05f;
                            continue;
                        }
                        if (h != null) { h.OnBulletHit(info); if (!b.pellet) Landed++; onAnyHit?.Invoke(info); }
                        else onMiss?.Invoke(hit.point, b.origin, b.t);
                        dead = true;
                        if (b.trace) b.trace.SetPosition(1, hit.point);
                        break;
                    }
                    b.pos = np; b.vel = nv; b.t += dt;
                }
                if (b.trace)
                {
                    b.trace.SetPosition(0, Vector3.Lerp(b.trace.GetPosition(0), b.pos, 0.35f));
                    b.trace.SetPosition(1, b.pos);
                }
                if (dead || b.t > 8f || b.pos.y < -500f)
                {
                    if (b.trace) Destroy(b.trace.gameObject, dead ? 0.15f : 0f);
                    live.RemoveAt(i);
                }
            }
        }

        static string SurfaceOf(Collider c)
        {
            string n = c.sharedMaterial ? c.sharedMaterial.name : c.name;
            n = n.ToLowerInvariant();
            if (n.Contains("metal") || n.Contains("steel")) return "metal";
            if (n.Contains("wood") || n.Contains("tree")) return "wood";
            if (n.Contains("concrete") || n.Contains("brick") || n.Contains("rock") || n.Contains("building")) return "stone";
            if (n.Contains("water")) return "water";
            if (n.Contains("snow")) return "snow";
            return "dirt";
        }
    }

    /// <summary>Global gusting wind. Speed in m/s, direction in world XZ.</summary>
    public static class Wind
    {
        public static float Min, Max, Speed;
        public static float DirectionDeg;
        static float seed = 12.3f;
        public static Vector3 Vector => Quaternion.Euler(0, DirectionDeg, 0) * Vector3.forward * Speed;

        public static void Setup(float min, float max, int levelSeed)
        {
            Min = min; Max = max; seed = levelSeed * 3.17f + 0.5f;
            DirectionDeg = Random.Range(0f, 360f);
            Speed = (min + max) * 0.5f;
        }

        public static void Tick(float time)
        {
            float n = Mathf.PerlinNoise(seed, time * 0.07f);
            float gust = Mathf.PerlinNoise(seed + 9.1f, time * 0.5f);
            Speed = Mathf.Lerp(Min, Max, n * 0.8f + gust * 0.2f);
            DirectionDeg += (Mathf.PerlinNoise(seed + 4.2f, time * 0.03f) - 0.5f) * 0.4f;
        }
    }
}
