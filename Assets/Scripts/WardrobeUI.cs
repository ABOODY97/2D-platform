using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class WardrobeUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; } = false;

    private static WardrobeUI instance;
    private static Sprite cachedLockSprite;

    private bool isMainMenuScene = false;
    private bool hasHandledInitialScene = false;

    private GameObject canvasObj;
    private GameObject launchButtonObj;
    private TMP_Text launchButtonText;

    private GameObject modalRoot;
    private CanvasGroup modalGroup;
    private RectTransform modalCard;
    private TMP_Text starHeaderText;

    private Image previewMannequinImage;
    private VictoryDanceController previewDanceController;
    private TMP_Text previewNameText;
    private TMP_Text previewStatusText;
    private TMP_Text danceNameText;

    private RectTransform gridContent;
    private readonly List<SkinCardRefs> cardRefs = new List<SkinCardRefs>();

    private SkinDefinition previewedSkin;
    private float previewFrameTimer = 0f;
    private int previewFrameIndex = 0;
    private Coroutine modalAnimRoutine;
    private Coroutine statusFlashRoutine;
    private Coroutine mannequinPulseRoutine;

    private class SkinCardRefs
    {
        public SkinDefinition Skin;
        public RectTransform ShakeTarget;
        public Image Border;
        public GameObject EquippedBadge;
        public GameObject LockOverlay;
        public Coroutine ShakeRoutine;
    }

    private static readonly string[] DanceDisplayNames =
    {
        "HAPPY HOP",
        "SPIN JUMP",
        "POWER FLOAT",
        "MOONWALK",
        "RANDOM"
    };

    private static readonly Color UnlockedBorderColor = new Color(0.28f, 0.36f, 0.5f, 1f);
    private static readonly Color EquippedBorderColor = new Color(0.22f, 0.91f, 1f, 1f);
    private static readonly Color SelectedPreviewBorderColor = new Color(1f, 0.84f, 0.32f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (instance != null)
            return;

        WardrobeUI existing = FindFirstObjectByType<WardrobeUI>();
        if (existing != null)
        {
            instance = existing;
            DontDestroyOnLoad(existing.gameObject);
            return;
        }

        GameObject obj = new GameObject("WardrobeUI");
        WardrobeUI created = obj.AddComponent<WardrobeUI>();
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
            IsOpen = false;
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

        isMainMenuScene = (scene.buildIndex == 0);
        IsOpen = false;

        if (modalAnimRoutine != null)
        {
            StopCoroutine(modalAnimRoutine);
            modalAnimRoutine = null;
        }

        if (previewDanceController != null)
            previewDanceController.StopDance();

        if (modalRoot != null)
            modalRoot.SetActive(false);

        if (launchButtonObj != null)
            launchButtonObj.SetActive(isMainMenuScene);

        if (isMainMenuScene)
        {
            RefreshLaunchButtonLabel();
            EnsureMenuPlayerSynced();
            SyncLaunchButtonEffect();
        }
    }

    private void SyncLaunchButtonEffect()
    {
        if (launchButtonObj == null || !launchButtonObj.TryGetComponent(out UIButtonEffect launchFx))
            return;

        MainMenuManager menuManager = FindFirstObjectByType<MainMenuManager>();
        if (menuManager == null)
            return;

        UIButtonEffect reference = menuManager.GetReferenceButtonEffect();
        if (reference != null)
        {
            launchFx.CopySettingsFrom(reference);
        }
    }

    private static void EnsureMenuPlayerSynced()
    {
        GameObject menuPlayer = GameObject.Find("MenuPlayer");
        if (menuPlayer == null)
            return;

        if (!menuPlayer.TryGetComponent(out PlayerSkinLoader loader))
            loader = menuPlayer.AddComponent<PlayerSkinLoader>();

        loader.RefreshEquippedSkin();
    }

    void Update()
    {
        if (!isMainMenuScene)
            return;

        if (!IsOpen)
            return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CloseWardrobe();
            return;
        }

        // Cycle preview mannequin Idle frames using unscaled time
        if (previewedSkin != null && previewMannequinImage != null && previewedSkin.IdleSprites != null && previewedSkin.IdleSprites.Length > 1)
        {
            previewFrameTimer += Time.unscaledDeltaTime;
            if (previewFrameTimer >= 0.12f)
            {
                previewFrameTimer = 0f;
                previewFrameIndex = (previewFrameIndex + 1) % previewedSkin.IdleSprites.Length;
                previewMannequinImage.sprite = previewedSkin.IdleSprites[previewFrameIndex];
            }
        }
    }

    public void OpenWardrobe()
    {
        if (!isMainMenuScene || IsOpen)
            return;

        BuildUI();
        WardrobeSkinCatalog.Reload();
        RebuildSkinGrid();

        SkinDefinition selected = WardrobeSkinCatalog.GetSelectedSkin();
        SetPreviewSkin(selected, playDance: true);
        RefreshStarCounter();
        RefreshDanceLabel();

        IsOpen = true;
        if (launchButtonObj != null)
            launchButtonObj.SetActive(false);

        modalRoot.SetActive(true);
        if (modalAnimRoutine != null)
            StopCoroutine(modalAnimRoutine);

        modalAnimRoutine = StartCoroutine(AnimateModalOpen());
    }

    public void CloseWardrobe()
    {
        if (!IsOpen)
            return;

        IsOpen = false;
        if (previewDanceController != null)
            previewDanceController.StopDance();

        if (modalAnimRoutine != null)
            StopCoroutine(modalAnimRoutine);

        modalAnimRoutine = StartCoroutine(AnimateModalClose());
    }

    private void RefreshLaunchButtonLabel()
    {
        if (launchButtonText != null)
        {
            int earned = LevelStarManager.GetTotalStarsEarned();
            launchButtonText.text = $"WARDROBE  <color=#FFD740>\u2605 {earned}</color>";
        }
    }

    private void RefreshStarCounter()
    {
        int earned = LevelStarManager.GetTotalStarsEarned();
        int possible = LevelStarManager.GetTotalPossibleStars();

        if (starHeaderText != null)
            starHeaderText.text = $"\u2605 {earned} / {possible}";

        RefreshLaunchButtonLabel();
    }

    private void RefreshDanceLabel()
    {
        if (danceNameText != null)
        {
            int idx = Mathf.Clamp((int)VictoryDanceController.GetSelectedDance(), 0, DanceDisplayNames.Length - 1);
            danceNameText.text = DanceDisplayNames[idx];
        }
    }

    private void CycleDance(int delta)
    {
        int count = DanceDisplayNames.Length;
        int current = (int)VictoryDanceController.GetSelectedDance();
        int next = (current + delta + count) % count;

        PlayerPrefs.SetInt(VictoryDanceController.SelectedDancePrefKey, next);
        PlayerPrefs.Save();

        RefreshDanceLabel();
        if (previewDanceController != null)
        {
            previewDanceController.PlayDance((VictoryDanceType)next, spawnConfetti: false, motionScale: 55f);
        }

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayJump();
    }

    private void SetPreviewSkin(SkinDefinition skin, bool playDance)
    {
        previewedSkin = skin;
        previewFrameIndex = 0;
        previewFrameTimer = 0f;

        if (skin == null)
        {
            if (previewNameText != null) previewNameText.text = "NO SKINS";
            if (previewStatusText != null) previewStatusText.text = "Run Setup Tool in Editor";
            return;
        }

        if (previewMannequinImage != null)
        {
            previewMannequinImage.sprite = WardrobeSkinCatalog.GetPreviewSprite(skin);
            previewMannequinImage.color = WardrobeSkinCatalog.IsUnlocked(skin)
                ? Color.white
                : new Color(0.55f, 0.58f, 0.65f, 1f);
        }

        if (previewNameText != null)
            previewNameText.text = skin.DisplayName.ToUpperInvariant();

        bool unlocked = WardrobeSkinCatalog.IsUnlocked(skin);
        SkinDefinition equipped = WardrobeSkinCatalog.GetSelectedSkin();
        bool isEquipped = equipped != null && equipped.Id == skin.Id;

        if (previewStatusText != null)
        {
            if (isEquipped)
                previewStatusText.text = "<color=#38E8FF>EQUIPPED</color>";
            else if (unlocked)
                previewStatusText.text = "<color=#7CFF9B>UNLOCKED</color>";
            else if (skin.Requires100Percent)
            {
                int earned = LevelStarManager.GetTotalStarsEarned();
                int possible = LevelStarManager.GetTotalPossibleStars();
                previewStatusText.text = $"<color=#FFD740>100% Completion ({earned}/{possible} \u2605)</color>";
            }
            else
            {
                int needed = Mathf.Max(0, skin.RequiredStars - LevelStarManager.GetTotalStarsEarned());
                previewStatusText.text = $"<color=#FFD740>Need {needed} more star{(needed == 1 ? "" : "s")}!</color>";
            }
        }

        if (playDance && previewDanceController != null)
        {
            previewDanceController.PlayDance(VictoryDanceController.GetSelectedDance(), spawnConfetti: false, motionScale: 55f);
        }

        RefreshCardStates();
    }

    private void OnCardClicked(SkinCardRefs cardRef)
    {
        if (cardRef == null || cardRef.Skin == null)
            return;

        SkinDefinition skin = cardRef.Skin;
        bool unlocked = WardrobeSkinCatalog.IsUnlocked(skin);

        if (unlocked)
        {
            WardrobeSkinCatalog.TryEquipSkin(skin.Id);
            SetPreviewSkin(skin, playDance: true);

            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayCheckpoint();

            if (mannequinPulseRoutine != null)
                StopCoroutine(mannequinPulseRoutine);
            mannequinPulseRoutine = StartCoroutine(PulseMannequinRoutine());
        }
        else
        {
            SetPreviewSkin(skin, playDance: false);

            if (skin.Requires100Percent)
            {
                int earned = LevelStarManager.GetTotalStarsEarned();
                int possible = LevelStarManager.GetTotalPossibleStars();
                ShowTemporaryStatus($"<color=#FF6B6B>Complete all levels 3/3 \u2605 (100%)! ({earned}/{possible})</color>");
            }
            else
            {
                int needed = Mathf.Max(1, skin.RequiredStars - LevelStarManager.GetTotalStarsEarned());
                ShowTemporaryStatus($"<color=#FF6B6B>Need {needed} more star{(needed == 1 ? "" : "s")}!</color>");
            }

            if (cardRef.ShakeRoutine != null)
                StopCoroutine(cardRef.ShakeRoutine);
            cardRef.ShakeRoutine = StartCoroutine(ShakeCardRoutine(cardRef));
        }
    }

    private void ShowTemporaryStatus(string message)
    {
        if (previewStatusText == null)
            return;

        if (statusFlashRoutine != null)
            StopCoroutine(statusFlashRoutine);

        previewStatusText.text = message;
        statusFlashRoutine = StartCoroutine(ResetStatusAfterDelay());
    }

    private IEnumerator ResetStatusAfterDelay()
    {
        yield return new WaitForSecondsRealtime(2.0f);
        SetPreviewSkin(previewedSkin, playDance: false);
        statusFlashRoutine = null;
    }

    private IEnumerator ShakeCardRoutine(SkinCardRefs cardRef)
    {
        float elapsed = 0f;
        const float duration = 0.28f;
        RectTransform target = cardRef.ShakeTarget;

        while (elapsed < duration && target != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / duration;
            float damper = 1f - t;
            float xOffset = Mathf.Sin(t * Mathf.PI * 6f) * 9f * damper;
            target.offsetMin = new Vector2(4f + xOffset, 4f);
            target.offsetMax = new Vector2(-4f + xOffset, -4f);
            yield return null;
        }

        if (target != null)
        {
            target.offsetMin = new Vector2(4f, 4f);
            target.offsetMax = new Vector2(-4f, -4f);
        }

        cardRef.ShakeRoutine = null;
    }

    private IEnumerator PulseMannequinRoutine()
    {
        if (previewMannequinImage == null)
            yield break;

        RectTransform rt = previewMannequinImage.rectTransform;
        float elapsed = 0f;
        const float duration = 0.2f;
        while (elapsed < duration && rt != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float bump = 1f + Mathf.Sin(t * Mathf.PI) * 0.16f;
            rt.sizeDelta = new Vector2(180f, 180f) * bump;
            yield return null;
        }

        if (rt != null)
            rt.sizeDelta = new Vector2(180f, 180f);

        mannequinPulseRoutine = null;
    }

    private void RebuildSkinGrid()
    {
        if (gridContent == null)
            return;

        for (int i = gridContent.childCount - 1; i >= 0; i--)
        {
            Destroy(gridContent.GetChild(i).gameObject);
        }
        cardRefs.Clear();

        IReadOnlyList<SkinDefinition> skins = WardrobeSkinCatalog.Skins;
        Sprite lockSprite = GetOrCreateLockSprite();
        Sprite starSprite = LevelStarManager.GetPixelStarSprite();

        for (int i = 0; i < skins.Count; i++)
        {
            SkinDefinition skin = skins[i];
            bool unlocked = WardrobeSkinCatalog.IsUnlocked(skin);

            GameObject cardObj = new GameObject($"SkinCard_{skin.Id}");
            cardObj.transform.SetParent(gridContent, false);
            RectTransform cardRect = cardObj.AddComponent<RectTransform>();
            cardRect.sizeDelta = new Vector2(168f, 184f);

            Image borderImg = cardObj.AddComponent<Image>();
            borderImg.color = UnlockedBorderColor;
            borderImg.raycastTarget = true;

            Button btn = cardObj.AddComponent<Button>();
            cardObj.AddComponent<UIButtonEffect>();

            // Inner background
            GameObject innerObj = new GameObject("Inner");
            innerObj.transform.SetParent(cardObj.transform, false);
            RectTransform innerRect = innerObj.AddComponent<RectTransform>();
            innerRect.anchorMin = Vector2.zero;
            innerRect.anchorMax = Vector2.one;
            innerRect.offsetMin = new Vector2(4f, 4f);
            innerRect.offsetMax = new Vector2(-4f, -4f);
            Image innerBg = innerObj.AddComponent<Image>();
            innerBg.color = new Color(0.11f, 0.14f, 0.22f, 1f);
            innerBg.raycastTarget = false;

            // Preview image
            GameObject imgObj = new GameObject("Preview");
            imgObj.transform.SetParent(innerObj.transform, false);
            RectTransform imgRect = imgObj.AddComponent<RectTransform>();
            imgRect.anchorMin = new Vector2(0.5f, 0.5f);
            imgRect.anchorMax = new Vector2(0.5f, 0.5f);
            imgRect.anchoredPosition = new Vector2(0f, 14f);
            imgRect.sizeDelta = new Vector2(110f, 110f);
            Image previewImg = imgObj.AddComponent<Image>();
            previewImg.sprite = WardrobeSkinCatalog.GetPreviewSprite(skin);
            previewImg.preserveAspect = true;
            previewImg.color = unlocked ? Color.white : new Color(0.5f, 0.52f, 0.58f, 1f);
            previewImg.raycastTarget = false;

            // Skin name label
            TMP_Text nameLabel = CreateLabel(
                innerObj.transform,
                "Name",
                skin.DisplayName,
                16f,
                FontStyles.Bold,
                Color.white,
                new Vector2(0f, -66f),
                new Vector2(152f, 34f));
            nameLabel.enableAutoSizing = true;
            nameLabel.fontSizeMin = 12f;
            nameLabel.fontSizeMax = 16f;

            // Equipped badge (top strip)
            GameObject equippedBadge = new GameObject("EquippedBadge");
            equippedBadge.transform.SetParent(innerObj.transform, false);
            RectTransform eqRect = equippedBadge.AddComponent<RectTransform>();
            eqRect.anchorMin = new Vector2(0f, 1f);
            eqRect.anchorMax = new Vector2(1f, 1f);
            eqRect.pivot = new Vector2(0.5f, 1f);
            eqRect.anchoredPosition = Vector2.zero;
            eqRect.sizeDelta = new Vector2(0f, 24f);
            Image eqBg = equippedBadge.AddComponent<Image>();
            eqBg.color = new Color(0.08f, 0.55f, 0.68f, 0.95f);
            eqBg.raycastTarget = false;
            CreateLabel(equippedBadge.transform, "Text", "EQUIPPED", 12f, FontStyles.Bold, Color.white, Vector2.zero, new Vector2(140f, 22f));
            equippedBadge.SetActive(false);

            // Lock overlay (darkened + pixel padlock + required star count)
            GameObject lockOverlay = new GameObject("LockOverlay");
            lockOverlay.transform.SetParent(innerObj.transform, false);
            RectTransform lockRect = lockOverlay.AddComponent<RectTransform>();
            lockRect.anchorMin = Vector2.zero;
            lockRect.anchorMax = Vector2.one;
            lockRect.offsetMin = Vector2.zero;
            lockRect.offsetMax = Vector2.zero;
            Image lockBg = lockOverlay.AddComponent<Image>();
            lockBg.color = new Color(0.02f, 0.03f, 0.06f, 0.68f);
            lockBg.raycastTarget = false;

            GameObject padlockObj = new GameObject("Padlock");
            padlockObj.transform.SetParent(lockOverlay.transform, false);
            RectTransform plRect = padlockObj.AddComponent<RectTransform>();
            plRect.anchorMin = new Vector2(0.5f, 0.5f);
            plRect.anchorMax = new Vector2(0.5f, 0.5f);
            plRect.anchoredPosition = new Vector2(0f, 18f);
            plRect.sizeDelta = new Vector2(46f, 54f);
            Image plImg = padlockObj.AddComponent<Image>();
            plImg.sprite = lockSprite;
            plImg.preserveAspect = true;
            plImg.raycastTarget = false;

            GameObject starReqObj = new GameObject("StarReqRow");
            starReqObj.transform.SetParent(lockOverlay.transform, false);
            RectTransform srRect = starReqObj.AddComponent<RectTransform>();
            srRect.anchorMin = new Vector2(0.5f, 0.5f);
            srRect.anchorMax = new Vector2(0.5f, 0.5f);
            srRect.anchoredPosition = new Vector2(0f, -26f);
            srRect.sizeDelta = new Vector2(110f, 28f);

            if (skin.Requires100Percent)
            {
                CreateLabel(
                    starReqObj.transform,
                    "ReqText",
                    "100%",
                    20f,
                    FontStyles.Bold,
                    new Color(1f, 0.86f, 0.25f, 1f),
                    Vector2.zero,
                    new Vector2(96f, 26f));
            }
            else
            {
                GameObject miniStarObj = new GameObject("MiniStar");
                miniStarObj.transform.SetParent(starReqObj.transform, false);
                RectTransform msRect = miniStarObj.AddComponent<RectTransform>();
                msRect.anchoredPosition = new Vector2(-18f, 0f);
                msRect.sizeDelta = new Vector2(22f, 22f);
                Image msImg = miniStarObj.AddComponent<Image>();
                msImg.sprite = starSprite;
                msImg.preserveAspect = true;
                msImg.raycastTarget = false;

                CreateLabel(
                    starReqObj.transform,
                    "ReqText",
                    skin.RequiredStars.ToString(),
                    20f,
                    FontStyles.Bold,
                    new Color(1f, 0.86f, 0.25f, 1f),
                    new Vector2(14f, 0f),
                    new Vector2(44f, 26f));
            }

            lockOverlay.SetActive(!unlocked);

            SkinCardRefs refs = new SkinCardRefs
            {
                Skin = skin,
                ShakeTarget = innerRect,
                Border = borderImg,
                EquippedBadge = equippedBadge,
                LockOverlay = lockOverlay
            };
            cardRefs.Add(refs);

            btn.onClick.AddListener(() => OnCardClicked(refs));
        }

        RefreshCardStates();
    }

    private void RefreshCardStates()
    {
        SkinDefinition equipped = WardrobeSkinCatalog.GetSelectedSkin();

        foreach (SkinCardRefs r in cardRefs)
        {
            if (r == null || r.Skin == null) continue;

            bool unlocked = WardrobeSkinCatalog.IsUnlocked(r.Skin);
            bool isEquipped = equipped != null && equipped.Id == r.Skin.Id;
            bool isPreviewed = previewedSkin != null && previewedSkin.Id == r.Skin.Id;

            if (r.LockOverlay != null)
                r.LockOverlay.SetActive(!unlocked);

            if (r.EquippedBadge != null)
                r.EquippedBadge.SetActive(isEquipped);

            if (r.Border != null)
            {
                if (isEquipped)
                    r.Border.color = EquippedBorderColor;
                else if (isPreviewed)
                    r.Border.color = SelectedPreviewBorderColor;
                else
                    r.Border.color = UnlockedBorderColor;
            }
        }
    }

    private IEnumerator AnimateModalOpen()
    {
        modalGroup.alpha = 0f;
        modalGroup.interactable = false;
        modalGroup.blocksRaycasts = true;

        Vector3 startScale = Vector3.one * 0.88f;
        modalCard.localScale = startScale;

        const float duration = 0.2f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float c1 = 1.70158f;
            float c3 = c1 + 1f;
            float scaleT = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);

            modalGroup.alpha = t;
            modalCard.localScale = Vector3.LerpUnclamped(startScale, Vector3.one, scaleT);
            yield return null;
        }

        modalGroup.alpha = 1f;
        modalCard.localScale = Vector3.one;
        modalGroup.interactable = true;
        modalAnimRoutine = null;
    }

    private IEnumerator AnimateModalClose()
    {
        modalGroup.interactable = false;
        modalGroup.blocksRaycasts = false;

        const float duration = 0.14f;
        float elapsed = 0f;
        float startAlpha = modalGroup.alpha;
        Vector3 startScale = modalCard.localScale;
        Vector3 endScale = Vector3.one * 0.88f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            modalGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
            modalCard.localScale = Vector3.Lerp(startScale, endScale, t * t);
            yield return null;
        }

        modalGroup.alpha = 0f;
        modalCard.localScale = Vector3.one;
        modalRoot.SetActive(false);

        if (launchButtonObj != null && isMainMenuScene)
        {
            launchButtonObj.SetActive(true);
            RefreshLaunchButtonLabel();
        }

        modalAnimRoutine = null;
    }

    private void BuildUI()
    {
        if (canvasObj != null)
            return;

        canvasObj = new GameObject("WardrobeCanvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        // 1. Sleek top-right WARDROBE launch button on MainMenu (clear of left menu stack & top-center logo)
        launchButtonObj = new GameObject("WardrobeLaunchButton");
        launchButtonObj.transform.SetParent(canvasObj.transform, false);
        RectTransform launchRect = launchButtonObj.AddComponent<RectTransform>();
        launchRect.anchorMin = new Vector2(1f, 1f);
        launchRect.anchorMax = new Vector2(1f, 1f);
        launchRect.pivot = new Vector2(1f, 1f);
        launchRect.anchoredPosition = new Vector2(-36f, -36f);
        launchRect.sizeDelta = new Vector2(246f, 58f);

        Image launchBg = launchButtonObj.AddComponent<Image>();
        launchBg.color = new Color(0.08f, 0.14f, 0.24f, 0.92f);
        launchBg.raycastTarget = true;

        Button launchBtn = launchButtonObj.AddComponent<Button>();
        launchBtn.onClick.AddListener(OpenWardrobe);
        launchButtonObj.AddComponent<UIButtonEffect>();

        GameObject accent = new GameObject("TopAccent");
        accent.transform.SetParent(launchButtonObj.transform, false);
        RectTransform accRect = accent.AddComponent<RectTransform>();
        accRect.anchorMin = new Vector2(0f, 1f);
        accRect.anchorMax = new Vector2(1f, 1f);
        accRect.pivot = new Vector2(0.5f, 1f);
        accRect.sizeDelta = new Vector2(0f, 3f);
        Image accImg = accent.AddComponent<Image>();
        accImg.color = EquippedBorderColor;
        accImg.raycastTarget = false;

        launchButtonText = CreateLabel(
            launchButtonObj.transform,
            "Text",
            "WARDROBE  <color=#FFD740>\u2605 0</color>",
            21f,
            FontStyles.Bold,
            Color.white,
            Vector2.zero,
            new Vector2(230f, 48f));

        launchButtonObj.SetActive(false);

        // 2. Full-screen Wardrobe Overlay
        modalRoot = new GameObject("WardrobeModal");
        modalRoot.transform.SetParent(canvasObj.transform, false);
        RectTransform modalRect = modalRoot.AddComponent<RectTransform>();
        modalRect.anchorMin = Vector2.zero;
        modalRect.anchorMax = Vector2.one;
        modalRect.offsetMin = Vector2.zero;
        modalRect.offsetMax = Vector2.zero;

        Image backdrop = modalRoot.AddComponent<Image>();
        backdrop.color = new Color(0.02f, 0.03f, 0.06f, 0.82f);
        backdrop.raycastTarget = true;

        modalGroup = modalRoot.AddComponent<CanvasGroup>();
        modalGroup.alpha = 0f;
        modalGroup.interactable = false;
        modalGroup.blocksRaycasts = true;

        // Centered Wardrobe Card
        GameObject cardObj = new GameObject("WardrobeCard");
        cardObj.transform.SetParent(modalRoot.transform, false);
        modalCard = cardObj.AddComponent<RectTransform>();
        modalCard.anchorMin = new Vector2(0.5f, 0.5f);
        modalCard.anchorMax = new Vector2(0.5f, 0.5f);
        modalCard.pivot = new Vector2(0.5f, 0.5f);
        modalCard.sizeDelta = new Vector2(1180f, 700f);

        Image cardBg = cardObj.AddComponent<Image>();
        cardBg.color = new Color(0.07f, 0.09f, 0.14f, 0.98f);
        cardBg.raycastTarget = true;

        // Header bar
        GameObject headerObj = new GameObject("Header");
        headerObj.transform.SetParent(cardObj.transform, false);
        RectTransform hRect = headerObj.AddComponent<RectTransform>();
        hRect.anchorMin = new Vector2(0f, 1f);
        hRect.anchorMax = new Vector2(1f, 1f);
        hRect.pivot = new Vector2(0.5f, 1f);
        hRect.sizeDelta = new Vector2(0f, 78f);
        Image hBg = headerObj.AddComponent<Image>();
        hBg.color = new Color(0.10f, 0.13f, 0.21f, 1f);
        hBg.raycastTarget = false;

        TMP_Text title = CreateLabel(headerObj.transform, "Title", "WARDROBE", 34f, FontStyles.Bold, Color.white, new Vector2(-430f, 0f), new Vector2(260f, 52f));
        title.alignment = TextAlignmentOptions.Left;

        starHeaderText = CreateLabel(headerObj.transform, "StarTotal", "\u2605 0 / 9", 28f, FontStyles.Bold, new Color(1f, 0.86f, 0.25f, 1f), new Vector2(360f, 0f), new Vector2(220f, 44f));
        starHeaderText.alignment = TextAlignmentOptions.Right;

        CreateSmallButton(headerObj.transform, "CloseButton", "X", new Color(0.72f, 0.2f, 0.24f, 1f), new Vector2(536f, 0f), new Vector2(48f, 48f), CloseWardrobe);

        // Left Live Preview Panel
        GameObject leftObj = new GameObject("PreviewPanel");
        leftObj.transform.SetParent(cardObj.transform, false);
        RectTransform lRect = leftObj.AddComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0f, 0f);
        lRect.anchorMax = new Vector2(0f, 1f);
        lRect.pivot = new Vector2(0f, 0.5f);
        lRect.offsetMin = new Vector2(26f, 26f);
        lRect.offsetMax = new Vector2(380f, -104f);

        Image leftBg = leftObj.AddComponent<Image>();
        leftBg.color = new Color(0.10f, 0.13f, 0.20f, 1f);
        leftBg.raycastTarget = false;

        // Pedestal disc behind mannequin
        GameObject pedestal = new GameObject("Pedestal");
        pedestal.transform.SetParent(leftObj.transform, false);
        RectTransform pRect = pedestal.AddComponent<RectTransform>();
        pRect.anchoredPosition = new Vector2(0f, -20f);
        pRect.sizeDelta = new Vector2(180f, 20f);
        Image pImg = pedestal.AddComponent<Image>();
        pImg.color = new Color(0.22f, 0.91f, 1f, 0.22f);
        pImg.raycastTarget = false;

        // Live preview mannequin
        GameObject manObj = new GameObject("PreviewMannequin");
        manObj.transform.SetParent(leftObj.transform, false);
        RectTransform manRect = manObj.AddComponent<RectTransform>();
        manRect.anchoredPosition = new Vector2(0f, 70f);
        manRect.sizeDelta = new Vector2(180f, 180f);
        previewMannequinImage = manObj.AddComponent<Image>();
        previewMannequinImage.preserveAspect = true;
        previewMannequinImage.raycastTarget = false;
        previewDanceController = manObj.AddComponent<VictoryDanceController>();

        previewNameText = CreateLabel(leftObj.transform, "SkinName", "CLASSIC", 26f, FontStyles.Bold, Color.white, new Vector2(0f, -72f), new Vector2(320f, 38f));
        previewStatusText = CreateLabel(leftObj.transform, "SkinStatus", "EQUIPPED", 19f, FontStyles.Bold, Color.white, new Vector2(0f, -110f), new Vector2(320f, 32f));

        // Victory Dance Selector
        CreateLabel(leftObj.transform, "DanceHeader", "VICTORY DANCE", 16f, FontStyles.Bold, new Color(0.68f, 0.78f, 0.9f, 1f), new Vector2(0f, -172f), new Vector2(300f, 26f));

        CreateSmallButton(leftObj.transform, "DancePrev", "<", new Color(0.22f, 0.28f, 0.40f, 1f), new Vector2(-120f, -214f), new Vector2(44f, 44f), () => CycleDance(-1));
        danceNameText = CreateLabel(leftObj.transform, "DanceName", "RANDOM", 20f, FontStyles.Bold, new Color(0.35f, 0.92f, 1f, 1f), new Vector2(0f, -214f), new Vector2(184f, 40f));
        CreateSmallButton(leftObj.transform, "DanceNext", ">", new Color(0.22f, 0.28f, 0.40f, 1f), new Vector2(120f, -214f), new Vector2(44f, 44f), () => CycleDance(1));

        // Right Scrollable Skin Grid
        GameObject scrollObj = new GameObject("SkinGridScroll");
        scrollObj.transform.SetParent(cardObj.transform, false);
        RectTransform scRect = scrollObj.AddComponent<RectTransform>();
        scRect.anchorMin = new Vector2(0f, 0f);
        scRect.anchorMax = new Vector2(1f, 1f);
        scRect.offsetMin = new Vector2(404f, 26f);
        scRect.offsetMax = new Vector2(-26f, -104f);

        Image scBg = scrollObj.AddComponent<Image>();
        scBg.color = new Color(0.08f, 0.10f, 0.16f, 0.75f);
        scBg.raycastTarget = true;

        ScrollRect scrollRect = scrollObj.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.scrollSensitivity = 28f;

        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(scrollObj.transform, false);
        RectTransform vpRect = viewport.AddComponent<RectTransform>();
        vpRect.anchorMin = Vector2.zero;
        vpRect.anchorMax = Vector2.one;
        vpRect.offsetMin = new Vector2(12f, 12f);
        vpRect.offsetMax = new Vector2(-12f, -12f);
        viewport.AddComponent<RectMask2D>();
        scrollRect.viewport = vpRect;

        GameObject content = new GameObject("Content");
        content.transform.SetParent(viewport.transform, false);
        gridContent = content.AddComponent<RectTransform>();
        gridContent.anchorMin = new Vector2(0f, 1f);
        gridContent.anchorMax = new Vector2(1f, 1f);
        gridContent.pivot = new Vector2(0.5f, 1f);
        gridContent.anchoredPosition = Vector2.zero;
        gridContent.sizeDelta = new Vector2(0f, 0f);

        GridLayoutGroup grid = content.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(168f, 184f);
        grid.spacing = new Vector2(16f, 16f);
        grid.padding = new RectOffset(8, 8, 8, 8);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        grid.childAlignment = TextAnchor.UpperLeft;

        ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.content = gridContent;
        modalRoot.SetActive(false);
    }

    private static Button CreateSmallButton(
        Transform parent,
        string name,
        string label,
        Color bgColor,
        Vector2 anchoredPos,
        Vector2 sizeDelta,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;

        Image img = obj.AddComponent<Image>();
        img.color = bgColor;
        img.raycastTarget = true;

        Button btn = obj.AddComponent<Button>();
        btn.onClick.AddListener(onClick);
        obj.AddComponent<UIButtonEffect>();

        CreateLabel(obj.transform, "Text", label, 22f, FontStyles.Bold, Color.white, Vector2.zero, sizeDelta);
        return btn;
    }

    private static TMP_Text CreateLabel(
        Transform parent,
        string objName,
        string text,
        float fontSize,
        FontStyles style,
        Color color,
        Vector2 anchoredPos,
        Vector2 sizeDelta)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null)
            tmp.font = TMP_Settings.defaultFontAsset;

        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Sprite GetOrCreateLockSprite()
    {
        if (cachedLockSprite != null)
            return cachedLockSprite;

        // Crisp 11x13 pixel-art padlock (O = dark outline, G = silver/gold shackle, B = gold body, K = keyhole)
        string[] pattern =
        {
            "...OOOOO...",
            "..OGGGGGO..",
            ".OG.....GO.",
            ".OG.....GO.",
            ".OG.....GO.",
            "OOOOOOOOOOO",
            "OBBBBBBBBBO",
            "OBBBKKKBBBO",
            "OBBBKKKBBBO",
            "OBBBBKBBBBO",
            "OBBBBKBBBBO",
            "OBBBBBBBBBO",
            "OOOOOOOOOOO"
        };

        int height = pattern.Length;
        int width = pattern[0].Length;

        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color transparent = new Color(0f, 0f, 0f, 0f);
        Color outline = new Color(0.08f, 0.08f, 0.12f, 1f);
        Color shackle = new Color(0.78f, 0.84f, 0.92f, 1f);
        Color body = new Color(0.95f, 0.78f, 0.25f, 1f);
        Color keyhole = new Color(0.18f, 0.12f, 0.04f, 1f);

        for (int y = 0; y < height; y++)
        {
            string row = pattern[height - 1 - y];
            for (int x = 0; x < width; x++)
            {
                char c = row[x];
                Color col = transparent;
                if (c == 'O') col = outline;
                else if (c == 'G') col = shackle;
                else if (c == 'B') col = body;
                else if (c == 'K') col = keyhole;
                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        cachedLockSprite = Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 13f);
        return cachedLockSprite;
    }
}
