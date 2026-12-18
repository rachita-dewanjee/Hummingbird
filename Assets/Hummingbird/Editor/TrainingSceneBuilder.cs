using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor helper: adds the menu item "Hummingbird > Create Training Scene".
/// It builds a scene with several copies of the FloatingIsland (each with its
/// own hummingbird agent), so training collects experience in parallel.
/// </summary>
public static class TrainingSceneBuilder
{
    private const string IslandPrefabPath = "Assets/Hummingbird/Prefabs/FloatingIsland.prefab";
    private const string ScenePath = "Assets/Hummingbird/Scenes/Training.unity";

    // Islands in a grid; 40 m apart so they never interact
    private const int GridSize = 2;          // 2 x 2 = 4 training areas
    private const float Spacing = 40f;

    [MenuItem("Hummingbird/Create Training Scene")]
    private static void CreateTrainingScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        GameObject islandPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IslandPrefabPath);
        if (islandPrefab == null)
        {
            Debug.LogError("FloatingIsland prefab not found at " + IslandPrefabPath);
            return;
        }

        // New scene with the default camera and directional light
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        int index = 0;
        for (int x = 0; x < GridSize; x++)
        {
            for (int z = 0; z < GridSize; z++)
            {
                var island = (GameObject)PrefabUtility.InstantiatePrefab(islandPrefab);
                island.transform.position = new Vector3(x * Spacing, 0f, z * Spacing);
                island.name = $"FloatingIsland ({index++})";
            }
        }

        // Point the main camera at the first island so you can watch it
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 6f, -10f);
            cam.transform.rotation = Quaternion.Euler(25f, 0f, 0f);
        }

        if (!AssetDatabase.IsValidFolder("Assets/Hummingbird/Scenes"))
        {
            AssetDatabase.CreateFolder("Assets/Hummingbird", "Scenes");
        }

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"Training scene created with {index} islands: {ScenePath}");
    }
}
