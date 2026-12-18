#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEditor.Media;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Editor-only feature demo. Plays one scripted round of the game (menu, countdown,
/// race, result screen), shows a caption for each feature, and records the Game view
/// to an MP4 file with Unity's built-in MediaEncoder.
/// Started by Hummingbird > Record Demo Video; never present in a build.
/// The human bird is driven through DemoInput, i.e. the same key presses a player would use.
/// </summary>
public class DemoRecorder : MonoBehaviour
{
    public string outputPath = "Hummingbird_Demo.mp4";
    public int width = 1920;
    public int height = 1080;
    public int frameRate = 30;
    public Action onFinished;
    public float previousBest;   // the player's real best score, cleared by DemoVideoMenu and always restored at the end

    private const string BestScoreKey = "Hummingbird_BestScore";   // same key as GameManager

    private GameManager gameManager;
    private Text titleText;
    private Text bodyText;
    private Camera shotCamera;
    private Transform shotTarget;
    private Flower shotFlower;
    private bool recording;
    private MediaEncoder encoder;
    private Texture2D frame;
    private int frames;

    private IEnumerator Start()
    {
        gameManager = FindFirstObjectByType<GameManager>();
        BuildCaptionUI();

        Time.captureFramerate = frameRate;   // game time advances exactly 1/30 s per recorded frame
        var attributes = new VideoTrackAttributes
        {
            frameRate = new MediaRational(frameRate),
            width = (uint)width,
            height = (uint)height,
            includeAlpha = false,
            bitRateMode = UnityEditor.VideoBitrateMode.High
        };
        encoder = new MediaEncoder(outputPath, attributes);
        frame = new Texture2D(width, height, TextureFormat.RGBA32, false);
        recording = true;
        StartCoroutine(CaptureFrames());

        // 1. Main menu
        Caption("Hummingbird Nectar Race", "Main menu: title, rules, controls, golden-flower tip and the saved best score");
        yield return new WaitForSeconds(7f);

        // 2. Start and countdown
        Caption("Start", "A 3-2-1 countdown; both birds are frozen until the race begins");
        gameManager.StartGame();
        yield return new WaitUntil(() => gameManager.State == GameManager.GameState.Playing);

        // 3. Keyboard controls
        Caption("Keyboard controls", "W/A/S/D move, E/C up and down, arrow keys turn (scaled down for easier control)");
        yield return HoldKeys(1.6f, Key.RightArrow);
        yield return HoldKeys(1.2f, Key.W);
        yield return HoldKeys(0.6f, Key.E);
        Caption("Braking", "Releasing the movement keys brakes the bird instead of letting it drift");
        yield return new WaitForSeconds(1.5f);
        Caption("Precision mode", "Hold Shift for slow, fine movement and turning near a flower");
        yield return HoldKeys(2.0f, Key.LeftShift, Key.LeftArrow);

        // 4. Flower assist for the rest of the round, with captions for the other features
        DemoInput.Hold(Key.Space);
        StartCoroutine(UnstickWhenBlocked());
        Caption("Flower assist", "Hold Space: the bird turns to the nearest flower with nectar and guides its beak in");
        yield return new WaitForSeconds(10f);
        Caption("Wider beak tolerance", "For the human player, nectar counts within 4 cm of the beak tip (the AI keeps its trained 8 mm)");
        yield return new WaitForSeconds(9f);
        Caption("HUD", "Round timer and live nectar bars for the player and the AI, scaled to the current leader");
        yield return new WaitForSeconds(9f);

        if (gameManager.GoldenFlower != null)
        {
            Caption("Golden flower", "One random flower per round glows gold: its nectar counts double, as the HUD hint says");
            ShowShot(gameManager.GoldenFlower.transform, gameManager.GoldenFlower);
            yield return new WaitForSeconds(4.5f);
            ShowShot(null, null);
            yield return new WaitForSeconds(3f);
        }

        Caption("AI opponent (its own camera)", "The AI hummingbird flies with the PPO model trained for 2.0 million steps (longer-training improvement)");
        ShowAIView(true);
        yield return new WaitForSeconds(7f);
        ShowAIView(false);
        yield return new WaitForSeconds(2f);

        Caption("Race", "Player against AI: the bird with the most nectar when the 2-minute timer ends wins");
        yield return new WaitUntil(() => gameManager.State == GameManager.GameState.Gameover);
        DemoInput.ReleaseAll();

        // 5. Result screen and best score
        Caption("Result screen", "Winner, both scores, and the saved best score (\"NEW BEST SCORE!\" when it is beaten)");
        yield return new WaitForSeconds(7f);
        gameManager.ReturnToMainMenu();
        Caption("Best score", "The best score is saved with PlayerPrefs and shown on the main menu next time");
        yield return new WaitForSeconds(5f);

        // Finish the video
        recording = false;
        yield return null;
        encoder.Dispose();
        Time.captureFramerate = 0;
        // Put the player's real best score back (the demo's score is not theirs)
        if (previousBest > 0f) PlayerPrefs.SetFloat(BestScoreKey, previousBest);
        else PlayerPrefs.DeleteKey(BestScoreKey);
        PlayerPrefs.Save();
        Debug.Log($"[DemoRecorder] Saved {frames} frames ({frames / (float)frameRate:0.0} s) to {outputPath}");
        onFinished?.Invoke();
    }

    /// <summary>
    /// Like a human player: if the bird gains no nectar for 5 s while using the
    /// flower assist (for example blocked by a stem), back away briefly and try again.
    /// </summary>
    private IEnumerator UnstickWhenBlocked()
    {
        HummingbirdAgent player = gameManager.player;
        float lastNectar = player.NectarObtained;
        float lastGain = Time.time;
        while (gameManager.State == GameManager.GameState.Playing)
        {
            if (player.NectarObtained > lastNectar + 0.0001f)
            {
                lastNectar = player.NectarObtained;
                lastGain = Time.time;
            }
            else if (Time.time - lastGain > 7f)
            {
                DemoInput.Release(Key.Space);
                yield return HoldKeys(0.8f, Key.S, Key.E);
                yield return HoldKeys(0.5f, Key.RightArrow);
                if (gameManager.State != GameManager.GameState.Playing) yield break;
                DemoInput.Hold(Key.Space);
                lastGain = Time.time;
            }
            yield return null;
        }
    }

    private IEnumerator HoldKeys(float seconds, params Key[] keys)
    {
        DemoInput.Hold(keys);
        yield return new WaitForSeconds(seconds);
        DemoInput.Release(keys);
    }

    private IEnumerator CaptureFrames()
    {
        var wait = new WaitForEndOfFrame();
        while (recording)
        {
            yield return wait;
            if (!recording) break;
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            if (shot.width == width && shot.height == height)
            {
                frame.SetPixels32(shot.GetPixels32());
            }
            else
            {
                // Game view not at the requested size: scale the capture to fit
                var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(shot, rt);
                var previous = RenderTexture.active;
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
            frame.Apply(false);
            Destroy(shot);
            encoder.AddFrame(frame);
            frames++;
        }
    }

    private void LateUpdate()
    {
        if (shotCamera == null || !shotCamera.enabled || shotTarget == null) return;
        if (shotFlower != null)
        {
            // Look into the flower from in front of its opening
            Vector3 center = shotFlower.FlowerCenterPosition;
            Vector3 eye = center + shotFlower.FlowerUpVector * 0.35f + Vector3.up * 0.15f;
            shotCamera.transform.position = eye;
            shotCamera.transform.LookAt(center);
        }
        else
        {
            // Follow the bird from behind and above
            Vector3 eye = shotTarget.position - shotTarget.forward * 0.7f + Vector3.up * 0.3f;
            shotCamera.transform.position = Vector3.Lerp(shotCamera.transform.position, eye, 0.2f);
            shotCamera.transform.LookAt(shotTarget.position);
        }
    }

    private bool aiCameraWasActive;
    private float aiCameraDepth;
    private RenderTexture aiCameraTarget;

    private void ShowAIView(bool on)
    {
        Camera cam = gameManager.opponent.agentCamera;
        if (cam == null) return;
        if (on)
        {
            aiCameraWasActive = cam.gameObject.activeSelf;
            aiCameraDepth = cam.depth;
            aiCameraTarget = cam.targetTexture;
            cam.gameObject.SetActive(true);
            cam.enabled = true;
            cam.targetTexture = null;
            cam.depth = 100f;
        }
        else
        {
            cam.depth = aiCameraDepth;
            cam.targetTexture = aiCameraTarget;
            cam.gameObject.SetActive(aiCameraWasActive);
        }
    }

    private void ShowShot(Transform target, Flower flower)
    {
        if (shotCamera == null)
        {
            var go = new GameObject("DemoShotCamera");
            shotCamera = go.AddComponent<Camera>();
            shotCamera.depth = 100f;
            shotCamera.nearClipPlane = 0.01f;
            shotCamera.fieldOfView = 60f;
        }
        shotTarget = target;
        shotFlower = flower;
        shotCamera.enabled = target != null;
        if (target != null)
        {
            // Jump straight to the first position
            shotCamera.transform.position = target.position - target.forward * 0.7f + Vector3.up * 0.3f;
            LateUpdate();
        }
    }

    private void Caption(string title, string body)
    {
        titleText.text = title;
        bodyText.text = body;
    }

    private void BuildCaptionUI()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvasGo = new GameObject("DemoCaptions", typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        var band = new GameObject("Band", typeof(RectTransform), typeof(Image));
        band.transform.SetParent(canvasGo.transform, false);
        var bandRect = band.GetComponent<RectTransform>();
        bandRect.anchorMin = new Vector2(0f, 0f);
        bandRect.anchorMax = new Vector2(1f, 0f);
        bandRect.pivot = new Vector2(0.5f, 0f);
        bandRect.sizeDelta = new Vector2(0f, 120f);
        band.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);

        titleText = MakeText(band.transform, font, 36, FontStyle.Bold, new Color(1f, 0.82f, 0.1f), -12f);
        bodyText = MakeText(band.transform, font, 30, FontStyle.Normal, Color.white, -62f);
    }

    private static Text MakeText(Transform parent, Font font, int size, FontStyle style, Color color, float y)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(-80f, 48f);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        return text;
    }

    private void OnDestroy()
    {
        DemoInput.ReleaseAll();
        Time.captureFramerate = 0;
        if (recording && encoder != null)
        {
            recording = false;
            encoder.Dispose();
        }
    }
}
#endif
