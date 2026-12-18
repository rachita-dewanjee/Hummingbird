using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Editor helper: adds the menu item "Hummingbird > Build Training Environment".
/// Builds the Training scene as a standalone Windows program, so training can
/// run in the background (python + this .exe) while the Unity Editor stays free.
/// </summary>
public static class TrainingBuildMenu
{
    private const string TrainingScene = "Assets/Hummingbird/Scenes/Training.unity";
    private const string OutputPath = "D:/VR 806/ml-agents/envs/HummingbirdTraining/HummingbirdTraining.exe";

    [MenuItem("Hummingbird/Build Training Environment")]
    private static void BuildTrainingEnvironment()
    {
        var options = new BuildPlayerOptions
        {
            scenes = new[] { TrainingScene },
            locationPathName = OutputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"Training environment built: {OutputPath} ({report.summary.totalTime.TotalSeconds:0} s)");
        }
        else
        {
            Debug.LogError("Training build failed: " + report.summary.result);
        }
    }
}
