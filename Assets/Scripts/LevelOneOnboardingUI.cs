using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelOneOnboardingUI : MonoBehaviour
{
    private static LevelOneOnboardingUI instance;

    private bool isActiveOnLevel1 = false;
    private bool completedThisSession = false;
    private bool isStompHintActive = false;
    private int currentStep = 0;
    private bool hasMoved = false;
    private bool hasJumped = false;
    private float step2Timer = 0f;
    private bool isTransitioningStep = false;
    private bool hasHandledInitialScene = false;

    private GameObject canvasObj;
    private GameObject pillRoot;
    private CanvasGroup pillGroup;
    private TMP_Text hintText;
    private Coroutine transitionRoutine;

    private const float Step2AutoFadeSeconds = 8f;
    private const float FadeDuration = 0.25f;
    private const string StompHintText = "Stomp on an enemy's head to defeat it!";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (instance != null)
            return;

        LevelOneOnboardingUI existing = FindFirstObjectByType<LevelOneOnboardingUI>();
        if (existing != null)
        {
            instance = existing;
            DontDestroyOnLoad(existing.gameObject);
            return;
        }

        GameObject obj = new GameObject("LevelOneOnboardingUI");
        LevelOneOnboardingUI created = obj.AddComponent<LevelOneOnboardingUI>();
        instance = created;
        DontDestroyOnLoad(obj);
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

    void Start()
    {
        if (!hasHandledInitialScene)
        {
            HandleSceneChanged(SceneManager.GetActiveScene());
        }
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        HandleSceneChanged(scene);
    }

    private void HandleSceneChanged(Scene scene)
    {
        hasHandledInitialScene = true;
        BuildUI();

        if (transitionRoutine != null)
        {
            StopCoroutine(transitionRoutine);
            transitionRoutine = null;
            isTransitioningStep = false;
        }

        isStompHintActive = false;

        if (scene.buildIndex == 0)
        {
            // Reset onboarding hints when returning to MainMenu
            completedThisSession = false;
            currentStep = 0;
            hasMoved = false;
            hasJumped = false;
            step2Timer = 0f;
            isActiveOnLevel1 = false;
            SetPillVisible(false);
            return;
        }

        isActiveOnLevel1 = (scene.buildIndex == 1);

        if (!isActiveOnLevel1 || completedThisSession)
        {
            SetPillVisible(false);
            return;
        }

        UpdateStepText(currentStep);
        if (pillGroup != null) pillGroup.alpha = 1f;
        SetPillVisible(true);
    }

    public static void SetStompHintActive(bool active)
    {
        if (instance == null || !instance.isActiveOnLevel1)
            return;

        if (instance.isStompHintActive == active)
            return;

        instance.isStompHintActive = active;

        if (instance.transitionRoutine != null)
        {
            instance.StopCoroutine(instance.transitionRoutine);
            instance.transitionRoutine = null;
            instance.isTransitioningStep = false;
        }

        if (active)
        {
            instance.transitionRoutine = instance.StartCoroutine(instance.ShowStompHintRoutine());
        }
        else
        {
            instance.transitionRoutine = instance.StartCoroutine(instance.RestoreAfterStompRoutine());
        }
    }

    void Update()
    {
        if (!isActiveOnLevel1 || (completedThisSession && !isStompHintActive))
        {
            SetPillVisible(false);
            return;
        }

        if (PauseMenu.IsPaused || LevelSummaryUI.IsOpen || SceneTransitionManager.IsTransitioning || LevelFinish.IsVictorySequenceActive)
        {
            SetPillVisible(false);
            return;
        }

        SetPillVisible(true);

        if (isTransitioningStep || isStompHintActive)
            return;

        if (currentStep == 0)
        {
            if (Mathf.Abs(Input.GetAxisRaw("Horizontal")) > 0.1f)
                hasMoved = true;

            if (Input.GetButtonDown("Jump"))
                hasJumped = true;

            if (hasMoved && hasJumped)
            {
                AdvanceToStep(1);
            }
        }
        else if (currentStep == 1)
        {
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            {
                step2Timer = 0f;
                AdvanceToStep(2);
            }
        }
        else if (currentStep == 2)
        {
            step2Timer += Time.deltaTime;
            bool pressedSpeed = Input.GetKeyDown(KeyCode.Z);
            bool pressedHeal = !HardcoreMode.IsHardcoreActive && Input.GetKeyDown(KeyCode.X);

            if (pressedSpeed || pressedHeal || step2Timer >= Step2AutoFadeSeconds)
            {
                CompleteOnboarding();
            }
            else
            {
                // Keep Step 2 text accurate if Hardcore mode state applies
                UpdateStepText(2);
            }
        }
    }

    private void AdvanceToStep(int nextStep)
    {
        if (transitionRoutine != null)
            StopCoroutine(transitionRoutine);

        transitionRoutine = StartCoroutine(TransitionStepRoutine(nextStep));
    }

    private IEnumerator TransitionStepRoutine(int nextStep)
    {
        isTransitioningStep = true;

        // Fade out current hint
        yield return FadeAlpha(pillGroup != null ? pillGroup.alpha : 1f, 0f, FadeDuration);

        currentStep = nextStep;
        UpdateStepText(currentStep);

        // Fade in next hint
        yield return FadeAlpha(0f, 1f, FadeDuration);

        isTransitioningStep = false;
        transitionRoutine = null;
    }

    private void CompleteOnboarding()
    {
        if (transitionRoutine != null)
            StopCoroutine(transitionRoutine);

        transitionRoutine = StartCoroutine(FadeOutAndFinishRoutine());
    }

    private IEnumerator FadeOutAndFinishRoutine()
    {
        isTransitioningStep = true;
        yield return FadeAlpha(pillGroup != null ? pillGroup.alpha : 1f, 0f, FadeDuration);

        completedThisSession = true;
        SetPillVisible(false);
        isTransitioningStep = false;
        transitionRoutine = null;
    }

    private IEnumerator ShowStompHintRoutine()
    {
        isTransitioningStep = true;

        bool wasVisible = pillRoot != null && pillRoot.activeSelf && pillGroup != null && pillGroup.alpha > 0.01f;
        if (wasVisible)
        {
            yield return FadeAlpha(pillGroup.alpha, 0f, FadeDuration);
        }

        if (hintText != null)
            hintText.text = StompHintText;

        if (!PauseMenu.IsPaused && !LevelSummaryUI.IsOpen && !SceneTransitionManager.IsTransitioning && !LevelFinish.IsVictorySequenceActive)
            SetPillVisible(true);

        if (pillGroup != null)
            yield return FadeAlpha(wasVisible ? 0f : pillGroup.alpha, 1f, FadeDuration);

        isTransitioningStep = false;
        transitionRoutine = null;
    }

    private IEnumerator RestoreAfterStompRoutine()
    {
        isTransitioningStep = true;

        bool wasVisible = pillRoot != null && pillRoot.activeSelf;
        if (wasVisible && pillGroup != null && pillGroup.alpha > 0.01f)
        {
            yield return FadeAlpha(pillGroup.alpha, 0f, FadeDuration);
        }

        if (completedThisSession)
        {
            SetPillVisible(false);
        }
        else
        {
            UpdateStepText(currentStep);
            if (!PauseMenu.IsPaused && !LevelSummaryUI.IsOpen && !SceneTransitionManager.IsTransitioning && !LevelFinish.IsVictorySequenceActive)
                SetPillVisible(true);

            yield return FadeAlpha(0f, 1f, FadeDuration);
        }

        isTransitioningStep = false;
        transitionRoutine = null;
    }

    private IEnumerator FadeAlpha(float startAlpha, float targetAlpha, float duration)
    {
        if (pillGroup == null)
            yield break;

        if (duration <= 0f)
        {
            pillGroup.alpha = targetAlpha;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            // Uses scaled Time.deltaTime so fading freezes cleanly while paused
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            pillGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        pillGroup.alpha = targetAlpha;
    }

    private void UpdateStepText(int step)
    {
        if (hintText == null)
            return;

        switch (step)
        {
            case 0:
                hintText.text = "Move [A / D]  •  Jump [Space]";
                break;
            case 1:
                hintText.text = "Blink Dash [Shift]  —  Dodge through hazards";
                break;
            case 2:
                hintText.text = HardcoreMode.IsHardcoreActive
                    ? "Ability: [Z] Speed Boost"
                    : "Abilities: [Z] Speed Boost  •  [X] Heal";
                break;
        }
    }

    private void BuildUI()
    {
        if (canvasObj != null)
            return;

        canvasObj = new GameObject("OnboardingCanvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 45;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        pillRoot = new GameObject("OnboardingPill");
        pillRoot.transform.SetParent(canvasObj.transform, false);

        RectTransform pillRect = pillRoot.AddComponent<RectTransform>();
        pillRect.anchorMin = new Vector2(0.5f, 0f);
        pillRect.anchorMax = new Vector2(0.5f, 0f);
        pillRect.pivot = new Vector2(0.5f, 0f);
        pillRect.anchoredPosition = new Vector2(0f, 26f);
        pillRect.sizeDelta = new Vector2(680f, 52f);

        Image pillBg = pillRoot.AddComponent<Image>();
        pillBg.color = new Color(0.06f, 0.08f, 0.13f, 0.82f);
        pillBg.raycastTarget = false;

        pillGroup = pillRoot.AddComponent<CanvasGroup>();
        pillGroup.alpha = 1f;
        pillGroup.interactable = false;
        pillGroup.blocksRaycasts = false;

        GameObject textObj = new GameObject("HintText");
        textObj.transform.SetParent(pillRoot.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(18f, 4f);
        textRect.offsetMax = new Vector2(-18f, -4f);

        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null)
            tmp.font = TMP_Settings.defaultFontAsset;

        tmp.fontSize = 21f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = new Color(0.92f, 0.96f, 1f, 1f);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        hintText = tmp;

        pillRoot.SetActive(false);
    }

    private void SetPillVisible(bool visible)
    {
        if (pillRoot != null && pillRoot.activeSelf != visible)
        {
            pillRoot.SetActive(visible);
        }
    }
}
