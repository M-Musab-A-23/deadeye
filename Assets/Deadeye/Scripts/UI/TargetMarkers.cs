using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Deadeye
{
    /// <summary>
    /// Shows the player what to shoot: a diamond and the range above every live target, an arrow at the screen
    /// edge for targets out of view, and the nearest target picked out. Civilians are never marked.
    /// </summary>
    public class TargetMarkers : MonoBehaviour
    {
        class Marker { public RectTransform root, diamond, arrow; public Image dImg, aImg; public Text label; }

        RectTransform area;
        LevelRunner run;
        readonly List<Marker> pool = new List<Marker>();
        static Sprite diamondSprite, arrowSprite;

        public static TargetMarkers Create(RectTransform parent, LevelRunner r)
        {
            var area = UIKit.Rect(parent, "targetMarkers"); area.Fill();
            var m = area.gameObject.AddComponent<TargetMarkers>();
            m.area = area; m.run = r;
            return m;
        }

        public static bool Enabled(LevelRunner r) => r != null && r.freeRange && Settings.TargetMarkers;

        Marker Get(int i)
        {
            while (pool.Count <= i)
            {
                var m = new Marker();
                m.root = UIKit.Rect(area, "marker"); m.root.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
                m.dImg = UIKit.Image(m.root, UIKit.AccentHi, "diamond"); m.dImg.sprite = Diamond(); m.dImg.raycastTarget = false;
                m.diamond = m.dImg.rectTransform; m.diamond.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(22, 22));
                m.aImg = UIKit.Image(m.root, UIKit.AccentHi, "arrow"); m.aImg.sprite = Arrow(); m.aImg.raycastTarget = false;
                m.arrow = m.aImg.rectTransform; m.arrow.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34));
                m.label = UIKit.Label(m.root, "", 18, Color.white, TextAnchor.LowerCenter, FontStyle.Bold); m.label.raycastTarget = false;
                m.label.rectTransform.At(new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(200, 24));
                var sh = m.label.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.8f); sh.effectDistance = new Vector2(1, -1);
                pool.Add(m);
            }
            return pool[i];
        }

        void LateUpdate()
        {
            int used = 0;
            if (Enabled(run) && run.player != null && run.player.cam != null && !GameUI.Blocking)
            {
                var cam = run.player.cam;
                Vector2 size = area.rect.size, half = size * 0.5f;
                Vector3 eye = cam.transform.position;
                Target nearest = null; float nearestD = float.MaxValue;
                foreach (var t in run.Targets) if (Valid(t)) { float d = Vector3.Distance(eye, t.transform.position); if (d < nearestD) { nearestD = d; nearest = t; } }

                foreach (var t in run.Targets)
                {
                    if (!Valid(t)) continue;
                    var m = Get(used++); m.root.gameObject.SetActive(true);
                    Vector3 wp = t.transform.position + Vector3.up * (LevelRunner.CentreHeight(t) + Lift(t));
                    Vector3 sp = cam.WorldToScreenPoint(wp);
                    bool behind = sp.z < 0;
                    Vector2 p = new Vector2(sp.x / Screen.width * size.x - half.x, sp.y / Screen.height * size.y - half.y);
                    if (behind) p = -p;
                    Vector2 inset = half - new Vector2(70, 90);
                    bool onScreen = !behind && Mathf.Abs(p.x) <= inset.x && Mathf.Abs(p.y) <= inset.y;
                    float dist = Vector3.Distance(eye, t.transform.position);
                    bool isNearest = t == nearest;
                    var col = isNearest ? UIKit.Gold : UIKit.AccentHi;

                    if (onScreen)
                    {
                        m.root.anchoredPosition = p;
                        m.diamond.gameObject.SetActive(true); m.arrow.gameObject.SetActive(false);
                        float s = isNearest ? 24f : 18f;
                        m.diamond.sizeDelta = new Vector2(s, s);
                        // fade a marker that sits right on the crosshair so it never hides the aim point
                        float a = Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(30f, 90f, p.magnitude));
                        m.dImg.color = new Color(col.r, col.g, col.b, a);
                        m.label.color = new Color(1, 1, 1, a);
                        m.label.rectTransform.anchoredPosition = new Vector2(0, 26);
                        m.label.text = (isNearest ? "NEAREST  " : "") + $"{dist:0} m";
                    }
                    else
                    {
                        // clamp to the edge, pointing towards the target
                        Vector2 dir = p.sqrMagnitude < 1f ? Vector2.down : p.normalized;
                        float k = Mathf.Min(inset.x / Mathf.Max(0.001f, Mathf.Abs(dir.x)), inset.y / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
                        m.root.anchoredPosition = dir * k;
                        m.diamond.gameObject.SetActive(false); m.arrow.gameObject.SetActive(true);
                        m.arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                        m.aImg.color = new Color(col.r, col.g, col.b, isNearest ? 1f : 0.75f);
                        m.label.color = Color.white;
                        m.label.rectTransform.anchoredPosition = -dir * 34f;
                        m.label.text = $"{dist:0} m";
                    }
                }
            }
            for (int i = used; i < pool.Count; i++) pool[i].root.gameObject.SetActive(false);
        }

        static bool Valid(Target t) => t != null && t.alive && t.type != TargetType.Civilian && t.isActiveAndEnabled;

        static float Lift(Target t)
        {
            switch (t.type)
            {
                case TargetType.Wanted: case TargetType.Deer: return 1.0f;
                case TargetType.Vehicle: return 1.6f;
                case TargetType.Steel: case TargetType.Paper: case TargetType.Silhouette: case TargetType.Popper: return 0.9f;
                default: return 0.6f;
            }
        }

        static Sprite Diamond()
        {
            if (diamondSprite) return diamondSprite;
            int s = 64; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = (Mathf.Abs(x - s / 2f + 0.5f) + Mathf.Abs(y - s / 2f + 0.5f)) / (s / 2f);   // 1 at the diamond edge
                    float outer = 1f - Procedural.Edge(0.92f, 1f, d);
                    float inner = Procedural.Edge(0.55f, 0.63f, d);                                      // hollow centre
                    px[y * s + x] = new Color(1, 1, 1, outer * inner);
                }
            tex.SetPixels(px); tex.Apply(false);
            return diamondSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        static Sprite Arrow()
        {
            if (arrowSprite) return arrowSprite;
            int s = 64; var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // upward-pointing chevron triangle
                    float u = (x + 0.5f) / s - 0.5f, v = (y + 0.5f) / s;
                    float w = (1f - v) * 0.5f;
                    float a = Procedural.Edge(w + 0.03f, w - 0.01f, Mathf.Abs(u)) * Procedural.Edge(0.05f, 0.1f, v) * Procedural.Edge(0.98f, 0.92f, v);
                    px[y * s + x] = new Color(1, 1, 1, a);
                }
            tex.SetPixels(px); tex.Apply(false);
            return arrowSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
