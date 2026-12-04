using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Deadeye
{
    public class RunResult
    {
        public LevelDef level; public bool success; public string reason;
        public int hits, shots, score, strikes, stars; public float time, longest, accuracy;
        public List<string> unlocked = new List<string>();
        public WeaponDef weapon;
    }

    /// <summary>Runs one level inside a loaded environment scene.</summary>
    public class LevelRunner : MonoBehaviour
    {
        public static LevelRunner I;
        public LevelDef level; public WeaponDef weapon; public Loadout loadout;
        public PlayerController player; public WeaponController gun;
        public int progress, score, hits, strikes; public float timeLeft, elapsed, longest;
        public bool live, ended, freeRange, drillDone;
        int shotsAtStart, landedAtStart;
        Transform spawnT; Vector3 origin; float downYaw;
        readonly List<Target> targets = new List<Target>();
        public IReadOnlyList<Target> Targets => targets;
        List<Vector3> road;
        public const int TargetLayer = 8, PlayerLayer = 9;

        public static void Begin(LevelDef l, WeaponDef w, Loadout lo, bool free)
        {
            var go = new GameObject("LevelRunner");
            var r = go.AddComponent<LevelRunner>();
            r.level = l; r.weapon = w; r.loadout = lo; r.freeRange = free;
        }

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; ThermalVision.Set(false); }

        IEnumerator Start()
        {
            Ground.Mask = ~((1 << TargetLayer) | (1 << PlayerLayer) | (1 << 2));
            Impacts.Reset();
            var bs = new GameObject("Bullets").AddComponent<BulletSystem>();
            bs.mask = ~((1 << PlayerLayer) | (1 << 2));
            bs.onMiss += OnMiss;
            EnvController.Setup(level.environment, level.time);
            Wind.Setup(level.windMin, level.windMax, level.index + 1);

            // --- player
            spawnT = FindSpawn(level.platform);
            var pgo = new GameObject("Player"); pgo.layer = PlayerLayer;
            player = pgo.AddComponent<PlayerController>();
            player.Place(spawnT, level.platform);
            player.SetCharacter(Settings.Operator);
            origin = spawnT.position; downYaw = spawnT.eulerAngles.y;
            road = FindPath("RoadPath");
            if (level.platform == PlatformType.Helicopter)
            {
                var centre = origin + Quaternion.Euler(0, downYaw, 0) * Vector3.forward * 150f;
                centre.y = Target.GroundY(centre, origin.y);
                HeliPlatform.Create(centre, player);
                player.AttachFacing(90f, 100f);
                origin = centre;
            }
            else if (level.platform == PlatformType.Vehicle)
            {
                var path = road != null && road.Count > 2 ? road : MakeLoop(origin, downYaw, 220f);
                VehiclePlatform.Create(path, player);
                player.AttachFacing(90f, 170f);
            }
            gun = WeaponController.Equip(player, weapon, loadout, level.environment);
            HUD.Create(this);

            yield return null;
            // --- targets
            foreach (var s in level.targets)
                for (int i = 0; i < s.count; i++) SpawnTarget(s);
            if (level.targets.Any(t => t.motion == TargetMotion.Thrown)) StartCoroutine(ClayLoop(level.targets.First(t => t.motion == TargetMotion.Thrown)));

            timeLeft = level.timeLimit > 0 ? level.timeLimit : 99999f;
            HUD.I.Briefing(level, freeRange);
            yield return new WaitUntil(() => HUD.I == null || !HUD.I.briefingOpen);
            shotsAtStart = BulletSystem.Fired; landedAtStart = BulletSystem.Landed;
            live = true;
            gun.onShot += () => AnimalTarget.Alarm(player.transform.position, gun.stats.loudnessDb);
        }

        Transform FindSpawn(PlatformType p)
        {
            string[] names = p == PlatformType.Bench ? new[] { "Spawn_Bench", "PlayerSpawn" } :
                             p == PlatformType.Prone ? new[] { "Spawn_Prone", "PlayerSpawn" } :
                             p == PlatformType.Rooftop ? new[] { "Spawn_Rooftop", "PlayerSpawn" } :
                             p == PlatformType.Tower ? new[] { "Spawn_Tower", "Spawn_Rooftop", "PlayerSpawn" } : new[] { "PlayerSpawn" };
            foreach (var n in names) { var g = GameObject.Find(n); if (g) return g.transform; }
            var t = new GameObject("PlayerSpawn").transform; t.position = new Vector3(0, Target.GroundY(Vector3.zero) + 0.05f, 0);
            return t;
        }

        List<Vector3> FindPath(string name)
        {
            var g = GameObject.Find(name);
            if (!g) return null;
            var l = new List<Vector3>(); foreach (Transform c in g.transform) l.Add(c.position);
            return l.Count > 1 ? l : null;
        }

        static List<Vector3> MakeLoop(Vector3 c, float yaw, float r)
        {
            var l = new List<Vector3>();
            for (int i = 0; i < 24; i++) { float a = i / 24f * Mathf.PI * 2; var p = c + Quaternion.Euler(0, yaw, 0) * new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r * 0.6f + r * 0.6f); p.y = Target.GroundY(p, c.y); l.Add(p); }
            return l;
        }

        Vector3 Eye => player.cam.transform.position;

        Vector3 FindSpot(TargetSpawn s, bool los, float lift = 1f)
        {
            Vector3 best = origin;
            for (int i = 0; i < 40; i++)
            {
                float d = Random.Range(s.distMin, s.distMax);
                float ang = Random.Range(-s.arcDeg * 0.5f, s.arcDeg * 0.5f);
                Vector3 o = origin;
                if (level.platform == PlatformType.Helicopter) { ang = Random.Range(0f, 360f); d = Random.Range(10f, Mathf.Min(120f, s.distMax * 0.6f)); }
                if (level.platform == PlatformType.Vehicle && road != null) { o = road[Random.Range(0, road.Count)]; d = Random.Range(Mathf.Min(s.distMin, 25f), Mathf.Min(s.distMax, 70f)); }
                var p = o + Quaternion.Euler(0, downYaw + ang, 0) * Vector3.forward * d;
                float gy = Target.TerrainY(p, -9999);
                if (gy < -9000) continue;
                p.y = gy;
                best = p;
                if (WaterLevel.Below(p)) continue;
                if (!los || level.platform == PlatformType.Helicopter || level.platform == PlatformType.Vehicle) return p;
                var tgt = p + Vector3.up * lift;
                if (!Physics.Linecast(Eye, tgt, out var hit, Ground.Mask, QueryTriggerInteraction.Ignore) || Vector3.Distance(hit.point, tgt) < 1.2f) return p;
            }
            return best;
        }

        public void SpawnTarget(TargetSpawn s)
        {
            Target t = null;
            Vector3 p;
            switch (s.type)
            {
                case TargetType.Paper: p = FindSpot(s, true, 1f); t = PaperTarget.Make(Vector3.Distance(origin, p)); Face(t, p); break;
                case TargetType.Steel: p = FindSpot(s, true, 1.2f); t = SteelTarget.Make(Vector3.Distance(origin, p)); Face(t, p); break;
                case TargetType.Popper: case TargetType.Silhouette: p = FindSpot(s, true, 0.9f); t = SilhouetteTarget.Make(s.type); Face(t, p); break;
                case TargetType.Disc:
                {
                    var d = Random.Range(s.distMin, s.distMax); var ang = Random.Range(-s.arcDeg * 0.5f, s.arcDeg * 0.5f);
                    p = origin + Quaternion.Euler(0, downYaw + ang, 0) * Vector3.forward * d;
                    p.y = Mathf.Max(Target.GroundY(p, origin.y) + 3f, origin.y + Random.Range(-2f, 7f));
                    t = DiscTarget.Make(); t.transform.position = p; break;
                }
                case TargetType.Drone: case TargetType.Bird:
                {
                    var d = Random.Range(s.distMin, s.distMax); var ang = Random.Range(-s.arcDeg * 0.5f, s.arcDeg * 0.5f);
                    var c = origin + Quaternion.Euler(0, downYaw + ang, 0) * Vector3.forward * d; c.y = Target.GroundY(c, origin.y);
                    t = FlyerTarget.Make(s.type, c, Random.Range(8f, 25f), s.type == TargetType.Drone ? Random.Range(8f, 28f) : Random.Range(6f, 18f));
                    t.transform.position = c + Vector3.up * 15f; break;
                }
                case TargetType.Deer: case TargetType.Boar: case TargetType.Wolf: case TargetType.Rabbit:
                    p = FindSpot(s, true, 0.6f); var a = AnimalTarget.Make(s.type); a.transform.position = p; a.spawnCentre = p;
                    a.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0); t = a; break;
                case TargetType.Wanted: case TargetType.Civilian:
                    p = FindSpot(s, true, 1.3f); t = HumanTarget.Make(s.type == TargetType.Wanted); t.transform.position = p;
                    t.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360), 0); break;
                case TargetType.Vehicle:
                {
                    var path = road;
                    if (path == null || level.platform == PlatformType.Vehicle)
                    {
                        float d = Random.Range(s.distMin, s.distMax);
                        var c = origin + Quaternion.Euler(0, downYaw, 0) * Vector3.forward * d;
                        var right = Quaternion.Euler(0, downYaw + 90, 0) * Vector3.forward;
                        path = new List<Vector3>();
                        for (int i = -6; i <= 6; i++) { var q = c + right * i * 60f; q.y = Target.GroundY(q, origin.y); path.Add(q); }
                        for (int i = 6; i >= -6; i--) { var q = c + right * i * 60f + Quaternion.Euler(0, downYaw, 0) * Vector3.forward * 8f; q.y = Target.GroundY(q, origin.y); path.Add(q); }
                    }
                    var v = VehicleTarget.Make(path);
                    int k = Random.Range(0, path.Count); v.transform.position = path[k]; v.transform.rotation = Quaternion.LookRotation(path[(k + 1) % path.Count] - path[k]);
                    t = v; break;
                }
                case TargetType.Clay: return; // thrown by ClayLoop
            }
            if (t == null) return;
            t.spawn = s; t.speedMul = s.speed;
            SetLayer(t.gameObject, TargetLayer);
            t.onHit += OnHit;
            t.onGone += OnGone;
            targets.Add(t);
        }

        void Face(Target t, Vector3 p)
        {
            t.transform.position = p;
            var d = origin - p; d.y = 0;
            t.transform.rotation = Quaternion.LookRotation(-d.normalized);
        }

        static void SetLayer(GameObject g, int l) { g.layer = l; foreach (Transform c in g.transform) SetLayer(c.gameObject, l); }

        IEnumerator ClayLoop(TargetSpawn s)
        {
            var trapPos = origin + Quaternion.Euler(0, downYaw - 35, 0) * Vector3.forward * 14f; trapPos.y = Target.GroundY(trapPos, origin.y);
            var trap = Assets.Spawn("Props/Trap"); if (trap) { trap.transform.position = trapPos; trap.transform.rotation = Quaternion.Euler(0, downYaw + 40, 0); }
            while (!ended)
            {
                yield return new WaitForSeconds(Random.Range(2.2f, 4f));
                if (!live) continue;
                var dir = Quaternion.Euler(-Random.Range(12f, 22f), downYaw + Random.Range(10f, 70f), 0) * Vector3.forward;
                var c = ClayTarget.Launch(trapPos + Vector3.up * 0.6f, dir * Random.Range(22f, 27f));
                c.spawn = s; SetLayer(c.gameObject, TargetLayer); c.onHit += OnHit;
                AudioFX.PlayAt(SoundSynth.Mech("bolt"), trapPos, 0.8f, 5f);
            }
        }

        void OnGone(Target t)
        {
            targets.Remove(t);
            if (!ended && t.spawn != null && t.type != TargetType.Clay) StartCoroutine(Respawn(t.spawn, 2.5f));
        }

        IEnumerator Respawn(TargetSpawn s, float delay) { yield return new WaitForSeconds(delay); if (!ended) SpawnTarget(s); }

        void OnHit(HitResult r)
        {
            if (!live) return;
            score += r.points;
            if (r.civilian) { strikes++; HUD.I.Strike(strikes); }
            bool countsFor = false;
            switch (level.objective)
            {
                case ObjectiveType.Hits: countsFor = r.counts && !r.isAnimal || (r.counts && r.target is FlyerTarget); break;
                case ObjectiveType.Hunt: countsFor = r.isAnimal && r.clean; break;
                case ObjectiveType.Eliminate: countsFor = r.counts && r.target.type == TargetType.Wanted; break;
                case ObjectiveType.Score: countsFor = false; break;
            }
            if (r.counts) { hits++; longest = Mathf.Max(longest, r.distance); }
            if (countsFor) progress++;
            if (freeRange && !drillDone && (level.objective == ObjectiveType.Score ? score >= level.goal : progress >= level.goal))
            {
                drillDone = true;
                HUD.Toast("DRILL COMPLETE  ·  keep shooting, or press Esc to end the session", 4f);
                AudioFX.Play2D(SoundSynth.Mech("ping"), 0.6f);
            }
            if (Settings.ShowFeedback) HUD.I.HitFeedback(r, r.hit.timeOfFlight);
            // repositioning targets after a hit (steel/paper/silhouettes stay; they are reset over time)
            if ((r.target is PaperTarget || r.target is SteelTarget) && level.objective != ObjectiveType.Score && Random.value < 0.35f)
                StartCoroutine(Relocate(r.target));
        }

        IEnumerator Relocate(Target t)
        {
            yield return new WaitForSeconds(1.2f);
            if (t == null || ended) yield break;
            var p = FindSpot(t.spawn, true, 1f);
            Face(t, p);
        }

        void OnMiss(Vector3 impact, Vector3 from, float tof)
        {
            if (!live || !Settings.ShowFeedback) return;
            // find the target the shooter was most likely aiming at: smallest angle from the shot line
            Target best = null; float bestAng = 4f;
            Vector3 shotDir = (impact - from).normalized;
            foreach (var t in targets)
            {
                if (!t || !t.alive) continue;
                var c = t.transform.position + Vector3.up * 1f;
                float ang = Vector3.Angle(shotDir, c - from);
                if (ang < bestAng) { bestAng = ang; best = t; }
            }
            if (best == null) { HUD.I.MissFeedback("MISS", impact); return; }
            Vector3 centre = best.transform.position + Vector3.up * CentreHeight(best);
            float dist = Vector3.Distance(from, centre);
            // project impact onto the plane through the target perpendicular to the line of sight
            Vector3 los = (centre - from).normalized;
            Vector3 approx = from + shotDir * dist;
            Vector3 off = approx - centre;
            Vector3 right = Vector3.Cross(Vector3.up, los).normalized, up = Vector3.Cross(los, right);
            float x = Vector3.Dot(off, right), y = Vector3.Dot(off, up);
            float mils = Mathf.Sqrt(x * x + y * y) / Mathf.Max(1f, dist) * 1000f;
            string vert = Mathf.Abs(y) < 0.05f ? "" : $"{Mathf.Abs(y) * 100:0} cm {(y > 0 ? "high" : "low")}";
            string hor = Mathf.Abs(x) < 0.05f ? "" : $"{Mathf.Abs(x) * 100:0} cm {(x > 0 ? "right" : "left")}";
            HUD.I.MissFeedback($"MISS · {vert}{(vert != "" && hor != "" ? ", " : "")}{hor}  ({mils:0.0} mil) @ {dist:0} m", impact);
        }

        public static float CentreHeight(Target t)
        {
            switch (t.type)
            {
                case TargetType.Wanted: case TargetType.Civilian: return 1.2f;
                case TargetType.Deer: return 1.0f; case TargetType.Boar: return 0.6f; case TargetType.Wolf: return 0.7f; case TargetType.Rabbit: return 0.15f;
                case TargetType.Steel: return 1.1f; case TargetType.Silhouette: case TargetType.Popper: return 0.85f;
                case TargetType.Disc: case TargetType.Drone: case TargetType.Bird: case TargetType.Clay: return 0f;
                case TargetType.Vehicle: return 0.9f;
                default: return 1.0f;
            }
        }

        void Update()
        {
            Wind.Tick(Time.time);
            if (!live || ended) return;
            elapsed += Time.deltaTime;
            if (level.timeLimit > 0) timeLeft -= Time.deltaTime;
            bool goalMet = level.objective == ObjectiveType.Score ? score >= level.goal : progress >= level.goal;
            if (!freeRange && goalMet) End(true, "Objective complete");
            else if (!freeRange && strikes >= 3) End(false, "Three civilian strikes");
            else if (level.timeLimit > 0 && timeLeft <= 0) End(freeRange, freeRange ? "Session over" : "Time expired");
            if (Input.GetKeyDown(KeyCode.Escape) && !GameUI.Blocking) GameUI.Pause();
        }

        public int Shots => BulletSystem.Fired - shotsAtStart;
        public int Landed => BulletSystem.Landed - landedAtStart;

        public void End(bool success, string reason)
        {
            if (ended) return;
            ended = true; live = false;
            var r = new RunResult { level = level, success = success, reason = reason, hits = hits, shots = Mathf.Max(Shots, hits), score = score, strikes = strikes, time = elapsed, longest = longest, weapon = weapon };
            r.accuracy = r.shots > 0 ? Mathf.Clamp01((float)Landed / Mathf.Max(1, Shots)) : 0;
            if (success && !freeRange)
            {
                r.stars = 1 + (r.accuracy >= 0.55f ? 1 : 0) + (r.accuracy >= 0.75f && (level.timeLimit <= 0 || elapsed <= level.timeLimit * 0.7f) ? 1 : 0);
                r.unlocked = GameState.CompleteLevel(level.index, r.stars, score);
            }
            GameState.D.totalHits += hits; GameState.D.totalShots += Shots; GameState.D.longestHit = Mathf.Max(GameState.D.longestHit, longest); GameState.Save();
            GameUI.ShowResults(r);
        }
    }

    public static class WaterLevel
    {
        public static float Y = -9999f;
        public static bool Below(Vector3 p) => p.y < Y + 0.2f;
    }
}
