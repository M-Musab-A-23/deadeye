using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    /// <summary>Input wrapper. Normally passes straight through to Unity's Input; in demo mode a script drives it.</summary>
    public static class In
    {
        public static bool Demo;
        public static Vector2 look;   // degrees to turn this frame (demo only)
        public static Vector2 move;   // WASD axes (demo only)
        public static Vector2 pointer; // pointer position in screen pixels (demo only)

        static readonly HashSet<KeyCode> held = new HashSet<KeyCode>(), downNow = new HashSet<KeyCode>(), downNext = new HashSet<KeyCode>();
        static readonly bool[] mHeld = new bool[3], mDownNow = new bool[3], mDownNext = new bool[3];

        public static Vector3 Pointer => Demo ? (Vector3)pointer : Input.mousePosition;

        public static void Hold(KeyCode k, bool on) { if (on) held.Add(k); else held.Remove(k); }
        public static void Tap(KeyCode k) { downNext.Add(k); }
        public static void HoldMouse(int b, bool on) { if (on && !mHeld[b]) mDownNext[b] = true; mHeld[b] = on; }
        public static void Click(int b) { mDownNext[b] = true; }

        public static void Tick()
        {
            downNow.Clear(); foreach (var k in downNext) downNow.Add(k); downNext.Clear();
            for (int i = 0; i < 3; i++) { mDownNow[i] = mDownNext[i]; mDownNext[i] = false; }
        }

        public static void Reset()
        {
            held.Clear(); downNow.Clear(); downNext.Clear();
            for (int i = 0; i < 3; i++) mHeld[i] = mDownNow[i] = mDownNext[i] = false;
            look = move = Vector2.zero;
        }

        public static bool Key(KeyCode k) => Demo ? held.Contains(k) : Input.GetKey(k);
        public static bool KeyDown(KeyCode k) => Demo ? downNow.Contains(k) : Input.GetKeyDown(k);
        public static bool Mouse(int b) => Demo ? (mHeld[b] || mDownNow[b]) : Input.GetMouseButton(b);
        public static bool MouseDown(int b) => Demo ? mDownNow[b] : Input.GetMouseButtonDown(b);
        public static float Axis(string a) => Demo ? 0f : Input.GetAxis(a);
        public static float AxisRaw(string a)
        {
            if (!Demo) return Input.GetAxisRaw(a);
            return a == "Horizontal" ? move.x : a == "Vertical" ? move.y : 0f;
        }
    }

    [DefaultExecutionOrder(-10000)]
    public class InDriver : MonoBehaviour { void Update() { In.Tick(); } }
}
