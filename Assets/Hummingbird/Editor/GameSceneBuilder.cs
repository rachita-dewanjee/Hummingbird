using Unity.InferenceEngine;
using Unity.MLAgents.Policies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor helper: adds the menu item "Hummingbird > Create Game Scene".
/// Builds the FlowerIsland game scene: one island, a keyboard-controlled
/// player bird, an AI bird driven by the trained model, and the game manager + UI.
/// </summary>
public static class GameSceneBuilder
{
    private const string IslandPrefabPath = "Assets/Hummingbird/Prefabs/FloatingIsland.prefab";
    private const string BirdPrefabPath = "Assets/Hummingbird/Prefabs/Hummingbird.prefab";
    private const string ModelPath = "Assets/Hummingbird/NNModel/Hummingbird.onnx";
    private const string ScenePath = "Assets/Hummingbird/Scenes/FlowerIsland.unity";

    [MenuItem("Hummingbird/Create Game Scene")]
    private static void CreateGameScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var islandPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IslandPrefabPath);
        var birdPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BirdPrefabPath);
        var model = AssetDatabase.LoadAssetAtPath<ModelAsset>(ModelPath);
        if (islandPrefab == null || birdPrefab == null)
        {
            Debug.LogError("Island or Hummingbird prefab not found.");
            return;
        }
        if (model == null)
        {
            Debug.LogWarning("Trained model not found at " + ModelPath +
                             ". The AI bird will have no brain until you assign a model in its Behavior Parameters.");
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // The player's view comes from the bird's own camera, so remove the default camera
        var defaultCamera = Camera.main;
        if (defaultCamera != null) Object.DestroyImmediate(defaultCamera.gameObject);

        // Island (it already contains one hummingbird: that one becomes the player)
        var island = (GameObject)PrefabUtility.InstantiatePrefab(islandPrefab);
        island.name = "FloatingIsland";
        var flowerArea = island.GetComponent<FlowerArea>();

        var player = island.GetComponentInChildren<HummingbirdAgent>(true);
        player.name = "PlayerHummingbird";
        ConfigureBird(player, BehaviorType.HeuristicOnly, null);
        player.agentCamera.gameObject.SetActive(true);
        PrefabUtility.RecordPrefabInstancePropertyModifications(player.agentCamera.gameObject);

        // AI opponent: a second hummingbird on the same island
        var aiObject = (GameObject)PrefabUtility.InstantiatePrefab(birdPrefab, island.transform);
        aiObject.name = "AIHummingbird";
        aiObject.transform.localPosition = player.transform.localPosition + new Vector3(1f, 0f, 0f);
        var ai = aiObject.GetComponent<HummingbirdAgent>();
        ConfigureBird(ai, BehaviorType.InferenceOnly, model);

        // Game manager and UI
        var managerObject = new GameObject("GameManager");
        var manager = managerObject.AddComponent<GameManager>();
        manager.player = player;
        manager.opponent = ai;
        manager.flowerArea = flowerArea;
        var ui = managerObject.AddComponent<GameUI>();
        ui.gameManager = manager;

        if (!AssetDatabase.IsValidFolder("Assets/Hummingbird/Scenes"))
        {
            AssetDatabase.CreateFolder("Assets/Hummingbird", "Scenes");
        }
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("Game scene created: " + ScenePath);
    }

    private static void ConfigureBird(HummingbirdAgent agent, BehaviorType behaviorType, ModelAsset model)
    {
        agent.trainingMode = false;
        agent.MaxStep = 0;

        PrefabUtility.RecordPrefabInstancePropertyModifications(agent);

        // Set the behaviour type and model through SerializedObject, so the
        // values are stored as prefab overrides and saved with the scene
        var parameters = agent.GetComponent<BehaviorParameters>();
        var serialized = new SerializedObject(parameters);
        serialized.FindProperty("m_BehaviorType").intValue = (int)behaviorType;
        if (model != null) serialized.FindProperty("m_Model").objectReferenceValue = model;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
