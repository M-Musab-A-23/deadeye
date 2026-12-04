using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Deadeye
{
    /// <summary>
    /// Code-built uGUI toolkit in the Deadeye style: black glass, steel silver and crimson.
    /// Menus render through a perspective UI camera, so cards really lift, tilt and cast shadows in 3D.
    /// </summary>
    public static class UIKit
    {
        public static readonly Color Bg = new Color(0.035f, 0.04f, 0.045f, 1f);
        public static readonly Color Panel = new Color(0.07f, 0.076f, 0.088f, 0.94f);
        public static readonly Color Panel2 = new Color(0.12f, 0.13f, 0.148f, 0.97f);
        public static readonly Color Line = new Color(1, 1, 1, 0.08f);
        public static readonly Color Accent = new Color(0.78f, 0.06f, 0.16f, 1f);
        public static readonly Color AccentHi = new Color(0.95f, 0.2f, 0.28f, 1f);
        public static readonly Color Silver = new Color(0.79f, 0.81f, 0.84f, 1f);
        public static readonly Color TextC = new Color(0.94f, 0.95f, 0.96f, 1f);
        public static readonly Color Muted = new Color(0.58f, 0.61f, 0.66f, 1f);
        public static readonly Color Good = new Color(0.35f, 0.82f, 0.45f, 1f);
        public static readonly Color Gold = new Color(0.95f, 0.76f, 0.25f, 1f);
        public static readonly Color Locked = new Color(0.055f, 0.058f, 0.065f, 0.92f);

        public const float PlaneDist = 1400f;
        public static Camera UICam;

        static Font font;
        public static Font Font => font ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        // ------------------------------------------------------------------ procedural sprites
        static Sprite sRound, sShadow, sSheen, sOutline, sDisc, sGradH, sGradV;
        public static Sprite RoundS { get { if (!sRound) sRound = MakeSprite(Sdf(64, 0, 16, (d, u, v) => 0.5f - d), 20); return sRound; } }
        public static Sprite OutlineS { get { if (!sOutline) sOutline = MakeSprite(Sdf(64, 0, 16, (d, u, v) => 1.6f - Mathf.Abs(d + 1.6f)), 20); return sOutline; } }
        public static Sprite ShadowS { get { if (!sShadow) sShadow = MakeSprite(Sdf(128, 36, 16, (d, u, v) => d <= 0 ? 1f : Mathf.Exp(-(d * d) / (2f * 13f * 13f))), 54); return sShadow; } }
        public static Sprite SheenS { get { if (!sSheen) sSheen = MakeSprite(Sdf(64, 0, 16, (d, u, v) => Mathf.Clamp01(0.5f - d) * Mathf.Pow(Mathf.Clamp01((v - 0.3f) / 0.7f), 1.7f)), 20); return sSheen; } }
        public static Sprite DiscS { get { if (!sDisc) sDisc = MakeSprite(Sdf(64, 0, 32, (d, u, v) => 0.5f - d), 0); return sDisc; } }
        public static Sprite GradH
        {
            get
            {
                if (sGradH) return sGradH;
                var t = new Texture2D(256, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int x = 0; x < 256; x++) { float a = 1f - Mathf.SmoothStep(0, 1, x / 255f); t.SetPixel(x, 0, new Color(1, 1, 1, a)); t.SetPixel(x, 1, new Color(1, 1, 1, a)); }
                t.Apply(); return sGradH = MakeSprite(t, 0);
            }
        }
        public static Sprite GradV
        {
            get
            {
                if (sGradV) return sGradV;
                var t = new Texture2D(2, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 256; y++) { float a = 1f - Mathf.SmoothStep(0, 1, y / 255f); t.SetPixel(0, y, new Color(1, 1, 1, a)); t.SetPixel(1, y, new Color(1, 1, 1, a)); }
                t.Apply(); return sGradV = MakeSprite(t, 0);
            }
        }

        static Texture2D Sdf(int size, float inset, float radius, Func<float, float, float, float> shade)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            float c = size * 0.5f, b = c - inset;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - c) - (b - radius), qy = Mathf.Abs(y + 0.5f - c) - (b - radius);
                    float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    float a = Mathf.Clamp01(shade(d, (x + 0.5f) / size, (y + 0.5f) / size));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255));
                }
            t.SetPixels32(px); t.Apply();
            return t;
        }

        static Sprite MakeSprite(Texture2D t, float border) =>
            UnityEngine.Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));

        // ------------------------------------------------------------------ canvas
        public static RectTransform Canvas(string name, int order, bool perspective = false)
        {
            var go = new GameObject(name); go.layer = 5;
            var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            if (!UnityEngine.Object.FindAnyObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>();
                UnityEngine.Object.DontDestroyOnLoad(es);
            }
            if (perspective) { EnsureUICam(); go.AddComponent<CanvasCam>(); }
            return go.GetComponent<RectTransform>();
        }

        static void EnsureUICam()
        {
            if (UICam) return;
            var go = new GameObject("UICamera"); UnityEngine.Object.DontDestroyOnLoad(go);
            go.transform.position = new Vector3(0, 20000, 0);
            UICam = go.AddComponent<Camera>();
            UICam.cullingMask = 1 << 5; UICam.clearFlags = CameraClearFlags.Depth; UICam.fieldOfView = 30f;
            UICam.nearClipPlane = 10f; UICam.farClipPlane = 6000f; UICam.depth = 50; UICam.allowHDR = false; UICam.allowMSAA = false;
            var d = UICam.GetUniversalAdditionalCameraData();
            d.renderType = CameraRenderType.Overlay; d.renderPostProcessing = false; d.antialiasing = AntialiasingMode.None;
            d.renderShadows = false; d.requiresColorOption = CameraOverrideOption.Off; d.requiresDepthOption = CameraOverrideOption.Off;
        }

        public static bool Perspective(Canvas root) => root && root.renderMode == RenderMode.ScreenSpaceCamera;
        public static Canvas RootCanvas(Transform t) { var c = t ? t.GetComponentInParent<Canvas>() : null; return c ? c.rootCanvas : null; }

        static int stagger;
        public static void ResetStagger() => stagger = 0;

        // ------------------------------------------------------------------ primitives
        public static RectTransform Rect(Transform parent, string name = "rect")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent ? parent.gameObject.layer : 5;
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        public static RectTransform Place(this RectTransform r, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = oMin; r.offsetMax = oMax; return r;
        }
        public static RectTransform Fill(this RectTransform r, float pad = 0) => r.Place(Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -pad));
        public static RectTransform At(this RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            r.anchorMin = r.anchorMax = anchor; r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size; return r;
        }
        /// <summary>Anchor a rect to a fraction of its parent (x0,y0)-(x1,y1), with an optional inner gap in reference pixels.</summary>
        public static RectTransform Frac(this RectTransform r, float x0, float y0, float x1, float y1, float gap = 0)
            => r.Place(new Vector2(x0, y0), new Vector2(x1, y1), new Vector2(gap, gap), new Vector2(-gap, -gap));
        public static RectTransform Area(Transform parent, float x0, float y0, float x1, float y1, string name = "area") => Rect(parent, name).Frac(x0, y0, x1, y1);

        public static Image Image(Transform parent, Color c, string name = "img")
        {
            var r = Rect(parent, name);
            var i = r.gameObject.AddComponent<Image>(); i.color = c; i.canvasRenderer.cullTransparentMesh = false;
            return i;
        }

        public static Image Sliced(Transform parent, Sprite s, Color c, string name = "img", bool ray = false)
        {
            var i = Image(parent, c, name); i.sprite = s; i.type = UnityEngine.UI.Image.Type.Sliced; i.raycastTarget = ray; return i;
        }

        public static RectTransform Box(Transform parent, Color c, string name = "panel")
        {
            var i = Image(parent, c, name);
            return i.rectTransform;
        }

        public static Text Label(Transform parent, string s, int size = 24, Color? c = null, TextAnchor a = TextAnchor.MiddleLeft, FontStyle st = FontStyle.Normal, bool fit = false)
        {
            var r = Rect(parent, "text");
            var t = r.gameObject.AddComponent<Text>();
            t.font = Font; t.text = s; t.fontSize = size; t.color = c ?? TextC; t.alignment = a; t.fontStyle = st; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            if (fit) { t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = Mathf.Max(9, size / 2); t.verticalOverflow = VerticalWrapMode.Truncate; }
            return t;
        }

        /// <summary>Big extruded 3D title: stacked layers pushed back in depth.</summary>
        public static RectTransform Title3D(Transform parent, string s, int size, TextAnchor a = TextAnchor.MiddleLeft, int layers = 7, float depth = 4f)
        {
            var root = Rect(parent, "title3d");
            for (int i = layers; i >= 1; i--)
            {
                float k = i / (float)layers;
                var l = Label(root, s, size, Color.Lerp(new Color(0.5f, 0.03f, 0.09f, 1), new Color(0.04f, 0.01f, 0.015f, 1), k), a, FontStyle.Bold);
                l.rectTransform.Fill(); l.rectTransform.anchoredPosition3D = new Vector3(i * 0.9f, -i * 0.9f, i * depth);
            }
            var top = Label(root, s, size, TextC, a, FontStyle.Bold); top.rectTransform.Fill(); top.name = "face";
            return root;
        }

        public static void AddHover(GameObject g) { if (!g.GetComponent<HoverSound>()) g.AddComponent<HoverSound>(); }

        // ------------------------------------------------------------------ 3D cards
        public static Card3D Card(Transform parent, Color fill, bool interactive = true, string name = "card", bool primary = false)
        {
            var root = Rect(parent, name);
            var sh = Sliced(root, ShadowS, new Color(0, 0, 0, 0.62f), "shadow");
            sh.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(-36, -50), new Vector2(36, 24));
            var face = Rect(root, "face"); face.Fill();
            var f = Sliced(face, RoundS, fill, "fill", true); f.rectTransform.Fill();
            var sheen = Sliced(face, SheenS, new Color(1, 1, 1, primary ? 0.26f : 0.08f), "sheen"); sheen.rectTransform.Fill();
            var rim = Sliced(face, OutlineS, new Color(1, 1, 1, primary ? 0.2f : 0.09f), "rim"); rim.rectTransform.Fill();
            var glow = Sliced(face, OutlineS, new Color(AccentHi.r, AccentHi.g, AccentHi.b, 0), "glow"); glow.rectTransform.Fill(-1.5f);
            var content = Rect(face, "content"); content.Fill();
            var c = root.gameObject.AddComponent<Card3D>();
            c.face = face; c.shadow = sh; c.glow = glow; c.content = content; c.fillImg = f; c.interactive = interactive;
            c.delay = Mathf.Min(stagger++ * 0.03f, 0.45f);
            return c;
        }

        static void Wire(Button b, Card3D c, Action onClick)
        {
            b.targetGraphic = c.fillImg;
            var cb = b.colors;
            cb.normalColor = Color.white; cb.highlightedColor = new Color(1.22f, 1.22f, 1.22f, 1); cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1); cb.selectedColor = Color.white; cb.fadeDuration = 0.08f;
            b.colors = cb;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            b.onClick.AddListener(() => { AudioFX.Play2D(SoundSynth.Mech("ui"), 0.7f); onClick?.Invoke(); });
        }

        public static LayoutElement LE(GameObject g)
        {
            var le = g.GetComponent<LayoutElement>();
            return le ? le : g.AddComponent<LayoutElement>();
        }

        public static Button Button(Transform parent, string label, Action onClick, bool primary = false, int size = 24)
        {
            var c = Card(parent, primary ? Accent : Panel2, true, "btn", primary);
            var b = c.gameObject.AddComponent<Button>();
            Wire(b, c, onClick);
            var t = Label(c.content, label, size, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            t.rectTransform.Fill(10);
            var le = LE(c.gameObject); le.minHeight = 52; le.preferredHeight = 56;
            return b;
        }

        /// <summary>Large menu tile: title, caption and an index number.</summary>
        public static Card3D Tile(Transform parent, string title, string caption, Action onClick, bool primary = false, string index = null)
        {
            var c = Card(parent, primary ? Accent : Panel2, true, "tile", primary);
            var b = c.gameObject.AddComponent<Button>(); Wire(b, c, onClick);
            float x0 = 0.05f;
            if (index != null)
            {
                var n = Label(c.content, index, 16, primary ? new Color(1, 1, 1, 0.8f) : AccentHi, TextAnchor.MiddleCenter, FontStyle.Bold); n.rectTransform.Frac(0, 0, 0.11f, 1);
                var sep = Image(c.content, new Color(1, 1, 1, primary ? 0.3f : 0.1f), "sep"); sep.raycastTarget = false; sep.rectTransform.Place(new Vector2(0.11f, 0.2f), new Vector2(0.11f, 0.8f), Vector2.zero, new Vector2(2, 0));
                x0 = 0.15f;
            }
            var t = Label(c.content, title, 30, Color.white, TextAnchor.LowerLeft, FontStyle.Bold, true); t.rectTransform.Frac(x0, 0.47f, 0.86f, 0.9f);
            var cap = Label(c.content, caption, 16, primary ? new Color(1, 1, 1, 0.85f) : Muted, TextAnchor.UpperLeft, FontStyle.Normal, true); cap.rectTransform.Frac(x0, 0.08f, 0.9f, 0.45f);
            var chev = Label(c.content, "►", 20, primary ? Color.white : new Color(1, 1, 1, 0.35f), TextAnchor.MiddleRight); chev.rectTransform.Frac(0.85f, 0, 0.96f, 1);
            return c;
        }

        public static RectTransform VList(Transform parent, float spacing = 10, int pad = 0, TextAnchor align = TextAnchor.UpperLeft, bool expand = false)
        {
            var r = Rect(parent, "vlist");
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.padding = new RectOffset(pad, pad, pad, pad); v.childAlignment = align;
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = expand; v.childForceExpandWidth = true;
            return r;
        }

        public static RectTransform HList(Transform parent, float spacing = 10, int pad = 0)
        {
            var r = Rect(parent, "hlist");
            var v = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            v.spacing = spacing; v.padding = new RectOffset(pad, pad, pad, pad);
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = true; v.childForceExpandWidth = true;
            return r;
        }

        /// <summary>Vertical scroll view with a slim scrollbar; returns the content transform (auto-sized).</summary>
        public static RectTransform Scroll(Transform parent, float spacing = 8)
        {
            var view = Box(parent, new Color(0, 0, 0, 0.0f), "scroll");
            view.Fill();
            var sr = view.gameObject.AddComponent<ScrollRect>();
            var port = Rect(view, "viewport"); port.Place(Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-18, 0));
            port.gameObject.AddComponent<RectMask2D>();
            var content = VList(port, spacing, 6);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1); content.offsetMin = content.offsetMax = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = content; sr.viewport = port; sr.horizontal = false; sr.scrollSensitivity = 40; sr.movementType = ScrollRect.MovementType.Clamped;
            // slim scrollbar
            var bar = Sliced(view, RoundS, new Color(1, 1, 1, 0.05f), "bar", true); bar.pixelsPerUnitMultiplier = 4f;
            bar.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 1), new Vector2(-7, 6), new Vector2(0, -6));
            var area = Rect(bar.transform, "area"); area.Fill();
            var h = Sliced(area, RoundS, new Color(1, 1, 1, 0.3f), "handle", true); h.rectTransform.Fill(); h.pixelsPerUnitMultiplier = 4f;
            var sb = bar.gameObject.AddComponent<Scrollbar>(); sb.direction = Scrollbar.Direction.BottomToTop; sb.handleRect = h.rectTransform; sb.targetGraphic = h;
            var nav = sb.navigation; nav.mode = Navigation.Mode.None; sb.navigation = nav;
            sr.verticalScrollbar = sb; sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            return content;
        }

        public static LayoutElement Size(Component c, float h = -1, float w = -1, float flex = -1)
        {
            var le = LE(c.gameObject);
            if (h >= 0) { le.minHeight = h; le.preferredHeight = h; }
            if (w >= 0) { le.minWidth = w; le.preferredWidth = w; }
            if (flex >= 0) le.flexibleWidth = flex;
            return le;
        }

        /// <summary>Stat bar with label and value, optional "delta" ghost showing change vs. baseline.</summary>
        public static RectTransform StatBar(Transform parent, string label, float value, string valueText, float baseline = -1)
        {
            var row = Rect(parent, "stat"); Size(row, 32);
            var l = Label(row, label.ToUpper(), 14, Muted, TextAnchor.MiddleLeft, FontStyle.Bold, true); l.rectTransform.Frac(0, 0, 0.36f, 1);
            var track = Sliced(row, RoundS, new Color(1, 1, 1, 0.07f), "track"); track.rectTransform.Place(new Vector2(0.37f, 0.36f), new Vector2(0.78f, 0.64f), Vector2.zero, Vector2.zero);
            track.pixelsPerUnitMultiplier = 4f;
            if (baseline >= 0 && Mathf.Abs(baseline - value) > 0.005f)
            {
                var g = Sliced(track.transform, RoundS, value > baseline ? Good : Accent, "delta"); g.pixelsPerUnitMultiplier = 4f;
                g.rectTransform.Place(new Vector2(Mathf.Clamp01(Mathf.Min(baseline, value)), 0), new Vector2(Mathf.Clamp01(Mathf.Max(baseline, value)), 1), Vector2.zero, Vector2.zero);
            }
            var fill = Sliced(track.transform, RoundS, Silver, "fill"); fill.pixelsPerUnitMultiplier = 4f;
            fill.rectTransform.Place(Vector2.zero, new Vector2(Mathf.Clamp01(baseline >= 0 ? Mathf.Min(value, baseline) : value), 1), Vector2.zero, Vector2.zero);
            var v = Label(row, valueText, 15, TextC, TextAnchor.MiddleRight, FontStyle.Bold, true); v.rectTransform.Frac(0.79f, 0, 1, 1);
            return row;
        }

        public static Slider Slider(Transform parent, string label, float min, float max, float val, Action<float> onChange, Func<float, string> fmt = null)
        {
            var row = Rect(parent, "slider"); Size(row, 74);
            var l = Label(row, label, 21, TextC, TextAnchor.MiddleLeft, FontStyle.Bold, true); l.rectTransform.Frac(0, 0.5f, 0.7f, 1);
            var vt = Label(row, fmt != null ? fmt(val) : val.ToString("0.00"), 21, AccentHi, TextAnchor.MiddleRight, FontStyle.Bold); vt.rectTransform.Frac(0.7f, 0.5f, 1, 1);
            var sgo = Rect(row, "s"); sgo.Place(new Vector2(0, 0.1f), new Vector2(1, 0.44f), new Vector2(12, 0), new Vector2(-12, 0));
            var bg = Sliced(sgo, RoundS, new Color(1, 1, 1, 0.09f), "bg", true); bg.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(-12, 5), new Vector2(12, -5)); bg.pixelsPerUnitMultiplier = 3f;
            var fa = Rect(sgo, "fa"); fa.Place(Vector2.zero, Vector2.one, new Vector2(-12, 5), new Vector2(12, -5));
            var f = Sliced(fa, RoundS, Accent, "fill"); f.pixelsPerUnitMultiplier = 3f;
            var ha = Rect(sgo, "ha"); ha.Fill();
            var h = Image(ha, Color.white, "handle"); h.sprite = DiscS; h.rectTransform.sizeDelta = new Vector2(28, 4);
            var s = sgo.gameObject.AddComponent<UnityEngine.UI.Slider>();
            s.fillRect = f.rectTransform; s.handleRect = h.rectTransform; s.targetGraphic = h; s.minValue = min; s.maxValue = max; s.value = val;
            var nav = s.navigation; nav.mode = Navigation.Mode.None; s.navigation = nav;
            f.rectTransform.offsetMin = f.rectTransform.offsetMax = Vector2.zero;
            s.onValueChanged.AddListener(x => { vt.text = fmt != null ? fmt(x) : x.ToString("0.00"); onChange(x); });
            AddHover(sgo.gameObject);
            return s;
        }

        /// <summary>Switch tile: label + caption with an animated pill switch.</summary>
        public static Card3D Switch(Transform parent, string label, string caption, bool val, Action<bool> onChange)
        {
            bool cap = !string.IsNullOrEmpty(caption);
            var c = Card(parent, Panel2, true, "switch");
            var b = c.gameObject.AddComponent<Button>();
            var sw = c.gameObject.AddComponent<SwitchAnim>(); sw.on = val;
            Wire(b, c, () => { sw.on = !sw.on; onChange(sw.on); });
            var t = Label(c.content, label, 21, TextC, cap ? TextAnchor.LowerLeft : TextAnchor.MiddleLeft, FontStyle.Bold, true);
            t.rectTransform.Frac(0, cap ? 0.5f : 0, 0.74f, cap ? 0.88f : 1); t.rectTransform.offsetMin += new Vector2(22, 0);
            if (cap) { var cp = Label(c.content, caption, 15, Muted, TextAnchor.UpperLeft, FontStyle.Normal, true); cp.rectTransform.Frac(0, 0.1f, 0.74f, 0.47f); cp.rectTransform.offsetMin += new Vector2(22, 0); }
            var track = Sliced(c.content, RoundS, new Color(1, 1, 1, 0.12f), "track"); track.pixelsPerUnitMultiplier = 1f;
            track.rectTransform.At(new Vector2(1, 0.5f), new Vector2(-22, 0), new Vector2(76, 38));
            var knob = Image(track.transform, Color.white, "knob"); knob.sprite = DiscS; knob.raycastTarget = false;
            knob.rectTransform.At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));
            sw.track = track; sw.knob = knob.rectTransform;
            var le = LE(c.gameObject); le.minHeight = 60; le.preferredHeight = 70;
            return c;
        }

        public static Card3D Toggle(Transform parent, string label, bool val, Action<bool> onChange) => Switch(parent, label, null, val, onChange);

        /// <summary>Option tile: caption, big value, ◄ ► arrows. Click the left third for previous, elsewhere for next.</summary>
        public static Card3D Cycler(Transform parent, string label, string[] options, int index, Action<int> onChange, int valueSize = 34)
        {
            int i = Mathf.Clamp(index, 0, options.Length - 1);
            var c = Card(parent, Panel2, true, "cycler");
            var b = c.gameObject.AddComponent<Button>();
            var cap = Label(c.content, label.ToUpper(), 15, AccentHi, TextAnchor.LowerCenter, FontStyle.Bold, true); cap.rectTransform.Frac(0.12f, 0.58f, 0.88f, 0.88f);
            var val = Label(c.content, options[i], valueSize, TextC, TextAnchor.UpperCenter, FontStyle.Bold, true); val.rectTransform.Frac(0.12f, 0.1f, 0.88f, 0.57f);
            var prev = Label(c.content, "◄", 22, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleCenter); prev.rectTransform.Frac(0, 0, 0.12f, 1);
            var next = Label(c.content, "►", 22, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleCenter); next.rectTransform.Frac(0.88f, 0, 1, 1);
            Wire(b, c, () =>
            {
                int dir = c.LocalPointer.x < -0.33f ? -1 : 1;
                i = (i + dir + options.Length) % options.Length;
                val.text = options[i]; c.Punch(); onChange(i);
            });
            var le = LE(c.gameObject); le.minHeight = 80; le.preferredHeight = 110;
            return c;
        }

        /// <summary>Small static stat card: big value over a caption.</summary>
        public static Card3D StatCard(Transform parent, string value, string caption, Color? valueColor = null)
        {
            var c = Card(parent, Panel, false, "stat");
            var v = Label(c.content, value, 34, valueColor ?? TextC, TextAnchor.LowerLeft, FontStyle.Bold, true); v.rectTransform.Frac(0, 0.42f, 1, 0.92f); v.rectTransform.offsetMin += new Vector2(22, 0);
            var t = Label(c.content, caption.ToUpper(), 13, Muted, TextAnchor.UpperLeft, FontStyle.Bold, true); t.rectTransform.Frac(0, 0.1f, 1, 0.4f); t.rectTransform.offsetMin += new Vector2(22, 0);
            return c;
        }

        static Sprite star;
        public static RectTransform StarRow(Transform parent, int n, float size = 26)
        {
            if (!star) star = Procedural.Sprite(Procedural.Star());
            var row = HList(parent, 4); row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false; row.GetComponent<HorizontalLayoutGroup>().childControlWidth = false;
            Size(row, size);
            for (int i = 0; i < 3; i++)
            {
                var im = Image(row, i < n ? Gold : new Color(1, 1, 1, 0.15f), "star"); im.sprite = star; im.preserveAspect = true; im.raycastTarget = false;
                im.rectTransform.sizeDelta = new Vector2(size, size);
            }
            return row;
        }
    }

    /// <summary>Keeps the perspective UI camera stacked on whichever camera is rendering; falls back to overlay.</summary>
    public class CanvasCam : MonoBehaviour
    {
        Canvas c;
        void Awake() { c = GetComponent<Canvas>(); }
        void LateUpdate()
        {
            var main = Camera.main; bool ok = false;
            if (main && UIKit.UICam && main != UIKit.UICam && main.targetTexture == null && main.isActiveAndEnabled)
            {
                var d = main.GetUniversalAdditionalCameraData();
                if (d != null && d.renderType == CameraRenderType.Base)
                {
                    if (!d.cameraStack.Contains(UIKit.UICam)) d.cameraStack.Add(UIKit.UICam);
                    ok = true;
                }
            }
            if (ok)
            {
                if (c.renderMode != RenderMode.ScreenSpaceCamera || c.worldCamera != UIKit.UICam)
                { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = UIKit.UICam; c.planeDistance = UIKit.PlaneDist; }
            }
            else if (c.renderMode != RenderMode.ScreenSpaceOverlay) c.renderMode = RenderMode.ScreenSpaceOverlay;
        }
    }

    /// <summary>Whole-screen depth: fly-in on open and a gentle tilt that follows the mouse.</summary>
    public class Stage3D : MonoBehaviour
    {
        public float yaw = 4.5f, pitch = 3f;
        float born; CanvasGroup cg; Vector2 cur; Canvas rc;
        void Awake() { born = Time.unscaledTime; cg = gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0; }
        void Update()
        {
            float e = Mathf.Clamp01((Time.unscaledTime - born) / 0.5f); float k = 1 - Mathf.Pow(1 - e, 3);
            cg.alpha = Mathf.Clamp01(e * 1.8f);
            var rt = (RectTransform)transform;
            if (!rc) rc = UIKit.RootCanvas(transform);
            if (!UIKit.Perspective(rc)) { rt.localRotation = Quaternion.identity; rt.anchoredPosition3D = Vector3.zero; return; }
            var mp = In.Pointer;
            var m = new Vector2(mp.x / Mathf.Max(1, Screen.width) - 0.5f, mp.y / Mathf.Max(1, Screen.height) - 0.5f) * 2f;
            m = Vector2.ClampMagnitude(m, 1.4f);
            cur = Vector2.Lerp(cur, m, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 3.5f));
            rt.localRotation = Quaternion.Euler(cur.y * pitch + (1 - k) * 6f, -cur.x * yaw, 0);
            rt.anchoredPosition3D = new Vector3(0, 0, (1 - k) * 260f);
        }
    }

    /// <summary>A card that lifts toward the camera on hover, tilts toward the pointer and presses in on click.</summary>
    public class Card3D : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public RectTransform face, content; public Image shadow, glow, fillImg;
        public bool interactive = true, selected; public float delay, lift = 34f, tilt = 7f;
        public Vector2 LocalPointer;
        bool over, down; float h, p, born, punch; CanvasGroup cg; Camera evCam; Canvas rc;

        void Awake() { born = Time.unscaledTime; cg = gameObject.AddComponent<CanvasGroup>(); cg.alpha = 0; }
        public void Punch() { punch = 1f; }

        /// <summary>Scripted hover/press, used by the demo recorder.</summary>
        public void FakeOver(bool on)
        {
            if (!rc) rc = UIKit.RootCanvas(transform);
            if (on && !over && interactive) AudioFX.Play2D(SoundSynth.Mech("hover"), 0.45f);
            over = on; evCam = UIKit.Perspective(rc) ? rc.worldCamera : null;
            if (!on) down = false;
        }
        public void FakePress(bool on) { down = on; }

        public void OnPointerEnter(PointerEventData e)
        {
            over = true; evCam = e.enterEventCamera;
            if (interactive) AudioFX.Play2D(SoundSynth.Mech("hover"), 0.45f);
        }
        public void OnPointerExit(PointerEventData e) { over = false; down = false; }
        public void OnPointerDown(PointerEventData e) { down = true; evCam = e.pressEventCamera; Track(e.position); }
        public void OnPointerUp(PointerEventData e) { down = false; }

        void Track(Vector2 screen)
        {
            var rt = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, evCam, out var lp))
            {
                var r = rt.rect; if (r.width < 1 || r.height < 1) return;
                LocalPointer = new Vector2(Mathf.Clamp((lp.x - r.center.x) / (r.width * 0.5f), -1, 1), Mathf.Clamp((lp.y - r.center.y) / (r.height * 0.5f), -1, 1));
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (over) Track(In.Pointer);
            h = Mathf.Lerp(h, over && interactive ? 1 : 0, 1 - Mathf.Exp(-dt * 13f));
            p = Mathf.Lerp(p, down && interactive ? 1 : 0, 1 - Mathf.Exp(-dt * 22f));
            punch = Mathf.MoveTowards(punch, 0, dt * 4f);
            float e = Mathf.Clamp01((Time.unscaledTime - born - delay) / 0.42f); float k = 1 - Mathf.Pow(1 - e, 3);
            cg.alpha = k;
            if (!rc) rc = UIKit.RootCanvas(transform);
            bool persp = UIKit.Perspective(rc);
            Vector2 n = over ? LocalPointer : Vector2.zero;
            float z = persp ? (-lift * h + lift * 0.7f * p + (1 - k) * 220f - punch * 10f) : 0f;
            if (face)
            {
                face.anchoredPosition3D = new Vector3(0, persp ? 0 : 3f * h, z);
                face.localRotation = persp ? Quaternion.Euler(n.y * tilt * h + (1 - k) * -16f, -n.x * tilt * h, 0) : Quaternion.identity;
                face.localScale = Vector3.one * (1 + (persp ? 0.015f : 0.02f) * h - 0.02f * p + 0.02f * punch);
            }
            if (shadow)
            {
                shadow.color = new Color(0, 0, 0, (0.5f + 0.3f * h) * k);
                shadow.rectTransform.anchoredPosition = new Vector2(0, -13f - 10f * h);
            }
            if (glow) glow.color = new Color(glow.color.r, glow.color.g, glow.color.b, Mathf.Max(h * 0.9f, selected ? 1f : 0f) * k);
        }
    }

    public class SwitchAnim : MonoBehaviour
    {
        public RectTransform knob; public Image track; public bool on; float v = -1;
        void Update()
        {
            if (v < 0) v = on ? 1 : 0;
            v = Mathf.MoveTowards(v, on ? 1 : 0, Time.unscaledDeltaTime * 7f);
            float s = Mathf.SmoothStep(0, 1, v);
            if (knob) knob.anchoredPosition = new Vector2(Mathf.Lerp(-19, 19, s), 0);
            if (track) track.color = Color.Lerp(new Color(1, 1, 1, 0.12f), UIKit.Accent, s);
        }
    }

    public class HoverSound : MonoBehaviour, IPointerEnterHandler
    {
        public void OnPointerEnter(PointerEventData e) { AudioFX.Play2D(SoundSynth.Mech("hover"), 0.45f); }
    }
}
