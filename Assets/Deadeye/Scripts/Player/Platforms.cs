using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    /// <summary>Door-gunner seat on a helicopter orbiting the target area.</summary>
    public class HeliPlatform : MonoBehaviour, IPlatformMotion
    {
        public Vector3 centre; public float radius = 140f, altitude = 60f, speed = 22f;
        float angle; Transform rotor, tail, seat; AudioSource snd;
        public float Shake => 1f;
        public Vector2 AimJitter => new Vector2(Mathf.PerlinNoise(Time.time * 6f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, Time.time * 6f) - 0.5f) * 0.25f;
        public Vector3 CameraTilt => new Vector3(0, 0, Mathf.Sin(Time.time * 0.4f) * 1.5f + bank * 0.35f);
        float bank;

        public static HeliPlatform Create(Vector3 centre, PlayerController p)
        {
            var go = Assets.Spawn("Props/Helicopter") ?? new GameObject("Helicopter");
            var h = go.AddComponent<HeliPlatform>(); h.centre = centre;
            h.rotor = Assets.Find(go.transform, "Rotor"); h.tail = Assets.Find(go.transform, "TailRotor");
            h.seat = Assets.Find(go.transform, "Seat") ?? go.transform;
            h.snd = go.AddComponent<AudioSource>(); h.snd.clip = SoundSynth.Ambience("heli"); h.snd.loop = true; h.snd.volume = 0.55f; h.snd.Play();
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var anchor = new GameObject("SeatAnchor").transform; anchor.SetParent(h.seat, false); anchor.localPosition = Vector3.zero;
            p.attachTo = anchor; p.mover = h;
            h.Tick(0);
            return h;
        }

        void Update() { Tick(Time.deltaTime); }

        void Tick(float dt)
        {
            angle -= dt * speed / radius;
            // clockwise orbit keeps the right-hand door facing the centre
            var pos = centre + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
            pos.y = Target.GroundY(pos, centre.y) + altitude + Mathf.Sin(Time.time * 0.3f) * 3f;
            var tangent = new Vector3(Mathf.Sin(angle), 0, -Mathf.Cos(angle));
            bank = Mathf.Lerp(bank, -12f, dt);
            transform.position = pos;
            transform.rotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(3f, 0, bank);
            if (rotor) rotor.Rotate(0, 0, 0); if (rotor) rotor.localRotation *= Quaternion.AngleAxis(1600f * dt, Vector3.up);
            if (tail) tail.localRotation *= Quaternion.AngleAxis(3000f * dt, Vector3.right);
        }
    }

    /// <summary>Standing in the bed of a pickup that drives along the level road.</summary>
    public class VehiclePlatform : MonoBehaviour, IPlatformMotion
    {
        public List<Vector3> path; int idx = 1; float speed = 13f; Transform seat; List<Transform> wheels = new List<Transform>();
        float bump;
        public float Shake => 0.8f;
        public Vector2 AimJitter => new Vector2(Mathf.PerlinNoise(Time.time * 3f, 1.3f) - 0.5f, (Mathf.PerlinNoise(2.7f, Time.time * 4f) - 0.5f) + bump) * 0.35f;
        public Vector3 CameraTilt => new Vector3(bump * 2f, 0, Mathf.Sin(Time.time * 1.3f) * 1.2f);

        public static VehiclePlatform Create(List<Vector3> path, PlayerController p)
        {
            var go = Assets.Spawn("Props/Pickup") ?? new GameObject("Pickup");
            var v = go.AddComponent<VehiclePlatform>(); v.path = path;
            go.transform.position = path[0];
            go.transform.rotation = Quaternion.LookRotation(path[1] - path[0]);
            v.seat = Assets.Find(go.transform, "Seat") ?? go.transform;
            foreach (var n in new[] { "WheelFL", "WheelFR", "WheelBL", "WheelBR" }) { var w = Assets.Find(go.transform, n); if (w) v.wheels.Add(w); }
            var a = go.AddComponent<AudioSource>(); a.clip = SoundSynth.Ambience("engine"); a.loop = true; a.volume = 0.5f; a.Play();
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var anchor = new GameObject("BedAnchor").transform; anchor.SetParent(v.seat, false);
            p.attachTo = anchor; p.mover = v;
            return v;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var target = path[idx]; var to = target - transform.position; to.y = 0;
            if (to.magnitude < 4f) idx = (idx + 1) % path.Count;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), dt * 1.5f);
            var p = transform.position + transform.forward * speed * dt;
            float gy = Target.GroundY(p, p.y);
            bump = Mathf.Lerp(bump, (gy - transform.position.y) * 3f + (Mathf.PerlinNoise(Time.time * 2f, 9f) - 0.5f) * 0.4f, dt * 5f);
            p.y = gy;
            transform.position = p;
            foreach (var w in wheels) w.localRotation *= Quaternion.AngleAxis(speed * dt / 0.36f * Mathf.Rad2Deg, Vector3.right);
        }
    }
}
