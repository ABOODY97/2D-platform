using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelRunTracker : MonoBehaviour
{
    public static LevelRunTracker Instance { get; private set; }

    public static float ElapsedTime => Instance != null ? Instance.elapsedTime : 0f;
    public static int DeathCount => Instance != null ? Instance.deathCount : 0;
    public static bool IsTimerRunning => Instance != null && Instance.isTimerRunning;

    private float elapsedTime = 0f;
    private int deathCount = 0;
    private int trackedBuildIndex = -1;
    private bool pendingExplicitReset = false;
    private bool isPausedForVictory = false;
    private bool isTimerRunning = false;
    private bool hasHandledInitialScene = false;
    private float currentBestTime = -1f;

    private PlayerHealth cachedPlayerHealth;

    private GameObject hudCanvasObj;
    private GameObject hudPillObj;
    private TMP_Text mainText;
    private TMP_Text bestText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        EnsureInstance();
    }

    private static LevelRunTracker EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        LevelRunTracker existing = FindFirstObjectByType<LevelRunTracker>();
        if (existing != null)
        {
            Instance = existing;
            DontDestroyOnLoad(existing.gameObject);
            return existing;
        }

        GameObject obj = new GameObject("LevelRunTracker");
        LevelRunTracker created = obj.AddComponent<LevelRunTracker>();
        Instance = created;
        DontDestroyOnLoad(obj);
        return created;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildHud();
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        if (!hasHandledInitialScene)
        {
            HandleSceneChanged(SceneManager.GetActiveScene());
        }
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        HandleSceneChanged(scene);
    }

    private void HandleSceneChanged(Scene scene)
    {
        hasHandledInitialScene = true;
        BuildHud();

        if (scene.buildIndex <= 0)
        {
            elapsedTime = 0f;
            deathCount = 0;
            trackedBuildIndex = 0;
            pendingExplicitReset = false;
            isPausedForVictory = false;
            isTimerRunning = false;
            currentBestTime = -1f;
            cachedPlayerHealth = null;
            SetHudVisible(false);
            return;
        }

        // Reset on explicit restart/replay/main menu/hardcore reset or when switching to a different level.
        // Keep elapsedTime and deathCount when the same gameplay scene reloads from a normal death.
        if (pendingExplicitReset || trackedBuildIndex != scene.buildIndex)
        {
            elapsedTime = 0f;
            deathCount = 0;
        }

        pendingExplicitReset = false;
        isPausedForVictory = false;
        trackedBuildIndex = scene.buildIndex;
        cachedPlayerHealth = FindFirstObjectByType<PlayerHealth>();
        currentBestTime = GetBestTime(scene.buildIndex, HardcoreMode.IsHardcoreActive);

        RefreshHud();
    }

    void Update()
    {
        if (trackedBuildIndex <= 0)
        {
            isTimerRunning = false;
            SetHudVisible(false);
            return;
        }

        bool playerDead = cachedPlayerHealth != null && cachedPlayerHealth.IsDead;
        bool shouldPause = PauseMenu.IsPaused
                           || SceneTransitionManager.IsTransitioning
                           || LevelSummaryUI.IsOpen
                           || isPausedForVictory
                           || playerDead;

        isTimerRunning = !shouldPause;

        if (isTimerRunning)
        {
            elapsedTime += Time.deltaTime;
        }

        bool showHud = trackedBuildIndex > 0 && !LevelSummaryUI.IsOpen;
        SetHudVisible(showHud);

        if (showHud)
        {
            RefreshHudText();
        }
    }

    public static void NotifyPlayerDeath()
    {
        LevelRunTracker tracker = EnsureInstance();
        tracker.deathCount++;
        tracker.RefreshHudText();
    }

    public static void PauseForVictory()
    {
        LevelRunTracker tracker = EnsureInstance();
        tracker.isPausedForVictory = true;
        tracker.isTimerRunning = false;
    }

    public static void ResetRunForExplicitRestart()
    {
        LevelRunTracker tracker = EnsureInstance();
        tracker.pendingExplicitReset = true;
        tracker.isPausedForVictory = false;
        tracker.elapsedTime = 0f;
        tracker.deathCount = 0;
        tracker.isTimerRunning = false;
        LevelStarManager.ResetRunStars();
    }

    public static string GetBestTimeKey(int buildIndex, bool isHardcore)
    {
        return isHardcore
            ? $"BestTime_Hardcore_L{buildIndex}"
            : $"BestTime_Normal_L{buildIndex}";
    }

    public static float GetBestTime(int buildIndex, bool isHardcore)
    {
        string key = GetBestTimeKey(buildIndex, isHardcore);
        return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : -1f;
    }

    public static void RecordLevelCompletion(int buildIndex, bool isHardcore, out float previousBest, out bool isNewRecord)
    {
        LevelRunTracker tracker = EnsureInstance();
        string key = GetBestTimeKey(buildIndex, isHardcore);
        previousBest = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : -1f;

        float runTime = tracker.elapsedTime;
        isNewRecord = previousBest < 0f || runTime < previousBest;

        if (isNewRecord)
        {
            PlayerPrefs.SetFloat(key, runTime);
            PlayerPrefs.Save();
            tracker.currentBestTime = runTime;
        }
        else
        {
            tracker.currentBestTime = previousBest;
        }
    }

    public static string FormatTime(float seconds)
    {
        float clamped = Mathf.Max(0f, seconds);
        int minutes = Mathf.FloorToInt(clamped / 60f);
        int secs = Mathf.FloorToInt(clamped % 60f);
        int centiseconds = Mathf.FloorToInt((clamped * 100f) % 100f);
        return $"{minutes:00}:{secs:00}.{centiseconds:00}";
    }

    private void BuildHud()
    {
        if (hudCanvasObj != null)
            return;

        hudCanvasObj = new GameObject("SpeedrunHudCanvas");
        hudCanvasObj.transform.SetParent(transform, false);

        Canvas canvas = hudCanvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = hudCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Dark translucent pill anchored at top-center (clear of top-right PauseButton and edge Heart/Skill HUDs)
        hudPillObj = new GameObject("SpeedrunHudPill");
        hudPillObj.transform.SetParent(hudCanvasObj.transform, false);

        RectTransform pillRect = hudPillObj.AddComponent<RectTransform>();
        pillRect.anchorMin = new Vector2(0.5f, 1f);
        pillRect.anchorMax = new Vector2(0.5f, 1f);
        pillRect.pivot = new Vector2(0.5f, 1f);
        pillRect.anchoredPosition = new Vector2(0f, -14f);
        pillRect.sizeDelta = new Vector2(560f, 66f);

        Image pillBg = hudPillObj.AddComponent<Image>();
        pillBg.color = new Color(0.06f, 0.08f, 0.13f, 0.78f);
        pillBg.raycastTarget = false;

        // Subtle cyan top accent stripe
        GameObject accentObj = new GameObject("TopAccent");
        accentObj.transform.SetParent(hudPillObj.transform, false);
        RectTransform accentRect = accentObj.AddComponent<RectTransform>();
        accentRect.anchorMin = new Vector2(0f, 1f);
        accentRect.anchorMax = new Vector2(1f, 1f);
        accentRect.pivot = new Vector2(0.5f, 1f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(0f, 2f);
        Image accentImg = accentObj.AddComponent<Image>();
        accentImg.color = new Color(0.35f, 0.9f, 1f, 0.9f);
        accentImg.raycastTarget = false;

        // Main timer & deaths row
        GameObject mainObj = new GameObject("MainText");
        mainObj.transform.SetParent(hudPillObj.transform, false);
        RectTransform mainRect = mainObj.AddComponent<RectTransform>();
        mainRect.anchorMin = new Vector2(0f, 0.38f);
        mainRect.anchorMax = new Vector2(1f, 1f);
        mainRect.offsetMin = new Vector2(12f, 0f);
        mainRect.offsetMax = new Vector2(-12f, -2f);

        TextMeshProUGUI mainTmp = mainObj.AddComponent<TextMeshProUGUI>();
        ApplyDefaultFont(mainTmp);
        mainTmp.fontSize = 24f;
        mainTmp.fontStyle = FontStyles.Bold;
        mainTmp.alignment = TextAlignmentOptions.Center;
        mainTmp.color = Color.white;
        mainTmp.raycastTarget = false;
        mainText = mainTmp;

        // Best time row
        GameObject bestObj = new GameObject("BestText");
        bestObj.transform.SetParent(hudPillObj.transform, false);
        RectTransform bestRect = bestObj.AddComponent<RectTransform>();
        bestRect.anchorMin = new Vector2(0f, 0f);
        bestRect.anchorMax = new Vector2(1f, 0.42f);
        bestRect.offsetMin = new Vector2(12f, 2f);
        bestRect.offsetMax = new Vector2(-12f, 0f);

        TextMeshProUGUI bestTmp = bestObj.AddComponent<TextMeshProUGUI>();
        ApplyDefaultFont(bestTmp);
        bestTmp.fontSize = 15f;
        bestTmp.alignment = TextAlignmentOptions.Center;
        bestTmp.color = new Color(0.75f, 0.85f, 0.95f, 0.9f);
        bestTmp.raycastTarget = false;
        bestText = bestTmp;

        hudPillObj.SetActive(false);
    }

    private void RefreshHud()
    {
        bool show = trackedBuildIndex > 0 && !LevelSummaryUI.IsOpen;
        SetHudVisible(show);
        if (show)
        {
            RefreshHudText();
        }
    }

    private void RefreshHudText()
    {
        if (mainText == null || bestText == null)
            return;

        string hardcoreTag = HardcoreMode.IsHardcoreActive ? "  <color=#FF5555>HARDCORE</color>" : string.Empty;
        string starsTag = $"  <color=#FFD740>\u2605 {LevelStarManager.CollectedCount}/3</color>";
        mainText.text = $"{FormatTime(elapsedTime)}  |  Deaths: {deathCount}{starsTag}{hardcoreTag}";

        if (currentBestTime >= 0f)
        {
            bestText.gameObject.SetActive(true);
            bestText.text = $"BEST: {FormatTime(currentBestTime)}";
        }
        else
        {
            bestText.gameObject.SetActive(false);
        }
    }

    private void SetHudVisible(bool visible)
    {
        if (hudPillObj != null && hudPillObj.activeSelf != visible)
        {
            hudPillObj.SetActive(visible);
        }
    }

    private static void ApplyDefaultFont(TMP_Text label)
    {
        if (label != null && TMP_Settings.defaultFontAsset != null)
        {
            label.font = TMP_Settings.defaultFontAsset;
        }
    }
}
