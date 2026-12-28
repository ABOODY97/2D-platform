using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class MainMenuManager : MonoBehaviour
{
    private const string UNLOCKED_LEVEL_KEY = "UnlockedLevel";
    private const string QUALITY_KEY = "GraphicsQuality";
    private const string FPS_KEY = "TargetFPS";
    private const string VSYNC_KEY = "VSyncEnabled";
    private const string MUSIC_VOL_KEY = "MusicVolume";
    private const string SFX_VOL_KEY = "SFXVolume";

    [Header("اللوحات (Panels)")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject levelsPanel;
    [SerializeField] private GameObject optionsPanel;

    [Header("أزرار المراحل العشر (1 إلى 10)")]
    [SerializeField] private Button[] levelButtons;
    [SerializeField] private Color normalUnlockedColor = Color.white;
    [SerializeField] private Color normalLockedColor = new Color(0.45f, 0.45f, 0.45f, 1f);
    [SerializeField] private Color bossUnlockedColor = new Color(0.95f, 0.18f, 0.18f, 1f);
    [SerializeField] private Color bossLockedColor = new Color(0.45f, 0.1f, 0.1f, 1f);

    [Header("إعدادات الجرافيك والفريمات")]
    [SerializeField] private TMP_Dropdown qualityDropdown;
    [SerializeField] private TMP_Dropdown fpsDropdown;

    [Header("زر V-Sync وصورتا الحالة")]
    [SerializeField] private Image vsyncButtonImage;
    [SerializeField] private Sprite vsyncOffSprite;
    [SerializeField] private Sprite vsyncOnSprite;

    [Header("إعدادات الصوت (Music & SFX)")]
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;

    private bool isVsyncOn = false;
    private readonly int[] fpsOptions = { 120, 60, 30 };

    void Awake()
    {
        ApplyConsistentButtonEffects();
    }

    void Start()
    {
        HardcoreMode.IsHardcoreActive = false;

        ShowMainPanel();
        SetupLevelButtons();
        InitializeOptions();
    }

    public UIButtonEffect GetReferenceButtonEffect()
    {
        if (optionsPanel == null)
            return null;

        UIButtonEffect[] effects = optionsPanel.GetComponentsInChildren<UIButtonEffect>(true);
        return (effects != null && effects.Length > 0) ? effects[0] : null;
    }

    private void ApplyConsistentButtonEffects()
    {
        UIButtonEffect reference = GetReferenceButtonEffect();

        ApplyButtonEffectsInPanel(mainPanel, reference);
        ApplyButtonEffectsInPanel(optionsPanel, reference);
        ApplyButtonEffectsInPanel(levelsPanel, reference);
    }

    private static void ApplyButtonEffectsInPanel(GameObject panel, UIButtonEffect reference)
    {
        if (panel == null)
            return;

        Button[] buttons = panel.GetComponentsInChildren<Button>(true);
        foreach (Button btn in buttons)
        {
            if (btn == null) continue;

            if (!btn.TryGetComponent(out UIButtonEffect fx))
            {
                fx = btn.gameObject.AddComponent<UIButtonEffect>();
            }

            if (reference != null && fx != reference)
            {
                fx.CopySettingsFrom(reference);
            }
        }
    }

    // ================= التنقل بين القوائم =================

    public void ShowMainPanel()
    {
        if (mainPanel != null) mainPanel.SetActive(true);
        if (levelsPanel != null) levelsPanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(false);
    }

    public void OpenLevelsPanel()
    {
        HardcoreMode.IsHardcoreActive = false;

        if (mainPanel != null) mainPanel.SetActive(false);
        if (levelsPanel != null) levelsPanel.SetActive(true);
        if (optionsPanel != null) optionsPanel.SetActive(false);
        SetupLevelButtons();
    }

    public void OpenOptionsPanel()
    {
        if (mainPanel != null) mainPanel.SetActive(false);
        if (levelsPanel != null) levelsPanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(true);
    }

    // اربط هذه الدالة بزر HARDCORE في القائمة الرئيسية
    public void StartHardcoreMode()
    {
        HardcoreMode.IsHardcoreActive = true;
        LoadLevel(1);
    }

    public void ExitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // ================= نظام المراحل الـ 10 =================

    private void SetupLevelButtons()
    {
        int unlockedLevel = PlayerPrefs.GetInt(UNLOCKED_LEVEL_KEY, 1);

        for (int i = 0; i < levelButtons.Length; i++)
        {
            if (levelButtons[i] == null) continue;

            int levelNumber = i + 1;
            bool isUnlocked = levelNumber <= unlockedLevel;
            bool isBossLevel = (levelNumber == 10);

            levelButtons[i].interactable = isUnlocked;

            Image btnImage = levelButtons[i].GetComponent<Image>();
            if (btnImage != null)
            {
                if (isBossLevel)
                    btnImage.color = isUnlocked ? bossUnlockedColor : bossLockedColor;
                else
                    btnImage.color = isUnlocked ? normalUnlockedColor : normalLockedColor;
            }

            int capturedLevel = levelNumber;
            levelButtons[i].onClick.RemoveAllListeners();
            levelButtons[i].onClick.AddListener(() => LoadLevel(capturedLevel));
        }
    }

    public void LoadLevel(int levelNumber)
    {
        if (levelNumber < SceneManager.sceneCountInBuildSettings)
            SceneTransitionManager.LoadScene(levelNumber);
        else
            Debug.LogWarning($"المرحلة {levelNumber} غير مضافة في Build Profiles!");
    }

    public static void UnlockNextLevel(int completedLevelNumber)
    {
        int currentUnlocked = PlayerPrefs.GetInt(UNLOCKED_LEVEL_KEY, 1);
        int nextLevel = Mathf.Clamp(completedLevelNumber + 1, 1, 10);

        if (nextLevel > currentUnlocked)
        {
            PlayerPrefs.SetInt(UNLOCKED_LEVEL_KEY, nextLevel);
            PlayerPrefs.Save();
        }
    }

    // ================= الإعدادات والصوت =================

    private void InitializeOptions()
    {
        if (qualityDropdown != null)
        {
            int savedQuality = PlayerPrefs.GetInt(QUALITY_KEY, 0);
            qualityDropdown.value = savedQuality;
            qualityDropdown.RefreshShownValue();
            SetGraphicsQuality(savedQuality);

            qualityDropdown.onValueChanged.RemoveAllListeners();
            qualityDropdown.onValueChanged.AddListener(SetGraphicsQuality);
        }

        isVsyncOn = PlayerPrefs.GetInt(VSYNC_KEY, 0) == 1;
        int savedFpsIndex = PlayerPrefs.GetInt(FPS_KEY, 1);

        if (fpsDropdown != null)
        {
            fpsDropdown.value = savedFpsIndex;
            fpsDropdown.RefreshShownValue();

            fpsDropdown.onValueChanged.RemoveAllListeners();
            fpsDropdown.onValueChanged.AddListener(SetFrameRateLimit);
        }

        ApplyVSyncVisualAndLogic(savedFpsIndex);

        float savedMusic = PlayerPrefs.GetFloat(MUSIC_VOL_KEY, 0.35f);
        float savedSfx = PlayerPrefs.GetFloat(SFX_VOL_KEY, 0.85f);

        if (musicSlider != null)
        {
            musicSlider.value = savedMusic;
            musicSlider.onValueChanged.RemoveAllListeners();
            musicSlider.onValueChanged.AddListener(SetMusicVolume);
        }
        SetMusicVolume(savedMusic);

        if (sfxSlider != null)
        {
            sfxSlider.value = savedSfx;
            sfxSlider.onValueChanged.RemoveAllListeners();
            sfxSlider.onValueChanged.AddListener(SetSFXVolume);
        }
        SetSFXVolume(savedSfx);
    }

    public void SetGraphicsQuality(int dropdownIndex)
    {
        int totalLevels = QualitySettings.names.Length;
        int targetIndex = (dropdownIndex == 0) ? totalLevels - 1 : (dropdownIndex == 1 ? totalLevels / 2 : 0);

        QualitySettings.SetQualityLevel(targetIndex, true);
        PlayerPrefs.SetInt(QUALITY_KEY, dropdownIndex);
        PlayerPrefs.Save();
    }

    public void SetFrameRateLimit(int fpsIndex)
    {
        PlayerPrefs.SetInt(FPS_KEY, fpsIndex);
        PlayerPrefs.Save();
        ApplyVSyncVisualAndLogic(fpsIndex);
    }

    public void ToggleVSync()
    {
        isVsyncOn = !isVsyncOn;
        PlayerPrefs.SetInt(VSYNC_KEY, isVsyncOn ? 1 : 0);
        PlayerPrefs.Save();

        int fpsIndex = (fpsDropdown != null) ? fpsDropdown.value : 1;
        ApplyVSyncVisualAndLogic(fpsIndex);
    }

    private void ApplyVSyncVisualAndLogic(int fpsIndex)
    {
        if (vsyncButtonImage != null)
            vsyncButtonImage.sprite = isVsyncOn ? vsyncOnSprite : vsyncOffSprite;

        if (isVsyncOn)
        {
            QualitySettings.vSyncCount = 1;
            if (fpsDropdown != null) fpsDropdown.interactable = false;
        }
        else
        {
            QualitySettings.vSyncCount = 0;
            if (fpsDropdown != null)
            {
                fpsDropdown.interactable = true;
                int clamped = Mathf.Clamp(fpsIndex, 0, fpsOptions.Length - 1);
                Application.targetFrameRate = fpsOptions[clamped];
            }
        }
    }

    public void SetMusicVolume(float value)
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetMusicVolume(value);
        }
        else
        {
            float vol = (value <= 0.001f) ? 0f : Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MUSIC_VOL_KEY, vol);
            PlayerPrefs.Save();
        }
    }

    public void SetSFXVolume(float value)
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetSFXVolume(value);
        }
        else
        {
            float vol = (value <= 0.001f) ? 0f : Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SFX_VOL_KEY, vol);
            PlayerPrefs.Save();
        }
    }
}
