using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace Deadeye.EditorTools
{
    /// <summary>Downloads CC0 skies (HDRIs) and PBR ground textures from Poly Haven on this PC.
    /// Everything has a procedural fallback, so a failed download never breaks the build.</summary>
    public static class AssetFetcher
    {
        public const string Dst = "Assets/Deadeye/Downloaded";
        public static readonly (string key, string id)[] Hdris =
        {
            ("Day", "kloofendal_48d_partly_cloudy_puresky"), ("Dusk", "belfast_sunset_puresky"), ("Dawn", "aristea_wreck_puresky"),
            ("Overcast", "autumn_field_puresky"), ("Night", "moonless_golf"),
        };
        public static readonly (string key, string id)[] Textures =
        {
            ("grass", "aerial_grass_rock"), ("rock", "aerial_rocks_02"), ("ground", "aerial_ground_rock"), ("sand", "aerial_sand"),
            ("mud", "aerial_mud_1"), ("asphalt", "aerial_asphalt_01"), ("dirtroad", "aarfontein_dirt_road"), ("snow", "snow_02"),
            ("leaves", "forest_leaves_02"), ("brick", "red_brick_03"), ("plaster", "beige_wall_001"), ("concrete", "concrete_wall_008"),
        };

        static readonly Queue<(string url, string path)> queue = new Queue<(string, string)>();
        static UnityWebRequest current; static string currentPath; static int total, done, failed;
        public static bool Busy => current != null || queue.Count > 0;
        public static Action onFinished;

        [MenuItem("Deadeye/2. Download CC0 skies && textures (Poly Haven)", priority = 2)]
        public static void FetchAll()
        {
            DeadeyeSetup.Dir(Dst);
            foreach (var h in Hdris)
                Enqueue($"https://dl.polyhaven.org/file/ph-assets/HDRIs/hdr/2k/{h.id}_2k.hdr", $"{Dst}/sky_{h.key}.hdr");
            foreach (var t in Textures)
                foreach (var map in new[] { "diff", "nor_gl", "rough" })
                    Enqueue($"https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/{t.id}/{t.id}_{map}_1k.jpg", $"{Dst}/{t.key}_{map}.jpg");
            total = queue.Count; done = failed = 0;
            EditorApplication.update -= Tick; EditorApplication.update += Tick;
        }

        static void Enqueue(string url, string path) { if (!File.Exists(path)) queue.Enqueue((url, path)); }

        static void Tick()
        {
            if (current == null)
            {
                if (queue.Count == 0)
                {
                    EditorApplication.update -= Tick;
                    EditorUtility.ClearProgressBar();
                    AssetDatabase.Refresh();
                    Debug.Log($"[Deadeye] Downloads finished: {done - failed} ok, {failed} failed (fallbacks will be used).");
                    var cb = onFinished; onFinished = null; cb?.Invoke();
                    return;
                }
                var (url, path) = queue.Dequeue();
                currentPath = path;
                current = UnityWebRequest.Get(url);
                current.timeout = 120;
                current.SendWebRequest();
            }
            EditorUtility.DisplayProgressBar("Deadeye — downloading CC0 assets", Path.GetFileName(currentPath), total > 0 ? (float)done / total : 0);
            if (!current.isDone) return;
            if (current.result == UnityWebRequest.Result.Success && current.downloadHandler.data.Length > 1000)
                File.WriteAllBytes(currentPath, current.downloadHandler.data);
            else { failed++; Debug.LogWarning($"[Deadeye] Could not download {current.url}: {current.error}"); }
            done++;
            current.Dispose(); current = null;
        }

        public static Texture2D Tex(string key, string map) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dst}/{key}_{map}.jpg");
        public static Cubemap Sky(string key) => AssetDatabase.LoadAssetAtPath<Cubemap>($"{Dst}/sky_{key}.hdr");
    }
}
