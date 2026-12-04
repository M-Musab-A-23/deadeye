using UnityEngine;

namespace Deadeye
{
    /// <summary>Procedurally drawn textures (no external art needed for these).</summary>
    public static class Procedural
    {
        static Texture2D hole, mask, bull, circle, softDot, vignette;

        /// <summary>GLSL-style smoothstep: 0 at e0, 1 at e1 (e0 may be greater than e1).
        /// Mathf.SmoothStep(from, to, t) is an interpolation, not an edge test, so it must not be used for masks.</summary>
        public static float Edge(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        static Texture2D New(int s, bool mip = true)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, mip) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            return t;
        }

        public static Texture2D BulletHole()
        {
            if (hole) return hole;
            int s = 64; hole = New(s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - s / 2f + 0.5f) / (s / 2f), dy = (y - s / 2f + 0.5f) / (s / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = Mathf.PerlinNoise(x * 0.3f, y * 0.3f);
                    float core = Mathf.SmoothStep(0.28f, 0.2f, r);
                    float ring = Mathf.SmoothStep(0.75f + n * 0.2f, 0.3f, r) * 0.55f;
                    float a = Mathf.Max(core, ring);
                    px[y * s + x] = new Color(0.03f, 0.025f, 0.02f, a);
                }
            hole.SetPixels(px); hole.Apply(true);
            return hole;
        }

        /// <summary>Scope tube: black everywhere except a soft-edged circle.</summary>
        public static Texture2D ScopeMask()
        {
            if (mask) return mask;
            int s = 1024; mask = New(s, false);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - s / 2f) / (s / 2f), dy = (y - s / 2f) / (s / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0.94f, 1.0f, r);
                    float edge = Mathf.Exp(-Mathf.Pow((r - 0.97f) * 30f, 2)) * 0.3f; // eyepiece ring
                    px[y * s + x] = new Color(edge * 0.2f, edge * 0.2f, edge * 0.22f, Mathf.Clamp01(a + edge));
                }
            mask.SetPixels(px); mask.Apply(false);
            return mask;
        }

        public static Texture2D Vignette()
        {
            if (vignette) return vignette;
            int s = 256; vignette = New(s, false);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - s / 2f) / (s / 2f), dy = (y - s / 2f) / (s / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * s + x] = new Color(0, 0, 0, Mathf.SmoothStep(0.55f, 1.25f, r));
                }
            vignette.SetPixels(px); vignette.Apply(false);
            return vignette;
        }

        /// <summary>ISSF-style 10-ring paper target. Ring 10 at center.</summary>
        public static Texture2D Bullseye()
        {
            if (bull) return bull;
            int s = 512; bull = New(s);
            var px = new Color[s * s];
            Color paper = new Color(0.93f, 0.91f, 0.85f), ink = new Color(0.05f, 0.05f, 0.05f), red = new Color(0.7f, 0.08f, 0.06f);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - s / 2f) / (s / 2f), dy = (y - s / 2f) / (s / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    int ring = Mathf.Clamp(10 - Mathf.FloorToInt(r * 10f), 0, 10);
                    bool black = r < 0.6f;
                    Color c = black ? ink : paper;
                    float lineDist = Mathf.Abs(r * 10f - Mathf.Round(r * 10f));
                    if (lineDist < 0.025f && r < 1f && r > 0.05f) c = black ? paper : ink;
                    if (r < 0.05f) c = red;
                    if (r >= 1f) c = paper;
                    float grain = 1f - Mathf.PerlinNoise(x * 0.8f, y * 0.8f) * 0.04f;
                    px[y * s + x] = c * grain;
                    px[y * s + x].a = 1;
                }
            bull.SetPixels(px); bull.Apply(true);
            return bull;
        }

        public static Texture2D Circle()
        {
            if (circle) return circle;
            int s = 128; circle = New(s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - s / 2f + .5f) / (s / 2f), dy = (y - s / 2f + .5f) / (s / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * s + x] = new Color(1, 1, 1, Mathf.SmoothStep(1f, 0.92f, r));
                }
            circle.SetPixels(px); circle.Apply(true);
            return circle;
        }

        public static Texture2D SoftDot()
        {
            if (softDot) return softDot;
            int s = 64; softDot = New(s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - s / 2f + .5f) / (s / 2f), dy = (y - s / 2f + .5f) / (s / 2f);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * s + x] = new Color(1, 1, 1, Mathf.Clamp01(Mathf.Exp(-r * r * 5f) - 0.01f));
                }
            softDot.SetPixels(px); softDot.Apply(true);
            return softDot;
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> camo = new System.Collections.Generic.Dictionary<string, Texture2D>();
        /// <summary>Four-colour blob camouflage, tileable.</summary>
        public static Texture2D Camo(string key, Color a, Color b, Color c, Color d, float scale)
        {
            if (camo.TryGetValue(key, out var t) && t) return t;
            int s = 512; t = new Texture2D(s, s, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[s * s];
            float seed = key.GetHashCode() % 1000;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s * Mathf.PI * 2, v = y / (float)s * Mathf.PI * 2;
                    float N(float off, float sc) => Mathf.PerlinNoise(Mathf.Cos(u) * sc + Mathf.Sin(v) * sc * 0.7f + off + seed, Mathf.Sin(u) * sc + Mathf.Cos(v) * sc * 0.7f - off);
                    float n1 = N(0, scale * 0.25f) + N(5, scale * 0.6f) * 0.35f, n2 = N(20, scale * 0.3f) + N(9, scale * 0.8f) * 0.3f, n3 = N(40, scale * 0.45f);
                    Color col = a;
                    if (n1 > 0.78f) col = b;
                    if (n2 > 0.85f) col = c;
                    if (n3 > 0.68f) col = d;
                    float grain = 0.94f + 0.06f * Mathf.PerlinNoise(x * 0.9f, y * 0.9f);
                    col *= grain; col.a = 1; px[y * s + x] = col;
                }
            t.SetPixels(px); t.Apply(true);
            return camo[key] = t;
        }

        static Texture2D star;
        public static Texture2D Star()
        {
            if (star) return star;
            int s = 64; star = New(s);
            var px = new Color[s * s];
            var pts = new Vector2[10];
            for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 + i * Mathf.PI / 5; float r = i % 2 == 0 ? 0.48f : 0.2f; pts[i] = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r); }
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var p = new Vector2((x + 0.5f) / s, (y + 0.5f) / s);
                    bool inside = false;
                    for (int i = 0, j = 9; i < 10; j = i++)
                        if ((pts[i].y > p.y) != (pts[j].y > p.y) && p.x < (pts[j].x - pts[i].x) * (p.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) inside = !inside;
                    px[y * s + x] = new Color(1, 1, 1, inside ? 1 : 0);
                }
            star.SetPixels(px); star.Apply(true);
            return star;
        }

        public static Sprite Sprite(Texture2D t) => UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
