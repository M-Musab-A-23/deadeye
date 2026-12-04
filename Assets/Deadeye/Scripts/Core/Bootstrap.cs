using UnityEngine;
using UnityEngine.SceneManagement;

namespace Deadeye
{
    /// <summary>Entry point: creates persistent systems and opens the main menu.</summary>
    public class Bootstrap : MonoBehaviour
    {
        static bool booted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (booted) return;
            booted = true;
            Diagnose();
            Db.Init();
            GameState.Load();
            var sys = new GameObject("Systems");
            DontDestroyOnLoad(sys);
            sys.AddComponent<AudioFX>();
            AudioListener.volume = Settings.Volume;
            GraphicsQuality.EnsureVolume();
            GraphicsQuality.Apply();
            GameUI.Init();
            Application.runInBackground = false;
            string scene = SceneManager.GetActiveScene().name;
            if (scene.StartsWith("Env_") && scene != "Env_Meridian" && Application.isEditor)
            {
                // editor convenience: pressing Play inside an environment scene starts free practice there
                var env = (EnvironmentId)System.Enum.Parse(typeof(EnvironmentId), scene.Substring(4));
                var w = Db.Weapon("m4a1");
                var lvl = new LevelDef { index = -1, name = "Editor Test", environment = env, platform = PlatformType.Standing, time = TimeOfDay.Day, objective = ObjectiveType.Score, goal = 999999,
                    windMin = 1, windMax = 3, briefing = "Editor test session.", targets = new[] { new TargetSpawn { type = TargetType.Steel, count = 5, distMin = 50, distMax = 300, arcDeg = 40, speed = 1 } } };
                LevelRunner.Begin(lvl, w, GameState.LoadoutFor(w), true);
                return;
            }
            GameUI.ToMenu();
        }
        static void Diagnose()
        {
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            Debug.Log($"[Deadeye/diag] pipeline={(rp ? rp.name : "NULL")} quality={QualitySettings.GetQualityLevel()} qrp={(QualitySettings.renderPipeline ? QualitySettings.renderPipeline.name : "null")} api={SystemInfo.graphicsDeviceType}");
            foreach (var n in new[] { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Terrain/Lit", "Hidden/Universal/CoreBlit", "Hidden/Universal Render Pipeline/FinalPost", "Hidden/Universal Render Pipeline/UberPost", "Hidden/Universal Render Pipeline/Blit", "Skybox/Cubemap", "Skybox/Procedural", "UI/Default", "Hidden/InternalErrorShader" })
            {
                var sh = Shader.Find(n);
                Debug.Log($"[Deadeye/diag] shader '{n}': {(sh == null ? "MISSING" : sh.isSupported ? "ok" : "NOT SUPPORTED")}");
            }
            foreach (var m in new[] { "Lit", "LitEmissive", "Unlit", "UnlitTransparent", "Particle" })
            {
                var mat = Resources.Load<Material>("Mats/" + m);
                Debug.Log($"[Deadeye/diag] mat {m}: {(mat == null ? "MISSING" : mat.shader.name + (mat.shader.isSupported ? " ok" : " NOT SUPPORTED"))}");
            }
        }
    }
}
