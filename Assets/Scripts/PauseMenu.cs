using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class PauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; } = false;

    private const string QUALITY_KEY = "GraphicsQuality";
    private const string FPS_KEY = "TargetFPS";
    private const string VSYNC_KEY = "VSyncEnabled";
    private const string MUSIC_VOL_KEY = "MusicVolume";
    private const string SFX_VOL_KEY = "SFXVolume";

    [Header("لوحات القائمة (Panels)")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject optionsPanel;

    [Header("زر الإيقاف في الزاوية (اختياري)")]
    [SerializeField] private GameObject pauseButton;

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
    private bool isAnimating = false;
    private readonly int[] fpsOptions = { 120, 60, 30 };

    void Awake()
    {
        IsPaused = false;
        isAnimating = false;
        Time.timeScale = 1f;

        if (pausePanel != null) pausePanel.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (pauseButton != null) pauseButton.SetActive(true);
    }

    void Start()
    {
        InitializeOptions();
    }

    void Update()
    {
        if (LevelSummaryUI.IsOpen || LevelFinish.IsVictorySequenceActive) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isAnimating) return;

            if (optionsPanel != null && optionsPanel.activeSelf)
            {
                CloseOptions();
                return;
            }

            TogglePause();
        }
    }

    // ================= التحكم بقائمة الإيقاف مع الأنيميشن =================

    public void TogglePause()
    {
        if (isAnimating) return;

        if (IsPaused)
            Resume();
        else
            Pause();
    }

    public void Pause()
    {
        if (isAnimating) return;

        isAnimating = true;
        IsPaused = true;
        Time.timeScale = 0f;

        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (pauseButton != null) pauseButton.SetActive(false);

        OpenPanel(pausePanel, () => isAnimating = false);
    }

    public void Resume()
    {
        if (isAnimating) return;

        isAnimating = true;
        GameObject activePanel = (optionsPanel != null && optionsPanel.activeSelf) ? optionsPanel : pausePanel;

        ClosePanel(activePanel, () =>
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (optionsPanel != null) optionsPanel.SetActive(false);

            IsPaused = false;
            Time.timeScale = 1f;
            if (pauseButton != null) pauseButton.SetActive(true);
            isAnimating = false;
        });
    }

    public void OpenOptions()
    {
        if (isAnimating) return;

        isAnimating = true;
        SyncOptionsUI();

        ClosePanel(pausePanel, () =>
        {
            OpenPanel(optionsPanel, () => isAnimating = false);
        });
    }

    public void CloseOptions()
    {
        if (isAnimating) return;

        isAnimating = true;
        ClosePanel(optionsPanel, () =>
        {
            OpenPanel(pausePanel, () => isAnimating = false);
        });
    }

    private void OpenPanel(GameObject panel, Action onComplete = null)
    {
        if (panel == null)
        {
            onComplete?.Invoke();
            return;
        }

        if (panel.TryGetComponent(out UIPanelAnimator animator))
        {
            animator.Open(onComplete);
        }
        else
        {
            panel.SetActive(true);
            onComplete?.Invoke();
        }
    }

    private void ClosePanel(GameObject panel, Action onComplete = null)
    {
        if (panel == null || !panel.activeInHierarchy)
        {
            onComplete?.Invoke();
            return;
        }

        if (panel.TryGetComponent(out UIPanelAnimator animator))
        {
            animator.Close(onComplete);
        }
        else
        {
            panel.SetActive(false);
            onComplete?.Invoke();
        }
    }

    public void RestartLevel()
    {
        if (SceneTransitionManager.IsTransitioning) return;

        isAnimating = true;
        LevelRunTracker.ResetRunForExplicitRestart();

        if (HardcoreMode.IsHardcoreActive)
            SceneTransitionManager.LoadScene(1);
        else
            SceneTransitionManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void LoadMainMenu()
    {
        if (SceneTransitionManager.IsTransitioning) return;

        isAnimating = true;
        HardcoreMode.IsHardcoreActive = false;
        LevelRunTracker.ResetRunForExplicitRestart();
        SceneTransitionManager.LoadScene(0);
    }

    // ================= إعدادات الجرافيك والفريمات والصوت =================

    private void InitializeOptions()
    {
        if (qualityDropdown != null)
        {
            qualityDropdown.onValueChanged.RemoveAllListeners();
            qualityDropdown.onValueChanged.AddListener(SetGraphicsQuality);
        }

        if (fpsDropdown != null)
        {
            fpsDropdown.onValueChanged.RemoveAllListeners();
            fpsDropdown.onValueChanged.AddListener(SetFrameRateLimit);
        }

        if (musicSlider != null)
        {
            musicSlider.onValueChanged.RemoveAllListeners();
            musicSlider.onValueChanged.AddListener(SetMusicVolume);
        }

        if (sfxSlider != null)
        {
            sfxSlider.onValueChanged.RemoveAllListeners();
            sfxSlider.onValueChanged.AddListener(SetSFXVolume);
        }

        SyncOptionsUI();
    }

    private void SyncOptionsUI()
    {
        int savedQuality = PlayerPrefs.GetInt(QUALITY_KEY, 0);
        if (qualityDropdown != null)
        {
            qualityDropdown.SetValueWithoutNotify(savedQuality);
            qualityDropdown.RefreshShownValue();
        }
        ApplyGraphicsQuality(savedQuality);

        isVsyncOn = PlayerPrefs.GetInt(VSYNC_KEY, 0) == 1;
        int savedFpsIndex = PlayerPrefs.GetInt(FPS_KEY, 1);
        if (fpsDropdown != null)
        {
            fpsDropdown.SetValueWithoutNotify(savedFpsIndex);
            fpsDropdown.RefreshShownValue();
        }
        ApplyVSyncVisualAndLogic(savedFpsIndex);

        float savedMusic = (AudioManager.Instance != null)
            ? AudioManager.Instance.GetMusicVolume()
            : PlayerPrefs.GetFloat(MUSIC_VOL_KEY, 0.35f);

        float savedSfx = (AudioManager.Instance != null)
            ? AudioManager.Instance.GetSFXVolume()
            : PlayerPrefs.GetFloat(SFX_VOL_KEY, 0.85f);

        if (musicSlider != null)
            musicSlider.SetValueWithoutNotify(savedMusic);

        if (sfxSlider != null)
            sfxSlider.SetValueWithoutNotify(savedSfx);
    }

    public void SetGraphicsQuality(int dropdownIndex)
    {
        ApplyGraphicsQuality(dropdownIndex);
        PlayerPrefs.SetInt(QUALITY_KEY, dropdownIndex);
        PlayerPrefs.Save();
    }

    private void ApplyGraphicsQuality(int dropdownIndex)
    {
        int totalLevels = QualitySettings.names.Length;
        if (totalLevels <= 0) return;

        int targetIndex = (dropdownIndex == 0) ? totalLevels - 1 : (dropdownIndex == 1 ? totalLevels / 2 : 0);
        QualitySettings.SetQualityLevel(targetIndex, true);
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

        int fpsIndex = (fpsDropdown != null) ? fpsDropdown.value : PlayerPrefs.GetInt(FPS_KEY, 1);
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
            if (fpsDropdown != null) fpsDropdown.interactable = true;

            int clamped = Mathf.Clamp(fpsIndex, 0, fpsOptions.Length - 1);
            Application.targetFrameRate = fpsOptions[clamped];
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

    private void OnDestroy()
    {
        if (IsPaused)
        {
            IsPaused = false;
            Time.timeScale = 1f;
        }
        isAnimating = false;
    }
}
