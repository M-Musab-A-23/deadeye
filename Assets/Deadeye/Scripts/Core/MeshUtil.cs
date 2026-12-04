using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    public static class MeshUtil
    {
        /// <summary>Extrude a convex-ish 2D outline (XY) along Z by depth. Fan triangulated from the centroid.</summary>
        public static Mesh Extrude(Vector2[] outline, float depth)
        {
            var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            Vector2 c = Vector2.zero; foreach (var p in outline) c += p; c /= outline.Length;
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? -depth / 2 : depth / 2;
                int start = v.Count;
                v.Add(new Vector3(c.x, c.y, z)); n.Add(new Vector3(0, 0, side == 0 ? -1 : 1)); uv.Add(c);
                foreach (var p in outline) { v.Add(new Vector3(p.x, p.y, z)); n.Add(new Vector3(0, 0, side == 0 ? -1 : 1)); uv.Add(p); }
                for (int i = 0; i < outline.Length; i++)
                {
                    int a = start + 1 + i, b = start + 1 + (i + 1) % outline.Length;
                    if (side == 0) { t.Add(start); t.Add(b); t.Add(a); } else { t.Add(start); t.Add(a); t.Add(b); }
                }
            }
            for (int i = 0; i < outline.Length; i++)
            {
                var p0 = outline[i]; var p1 = outline[(i + 1) % outline.Length];
                Vector3 nn = new Vector3(p1.y - p0.y, -(p1.x - p0.x), 0).normalized;
                int s = v.Count;
                v.Add(new Vector3(p0.x, p0.y, -depth / 2)); v.Add(new Vector3(p1.x, p1.y, -depth / 2)); v.Add(new Vector3(p1.x, p1.y, depth / 2)); v.Add(new Vector3(p0.x, p0.y, depth / 2));
                for (int k = 0; k < 4; k++) { n.Add(nn); uv.Add(new Vector2(k / 2, k % 2)); }
                t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2);
            }
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.SetUVs(0, uv); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Box with world-scaled UVs (tiles = metres / tileSize) so facade textures don't stretch.</summary>
        public static Mesh Box(Vector3 size, float tileU = 3f, float tileV = 3.2f)
        {
            var m = new Mesh();
            var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            Vector3 h = size * 0.5f;
            void Face(Vector3 o, Vector3 u, Vector3 w, float uLen, float vLen)
            {
                int s = v.Count;
                v.Add(o); v.Add(o + u); v.Add(o + u + w); v.Add(o + w);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(uLen / tileU, 0)); uv.Add(new Vector2(uLen / tileU, vLen / tileV)); uv.Add(new Vector2(0, vLen / tileV));
                t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2);
            }
            Face(new Vector3(-h.x, -h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, size.y, 0), size.x, size.y);   // front (-z)
            Face(new Vector3(h.x, -h.y, h.z), new Vector3(-size.x, 0, 0), new Vector3(0, size.y, 0), size.x, size.y);    // back
            Face(new Vector3(h.x, -h.y, -h.z), new Vector3(0, 0, size.z), new Vector3(0, size.y, 0), size.z, size.y);    // right
            Face(new Vector3(-h.x, -h.y, h.z), new Vector3(0, 0, -size.z), new Vector3(0, size.y, 0), size.z, size.y);   // left
            Face(new Vector3(-h.x, h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, 0, size.z), size.x * 0.1f, size.z * 0.1f); // top
            Face(new Vector3(-h.x, -h.y, h.z), new Vector3(size.x, 0, 0), new Vector3(0, 0, -size.z), size.x * 0.1f, size.z * 0.1f); // bottom
            m.SetVertices(v); m.SetTriangles(t, 0); m.SetUVs(0, uv); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
