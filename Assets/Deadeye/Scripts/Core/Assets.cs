using System.Collections.Generic;
using UnityEngine;

namespace Deadeye
{
    /// <summary>Runtime access to materials/models. Template materials live in Resources/Mats (created by the editor setup)
    /// so URP keeps the right shader variants in the build.</summary>
    public static class Assets
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Material Template(string n)
        {
            var m = Resources.Load<Material>("Mats/" + n);
            if (m == null)
            {
                var sh = Shader.Find(n.Contains("Unlit") ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                m = new Material(sh);
            }
            return m;
        }

        public static Material Lit(Color c, float metal = 0f, float smooth = 0.35f)
        {
            string k = $"lit{c}{metal}{smooth}";
            if (mats.TryGetValue(k, out var m) && m) return m;
            m = new Material(Template("Lit"));
            m.SetColor("_BaseColor", c); m.color = c;
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            m.enableInstancing = true;
            return mats[k] = m;
        }

        public static Material Emissive(Color c, float intensity = 2f)
        {
            string k = $"em{c}{intensity}";
            if (mats.TryGetValue(k, out var m) && m) return m;
            m = new Material(Template("LitEmissive"));
            m.SetColor("_BaseColor", c * 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            return mats[k] = m;
        }

        public static Material Transparent(Color c)
        {
            string k = $"tr{c}";
            if (mats.TryGetValue(k, out var m) && m) return m;
            m = new Material(Template("LitTransparent"));
            m.SetColor("_BaseColor", c);
            return mats[k] = m;
        }

        public static Material Unlit(Color c)
        {
            string k = $"ul{c}";
            if (mats.TryGetValue(k, out var m) && m) return m;
            m = new Material(Template("Unlit"));
            m.SetColor("_BaseColor", c);
            return mats[k] = m;
        }

        public static Material UnlitTex(Texture t, Color c)
        {
            var m = new Material(Template("UnlitTransparent"));
            m.SetTexture("_BaseMap", t); m.SetColor("_BaseColor", c);
            return m;
        }

        static Material trace, particle, decal;
        public static Material TraceMaterial => trace ? trace : (trace = new Material(Template("UnlitTransparent")) { color = Color.white });
        public static Material ParticleMaterial
        {
            get
            {
                if (particle) return particle;
                particle = Resources.Load<Material>("Mats/Particle");
                if (!particle) particle = new Material(Template("UnlitTransparent"));
                return particle;
            }
        }
        public static Material DecalMaterial
        {
            get
            {
                if (decal) return decal;
                decal = new Material(Template("UnlitTransparent"));
                decal.SetTexture("_BaseMap", Procedural.BulletHole());
                decal.SetColor("_BaseColor", Color.white);
                return decal;
            }
        }

        static readonly Dictionary<string, GameObject> models = new Dictionary<string, GameObject>();
        public static GameObject Model(string path)
        {
            if (models.TryGetValue(path, out var g)) return g;
            g = Resources.Load<GameObject>("Models/" + path);
            models[path] = g;
            return g;
        }

        /// <summary>Instantiate a Blender model and re-orient it with its Front/Top empties so +Z is forward, +Y up.</summary>
        public static GameObject Spawn(string path, Transform parent = null)
        {
            var src = Model(path);
            if (src == null) return null;
            var inst = Object.Instantiate(src);
            inst.name = path;
            var root = new GameObject(path.Replace('/', '_'));
            if (parent) root.transform.SetParent(parent, false);
            inst.transform.SetParent(root.transform, false);
            Orient(inst.transform);
            RemapMaterials(inst);
            return root;
        }

        public static void Orient(Transform model)
        {
            var root = model.parent;
            var front = Find(model, "Front"); var top = Find(model, "Top"); var origin = Find(model, "Origin");
            if (front == null || top == null || root == null) return;
            Vector3 o = origin ? origin.position : model.position;
            Vector3 f = root.InverseTransformDirection(front.position - o).normalized;
            Vector3 u = root.InverseTransformDirection(top.position - o).normalized;
            var have = Quaternion.LookRotation(f, u);
            model.localRotation = Quaternion.Inverse(have) * model.localRotation;
            // undo mirroring if the importer flipped handedness: the Right empty must end up on +X
            var right = Find(model, "Right");
            if (right && root.InverseTransformPoint(right.position).x < root.InverseTransformPoint(origin ? origin.position : model.position).x)
            {
                var sc = model.localScale; sc.x = -sc.x; model.localScale = sc;
            }
            Vector3 oLocal = root.InverseTransformPoint(origin ? origin.position : model.position);
            model.localPosition -= oLocal;
        }

        public static Transform Find(Transform t, string name)
        {
            if (t.name == name || t.name.StartsWith(name + ".")) return t;
            foreach (Transform c in t) { var r = Find(c, name); if (r) return r; }
            return null;
        }

        /// <summary>Blender materials are named by finish; map them to URP materials.</summary>
        public static void RemapMaterials(GameObject g)
        {
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = Finish(ms[i] ? ms[i].name : "Metal");
                r.sharedMaterials = ms;
            }
        }

        static Material Camo(string key, Color a, Color b, Color c, Color d, float scale)
        {
            if (mats.TryGetValue(key, out var m) && m) return m;
            m = new Material(Template("Lit"));
            var t = Procedural.Camo(key, a, b, c, d, scale);
            m.SetTexture("_BaseMap", t); m.mainTexture = t; m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.18f); m.SetFloat("_Metallic", 0f);
            return mats[key] = m;
        }

        public static Material Finish(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.StartsWith("camo_desert")) return Camo("camo_desert", new Color(0.62f, 0.52f, 0.37f), new Color(0.5f, 0.41f, 0.28f), new Color(0.72f, 0.63f, 0.47f), new Color(0.38f, 0.33f, 0.22f), 6f);
            if (n.StartsWith("camo_wood")) return Camo("camo_wood", new Color(0.3f, 0.33f, 0.2f), new Color(0.2f, 0.24f, 0.13f), new Color(0.4f, 0.36f, 0.24f), new Color(0.1f, 0.1f, 0.08f), 7f);
            if (n.StartsWith("camo_urban")) return Camo("camo_urban", new Color(0.18f, 0.19f, 0.2f), new Color(0.1f, 0.1f, 0.11f), new Color(0.3f, 0.31f, 0.33f), new Color(0.05f, 0.05f, 0.06f), 8f);
            if (n.StartsWith("camo_snow")) return Camo("camo_snow", new Color(0.88f, 0.89f, 0.91f), new Color(0.75f, 0.77f, 0.8f), new Color(0.96f, 0.96f, 0.97f), new Color(0.55f, 0.58f, 0.62f), 7f);
            if (n.StartsWith("vest_tan")) return Lit(new Color(0.48f, 0.41f, 0.3f), 0f, 0.22f);
            if (n.StartsWith("vest_olive")) return Lit(new Color(0.23f, 0.26f, 0.16f), 0f, 0.22f);
            if (n.StartsWith("vest_black")) return Lit(new Color(0.05f, 0.05f, 0.055f), 0f, 0.25f);
            if (n.StartsWith("vest_white")) return Lit(new Color(0.8f, 0.81f, 0.83f), 0f, 0.22f);
            if (n.StartsWith("helmet_tan")) return Lit(new Color(0.55f, 0.47f, 0.34f), 0.05f, 0.35f);
            if (n.StartsWith("helmet_olive")) return Lit(new Color(0.25f, 0.28f, 0.18f), 0.05f, 0.35f);
            if (n.StartsWith("helmet_black")) return Lit(new Color(0.06f, 0.06f, 0.065f), 0.05f, 0.4f);
            if (n.StartsWith("helmet_white")) return Lit(new Color(0.88f, 0.89f, 0.9f), 0.05f, 0.35f);
            if (n.StartsWith("balaclava")) return Lit(new Color(0.07f, 0.07f, 0.075f), 0f, 0.1f);
            if (n.StartsWith("glove")) return Lit(new Color(0.14f, 0.12f, 0.1f), 0f, 0.3f);
            if (n.StartsWith("boot")) return Lit(new Color(0.27f, 0.2f, 0.13f), 0f, 0.3f);
            if (n.StartsWith("gunmetal")) return Lit(new Color(0.11f, 0.115f, 0.12f), 0.85f, 0.55f);
            if (n.StartsWith("blued")) return Lit(new Color(0.08f, 0.09f, 0.11f), 0.9f, 0.7f);
            if (n.StartsWith("steel")) return Lit(new Color(0.55f, 0.56f, 0.58f), 0.95f, 0.6f);
            if (n.StartsWith("polymer")) return Lit(new Color(0.07f, 0.07f, 0.075f), 0f, 0.3f);
            if (n.StartsWith("tan")) return Lit(new Color(0.55f, 0.47f, 0.34f), 0f, 0.3f);
            if (n.StartsWith("wood")) return Lit(new Color(0.36f, 0.18f, 0.08f), 0f, 0.5f);
            if (n.StartsWith("glass")) return Transparent(new Color(0.25f, 0.4f, 0.45f, 0.35f));
            if (n.StartsWith("lens")) return Lit(new Color(0.05f, 0.12f, 0.15f), 0.2f, 0.95f);
            if (n.StartsWith("rubber")) return Lit(new Color(0.04f, 0.04f, 0.04f), 0f, 0.15f);
            if (n.StartsWith("brass")) return Lit(new Color(0.78f, 0.6f, 0.25f), 1f, 0.7f);
            if (n.StartsWith("fur_deer")) return Lit(new Color(0.48f, 0.32f, 0.18f), 0f, 0.15f);
            if (n.StartsWith("fur_boar")) return Lit(new Color(0.22f, 0.17f, 0.13f), 0f, 0.12f);
            if (n.StartsWith("fur_wolf")) return Lit(new Color(0.42f, 0.42f, 0.4f), 0f, 0.15f);
            if (n.StartsWith("fur_rabbit")) return Lit(new Color(0.56f, 0.48f, 0.38f), 0f, 0.15f);
            if (n.StartsWith("fur_belly")) return Lit(new Color(0.75f, 0.7f, 0.62f), 0f, 0.15f);
            if (n.StartsWith("feather")) return Lit(new Color(0.05f, 0.05f, 0.06f), 0f, 0.45f);
            if (n.StartsWith("horn")) return Lit(new Color(0.3f, 0.25f, 0.2f), 0f, 0.4f);
            if (n.StartsWith("skin")) return Lit(new Color(0.62f, 0.47f, 0.37f), 0f, 0.35f);
            if (n.StartsWith("mannequin")) return Lit(new Color(0.78f, 0.74f, 0.68f), 0f, 0.4f);
            if (n.StartsWith("vest_red")) return Lit(new Color(0.65f, 0.06f, 0.05f), 0f, 0.3f);
            if (n.StartsWith("cloth_blue")) return Lit(new Color(0.15f, 0.25f, 0.45f), 0f, 0.2f);
            if (n.StartsWith("cloth_grey")) return Lit(new Color(0.4f, 0.4f, 0.42f), 0f, 0.2f);
            if (n.StartsWith("cloth_khaki")) return Lit(new Color(0.5f, 0.45f, 0.32f), 0f, 0.2f);
            if (n.StartsWith("cloth_white")) return Lit(new Color(0.85f, 0.85f, 0.82f), 0f, 0.2f);
            if (n.StartsWith("paint_olive")) return Lit(new Color(0.25f, 0.28f, 0.18f), 0.3f, 0.45f);
            if (n.StartsWith("paint_red")) return Lit(new Color(0.55f, 0.07f, 0.06f), 0.4f, 0.75f);
            if (n.StartsWith("paint_white")) return Lit(new Color(0.85f, 0.86f, 0.88f), 0.4f, 0.75f);
            if (n.StartsWith("paint_black")) return Lit(new Color(0.03f, 0.03f, 0.035f), 0.4f, 0.75f);
            if (n.StartsWith("paint_sand")) return Lit(new Color(0.7f, 0.6f, 0.42f), 0.2f, 0.4f);
            if (n.StartsWith("chrome")) return Lit(new Color(0.8f, 0.8f, 0.8f), 1f, 0.9f);
            if (n.StartsWith("tire")) return Lit(new Color(0.05f, 0.05f, 0.05f), 0f, 0.2f);
            if (n.StartsWith("bark")) return Lit(new Color(0.24f, 0.18f, 0.12f), 0f, 0.1f);
            if (n.StartsWith("leaf_dark")) return Lit(new Color(0.08f, 0.2f, 0.06f), 0f, 0.25f);
            if (n.StartsWith("leaf_palm")) return Lit(new Color(0.18f, 0.32f, 0.08f), 0f, 0.3f);
            if (n.StartsWith("leaf")) return Lit(new Color(0.14f, 0.28f, 0.08f), 0f, 0.25f);
            if (n.StartsWith("pine")) return Lit(new Color(0.07f, 0.16f, 0.09f), 0f, 0.2f);
            if (n.StartsWith("rock")) return Lit(new Color(0.42f, 0.4f, 0.37f), 0f, 0.2f);
            if (n.StartsWith("mud")) return Lit(new Color(0.55f, 0.42f, 0.3f), 0f, 0.15f);
            if (n.StartsWith("plaster")) return Lit(new Color(0.8f, 0.74f, 0.62f), 0f, 0.2f);
            if (n.StartsWith("thatch")) return Lit(new Color(0.55f, 0.46f, 0.28f), 0f, 0.1f);
            if (n.StartsWith("concrete")) return Lit(new Color(0.5f, 0.5f, 0.5f), 0f, 0.25f);
            if (n.StartsWith("window")) return Emissive(new Color(1f, 0.8f, 0.5f), 1.2f);
            if (n.StartsWith("emit_red")) return Emissive(new Color(1f, 0.1f, 0.05f), 4f);
            if (n.StartsWith("emit")) return Emissive(new Color(0.6f, 0.9f, 1f), 3f);
            if (n.StartsWith("target_white")) return Lit(new Color(0.92f, 0.9f, 0.85f), 0f, 0.2f);
            if (n.StartsWith("target_black")) return Lit(new Color(0.05f, 0.05f, 0.05f), 0f, 0.2f);
            if (n.StartsWith("hay")) return Lit(new Color(0.72f, 0.6f, 0.3f), 0f, 0.1f);
            if (n.StartsWith("sand")) return Lit(new Color(0.76f, 0.64f, 0.45f), 0f, 0.1f);
            return Lit(new Color(0.3f, 0.3f, 0.3f), 0.5f, 0.4f);
        }
    }
}
