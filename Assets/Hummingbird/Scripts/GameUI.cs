using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Builds and updates the game's user interface entirely from code:
/// main menu, countdown, in-game HUD (timer and two nectar bars) and game-over screen.
/// Attach to the same object as the GameManager.
/// </summary>
public class GameUI : MonoBehaviour
{
    public GameManager gameManager;

    // Colours
    private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.6f);
    private static readonly Color PlayerColor = new Color(0.2f, 0.8f, 0.3f);
    private static readonly Color AIColor = new Color(0.9f, 0.3f, 0.5f);
    private static readonly Color ButtonColor = new Color(0.15f, 0.45f, 0.85f);

    private Font font;

    // Screens
    private GameObject menuPanel;
    private GameObject hudPanel;
    private GameObject gameOverPanel;

    // HUD elements
    private Text timerText;
    private Text countdownText;
    private RectTransform playerBarFill;
    private RectTransform aiBarFill;
    private Text playerValueText;
    private Text aiValueText;
    private Text goldenHintText;

    // Menu element
    private Text bestScoreMenuText;

    // Game-over elements
    private Text resultText;
    private Text finalScoreText;

    private void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildUI();
    }

    private void OnEnable()
    {
        if (gameManager != null) gameManager.OnStateChange += Refresh;
    }

    private void OnDisable()
    {
        if (gameManager != null) gameManager.OnStateChange -= Refresh;
    }

    private void Start()
    {
        Refresh();
    }

    // ------------------------------------------------------------------
    // Updating
    // ------------------------------------------------------------------

    /// <summary>Shows the right screen for the current game state.</summary>
    private void Refresh()
    {
        var state = gameManager.State;
        menuPanel.SetActive(state == GameManager.GameState.MainMenu);
        hudPanel.SetActive(state == GameManager.GameState.Preparing || state == GameManager.GameState.Playing);
        gameOverPanel.SetActive(state == GameManager.GameState.Gameover);

        if (state == GameManager.GameState.MainMenu)
        {
            bestScoreMenuText.text = gameManager.BestScore > 0f
                ? $"Your best score: {gameManager.BestScore:0.00}"
                : "No best score yet: play a round!";
        }

        if (state == GameManager.GameState.Gameover)
        {
            resultText.text = gameManager.ResultText();
            finalScoreText.text =
                $"Your nectar: {gameManager.player.NectarObtained:0.00}\n" +
                $"AI nectar: {gameManager.opponent.NectarObtained:0.00}\n" +
                (gameManager.NewBestScore
                    ? "<color=#FFD21A>NEW BEST SCORE!</color>"
                    : $"Best score: {gameManager.BestScore:0.00}");
        }
    }

    private void Update()
    {
        if (!hudPanel.activeSelf) return;

        // Countdown "3, 2, 1, GO"
        bool preparing = gameManager.State == GameManager.GameState.Preparing;
        countdownText.gameObject.SetActive(preparing);
        if (preparing)
        {
            countdownText.text = Mathf.CeilToInt(gameManager.CountdownRemaining).ToString();
        }

        // Golden flower hint (disappears once the golden flower is empty)
        var golden = gameManager.GoldenFlower;
        goldenHintText.gameObject.SetActive(golden != null && golden.HasNectar);

        // Timer as m:ss
        float t = preparing ? gameManager.roundDuration : gameManager.TimeRemaining;
        int seconds = Mathf.CeilToInt(Mathf.Max(t, 0f));
        timerText.text = $"{seconds / 60}:{seconds % 60:00}";

        // Nectar bars: scaled to the leader, so the race is easy to read
        float p = gameManager.player.NectarObtained;
        float ai = gameManager.opponent.NectarObtained;
        float max = Mathf.Max(1f, Mathf.Max(p, ai));
        SetBar(playerBarFill, p / max);
        SetBar(aiBarFill, ai / max);
        playerValueText.text = p.ToString("0.00");
        aiValueText.text = ai.ToString("0.00");
    }

    private static void SetBar(RectTransform fill, float value)
    {
        fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
    }

    // ------------------------------------------------------------------
    // Building
    // ------------------------------------------------------------------

    private void BuildUI()
    {
        // Event system (needed for buttons), using the new Input System
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        // Canvas that scales with screen size
        var canvasGO = new GameObject("GameCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        Transform root = canvasGO.transform;

        // ---------- Main menu ----------
        menuPanel = CreatePanel(root, "MainMenu", Vector2.zero, Vector2.one, PanelColor);
        CreateText(menuPanel.transform, "Hummingbird Nectar Race", 80, new Vector2(0.5f, 0.72f), new Vector2(1400, 120), Color.white, FontStyle.Bold);
        CreateText(menuPanel.transform, "Collect more nectar than the AI hummingbird before time runs out!", 34,
            new Vector2(0.5f, 0.62f), new Vector2(1400, 60), Color.white);
        CreateText(menuPanel.transform, "Move: W/A/S/D   Up/Down: E/C   Turn: Arrow keys   Shift: slow   Hold SPACE: fly to nearest flower", 30,
            new Vector2(0.5f, 0.55f), new Vector2(1400, 60), new Color(0.85f, 0.85f, 0.85f));
        CreateText(menuPanel.transform, "Find the GOLDEN flower: its nectar counts double!", 32,
            new Vector2(0.5f, 0.50f), new Vector2(1400, 50), new Color(1f, 0.82f, 0.1f), FontStyle.Bold);
        bestScoreMenuText = CreateText(menuPanel.transform, "", 32, new Vector2(0.5f, 0.20f), new Vector2(1000, 50), Color.white);
        CreateButton(menuPanel.transform, "Start", new Vector2(0.5f, 0.42f), gameManager.StartGame);
        CreateButton(menuPanel.transform, "Quit", new Vector2(0.5f, 0.32f), gameManager.QuitGame);

        // ---------- HUD ----------
        hudPanel = CreatePanel(root, "HUD", Vector2.zero, Vector2.one, Color.clear);
        timerText = CreateText(hudPanel.transform, "2:00", 64, new Vector2(0.5f, 0.94f), new Vector2(300, 90), Color.white, FontStyle.Bold);
        (playerBarFill, playerValueText) = CreateBar(hudPanel.transform, "You", PlayerColor, new Vector2(0.2f, 0.94f));
        (aiBarFill, aiValueText) = CreateBar(hudPanel.transform, "AI", AIColor, new Vector2(0.8f, 0.94f));
        goldenHintText = CreateText(hudPanel.transform, "Golden flower = 2x nectar!", 30, new Vector2(0.5f, 0.87f), new Vector2(700, 50),
            new Color(1f, 0.82f, 0.1f), FontStyle.Bold);
        countdownText = CreateText(hudPanel.transform, "3", 200, new Vector2(0.5f, 0.55f), new Vector2(400, 260), Color.white, FontStyle.Bold);

        // ---------- Game over ----------
        gameOverPanel = CreatePanel(root, "GameOver", Vector2.zero, Vector2.one, PanelColor);
        resultText = CreateText(gameOverPanel.transform, "You win!", 90, new Vector2(0.5f, 0.68f), new Vector2(1400, 130), Color.white, FontStyle.Bold);
        finalScoreText = CreateText(gameOverPanel.transform, "", 40, new Vector2(0.5f, 0.53f), new Vector2(1200, 170), Color.white);
        CreateButton(gameOverPanel.transform, "Play Again", new Vector2(0.5f, 0.38f), gameManager.StartGame);
        CreateButton(gameOverPanel.transform, "Main Menu", new Vector2(0.5f, 0.28f), gameManager.ReturnToMainMenu);
    }

    private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = color.a > 0f;
        return go;
    }

    private Text CreateText(Transform parent, string content, int size, Vector2 anchor, Vector2 boxSize,
                            Color color, FontStyle style = FontStyle.Normal)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = boxSize;
        var text = go.GetComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }

    private void CreateButton(Transform parent, string label, Vector2 anchor, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject(label + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(360, 80);
        go.GetComponent<Image>().color = ButtonColor;
        go.GetComponent<Button>().onClick.AddListener(onClick);
        CreateText(go.transform, label, 38, new Vector2(0.5f, 0.5f), new Vector2(360, 80), Color.white, FontStyle.Bold);
    }

    private (RectTransform fill, Text value) CreateBar(Transform parent, string label, Color color, Vector2 anchor)
    {
        // Label above the bar
        CreateText(parent, label, 34, anchor + new Vector2(0f, 0.035f), new Vector2(500, 50), color, FontStyle.Bold);

        // Background
        var bg = new GameObject(label + "Bar", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(parent, false);
        var bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = bgRt.anchorMax = anchor;
        bgRt.sizeDelta = new Vector2(500, 36);
        bg.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);

        // Fill (its right edge moves with the score)
        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(bg.transform, false);
        var fillRt = fill.GetComponent<RectTransform>();
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        fill.GetComponent<Image>().color = color;

        // Numeric value next to the bar
        var value = CreateText(bg.transform, "0.00", 28, new Vector2(0.5f, 0.5f), new Vector2(500, 36), Color.white, FontStyle.Bold);
        return (fillRt, value);
    }
}
