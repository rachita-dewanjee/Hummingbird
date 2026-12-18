using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Hummingbird > Record Demo Video: opens the game scene, enters Play mode and lets
/// DemoRecorder play and record one captioned round to Hummingbird_Demo.mp4
/// (saved next to the project folder).
/// Command line: Unity.exe -projectPath ... -executeMethod DemoVideoMenu.RecordFromCommandLine
/// (Unity then quits when the video is finished).
/// </summary>
[InitializeOnLoad]
public static class DemoVideoMenu
{
    private const string ScenePath = "Assets/Hummingbird/Scenes/FlowerIsland.unity";
    private const string StartFlag = "Hummingbird.DemoVideo.Start";
    private const string ExitFlag = "Hummingbird.DemoVideo.Exit";
    private const string PreviousBestKey = "Hummingbird.DemoVideo.PreviousBest";
    private const string BestScoreKey = "Hummingbird_BestScore";   // same key as GameManager

    static DemoVideoMenu()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    public static string OutputPath =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Hummingbird_Demo.mp4"));

    [MenuItem("Hummingbird/Record Demo Video")]
    public static void Record() => Begin(false);

    public static void RecordFromCommandLine() => Begin(true);

    private static void Begin(bool quitWhenDone)
    {
        if (EditorApplication.isPlaying) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);

        PlayModeWindow.SetViewType(PlayModeWindow.PlayModeViewTypes.GameView);
        PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "Demo 1080p");

        // Start the demo with no best score, so the menu and the result screen agree;
        // DemoRecorder puts the real best score back afterwards
        SessionState.SetFloat(PreviousBestKey, PlayerPrefs.GetFloat(BestScoreKey, 0f));
        PlayerPrefs.DeleteKey(BestScoreKey);
        PlayerPrefs.Save();

        SessionState.SetBool(StartFlag, true);
        SessionState.SetBool(ExitFlag, quitWhenDone);
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(StartFlag, false))
        {
            SessionState.SetBool(StartFlag, false);
            var recorder = new GameObject("DemoRecorder").AddComponent<DemoRecorder>();
            recorder.outputPath = OutputPath;
            recorder.previousBest = SessionState.GetFloat(PreviousBestKey, 0f);
            recorder.onFinished = () => EditorApplication.ExitPlaymode();
            Debug.Log("[DemoRecorder] Recording to " + OutputPath);
        }
        else if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitFlag, false))
        {
            SessionState.SetBool(ExitFlag, false);
            EditorApplication.Exit(0);
        }
    }
}
