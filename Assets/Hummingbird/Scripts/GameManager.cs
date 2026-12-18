using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Runs one round of the mini-game: the player's hummingbird races the
/// trained AI hummingbird to collect the most nectar before time runs out.
/// Game loop: Main menu -> countdown -> playing -> game over -> main menu.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum GameState { MainMenu, Preparing, Playing, Gameover }

    [Tooltip("The hummingbird controlled by the keyboard (Behavior Type = Heuristic Only)")]
    public HummingbirdAgent player;

    [Tooltip("The hummingbird controlled by the trained model (Behavior Type = Inference Only)")]
    public HummingbirdAgent opponent;

    [Tooltip("The island with the flowers")]
    public FlowerArea flowerArea;

    [Tooltip("Length of one round, in seconds")]
    public float roundDuration = 120f;

    [Tooltip("Countdown before the round starts, in seconds")]
    public float countdownDuration = 3f;

    // NEW FEATURE: the player's best score is saved on this computer between sessions
    private const string BestScoreKey = "Hummingbird_BestScore";

    /// <summary>Best player score ever (saved with PlayerPrefs).</summary>
    public float BestScore => PlayerPrefs.GetFloat(BestScoreKey, 0f);

    /// <summary>True if the round that just ended set a new best score.</summary>
    public bool NewBestScore { get; private set; }

    /// <summary>The golden bonus flower of the current round.</summary>
    public Flower GoldenFlower { get; private set; }

    /// <summary>The current state of the game.</summary>
    public GameState State { get; private set; } = GameState.MainMenu;

    /// <summary>Seconds left in the current round.</summary>
    public float TimeRemaining { get; private set; }

    /// <summary>Seconds left in the countdown before the round starts.</summary>
    public float CountdownRemaining { get; private set; }

    /// <summary>Raised whenever the state changes, so the UI can update.</summary>
    public event Action OnStateChange;

    private void Start()
    {
        // Birds wait still while the main menu is shown
        player.FreezeAgent();
        opponent.FreezeAgent();
        SetState(GameState.MainMenu);
    }

    /// <summary>Called by the Start button.</summary>
    public void StartGame()
    {
        if (State == GameState.Preparing || State == GameState.Playing) return;
        StartCoroutine(StartGameRoutine());
    }

    private IEnumerator StartGameRoutine()
    {
        SetState(GameState.Preparing);

        // Fresh flowers and fresh starting positions for both birds
        flowerArea.ResetFlowers();
        GoldenFlower = flowerArea.PickGoldenFlower();
        NewBestScore = false;
        player.OnEpisodeBegin();
        opponent.OnEpisodeBegin();
        player.FreezeAgent();
        opponent.FreezeAgent();

        // Countdown 3, 2, 1
        CountdownRemaining = countdownDuration;
        while (CountdownRemaining > 0f)
        {
            yield return null;
            CountdownRemaining -= Time.deltaTime;
        }

        // Go!
        TimeRemaining = roundDuration;
        player.UnfreezeAgent();
        opponent.UnfreezeAgent();
        SetState(GameState.Playing);
    }

    private void Update()
    {
        if (State != GameState.Playing) return;

        TimeRemaining -= Time.deltaTime;

        // The round ends when time is up or every flower is empty
        bool allFlowersEmpty = flowerArea.Flowers.TrueForAll(f => !f.HasNectar);
        if (TimeRemaining <= 0f || allFlowersEmpty)
        {
            TimeRemaining = Mathf.Max(TimeRemaining, 0f);
            EndGame();
        }
    }

    private void EndGame()
    {
        player.FreezeAgent();
        opponent.FreezeAgent();

        // Save a new best score
        if (player.NectarObtained > BestScore)
        {
            PlayerPrefs.SetFloat(BestScoreKey, player.NectarObtained);
            PlayerPrefs.Save();
            NewBestScore = true;
        }
        SetState(GameState.Gameover);
    }

    /// <summary>Called by the Main Menu button on the game-over screen.</summary>
    public void ReturnToMainMenu()
    {
        StopAllCoroutines();
        player.FreezeAgent();
        opponent.FreezeAgent();
        SetState(GameState.MainMenu);
    }

    /// <summary>Called by the Quit button.</summary>
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>Text describing the winner, for the game-over screen.</summary>
    public string ResultText()
    {
        float p = player.NectarObtained;
        float ai = opponent.NectarObtained;
        if (Mathf.Approximately(p, ai)) return "It's a tie!";
        return p > ai ? "You win!" : "The AI wins!";
    }

    private void SetState(GameState newState)
    {
        State = newState;
        OnStateChange?.Invoke();
    }
}
