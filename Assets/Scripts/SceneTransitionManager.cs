using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }
    public static bool IsTransitioning => Instance != null && Instance.isTransitioning;

    [Header("إعدادات مدة التلاشي (Fade Durations)")]
    [SerializeField] private float fadeOutDuration = 0.25f;
    [SerializeField] private float fadeInDuration = 0.25f;

    private CanvasGroup canvasGroup;
    private Image fadeImage;
    private bool isTransitioning = false;
    private bool sceneLoaded = false;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildOverlayUI();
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
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private static SceneTransitionManager EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        SceneTransitionManager existing = FindFirstObjectByType<SceneTransitionManager>();
        if (existing != null)
        {
            Instance = existing;
            DontDestroyOnLoad(existing.gameObject);
            existing.BuildOverlayUI();
            return existing;
        }

        GameObject managerObj = new GameObject("SceneTransitionManager");
        SceneTransitionManager created = managerObj.AddComponent<SceneTransitionManager>();
        Instance = created;
        DontDestroyOnLoad(managerObj);
        created.BuildOverlayUI();
        return created;
    }

    private void BuildOverlayUI()
    {
        if (canvasGroup != null && fadeImage != null)
            return;

        GameObject canvasObj = new GameObject("TransitionCanvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;

        canvasObj.AddComponent<GraphicRaycaster>();

        canvasGroup = canvasObj.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        GameObject imageObj = new GameObject("FadeImage");
        imageObj.transform.SetParent(canvasObj.transform, false);

        fadeImage = imageObj.AddComponent<Image>();
        fadeImage.color = Color.black;
        fadeImage.raycastTarget = false;

        RectTransform rectTransform = fadeImage.rectTransform;
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;
    }

    public static void LoadScene(int buildIndex)
    {
        if (buildIndex < 0 || buildIndex >= SceneManager.sceneCountInBuildSettings)
        {
            Debug.LogWarning($"SceneTransitionManager: Invalid scene build index {buildIndex}.");
            return;
        }

        EnsureInstance().StartTransition(() => SceneManager.LoadScene(buildIndex));
    }

    public static void LoadScene(string sceneName)
    {
        if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"SceneTransitionManager: Scene '{sceneName}' cannot be loaded.");
            return;
        }

        EnsureInstance().StartTransition(() => SceneManager.LoadScene(sceneName));
    }

    private void StartTransition(Action loadSceneAction)
    {
        if (isTransitioning)
            return;

        BuildOverlayUI();
        StartCoroutine(TransitionRoutine(loadSceneAction));
    }

    private IEnumerator TransitionRoutine(Action loadSceneAction)
    {
        isTransitioning = true;
        sceneLoaded = false;
        SetBlocking(true);

        // Fade out to black
        yield return Fade(canvasGroup.alpha, 1f, fadeOutDuration);
        canvasGroup.alpha = 1f;

        Time.timeScale = 1f;

        try
        {
            loadSceneAction?.Invoke();
        }
        catch (Exception ex)
        {
            Debug.LogError($"SceneTransitionManager: Failed to load scene. {ex.Message}");
            canvasGroup.alpha = 0f;
            SetBlocking(false);
            isTransitioning = false;
            yield break;
        }

        // Wait until Unity finishes loading the new scene
        while (!sceneLoaded)
        {
            yield return null;
        }

        // Skip one frame after sceneLoaded so initialization completes and unscaledDeltaTime stabilizes
        yield return null;

        // Fade in from black
        yield return Fade(1f, 0f, fadeInDuration);
        canvasGroup.alpha = 0f;

        SetBlocking(false);
        isTransitioning = false;
    }

    private IEnumerator Fade(float startAlpha, float targetAlpha, float duration)
    {
        if (duration <= 0f)
        {
            canvasGroup.alpha = targetAlpha;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
    }

    private void SetBlocking(bool block)
    {
        if (canvasGroup != null)
        {
            canvasGroup.blocksRaycasts = block;
            canvasGroup.interactable = false;
        }

        if (fadeImage != null)
        {
            fadeImage.raycastTarget = block;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        sceneLoaded = true;
    }
}
