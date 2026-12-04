using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Deadeye.EditorTools
{
    /// <summary>Records the scripted one-minute showcase (video + game audio) to Video/Deadeye_Gameplay_raw.mp4.</summary>
    [InitializeOnLoad]
    public static class DemoRecorder
    {
        const string Key = "Deadeye.RecordDemo";
        static RecorderController ctrl;

        static DemoRecorder() { EditorApplication.playModeStateChanged += OnPlay; }

        [MenuItem("Deadeye/7. Record showcase video (1 min, with audio)", false, 40)]
        public static void Record()
        {
            if (EditorApplication.isPlaying) return;
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorSceneManager.OpenScene(EnvironmentBuilder.Scenes + "Boot.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        static void OnPlay(PlayModeStateChange s)
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            DemoTour.StartRec = StartRec; DemoTour.StopRec = StopRec;
            DemoTour.Begin();
            EditorApplication.update += Poll;
        }

        static void StartRec()
        {
            var cs = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var m = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            m.name = "Deadeye Showcase"; m.Enabled = true;
            m.EncoderSettings = new CoreEncoderSettings { EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High, Codec = CoreEncoderSettings.OutputCodec.MP4 };
            m.CaptureAudio = true;
            m.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Video"));
            Directory.CreateDirectory(dir);
            m.OutputFile = Path.Combine(dir, "Deadeye_Gameplay_raw").Replace('\\', '/');
            cs.AddRecorderSettings(m);
            cs.SetRecordModeToManual();
            cs.FrameRate = 30f; cs.FrameRatePlayback = FrameRatePlayback.Constant; cs.CapFrameRate = true;
            ctrl = new RecorderController(cs);
            ctrl.PrepareRecording();
            ctrl.StartRecording();
            Debug.Log("[Deadeye] Recording showcase to " + m.OutputFile + ".mp4");
        }

        static void StopRec()
        {
            if (ctrl != null && ctrl.IsRecording()) ctrl.StopRecording();
        }

        static void Poll()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Poll; return; }
            if (!DemoTour.Done) return;
            EditorApplication.update -= Poll;
            Debug.Log("[Deadeye] Showcase recorded: Video/Deadeye_Gameplay_raw.mp4");
            EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        }
    }
}
