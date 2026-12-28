using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelSummaryUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; } = false;

    private static LevelSummaryUI instance;

    private GameObject overlayRoot;
    private CanvasGroup backdropGroup;
    private RectTransform cardRect;

    private TMP_Text headerText;
    private TMP_Text hardcoreBadgeText;
    private TMP_Text timeValueText;
    private TMP_Text newRecordBadgeText;
    private TMP_Text bestValueText;
    private TMP_Text deathsValueText;

    private Button nextButton;
    private Button replayButton;
    private Button menuButton;

    private int activeCompletedBuildIndex = 1;
    private int activeNextBuildIndex = 2;
    private bool activeHasNextLevel = false;
    private bool activeIsHardcore = false;
    private bool isActionLocked = false;
    private Coroutine animateRoutine;

    private const float OpenDuration = 0.22f;

    private static LevelSummaryUI EnsureInstance()
    {
        if (instance != null)
            return instance;

        LevelSummaryUI existing = FindFirstObjectByType<LevelSummaryUI>();
        if (existing != null)
        {
            instance = existing;
            DontDestroyOnLoad(existing.gameObject);
            existing.BuildUI();
            return existing;
        }

        GameObject obj = new GameObject("LevelSummaryUI");
        LevelSummaryUI created = obj.AddComponent<LevelSummaryUI>();
        instance = created;
        DontDestroyOnLoad(obj);
        created.BuildUI();
        return created;
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        BuildUI();
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            IsOpen = false;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (animateRoutine != null)
        {
            StopCoroutine(animateRoutine);
            animateRoutine = null;
        }

        if (overlayRoot != null)
            overlayRoot.SetActive(false);

        IsOpen = false;
        isActionLocked = false;
    }

    void Update()
    {
        if (!IsOpen || isActionLocked || SceneTransitionManager.IsTransitioning)
            return;

        if (activeHasNextLevel && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)))
        {
            OnNextLevelClicked();
            return;
        }

        if (!activeIsHardcore && Input.GetKeyDown(KeyCode.R))
        {
            OnReplayClicked();
        }
    }

    public static void Show(
        int completedBuildIndex,
        int nextBuildIndex,
        bool hasNextLevel,
        float runTime,
        float bestTime,
        bool isNewRecord,
        int deaths,
        bool isHardcore)
    {
        if (IsOpen)
            return;

        LevelSummaryUI ui = EnsureInstance();
        ui.Display(completedBuildIndex, nextBuildIndex, hasNextLevel, runTime, bestTime, isNewRecord, deaths, isHardcore);
    }

    private void Display(
        int completedBuildIndex,
        int nextBuildIndex,
        bool hasNextLevel,
        float runTime,
        float bestTime,
        bool isNewRecord,
        int deaths,
        bool isHardcore)
    {
        BuildUI();

        activeCompletedBuildIndex = completedBuildIndex;
        activeNextBuildIndex = nextBuildIndex;
        activeHasNextLevel = hasNextLevel;
        activeIsHardcore = isHardcore;
        isActionLocked = false;

        IsOpen = true;
        Time.timeScale = 0f;

        if (headerText != null)
            headerText.text = $"LEVEL {completedBuildIndex} CLEAR!";

        if (hardcoreBadgeText != null)
            hardcoreBadgeText.gameObject.SetActive(isHardcore);

        if (timeValueText != null)
            timeValueText.text = LevelRunTracker.FormatTime(runTime);

        if (newRecordBadgeText != null)
            newRecordBadgeText.gameObject.SetActive(isNewRecord);

        if (bestValueText != null)
            bestValueText.text = bestTime >= 0f ? LevelRunTracker.FormatTime(bestTime) : LevelRunTracker.FormatTime(runTime);

        if (deathsValueText != null)
            deathsValueText.text = deaths.ToString();

        if (nextButton != null)
            nextButton.gameObject.SetActive(hasNextLevel);

        // Hide Replay in Hardcore mode so Hardcore remains a continuous 1-life run from Level 1
        if (replayButton != null)
            replayButton.gameObject.SetActive(!isHardcore);

        if (menuButton != null)
            menuButton.gameObject.SetActive(true);

        overlayRoot.SetActive(true);

        if (animateRoutine != null)
            StopCoroutine(animateRoutine);

        animateRoutine = StartCoroutine(AnimateOpenRoutine());
    }

    private IEnumerator AnimateOpenRoutine()
    {
        backdropGroup.alpha = 0f;
        backdropGroup.interactable = false;
        backdropGroup.blocksRaycasts = true;

        Vector3 startScale = Vector3.one * 0.85f;
        cardRect.localScale = startScale;

        float elapsed = 0f;
        while (elapsed < OpenDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / OpenDuration);

            // EaseOutBack curve matching UIPanelAnimator
            float c1 = 1.70158f;
            float c3 = c1 + 1f;
            float scaleT = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);

            backdropGroup.alpha = t;
            cardRect.localScale = Vector3.LerpUnclamped(startScale, Vector3.one, scaleT);

            yield return null;
        }

        backdropGroup.alpha = 1f;
        cardRect.localScale = Vector3.one;
        backdropGroup.interactable = true;
        animateRoutine = null;
    }

    private void OnNextLevelClicked()
    {
        if (isActionLocked || SceneTransitionManager.IsTransitioning)
            return;

        isActionLocked = true;
        if (backdropGroup != null) backdropGroup.interactable = false;

        LevelRunTracker.ResetRunForExplicitRestart();
        SceneTransitionManager.LoadScene(activeNextBuildIndex);
    }

    private void OnReplayClicked()
    {
        if (isActionLocked || SceneTransitionManager.IsTransitioning)
            return;

        isActionLocked = true;
        if (backdropGroup != null) backdropGroup.interactable = false;

        LevelRunTracker.ResetRunForExplicitRestart();
        SceneTransitionManager.LoadScene(activeCompletedBuildIndex);
    }

    private void OnMainMenuClicked()
    {
        if (isActionLocked || SceneTransitionManager.IsTransitioning)
            return;

        isActionLocked = true;
        if (backdropGroup != null) backdropGroup.interactable = false;

        HardcoreMode.IsHardcoreActive = false;
        LevelRunTracker.ResetRunForExplicitRestart();
        SceneTransitionManager.LoadScene(0);
    }

    private void BuildUI()
    {
        if (overlayRoot != null)
            return;

        GameObject canvasObj = new GameObject("LevelSummaryCanvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // Full-screen translucent dark backdrop
        overlayRoot = new GameObject("SummaryOverlay");
        overlayRoot.transform.SetParent(canvasObj.transform, false);
        RectTransform overlayRect = overlayRoot.AddComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image backdropImg = overlayRoot.AddComponent<Image>();
        backdropImg.color = new Color(0.02f, 0.03f, 0.06f, 0.48f);
        backdropImg.raycastTarget = true;

        backdropGroup = overlayRoot.AddComponent<CanvasGroup>();
        backdropGroup.alpha = 0f;
        backdropGroup.interactable = false;
        backdropGroup.blocksRaycasts = true;

        // Centered Summary Card (nudged upward so the dancing player stays clearly visible below)
        GameObject cardObj = new GameObject("SummaryCard");
        cardObj.transform.SetParent(overlayRoot.transform, false);
        cardRect = cardObj.AddComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = new Vector2(0f, 125f);
        cardRect.sizeDelta = new Vector2(600f, 440f);

        Image cardBg = cardObj.AddComponent<Image>();
        cardBg.color = new Color(0.08f, 0.10f, 0.16f, 0.88f);
        cardBg.raycastTarget = true;

        // Cyan top accent bar
        GameObject accentObj = new GameObject("AccentBar");
        accentObj.transform.SetParent(cardObj.transform, false);
        RectTransform accentRect = accentObj.AddComponent<RectTransform>();
        accentRect.anchorMin = new Vector2(0f, 1f);
        accentRect.anchorMax = new Vector2(1f, 1f);
        accentRect.pivot = new Vector2(0.5f, 1f);
        accentRect.anchoredPosition = Vector2.zero;
        accentRect.sizeDelta = new Vector2(0f, 6f);
        Image accentImg = accentObj.AddComponent<Image>();
        accentImg.color = new Color(0.35f, 0.92f, 1f, 1f);
        accentImg.raycastTarget = false;

        // Header
        headerText = CreateLabel(
            cardObj.transform,
            "HeaderText",
            "LEVEL 1 CLEAR!",
            42f,
            FontStyles.Bold,
            Color.white,
            new Vector2(0f, 150f),
            new Vector2(540f, 56f));

        // Hardcore badge
        hardcoreBadgeText = CreateLabel(
            cardObj.transform,
            "HardcoreBadge",
            "HARDCORE",
            18f,
            FontStyles.Bold,
            new Color(1f, 0.33f, 0.33f, 1f),
            new Vector2(0f, 108f),
            new Vector2(260f, 28f));

        // Stats rows
        CreateStatRow(cardObj.transform, "TIME", new Vector2(0f, 42f), out timeValueText, out newRecordBadgeText, true);
        CreateStatRow(cardObj.transform, "BEST", new Vector2(0f, -18f), out bestValueText, out _, false);
        CreateStatRow(cardObj.transform, "DEATHS", new Vector2(0f, -78f), out deathsValueText, out _, false);

        // Button Row
        GameObject btnRowObj = new GameObject("ButtonRow");
        btnRowObj.transform.SetParent(cardObj.transform, false);
        RectTransform rowRect = btnRowObj.AddComponent<RectTransform>();
        rowRect.anchorMin = new Vector2(0.5f, 0.5f);
        rowRect.anchorMax = new Vector2(0.5f, 0.5f);
        rowRect.pivot = new Vector2(0.5f, 0.5f);
        rowRect.anchoredPosition = new Vector2(0f, -155f);
        rowRect.sizeDelta = new Vector2(540f, 64f);

        HorizontalLayoutGroup layout = btnRowObj.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        nextButton = CreateButton(btnRowObj.transform, "NextLevelButton", "NEXT LEVEL", new Color(0.18f, 0.62f, 0.78f, 1f), OnNextLevelClicked);
        replayButton = CreateButton(btnRowObj.transform, "ReplayButton", "REPLAY [R]", new Color(0.22f, 0.28f, 0.40f, 1f), OnReplayClicked);
        menuButton = CreateButton(btnRowObj.transform, "MainMenuButton", "MAIN MENU", new Color(0.22f, 0.22f, 0.28f, 1f), OnMainMenuClicked);

        overlayRoot.SetActive(false);
    }

    private void CreateStatRow(
        Transform parent,
        string label,
        Vector2 anchoredPos,
        out TMP_Text valueText,
        out TMP_Text recordBadge,
        bool includeRecordBadge)
    {
        GameObject rowObj = new GameObject($"Row_{label}");
        rowObj.transform.SetParent(parent, false);
        RectTransform rowRect = rowObj.AddComponent<RectTransform>();
        rowRect.anchorMin = new Vector2(0.5f, 0.5f);
        rowRect.anchorMax = new Vector2(0.5f, 0.5f);
        rowRect.pivot = new Vector2(0.5f, 0.5f);
        rowRect.anchoredPosition = anchoredPos;
        rowRect.sizeDelta = new Vector2(460f, 44f);

        Image rowBg = rowObj.AddComponent<Image>();
        rowBg.color = new Color(0.12f, 0.15f, 0.23f, 0.85f);
        rowBg.raycastTarget = false;

        TMP_Text nameLabel = CreateLabel(
            rowObj.transform,
            "Label",
            label,
            20f,
            FontStyles.Bold,
            new Color(0.68f, 0.78f, 0.90f, 1f),
            new Vector2(-130f, 0f),
            new Vector2(160f, 36f));
        nameLabel.alignment = TextAlignmentOptions.Left;

        valueText = CreateLabel(
            rowObj.transform,
            "Value",
            "00:00.00",
            24f,
            FontStyles.Bold,
            Color.white,
            new Vector2(120f, 0f),
            new Vector2(180f, 36f));
        valueText.alignment = TextAlignmentOptions.Right;

        if (includeRecordBadge)
        {
            recordBadge = CreateLabel(
                rowObj.transform,
                "NewRecordBadge",
                "NEW RECORD!",
                15f,
                FontStyles.Bold,
                new Color(1f, 0.84f, 0.35f, 1f),
                new Vector2(-12f, 0f),
                new Vector2(150f, 28f));
            recordBadge.alignment = TextAlignmentOptions.Center;
            recordBadge.gameObject.SetActive(false);
        }
        else
        {
            recordBadge = null;
        }
    }

    private Button CreateButton(Transform parent, string objName, string text, Color bgColor, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject(objName);
        btnObj.transform.SetParent(parent, false);

        RectTransform btnRect = btnObj.AddComponent<RectTransform>();
        btnRect.sizeDelta = new Vector2(164f, 54f);

        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = bgColor;
        btnImg.raycastTarget = true;

        Button btn = btnObj.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.selectedColor = Color.white;
        btn.colors = colors;
        btn.onClick.AddListener(onClick);

        btnObj.AddComponent<UIButtonEffect>();

        TMP_Text label = CreateLabel(
            btnObj.transform,
            "Text",
            text,
            19f,
            FontStyles.Bold,
            Color.white,
            Vector2.zero,
            new Vector2(156f, 46f));
        label.raycastTarget = false;

        return btn;
    }

    private static TMP_Text CreateLabel(
        Transform parent,
        string objName,
        string content,
        float fontSize,
        FontStyles style,
        Color color,
        Vector2 anchoredPos,
        Vector2 sizeDelta)
    {
        GameObject textObj = new GameObject(objName);
        textObj.transform.SetParent(parent, false);

        RectTransform rect = textObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null)
            tmp.font = TMP_Settings.defaultFontAsset;

        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }
}
