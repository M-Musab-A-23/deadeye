using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Deadeye
{
    /// <summary>
    /// Vector-drawn reticles in true angular units. FFP reticles scale with magnification so 1 mil on the reticle
    /// is always 1 mil downrange; BDC marks are computed from the actual ballistics of the equipped weapon.
    /// </summary>
    public class ReticleGraphic : MaskableGraphic
    {
        public string kind = "dot";
        public float pxPerMil = 10f;     // canvas units per milliradian at current FOV
        public float maxMag = 1f, mag = 1f;
        public Color etch = new Color(0.02f, 0.02f, 0.02f, 1f), lit = new Color(1f, 0.1f, 0.08f, 1f);
        public List<(float mil, string label)> bdc = new List<(float, string)>();
        readonly List<UIVertex> verts = new List<UIVertex>();
        VertexHelper vh;

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear(); vh = v;
            float m = pxPerMil;
            switch (kind)
            {
                case "dot": Disc(0, 0, Mathf.Max(2.2f, 0.29f * m), lit); break;
                case "holo":
                    Ring(0, 0, 9.9f * m, Mathf.Max(1.6f, 0.4f * m), lit, 64);
                    Disc(0, 0, Mathf.Max(1.8f, 0.15f * m), lit);
                    for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2; Line(Mathf.Cos(a) * 9.9f * m, Mathf.Sin(a) * 9.9f * m, Mathf.Cos(a) * 11.5f * m, Mathf.Sin(a) * 11.5f * m, Mathf.Max(1.6f, 0.4f * m), lit); }
                    break;
                case "ring": Ring(0, 0, 3f * m, 1.6f, etch, 64); Disc(0, 0, 1.6f, etch); break;
                case "iron": break;
                case "acog": case "pso":
                {
                    // chevron at the zero, BDC ticks below from real ballistics
                    float w = 0.6f * m;
                    Line(-w, -w * 0.9f, 0, 0, 2.2f, kind == "acog" ? lit : etch); Line(0, 0, w, -w * 0.9f, 2.2f, kind == "acog" ? lit : etch);
                    Line(0, -1.5f * m, 0, -18f * m, 1.4f, etch);
                    foreach (var b in bdc) { float y = -b.mil * m; float half = Mathf.Max(0.5f, 2.2f - b.mil * 0.12f) * m; Line(-half, y, half, y, 1.5f, etch); }
                    Line(-14f * m, 0, -3f * m, 0, 1.4f, etch); Line(3f * m, 0, 14f * m, 0, 1.4f, etch);
                    break;
                }
                case "duplex":
                {
                    // second focal plane: fixed on screen, subtensions true at max magnification
                    float k = m * mag / Mathf.Max(1f, maxMag) * 3f;
                    float thin = 1.3f, thick = 6f, gap = 12f * k;
                    Line(-2000, 0, -gap, 0, thick, etch); Line(gap, 0, 2000, 0, thick, etch); Line(0, -2000, 0, -gap, thick, etch); Line(0, gap, 0, 2000, thick, etch);
                    Line(-gap, 0, gap, 0, thin, etch); Line(0, -gap, 0, gap, thin, etch);
                    break;
                }
                case "post":
                    Line(0, -2000, 0, 0, 3.5f, etch); Line(-2000, 0, -12, 0, 1.6f, etch); Line(12, 0, 2000, 0, 1.6f, etch);
                    Disc(0, 0, 2.2f, etch);
                    break;
                case "thermal":
                    Line(-2000, 0, -6, 0, 1.4f, Color.black); Line(6, 0, 2000, 0, 1.4f, Color.black); Line(0, -2000, 0, -6, 1.4f, Color.black); Line(0, 6, 0, 2000, 1.4f, Color.black); Disc(0, 0, 1.6f, new Color(1, 0.1f, 0.1f));
                    break;
                case "lpvo":
                    if (mag < 1.6f) { Ring(0, 0, 5f * m, 2f, lit, 48); Disc(0, 0, Mathf.Max(2f, 0.25f * m), lit); }
                    else MilReticle(m, true);
                    break;
                default: MilReticle(m, false); break;
            }
        }

        void MilReticle(float m, bool lpvo)
        {
            float thin = 1.2f;
            Line(-2000, 0, 2000, 0, thin, etch); Line(0, -2000, 0, 2000, thin, etch);
            for (int i = -10; i <= 10; i++)
            {
                if (i == 0) continue;
                float len = i % 5 == 0 ? 0.5f * m : 0.25f * m;
                Line(i * m, -len, i * m, len, thin, etch); Line(-len, i * m, len, i * m, thin, etch);
                // 0.2 mil sub-ticks in the first mil for precise holds
                if (Mathf.Abs(i) == 1 && m > 25) for (int k = 1; k < 5; k++) { float x = Mathf.Sign(i) * k * 0.2f * m; Line(x, -0.12f * m, x, 0.12f * m, 1f, etch); Line(-0.12f * m, x, 0.12f * m, x, 1f, etch); }
            }
            // christmas-tree wind holds below centre
            for (int row = 2; row <= 10; row += 2)
                for (int c = -row / 2; c <= row / 2; c++) if (c != 0) Disc(c * m, -row * m, Mathf.Max(1.2f, 0.06f * m), etch);
            Disc(0, 0, Mathf.Max(1.4f, 0.05f * m), lit);
            // heavy outer posts
            Line(-2000, 0, -11 * m, 0, 5f, etch); Line(11 * m, 0, 2000, 0, 5f, etch); Line(0, -2000, 0, -11 * m, 5f, etch);
        }

        // ------------------------------------------------ primitives
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int i = vh.currentVertCount;
            var v = UIVertex.simpleVert; v.color = col;
            v.position = a; vh.AddVert(v); v.position = b; vh.AddVert(v); v.position = c; vh.AddVert(v); v.position = d; vh.AddVert(v);
            vh.AddTriangle(i, i + 1, i + 2); vh.AddTriangle(i, i + 2, i + 3);
        }

        void Line(float x0, float y0, float x1, float y1, float w, Color c)
        {
            var a = new Vector2(x0, y0); var b = new Vector2(x1, y1);
            var n = (b - a).normalized; var p = new Vector2(-n.y, n.x) * w * 0.5f;
            Quad(a - p, a + p, b + p, b - p, c);
        }

        void Disc(float x, float y, float r, Color c, int seg = 20)
        {
            int start = vh.currentVertCount;
            var v = UIVertex.simpleVert; v.color = c; v.position = new Vector2(x, y); vh.AddVert(v);
            for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2 / seg; v.position = new Vector2(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r); vh.AddVert(v); }
            for (int i = 1; i <= seg; i++) vh.AddTriangle(start, start + i, start + i + 1);
        }

        void Ring(float x, float y, float r, float w, Color c, int seg)
        {
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                Vector2 o0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)), o1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Vector2 c0 = new Vector2(x, y);
                Quad(c0 + o0 * (r - w / 2), c0 + o0 * (r + w / 2), c0 + o1 * (r + w / 2), c0 + o1 * (r - w / 2), c);
            }
        }

        public void Refresh() => SetVerticesDirty();
    }
}
