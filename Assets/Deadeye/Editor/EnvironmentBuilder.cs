using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace Deadeye.EditorTools
{
    /// <summary>Builds the seven environment scenes procedurally from the Blender models and CC0 textures.</summary>
    public static class EnvironmentBuilder
    {
        const string Gen = DeadeyeSetup.Gen;
        const string Models = DeadeyeSetup.Res + "/Models/";
        public const string Scenes = DeadeyeSetup.Root + "/Scenes/";

        [MenuItem("Deadeye/3. Build sky materials", priority = 3)]
        public static void BuildSkies()
        {
            DeadeyeSetup.Dir(DeadeyeSetup.Res + "/Sky");
            foreach (var key in new[] { "Day", "Dusk", "Dawn", "Overcast", "Night" })
            {
                string p = DeadeyeSetup.Res + "/Sky/" + key + ".mat";
                var cube = AssetFetcher.Sky(key);
                Material m;
                if (cube != null)
                {
                    m = new Material(Shader.Find("Skybox/Cubemap"));
                    m.SetTexture("_Tex", cube);
                    m.SetFloat("_Exposure", key == "Night" ? 0.35f : key == "Overcast" ? 0.9f : 1.0f);
                    m.SetFloat("_Rotation", key == "Dusk" ? 80 : key == "Dawn" ? 270 : 0);
                }
                else
                {
                    m = new Material(Shader.Find("Skybox/Procedural"));
                    m.SetFloat("_SunSize", 0.04f); m.SetFloat("_AtmosphereThickness", key == "Dusk" || key == "Dawn" ? 1.6f : 1.0f);
                    m.SetColor("_SkyTint", key == "Night" ? new Color(0.05f, 0.06f, 0.12f) : key == "Overcast" ? new Color(0.6f, 0.62f, 0.65f) : new Color(0.5f, 0.55f, 0.65f));
                    m.SetColor("_GroundColor", new Color(0.37f, 0.35f, 0.34f));
                    m.SetFloat("_Exposure", key == "Night" ? 0.15f : 1.25f);
                }
                var old = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (old) { old.shader = m.shader; old.CopyPropertiesFromMaterial(m); EditorUtility.SetDirty(old); }
                else AssetDatabase.CreateAsset(m, p);
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Deadeye/4. Build all environment scenes", priority = 4)]
        public static void BuildAll()
        {
            BuildSkies();
            BootScene();
            foreach (EnvironmentId e in Enum.GetValues(typeof(EnvironmentId))) Build(e);
            RegisterScenes();
            EditorSceneManager.OpenScene(Scenes + "Boot.unity");
        }

        public static void RegisterScenes()
        {
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(Scenes + "Boot.unity", true) };
            foreach (EnvironmentId e in Enum.GetValues(typeof(EnvironmentId))) list.Add(new EditorBuildSettingsScene(Scenes + "Env_" + e + ".unity", true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void BootScene()
        {
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("BootCamera").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            EditorSceneManager.SaveScene(s, Scenes + "Boot.unity");
        }

        // ================================================================== shared helpers
        static readonly Dictionary<string, Material> envMats = new Dictionary<string, Material>();
        public static Material EnvMat(string finish)
        {
            string key = finish.Split('.')[0];
            if (envMats.TryGetValue(key, out var m) && m) return m;
            string p = Gen + "/Mats/" + key + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                var src = Deadeye.Assets.Finish(key);
                m = new Material(src);
                AssetDatabase.CreateAsset(m, p);
            }
            return envMats[key] = m;
        }

        static GameObject LoadModel(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(Models + path + ".fbx");

        /// <summary>Instantiates a Blender model in the scene, oriented and with URP materials.</summary>
        static GameObject Place(string path, Vector3 pos, float yaw, float scale = 1f, Transform parent = null, bool collide = true)
        {
            var src = LoadModel(path);
            if (src == null) return null;
            var root = new GameObject(Path.GetFileName(path));
            var inst = (GameObject)UnityEngine.Object.Instantiate(src, root.transform);
            Deadeye.Assets.Orient(inst.transform);
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = EnvMat(ms[i] ? ms[i].name : "Metal"); r.sharedMaterials = ms;
                if (collide) r.gameObject.AddComponent<MeshCollider>();
            }
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0, yaw, 0); root.transform.localScale = Vector3.one * scale;
            if (parent) root.transform.SetParent(parent, true);
            GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            foreach (Transform t in root.GetComponentsInChildren<Transform>()) if (t.name != "Flag") GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            return root;
        }

        /// <summary>Flattened single-mesh prefab (needed for terrain trees). Trunk capsule collider for trees.</summary>
        static GameObject FlatPrefab(string path, float trunkRadius = 0f, float trunkHeight = 4f)
        {
            string name = Path.GetFileName(path);
            string pp = Gen + "/Prefabs/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(pp);
            if (existing) return existing;
            var src = LoadModel(path);
            if (src == null) return null;
            var tmpRoot = new GameObject("tmp");
            var inst = (GameObject)UnityEngine.Object.Instantiate(src, tmpRoot.transform);
            Deadeye.Assets.Orient(inst.transform);
            var byMat = new Dictionary<string, List<CombineInstance>>();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>();
                for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                {
                    string mn = r.sharedMaterials.Length > s && r.sharedMaterials[s] ? r.sharedMaterials[s].name : "Metal";
                    if (!byMat.ContainsKey(mn)) byMat[mn] = new List<CombineInstance>();
                    byMat[mn].Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = tmpRoot.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix });
                }
            }
            var parts = new List<CombineInstance>(); var mats = new List<Material>();
            foreach (var kv in byMat)
            {
                var sub = new Mesh { indexFormat = IndexFormat.UInt32 };
                sub.CombineMeshes(kv.Value.ToArray(), true, true);
                parts.Add(new CombineInstance { mesh = sub, transform = Matrix4x4.identity });
                mats.Add(EnvMat(kv.Key));
            }
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), false, true);
            mesh.RecalculateBounds();
            DeadeyeSetup.Dir(Gen + "/Meshes");
            AssetDatabase.CreateAsset(mesh, Gen + "/Meshes/" + name + ".asset");
            UnityEngine.Object.DestroyImmediate(tmpRoot);
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray();
            if (trunkRadius > 0) { var c = go.AddComponent<CapsuleCollider>(); c.radius = trunkRadius; c.height = trunkHeight; c.center = new Vector3(0, trunkHeight / 2, 0); }
            else if (trunkRadius < 0) { var b = mesh.bounds; var c = go.AddComponent<CapsuleCollider>(); c.radius = Mathf.Min(b.extents.x, b.extents.z) * 0.9f; c.height = Mathf.Max(b.size.y, c.radius * 2); c.center = b.center; }
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, pp);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        static float Fbm(float x, float z, int oct, float scale, float seed = 0)
        {
            float a = 0, amp = 1, f = 1 / scale, norm = 0;
            for (int i = 0; i < oct; i++) { a += (Mathf.PerlinNoise(x * f + seed + i * 17.3f, z * f - seed + i * 9.1f) - 0.5f) * 2f * amp; norm += amp; amp *= 0.5f; f *= 2.03f; }
            return a / norm;
        }

        static float Ridged(float x, float z, int oct, float scale, float seed = 0)
        {
            float a = 0, amp = 1, f = 1 / scale, norm = 0;
            for (int i = 0; i < oct; i++) { float n = 1f - Mathf.Abs(Mathf.PerlinNoise(x * f + seed + i * 13.1f, z * f + seed - i * 7.7f) * 2f - 1f); a += n * n * amp; norm += amp; amp *= 0.5f; f *= 2.1f; }
            return a / norm;
        }

        static float DistToPolyline(Vector2 p, List<Vector2> pts)
        {
            float best = float.MaxValue;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1], ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        // ------------------------------------------------------------------ textures & layers
        static Texture2D Noise(string name, Color a, Color b, float scale, float detail = 0.25f)
        {
            string p = Gen + "/Textures/" + name + ".png";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t) return t;
            int s = 512; var tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // tileable: sample a torus in 4D via two perlin planes
                    float u = x / (float)s, v = y / (float)s;
                    float n = 0;
                    for (int o = 0; o < 5; o++)
                    {
                        float f = scale * (1 << o);
                        float nx = Mathf.Cos(u * 2 * Mathf.PI) * f, ny = Mathf.Sin(u * 2 * Mathf.PI) * f, nz = Mathf.Cos(v * 2 * Mathf.PI) * f, nw = Mathf.Sin(v * 2 * Mathf.PI) * f;
                        n += (Mathf.PerlinNoise(nx + nz * 0.7f + 31, ny + nw * 0.7f + 17) - 0.5f) / (1 << o);
                    }
                    float g = Mathf.Clamp01(0.5f + n * 1.3f);
                    var c = Color.Lerp(a, b, g) * (1f - detail * 0.5f + detail * Random.value);
                    c.a = 1; px[y * s + x] = c;
                }
            tex.SetPixels(px); tex.Apply(true);
            return DeadeyeSetup.SaveTex(name, tex, false, false);
        }

        static TerrainLayer Layer(string key, Color a, Color b, float tile, float smooth = 0.1f)
        {
            string p = Gen + "/Terrain/L_" + key + ".terrainlayer";
            var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(p);
            if (l == null) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, p); }
            var diff = AssetFetcher.Tex(key, "diff");
            l.diffuseTexture = diff ? diff : Noise("N_" + key, a, b, 3f);
            l.normalMapTexture = AssetFetcher.Tex(key, "nor_gl");
            l.tileSize = new Vector2(tile, tile);
            l.smoothness = smooth; l.metallic = 0;
            if (diff) l.diffuseRemapMax = new Vector4(1.05f, 1.05f, 1.05f, 1);
            EditorUtility.SetDirty(l);
            return l;
        }

        static Texture2D GrassBlades(string name, Color c)
        {
            string p = Gen + "/Textures/" + name + ".png";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t) return t;
            int w = 256, h = 256; var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(c.r, c.g, c.b, 0);
            for (int b = 0; b < 26; b++)
            {
                float x0 = Random.Range(10, w - 10), lean = Random.Range(-40f, 40f), height = Random.Range(0.45f, 1f) * h, wid = Random.Range(3f, 7f);
                var col = c * Random.Range(0.75f, 1.2f);
                for (int y = 0; y < height; y++)
                {
                    float t2 = y / height;
                    float cx = x0 + lean * t2 * t2; float half = wid * (1 - t2);
                    for (int x = Mathf.FloorToInt(cx - half); x <= Mathf.CeilToInt(cx + half); x++)
                        if (x >= 0 && x < w) px[y * w + x] = new Color(col.r * (0.6f + 0.4f * t2), col.g * (0.6f + 0.4f * t2), col.b, 1);
                }
            }
            tex.SetPixels(px); tex.Apply(true);
            return DeadeyeSetup.SaveTex(name, tex, false, true);
        }

        class TerrainSpec
        {
            public Vector3 origin, size; public int res = 513;
            public Func<float, float, float> height;                    // world x,z → metres
            public TerrainLayer[] layers;
            public Func<float, float, float, float, float[]> splat;     // x,z,h,slope → weights
            public List<(GameObject prefab, int count, Func<float, float, float, float, bool> ok, float minS, float maxS)> trees = new List<(GameObject, int, Func<float, float, float, float, bool>, float, float)>();
            public List<(Texture2D tex, Color healthy, Color dry, Func<float, float, float, float, float> density)> grass = new List<(Texture2D, Color, Color, Func<float, float, float, float, float>)>();
        }

        static Terrain MakeTerrain(string name, TerrainSpec s)
        {
            var td = new TerrainData { heightmapResolution = s.res };
            td.size = s.size;
            int r = td.heightmapResolution;
            var h = new float[r, r];
            for (int z = 0; z < r; z++)
                for (int x = 0; x < r; x++)
                {
                    float wx = s.origin.x + x / (float)(r - 1) * s.size.x, wz = s.origin.z + z / (float)(r - 1) * s.size.z;
                    h[z, x] = Mathf.Clamp01(s.height(wx, wz) / s.size.y);
                }
            td.SetHeights(0, 0, h);
            td.terrainLayers = s.layers;
            int am = 512; td.alphamapResolution = am;
            var maps = new float[am, am, s.layers.Length];
            for (int z = 0; z < am; z++)
                for (int x = 0; x < am; x++)
                {
                    float nx = x / (float)(am - 1), nz = z / (float)(am - 1);
                    float wx = s.origin.x + nx * s.size.x, wz = s.origin.z + nz * s.size.z;
                    float hh = td.GetInterpolatedHeight(nx, nz), slope = td.GetSteepness(nx, nz);
                    var w = s.splat(wx, wz, hh, slope);
                    float sum = 0; for (int i = 0; i < w.Length; i++) sum += w[i];
                    for (int i = 0; i < s.layers.Length; i++) maps[z, x, i] = sum > 0 ? w[i] / sum : (i == 0 ? 1 : 0);
                }
            td.SetAlphamaps(0, 0, maps);
            // trees
            var protos = s.trees.Select(t => new TreePrototype { prefab = t.prefab }).ToArray();
            td.treePrototypes = protos;
            var inst = new List<TreeInstance>();
            for (int i = 0; i < s.trees.Count; i++)
            {
                var t = s.trees[i]; if (t.prefab == null) continue;
                int placed = 0, tries = 0;
                while (placed < t.count && tries < t.count * 12)
                {
                    tries++;
                    float nx = Random.value, nz = Random.value;
                    float wx = s.origin.x + nx * s.size.x, wz = s.origin.z + nz * s.size.z;
                    float hh = td.GetInterpolatedHeight(nx, nz), slope = td.GetSteepness(nx, nz);
                    if (!t.ok(wx, wz, hh, slope)) continue;
                    float sc = Random.Range(t.minS, t.maxS);
                    inst.Add(new TreeInstance { prototypeIndex = i, position = new Vector3(nx, hh / s.size.y, nz), widthScale = sc, heightScale = sc * Random.Range(0.9f, 1.1f), rotation = Random.Range(0, Mathf.PI * 2), color = Color.white, lightmapColor = Color.white });
                    placed++;
                }
            }
            td.SetTreeInstances(inst.ToArray(), true);
            // grass details
            if (s.grass.Count > 0)
            {
                td.SetDetailResolution(512, 16);
                td.detailPrototypes = s.grass.Select(g => new DetailPrototype { prototypeTexture = g.tex, renderMode = DetailRenderMode.Grass, healthyColor = g.healthy, dryColor = g.dry, minWidth = 0.5f, maxWidth = 1.0f, minHeight = 0.3f, maxHeight = 0.75f, noiseSpread = 0.3f, useInstancing = false }).ToArray();
                for (int gi = 0; gi < s.grass.Count; gi++)
                {
                    var map = new int[512, 512];
                    for (int z = 0; z < 512; z++)
                        for (int x = 0; x < 512; x++)
                        {
                            float nx = x / 511f, nz = z / 511f;
                            float wx = s.origin.x + nx * s.size.x, wz = s.origin.z + nz * s.size.z;
                            float d = s.grass[gi].density(wx, wz, td.GetInterpolatedHeight(nx, nz), td.GetSteepness(nx, nz));
                            map[z, x] = Mathf.RoundToInt(d * 6 * Random.Range(0.6f, 1.2f));
                        }
                    td.SetDetailLayer(0, 0, gi, map);
                }
                td.wavingGrassAmount = 0.35f; td.wavingGrassStrength = 0.4f; td.wavingGrassSpeed = 0.5f; td.wavingGrassTint = new Color(0.75f, 0.8f, 0.6f);
            }
            AssetDatabase.CreateAsset(td, Gen + "/Terrain/" + name + ".asset");
            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Terrain"; go.transform.position = s.origin;
            var ter = go.GetComponent<Terrain>();
            ter.materialTemplate = TerrainMaterial();
            ter.drawInstanced = true; ter.heightmapPixelError = 5; ter.basemapDistance = 400; ter.treeDistance = 1600; ter.treeBillboardDistance = 250; ter.detailObjectDistance = 80;
            ter.shadowCastingMode = ShadowCastingMode.TwoSided;
            go.GetComponent<TerrainCollider>().terrainData = td;
            return ter;
        }

        static Material terrainMat;
        static Material TerrainMaterial()
        {
            if (terrainMat) return terrainMat;
            string p = Gen + "/Mats/TerrainLit.mat";
            terrainMat = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (!terrainMat) { terrainMat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")); AssetDatabase.CreateAsset(terrainMat, p); }
            return terrainMat;
        }

        static Transform Anchor(string name, Vector3 pos, float yaw)
        {
            var t = new GameObject(name).transform; t.position = pos; t.rotation = Quaternion.Euler(0, yaw, 0); return t;
        }

        static float H(Terrain t, float x, float z) => t.SampleHeight(new Vector3(x, 0, z)) + t.transform.position.y;

        static void Sun()
        {
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.intensity = 1.4f;
            sun.transform.rotation = Quaternion.Euler(48, 140, 0);
            var wz = new GameObject("WindZone").AddComponent<WindZone>(); wz.windMain = 0.6f; wz.windTurbulence = 0.4f;
        }

        static void Flags(Terrain t, float x, float[] zs)
        {
            foreach (var z in zs) Place("Props/WindFlag", new Vector3(x, H(t, x, z), z), 0, 1f, null, false);
        }

        static void Road(Terrain t, List<Vector2> pts, string name = "RoadPath")
        {
            var g = new GameObject(name);
            foreach (var p in pts) { var c = new GameObject("p").transform; c.SetParent(g.transform); c.position = new Vector3(p.x, H(t, p.x, p.y), p.y); }
        }

        static void Water(float y, Vector3 centre, Vector2 size)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Plane); w.name = "Water";
            w.transform.position = new Vector3(centre.x, y, centre.z); w.transform.localScale = new Vector3(size.x / 10f, 1, size.y / 10f);
            var m = AssetDatabase.LoadAssetAtPath<Material>(Gen + "/Mats/Water.mat");
            if (!m) { m = new Material(Deadeye.Assets.Lit(new Color(0.06f, 0.14f, 0.13f), 0.0f, 0.96f)); AssetDatabase.CreateAsset(m, Gen + "/Mats/Water.mat"); }
            w.GetComponent<Renderer>().sharedMaterial = m;
            UnityEngine.Object.DestroyImmediate(w.GetComponent<Collider>());
            var bc = w.AddComponent<BoxCollider>(); bc.size = new Vector3(10, 0.1f, 10); bc.isTrigger = false;
            w.name = "Water";
        }

        static void Save(Scene s, EnvironmentId e)
        {
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(DeadeyeSetup.Res + "/Sky/Day.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.0008f;
            Lightmapping.bakedGI = false; Lightmapping.realtimeGI = false;
            EditorSceneManager.SaveScene(s, Scenes + "Env_" + e + ".unity");
            Debug.Log("[Deadeye] Built Env_" + e);
        }

        public static void Build(EnvironmentId e)
        {
            Random.InitState(1000 + (int)e);
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Sun();
            switch (e)
            {
                case EnvironmentId.Range: BuildRange(); break;
                case EnvironmentId.Desert: BuildDesert(); break;
                case EnvironmentId.Mountain: BuildMountain(); break;
                case EnvironmentId.Jungle: BuildJungle(); break;
                case EnvironmentId.Village: BuildVillage(); break;
                case EnvironmentId.City: BuildCity(false); break;
                case EnvironmentId.Meridian: BuildCity(true); break;
            }
            Save(s, e);
        }

        // ================================================================== RANGE
        static void BuildRange()
        {
            var grass = Layer("grass", new Color(0.24f, 0.33f, 0.14f), new Color(0.36f, 0.4f, 0.2f), 8f);
            var dirt = Layer("ground", new Color(0.42f, 0.35f, 0.26f), new Color(0.55f, 0.47f, 0.35f), 7f);
            var gravel = Layer("dirtroad", new Color(0.5f, 0.48f, 0.44f), new Color(0.62f, 0.6f, 0.55f), 5f);
            var rock = Layer("rock", new Color(0.4f, 0.39f, 0.37f), new Color(0.55f, 0.53f, 0.5f), 9f);
            var spec = new TerrainSpec { origin = new Vector3(-700, 0, -300), size = new Vector3(1400, 160, 2900), res = 1025, layers = new[] { grass, dirt, gravel, rock } };
            spec.height = (x, z) =>
            {
                float baseH = 20f + Fbm(x, z, 4, 300f) * 3f;
                float lane = Mathf.Abs(x);
                float berm = Mathf.Exp(-Mathf.Pow((lane - 85f) / 8f, 2)) * 5f;
                float hills = Mathf.SmoothStep(0, 1, (lane - 120f) / 400f) * (40f + Fbm(x, z, 5, 250f, 3) * 35f);
                float back = Mathf.SmoothStep(0, 1, (z - 2250f) / 150f) * 55f;
                float flat = lane < 80 ? 20f + Fbm(x, z, 3, 500f) * 0.8f : baseH;
                return Mathf.Lerp(flat, baseH, Mathf.SmoothStep(0, 1, (lane - 70f) / 20f)) + berm + Mathf.Max(0, hills) + back;
            };
            spec.splat = (x, z, h, sl) =>
            {
                float lane = Mathf.Abs(x);
                float path = Mathf.Abs(x) < 2.5f || (z > -15 && z < 6 && lane < 40) ? 1 : 0;
                float bermW = Mathf.Exp(-Mathf.Pow((lane - 85f) / 9f, 2)) + (z > 2230 ? 0.8f : 0);
                return new[] { 1f - bermW * 0.7f, bermW + (Fbm(x, z, 3, 40f) > 0.35f ? 0.4f : 0), path * 3f, sl > 30 ? 2f : 0 };
            };
            var broad = FlatPrefab("Props/TreeBroad", 0.3f, 5); var broad2 = FlatPrefab("Props/TreeBroad2", 0.25f, 4); var pine = FlatPrefab("Props/TreePine", 0.25f, 6); var bush = FlatPrefab("Props/Bush");
            Func<float, float, float, float, bool> outside = (x, z, h, sl) => Mathf.Abs(x) > 105 && sl < 35;
            spec.trees.Add((broad, 900, outside, 0.8f, 1.3f)); spec.trees.Add((broad2, 700, outside, 0.8f, 1.2f)); spec.trees.Add((pine, 500, (x, z, h, sl) => outside(x, z, h, sl) && (Mathf.Abs(x) > 220 || z > 2300), 0.8f, 1.3f));
            spec.trees.Add((bush, 900, (x, z, h, sl) => Mathf.Abs(x) > 92 && Mathf.Abs(x) < 400, 0.7f, 1.3f));
            spec.grass.Add((GrassBlades("Grass_Green", new Color(0.35f, 0.48f, 0.2f)), new Color(0.42f, 0.55f, 0.25f), new Color(0.6f, 0.58f, 0.32f), (x, z, h, sl) => Mathf.Abs(x) > 4 && !(z > -15 && z < 6 && Mathf.Abs(x) < 40) && Mathf.Abs(x) < 300 ? 1f : 0f));
            var t = MakeTerrain("T_Range", spec);
            float y0 = H(t, 0, 0);
            // firing line
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cube); pad.name = "Walkable_Pad"; pad.transform.position = new Vector3(0, y0 - 0.12f, -4); pad.transform.localScale = new Vector3(80, 0.3f, 14);
            pad.GetComponent<Renderer>().sharedMaterial = EnvMat("Concrete");
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube); roof.name = "ShelterRoof"; roof.transform.position = new Vector3(0, y0 + 3.4f, -9.5f); roof.transform.localScale = new Vector3(80, 0.2f, 7);
            roof.GetComponent<Renderer>().sharedMaterial = EnvMat("Paint_Olive");
            for (int i = -4; i <= 4; i++) { var post = GameObject.CreatePrimitive(PrimitiveType.Cube); post.transform.position = new Vector3(i * 9.5f, y0 + 1.7f, -12.5f); post.transform.localScale = new Vector3(0.25f, 3.2f, 0.25f); post.GetComponent<Renderer>().sharedMaterial = EnvMat("Steel"); }
            for (int i = -3; i <= 3; i++) Place("Props/Bench", new Vector3(i * 3.2f, y0, -1.2f), 0, 1f);
            for (int i = -3; i <= 3; i += 2) Place("Props/Sandbags", new Vector3(i * 3.2f + 1.6f, y0, 2.5f), 0, 1f);
            Place("Props/Tower", new Vector3(-26, H(t, -26, -14), -14), 0, 1f);
            for (int d = 100; d <= 2200; d += 100) Place("Props/DistSign", new Vector3(-70, H(t, -70, d), d), 0, 1.6f);
            Flags(t, 45, new float[] { 25, 100, 200, 300, 500, 750, 1000, 1500, 2000 });
            Flags(t, -45, new float[] { 50, 150, 400, 600, 900, 1250 });
            Anchor("PlayerSpawn", new Vector3(0, y0 + 0.05f, 0), 0);
            Anchor("Spawn_Bench", new Vector3(0, y0 + 0.05f, -1.75f), 0);
            Anchor("Spawn_Prone", new Vector3(1.6f, y0 + 0.05f, 4.0f), 0);
            Anchor("Spawn_Tower", new Vector3(-26, H(t, -26, -14) + 6.25f, -14), 0);
        }

        // ================================================================== DESERT
        static void BuildDesert()
        {
            var sand = Layer("sand", new Color(0.72f, 0.6f, 0.42f), new Color(0.82f, 0.7f, 0.5f), 10f);
            var rock = Layer("rock", new Color(0.55f, 0.42f, 0.32f), new Color(0.68f, 0.52f, 0.4f), 12f);
            var ground = Layer("ground", new Color(0.6f, 0.5f, 0.38f), new Color(0.7f, 0.58f, 0.44f), 8f);
            var asphalt = Layer("asphalt", new Color(0.2f, 0.2f, 0.21f), new Color(0.27f, 0.27f, 0.28f), 6f);
            var road = new List<Vector2>();
            for (int i = 0; i <= 40; i++) { float x = -1400 + i * 70; road.Add(new Vector2(x, 650 + Mathf.Sin(x / 380f) * 160f + Mathf.Sin(x / 140f) * 25f)); }
            var spec = new TerrainSpec { origin = new Vector3(-1500, 0, -600), size = new Vector3(3000, 320, 3200), res = 1025, layers = new[] { sand, rock, ground, asphalt } };
            spec.height = (x, z) =>
            {
                float dunes = 40f + Fbm(x, z, 5, 420f) * 25f + Mathf.Abs(Mathf.Sin((x * 0.6f + z) / 90f)) * 6f;
                float mesas = Mathf.Pow(Mathf.Clamp01(Ridged(x, z, 4, 700f, 5) - 0.35f) * 1.6f, 1.6f) * 160f;
                float dRoad = DistToPolyline(new Vector2(x, z), road);
                float canyon = Mathf.SmoothStep(1, 0, dRoad / 260f) * 55f;
                float ridge = Mathf.Exp(-(x * x + z * z) / (2 * 160f * 160f)) * 55f; // shooting ridge at spawn
                float h = dunes + mesas - canyon + ridge;
                float roadFlat = Mathf.SmoothStep(0, 1, (dRoad - 6f) / 20f);
                float roadH = 20f;
                return Mathf.Lerp(roadH, h, roadFlat);
            };
            spec.splat = (x, z, h, sl) =>
            {
                float dRoad = DistToPolyline(new Vector2(x, z), road);
                return new[] { 1f, sl > 22 ? 3f : 0f, (h < 40 ? 0.8f : 0) + (Fbm(x, z, 3, 60) > 0.3f ? 0.6f : 0), dRoad < 6.5f ? 8f : 0 };
            };
            var rockP = FlatPrefab("Props/Rock", -1); var rock2 = FlatPrefab("Props/Rock2", -1); var boulder = FlatPrefab("Props/Boulder", -1); var bush = FlatPrefab("Props/Bush2");
            Func<float, float, float, float, bool> offRoad = (x, z, h, sl) => DistToPolyline(new Vector2(x, z), road) > 14 && (x * x + z * z) > 30 * 30;
            spec.trees.Add((rockP, 700, offRoad, 0.6f, 1.6f)); spec.trees.Add((rock2, 1200, offRoad, 0.6f, 1.8f)); spec.trees.Add((boulder, 220, offRoad, 0.7f, 1.8f)); spec.trees.Add((bush, 900, (x, z, h, sl) => offRoad(x, z, h, sl) && sl < 20, 0.5f, 0.9f));
            spec.grass.Add((GrassBlades("Grass_Dry", new Color(0.62f, 0.55f, 0.35f)), new Color(0.7f, 0.62f, 0.4f), new Color(0.75f, 0.65f, 0.45f), (x, z, h, sl) => Fbm(x, z, 2, 30) > 0.25f && sl < 15 && DistToPolyline(new Vector2(x, z), road) > 8 ? 0.5f : 0));
            var t = MakeTerrain("T_Desert", spec);
            float y0 = H(t, 0, 0);
            Road(t, road);
            Place("Props/Sandbags", new Vector3(0, y0, 3f), 0);
            Flags(t, 30, new float[] { 60, 200, 400 }); Flags(t, -60, new float[] { 300, 550, 800 });
            Anchor("PlayerSpawn", new Vector3(0, y0 + 0.05f, 0), 0);
            Anchor("Spawn_Prone", new Vector3(0, H(t, 0, 4.5f) + 0.05f, 4.5f), 0);
            Anchor("Spawn_Bench", new Vector3(0, y0 + 0.05f, 0), 0);
        }

        // ================================================================== MOUNTAIN
        static void BuildMountain()
        {
            var grass = Layer("grass", new Color(0.26f, 0.32f, 0.16f), new Color(0.35f, 0.38f, 0.2f), 9f);
            var rock = Layer("rock", new Color(0.38f, 0.37f, 0.36f), new Color(0.55f, 0.54f, 0.52f), 14f);
            var snow = Layer("snow", new Color(0.86f, 0.88f, 0.92f), new Color(0.96f, 0.97f, 1f), 10f, 0.4f);
            var ground = Layer("ground", new Color(0.36f, 0.32f, 0.27f), new Color(0.46f, 0.42f, 0.36f), 8f);
            var spec = new TerrainSpec { origin = new Vector3(-1600, 0, -400), size = new Vector3(3200, 700, 3400), res = 1025, layers = new[] { grass, rock, snow, ground } };
            spec.height = (x, z) =>
            {
                float big = Ridged(x, z, 6, 900f, 11) * 520f;
                float valley = Mathf.SmoothStep(0, 1, Mathf.Abs(z - 900f) / 700f);
                float h = 60f + big * (0.35f + 0.65f * valley) + Fbm(x, z, 4, 120f) * 12f;
                float spawn = Mathf.Exp(-(x * x + z * z) / (2 * 120f * 120f));
                return Mathf.Lerp(h, 260f, spawn * 0.9f);
            };
            spec.splat = (x, z, h, sl) => new[] { sl < 25 && h < 330 ? 1f : 0.05f, sl > 30 ? 3f : 0, h > 360 + Fbm(x, z, 3, 80) * 40 ? 4f : 0, sl < 20 && Fbm(x, z, 3, 50) > 0.3f ? 0.7f : 0 };
            var pine = FlatPrefab("Props/TreePine", 0.3f, 6); var pine2 = FlatPrefab("Props/TreePine2", 0.25f, 5); var srock = FlatPrefab("Props/SnowRock", -1); var rockP = FlatPrefab("Props/Rock", -1);
            Func<float, float, float, float, bool> clear = (x, z, h, sl) => (x * x + z * z) > 40 * 40 && sl < 32 && h < 400;
            spec.trees.Add((pine, 3200, clear, 0.8f, 1.5f)); spec.trees.Add((pine2, 2600, clear, 0.8f, 1.4f));
            spec.trees.Add((srock, 500, (x, z, h, sl) => (x * x + z * z) > 30 * 30, 0.6f, 1.6f)); spec.trees.Add((rockP, 700, (x, z, h, sl) => (x * x + z * z) > 30 * 30, 0.6f, 1.6f));
            spec.grass.Add((GrassBlades("Grass_Alpine", new Color(0.4f, 0.46f, 0.24f)), new Color(0.45f, 0.5f, 0.28f), new Color(0.6f, 0.55f, 0.35f), (x, z, h, sl) => h < 320 && sl < 22 ? 0.7f : 0));
            var t = MakeTerrain("T_Mountain", spec);
            float y0 = H(t, 0, 0);
            Place("Props/Sandbags", new Vector3(0, y0, 3f), 0);
            Flags(t, 25, new float[] { 40 }); Flags(t, -40, new float[] { 30 });
            for (int i = 0; i < 6; i++) { float zz = 300 + i * 250, xx = (i % 2 == 0 ? 1 : -1) * 120; Place("Props/WindFlag", new Vector3(xx, H(t, xx, zz), zz), 0, 3f, null, false); }
            Anchor("PlayerSpawn", new Vector3(0, y0 + 0.05f, 0), 0);
            Anchor("Spawn_Prone", new Vector3(0, H(t, 0, 4.5f) + 0.05f, 4.5f), 0);
        }

        // ================================================================== JUNGLE
        static void BuildJungle()
        {
            var leaves = Layer("leaves", new Color(0.2f, 0.22f, 0.1f), new Color(0.32f, 0.28f, 0.15f), 6f);
            var grass = Layer("grass", new Color(0.18f, 0.32f, 0.1f), new Color(0.28f, 0.4f, 0.14f), 7f);
            var mud = Layer("mud", new Color(0.3f, 0.24f, 0.17f), new Color(0.4f, 0.32f, 0.22f), 6f);
            var rock = Layer("rock", new Color(0.3f, 0.32f, 0.28f), new Color(0.42f, 0.44f, 0.4f), 9f);
            var river = new List<Vector2>(); for (int i = 0; i <= 30; i++) { float x = -800 + i * 55; river.Add(new Vector2(x, 210 + Mathf.Sin(x / 160f) * 60f)); }
            var spec = new TerrainSpec { origin = new Vector3(-800, 0, -800), size = new Vector3(1600, 160, 1600), res = 1025, layers = new[] { leaves, grass, mud, rock } };
            spec.height = (x, z) =>
            {
                float h = 30f + Fbm(x, z, 5, 260f) * 30f + Ridged(x, z, 3, 500f, 2) * 45f;
                float dr = DistToPolyline(new Vector2(x, z), river);
                h -= Mathf.SmoothStep(1, 0, dr / 30f) * Mathf.Max(0, h - 18f);
                float clearing = Mathf.Exp(-(x * x + z * z) / (2 * 40f * 40f));
                return Mathf.Lerp(h, 32f, clearing);
            };
            spec.splat = (x, z, h, sl) => { float dr = DistToPolyline(new Vector2(x, z), river); return new[] { 1f, (x * x + z * z) < 45 * 45 || Fbm(x, z, 3, 90) > 0.3f ? 1.2f : 0.1f, dr < 40 ? 3f : 0, sl > 30 ? 2.5f : 0 }; };
            var jt = FlatPrefab("Props/TreeJungle", 0.6f, 8); var jt2 = FlatPrefab("Props/TreeJungle2", 0.5f, 7); var palm = FlatPrefab("Props/TreePalm", 0.25f, 5); var palm2 = FlatPrefab("Props/TreePalm2", 0.2f, 4);
            var fern = FlatPrefab("Props/Fern"); var bush = FlatPrefab("Props/Bush"); var rockP = FlatPrefab("Props/Rock", -1);
            Func<float, float, float, float, bool> ok = (x, z, h, sl) => (x * x + z * z) > 35 * 35 && DistToPolyline(new Vector2(x, z), river) > 22 && sl < 38 && Fbm(x, z, 2, 70, 4) > -0.25f;
            spec.trees.Add((jt, 2200, ok, 0.7f, 1.3f)); spec.trees.Add((jt2, 2200, ok, 0.7f, 1.3f)); spec.trees.Add((palm, 1500, ok, 0.8f, 1.4f)); spec.trees.Add((palm2, 1500, ok, 0.8f, 1.3f));
            spec.trees.Add((fern, 6000, (x, z, h, sl) => (x * x + z * z) > 20 * 20 && DistToPolyline(new Vector2(x, z), river) > 12, 0.8f, 1.6f));
            spec.trees.Add((bush, 3000, ok, 0.8f, 1.6f)); spec.trees.Add((rockP, 400, (x, z, h, sl) => DistToPolyline(new Vector2(x, z), river) < 45, 0.5f, 1.4f));
            spec.grass.Add((GrassBlades("Grass_Jungle", new Color(0.22f, 0.42f, 0.12f)), new Color(0.25f, 0.45f, 0.14f), new Color(0.35f, 0.42f, 0.18f), (x, z, h, sl) => sl < 30 && DistToPolyline(new Vector2(x, z), river) > 15 ? 1f : 0));
            var t = MakeTerrain("T_Jungle", spec);
            Water(19.5f, new Vector3(0, 0, 210), new Vector2(1600, 260));
            float y0 = H(t, 0, 0);
            Flags(t, 20, new float[] { 30 }); Flags(t, -25, new float[] { 45 });
            Anchor("PlayerSpawn", new Vector3(0, y0 + 0.05f, 0), 0);
            Anchor("Spawn_Prone", new Vector3(0, y0 + 0.05f, 3f), 0);
        }

        // ================================================================== VILLAGE
        static void BuildVillage()
        {
            var grass = Layer("grass", new Color(0.3f, 0.38f, 0.16f), new Color(0.42f, 0.45f, 0.22f), 8f);
            var dirt = Layer("dirtroad", new Color(0.5f, 0.42f, 0.3f), new Color(0.6f, 0.5f, 0.36f), 6f);
            var mud = Layer("mud", new Color(0.42f, 0.33f, 0.22f), new Color(0.5f, 0.4f, 0.28f), 6f);
            var field = Layer("ground", new Color(0.55f, 0.48f, 0.3f), new Color(0.62f, 0.55f, 0.34f), 5f);
            var loop = new List<Vector2>(); for (int i = 0; i <= 32; i++) { float a = i / 32f * Mathf.PI * 2; loop.Add(new Vector2(Mathf.Sin(a) * 210f, 180 + Mathf.Cos(a) * 150f)); }
            var spec = new TerrainSpec { origin = new Vector3(-700, 0, -500), size = new Vector3(1400, 80, 1400), res = 513, layers = new[] { grass, dirt, mud, field } };
            spec.height = (x, z) => 15f + Fbm(x, z, 4, 380f) * 6f + Mathf.SmoothStep(0, 1, (Mathf.Sqrt(x * x + (z - 180) * (z - 180)) - 380f) / 250f) * 30f;
            Func<float, float, bool> inField = (x, z) => (Mathf.Repeat(x + 1000, 120) < 100 && Mathf.Repeat(z + 1000, 90) < 75) && Mathf.Sqrt(x * x + (z - 180) * (z - 180)) > 120;
            spec.splat = (x, z, h, sl) => { float dr = DistToPolyline(new Vector2(x, z), loop); bool village = Mathf.Sqrt(x * x + (z - 180) * (z - 180)) < 110; return new[] { 1f, dr < 4.5f ? 6f : 0, village ? 1.5f : 0, inField(x, z) ? 2.5f : 0 }; };
            var broad = FlatPrefab("Props/TreeBroad", 0.3f, 5); var broad2 = FlatPrefab("Props/TreeBroad2", 0.25f, 4); var palm = FlatPrefab("Props/TreePalm", 0.25f, 5); var bush = FlatPrefab("Props/Bush2");
            Func<float, float, float, float, bool> ok = (x, z, h, sl) => DistToPolyline(new Vector2(x, z), loop) > 8 && Mathf.Sqrt(x * x + (z - 180) * (z - 180)) > 95 && !inField(x, z) && (x * x + z * z) > 25 * 25;
            spec.trees.Add((broad, 700, ok, 0.8f, 1.4f)); spec.trees.Add((broad2, 700, ok, 0.8f, 1.3f)); spec.trees.Add((palm, 300, ok, 0.8f, 1.3f)); spec.trees.Add((bush, 800, ok, 0.6f, 1.2f));
            spec.grass.Add((GrassBlades("Grass_Village", new Color(0.4f, 0.5f, 0.22f)), new Color(0.45f, 0.55f, 0.25f), new Color(0.62f, 0.58f, 0.32f), (x, z, h, sl) => DistToPolyline(new Vector2(x, z), loop) > 5 && Mathf.Sqrt(x * x + (z - 180) * (z - 180)) > 100 ? 0.9f : 0));
            spec.grass.Add((GrassBlades("Wheat", new Color(0.78f, 0.66f, 0.32f)), new Color(0.8f, 0.68f, 0.35f), new Color(0.85f, 0.72f, 0.4f), (x, z, h, sl) => inField(x, z) ? 1.2f : 0));
            var t = MakeTerrain("T_Village", spec);
            var vil = new GameObject("Village").transform;
            var rng = new System.Random(7);
            for (int i = 0; i < 34; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, r = 20 + (float)rng.NextDouble() * 85;
                float x = Mathf.Sin(a) * r, z = 180 + Mathf.Cos(a) * r;
                if (DistToPolyline(new Vector2(x, z), loop) < 10) continue;
                string m = i % 4 == 0 ? "Props/Hut" : i % 3 == 0 ? "Props/MudHouse2" : "Props/MudHouse";
                Place(m, new Vector3(x, H(t, x, z) - 0.05f, z), Mathf.Round((float)rng.NextDouble() * 4) * 90 + (float)rng.NextDouble() * 10, 1f, vil);
            }
            foreach (var pr in new[] { "Props/Well", "Props/Haystack", "Props/Haystack", "Props/Cart", "Props/Cart", "Props/Fence", "Props/Fence", "Props/Fence", "Props/Haystack" })
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2, r = 30 + (float)rng.NextDouble() * 120; float x = Mathf.Sin(a) * r, z = 180 + Mathf.Cos(a) * r;
                Place(pr, new Vector3(x, H(t, x, z), z), (float)rng.NextDouble() * 360, 1f, vil);
            }
            Road(t, loop);
            Flags(t, 18, new float[] { 30, 160 }); Flags(t, -30, new float[] { 90 });
            float y0 = H(t, 0, 0);
            for (int i = 0; i < 10; i++) { var l = new GameObject("NightLight").AddComponent<Light>(); l.type = LightType.Point; l.range = 14; l.intensity = 2.2f; l.color = new Color(1f, 0.7f, 0.4f); float a = i / 10f * Mathf.PI * 2; l.transform.position = new Vector3(Mathf.Sin(a) * 60, H(t, Mathf.Sin(a) * 60, 180 + Mathf.Cos(a) * 60) + 3, 180 + Mathf.Cos(a) * 60); l.enabled = false; }
            Anchor("PlayerSpawn", new Vector3(0, y0 + 0.05f, 0), 0);
            Anchor("Spawn_Prone", new Vector3(0, y0 + 0.05f, 2f), 0);
        }

        // ================================================================== CITY & MERIDIAN
        static Material[] facades;
        static Material[] Facades()
        {
            if (facades != null && facades.All(f => f)) return facades;
            var styles = new (string n, Color wall, Color glass, float glassFrac)[] { ("Glass", new Color(0.2f, 0.27f, 0.33f), new Color(0.32f, 0.45f, 0.55f), 0.85f), ("Concrete", new Color(0.62f, 0.6f, 0.56f), new Color(0.18f, 0.22f, 0.26f), 0.5f), ("Brick", new Color(0.45f, 0.24f, 0.18f), new Color(0.15f, 0.18f, 0.2f), 0.45f), ("Dark", new Color(0.12f, 0.12f, 0.14f), new Color(0.12f, 0.16f, 0.2f), 0.75f), ("Sand", new Color(0.7f, 0.63f, 0.5f), new Color(0.2f, 0.24f, 0.28f), 0.5f) };
            facades = new Material[styles.Length];
            for (int i = 0; i < styles.Length; i++)
            {
                var st = styles[i];
                string p = Gen + "/Mats/Facade_" + st.n + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (!m)
                {
                    int bays = 8, floors = 8, px = 64, S = bays * px;
                    var baseT = new Texture2D(S, S, TextureFormat.RGBA32, true); var emT = new Texture2D(S, S, TextureFormat.RGBA32, true);
                    var b = new Color[S * S]; var em = new Color[S * S];
                    for (int fy = 0; fy < floors; fy++)
                        for (int bx = 0; bx < bays; bx++)
                        {
                            bool lit = Random.value < 0.35f; float tint = Random.Range(0.7f, 1.1f);
                            for (int y = 0; y < px; y++)
                                for (int x = 0; x < px; x++)
                                {
                                    float u = x / (float)px, v = y / (float)px;
                                    float gw = Mathf.Sqrt(st.glassFrac);
                                    bool win = Mathf.Abs(u - 0.5f) < gw * 0.5f && v > 0.18f && v < 0.18f + gw * 0.78f;
                                    Color c = st.wall * (0.92f + 0.08f * Mathf.PerlinNoise((bx * px + x) * 0.15f, (fy * px + y) * 0.15f));
                                    Color e = Color.black;
                                    if (win) { c = Color.Lerp(st.glass, Color.white, v * 0.25f) * tint; if (lit) e = new Color(1f, 0.82f, 0.55f) * Random.Range(0.6f, 1f); }
                                    if (!win && (Mathf.Abs(u - 0.5f) < gw * 0.5f + 0.03f) && v > 0.15f && v < 0.21f + gw * 0.78f) c *= 0.6f; // frame
                                    int idx = (fy * px + y) * S + bx * px + x;
                                    c.a = 1; b[idx] = c; em[idx] = e;
                                }
                        }
                    baseT.SetPixels(b); baseT.Apply(true); emT.SetPixels(em); emT.Apply(true);
                    var bt = DeadeyeSetup.SaveTex("Facade_" + st.n, baseT, false, false); var et = DeadeyeSetup.SaveTex("FacadeEm_" + st.n, emT, false, false);
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    m.SetTexture("_BaseMap", bt); m.SetFloat("_Smoothness", st.n == "Glass" || st.n == "Dark" ? 0.75f : 0.35f); m.SetFloat("_Metallic", st.n == "Glass" ? 0.4f : 0.05f);
                    m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", et); m.SetColor("_EmissionColor", new Color(1f, 0.9f, 0.75f) * 1.3f);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.enableInstancing = true;
                    AssetDatabase.CreateAsset(m, p);
                }
                facades[i] = m;
            }
            return facades;
        }

        static readonly Dictionary<string, Mesh> boxCache = new Dictionary<string, Mesh>();
        static Mesh BoxMesh(Vector3 size)
        {
            string k = $"{size.x:0}_{size.y:0}_{size.z:0}";
            if (boxCache.TryGetValue(k, out var m) && m) return m;
            string p = Gen + "/Meshes/Box_" + k + ".asset";
            m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (!m) { DeadeyeSetup.Dir(Gen + "/Meshes"); m = MeshUtil.Box(size, 24f, 25.6f); AssetDatabase.CreateAsset(m, p); }
            return boxCache[k] = m;
        }

        static GameObject Building(Vector3 basePos, Vector3 size, Material mat, Transform parent)
        {
            size = new Vector3(Mathf.Round(size.x), Mathf.Round(size.y), Mathf.Round(size.z));
            var go = new GameObject("Building");
            go.transform.SetParent(parent); go.transform.position = basePos + Vector3.up * size.y / 2;
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<BoxCollider>().size = size;
            // roof cap & parapet
            var cap = GameObject.CreatePrimitive(PrimitiveType.Cube); cap.name = "Walkable_Roof"; cap.transform.SetParent(go.transform, false);
            cap.transform.localPosition = new Vector3(0, size.y / 2 + 0.1f, 0); cap.transform.localScale = new Vector3(size.x + 0.4f, 0.4f, size.z + 0.4f);
            cap.GetComponent<Renderer>().sharedMaterial = EnvMat("Concrete");
            if (Random.value < 0.6f)
            {
                var hvac = GameObject.CreatePrimitive(PrimitiveType.Cube); hvac.transform.SetParent(go.transform, false);
                hvac.transform.localPosition = new Vector3(Random.Range(-size.x / 4, size.x / 4), size.y / 2 + 1.2f, Random.Range(-size.z / 4, size.z / 4)); hvac.transform.localScale = new Vector3(4, 2, 3);
                hvac.GetComponent<Renderer>().sharedMaterial = EnvMat("Steel");
            }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        static void BuildCity(bool meridian)
        {
            var asphalt = Layer("asphalt", new Color(0.18f, 0.18f, 0.19f), new Color(0.25f, 0.25f, 0.26f), 8f);
            var concrete = Layer("concrete", new Color(0.55f, 0.55f, 0.53f), new Color(0.65f, 0.65f, 0.62f), 4f);
            var grass = Layer("grass", new Color(0.25f, 0.35f, 0.15f), new Color(0.35f, 0.42f, 0.2f), 6f);
            float block = 64f, street = 18f, cell = block + street;
            int n = meridian ? 9 : 7;
            float half = n * cell / 2f;
            var spec = new TerrainSpec { origin = new Vector3(-1000, 0, -1000), size = new Vector3(2000, 120, 2000), res = 513, layers = new[] { asphalt, concrete, grass } };
            spec.height = (x, z) => 10f + (Mathf.Abs(x) > half + 40 || Mathf.Abs(z) > half + 40 ? Mathf.SmoothStep(0, 1, (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - half - 40) / 400f) * 50f : 0);
            spec.splat = (x, z, h, sl) =>
            {
                float lx = Mathf.Repeat(x + half, cell), lz = Mathf.Repeat(z + half, cell);
                bool inBlock = lx > street / 2 && lx < street / 2 + block && lz > street / 2 && lz < street / 2 + block && Mathf.Abs(x) < half && Mathf.Abs(z) < half;
                bool sidewalk = !inBlock && (Mathf.Abs(lx - street / 2) < 3.5f || Mathf.Abs(lx - street / 2 - block) < 3.5f || Mathf.Abs(lz - street / 2) < 3.5f || Mathf.Abs(lz - street / 2 - block) < 3.5f);
                bool outside = Mathf.Abs(x) > half + 20 || Mathf.Abs(z) > half + 20;
                return new[] { inBlock || outside ? 0 : 1f, inBlock || sidewalk ? 1.5f : 0, outside ? 2f : 0 };
            };
            var broad = FlatPrefab("Props/TreeBroad2", 0.25f, 4);
            spec.trees.Add((broad, 1200, (x, z, h, sl) => Mathf.Abs(x) > half + 30 || Mathf.Abs(z) > half + 30, 0.8f, 1.2f));
            var t = MakeTerrain(meridian ? "T_Meridian" : "T_City", spec);
            var city = new GameObject("City").transform;
            var fac = Facades();
            float ground = 10f;
            Transform spawnRoof = null; float spawnRoofH = 0;
            for (int bx = 0; bx < n; bx++)
                for (int bz = 0; bz < n; bz++)
                {
                    float cx = -half + bx * cell + street / 2 + block / 2, cz = -half + bz * cell + street / 2 + block / 2;
                    bool centre = Mathf.Abs(cx) < cell * 0.6f && Mathf.Abs(cz) < cell * 0.6f;
                    int lots = Random.value < 0.5f ? 1 : Random.value < 0.6f ? 2 : 4;
                    for (int l = 0; l < lots; l++)
                    {
                        float w = lots == 1 ? block - 6 : block / 2 - 4, d = lots == 4 ? block / 2 - 4 : block - 6;
                        float ox = lots == 1 ? 0 : (l % 2 == 0 ? -block / 4 : block / 4), oz = lots == 4 ? (l < 2 ? -block / 4 : block / 4) : 0;
                        float distC = new Vector2(cx, cz).magnitude;
                        float hmax = meridian ? Mathf.Lerp(150, 45, distC / half) : Mathf.Lerp(90, 25, distC / half);
                        float h = Random.Range(hmax * 0.35f, hmax);
                        if (meridian && centre) h = Random.Range(25, 45); // keep the view around Meridian open below
                        if (!meridian && bx == n / 2 + 1 && bz == 1 && l == 0) h = 95f;   // the High-Rise sniper tower
                        var b = Building(new Vector3(cx + ox, ground, cz + oz), new Vector3(w, h, d), fac[Random.Range(0, fac.Length)], city);
                        if (!meridian && bx == n / 2 + 1 && bz == 1 && l == 0) { spawnRoof = b.transform; spawnRoofH = Mathf.Round(h); }
                    }
                }
            // streetlights & parked cars around the core
            for (int i = 0; i < 40; i++)
            {
                float x = Random.Range(-half + 20, half - 20), z = Random.Range(-half + 20, half - 20);
                float lx = Mathf.Repeat(x + half, cell); x += street / 2 - 4f - lx; // snap to the sidewalk line
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pole.name = "Lamp"; pole.transform.SetParent(city); pole.transform.position = new Vector3(x, ground + 3.5f, z); pole.transform.localScale = new Vector3(0.18f, 3.5f, 0.18f);
                pole.GetComponent<Renderer>().sharedMaterial = EnvMat("Paint_Black");
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); bulb.transform.SetParent(pole.transform, false); bulb.transform.localPosition = new Vector3(0, 1.02f, 0); bulb.transform.localScale = new Vector3(3, 0.12f, 3);
                bulb.GetComponent<Renderer>().sharedMaterial = EnvMat("Window");
                if (i < 14) { var l = new GameObject("NightLight").AddComponent<Light>(); l.type = LightType.Point; l.range = 22; l.intensity = 3f; l.color = new Color(1f, 0.82f, 0.55f); l.transform.position = new Vector3(x, ground + 6.5f, z); l.enabled = false; }
                if (Random.value < 0.7f) Place("Props/Sedan", new Vector3(x + 3f, ground, z + 6), Random.value < 0.5f ? 0 : 180);
            }
            // road loop for vehicles (around the central blocks)
            float rr = cell * 1.5f - street / 2 + street / 2;
            var loop = new List<Vector2> { new Vector2(-rr, -rr), new Vector2(-rr, rr), new Vector2(rr, rr), new Vector2(rr, -rr), new Vector2(-rr, -rr) };
            var dense = new List<Vector2>();
            for (int i = 0; i < loop.Count - 1; i++) for (int k = 0; k < 6; k++) dense.Add(Vector2.Lerp(loop[i], loop[i + 1], k / 6f));
            Road(t, dense);
            Flags(t, 8, new float[] { -cell * 0.5f });

            if (meridian)
            {
                // Meridian deck from the original BullsEye art, lifted onto a tower in the city centre
                var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Meridian.fbx");
                float deckY = 70f;
                if (src)
                {
                    var deck = (GameObject)UnityEngine.Object.Instantiate(src);
                    deck.name = "Meridian";
                    var b0 = new Bounds(deck.transform.position, Vector3.zero);
                    foreach (var r in deck.GetComponentsInChildren<Renderer>()) { b0.Encapsulate(r.bounds); var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = MeridianMat(r.name); r.sharedMaterials = ms; r.gameObject.AddComponent<MeshCollider>(); if (r.name == "Glass" && r.bounds.center.z < 0) deck.transform.rotation = Quaternion.Euler(0, 180, 0); }
                    deck.transform.position = new Vector3(0, ground + deckY, 0);
                    var tower = Building(new Vector3(0, ground, -2), new Vector3(Mathf.Clamp(b0.size.x * 0.4f, 16, 30), deckY - 0.5f, 18), fac[3], city);
                }
                float top = ground + deckY + 0.2f;
                Physics.SyncTransforms();
                if (Physics.Raycast(new Vector3(0, ground + deckY + 60, 0), Vector3.down, out var hit, 200f)) top = hit.point.y;
                Physics.SyncTransforms();
                Anchor("PlayerSpawn", new Vector3(0, top + 0.05f, -2f), 0);
                Anchor("Spawn_Rooftop", new Vector3(0, top + 0.05f, -2f), 0);
                Anchor("Spawn_Tower", new Vector3(0, top + 0.05f, -2f), 0);
            }
            else
            {
                float sx = -half + (n / 2 + 1) * cell, sz = -half + 30f;      // centre line of a north-south avenue
                Anchor("PlayerSpawn", new Vector3(sx, ground + 0.05f, sz), 0);
                if (spawnRoof)
                {
                    var p = spawnRoof.position + Vector3.up * (spawnRoofH / 2 + 0.3f);
                    Anchor("Spawn_Tower", p, 0); Anchor("Spawn_Rooftop", p, 0);
                }
            }
        }

        static Material MeridianMat(string rendererName)
        {
            switch (rendererName)
            {
                case "Crimson": return EnvMat("Paint_Red");
                case "Ice": return EnvMat("Emit");
                case "Basalt": return EnvMat("Gunmetal");
                case "Titanium": return EnvMat("Steel");
                case "Glass": return EnvMat("Glass");
                case "Brass": return EnvMat("Brass");
                case "Window": return EnvMat("Window");
                case "Pearl": return EnvMat("Paint_White");
                default: return EnvMat("Concrete");
            }
        }
    }
}
