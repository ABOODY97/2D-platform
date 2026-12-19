using UnityEngine;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private const string MUSIC_VOL_KEY = "MusicVolume";
    private const string SFX_VOL_KEY = "SFXVolume";

    [Header("مستوى الصوت الافتراضي")]
    [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.35f;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;

    [Header("موسيقى القوائم وموسيقى المراحل")]
    [SerializeField] private AudioClip menuMusic;       // تعمل فور تشغيل اللعبة في MainMenu
    [SerializeField] private AudioClip backgroundMusic; // تعمل تلقائياً عند دخول المراحل

    [Header("المؤثرات الصوتية (SFX)")]
    [SerializeField] private AudioClip jumpClip;
    [SerializeField] private AudioClip stompClip;
    [SerializeField] private AudioClip teleportClip;
    [SerializeField] private AudioClip hurtClip;
    [SerializeField] private AudioClip deathBuildupClip;
    [SerializeField] private AudioClip explosionClip;
    [SerializeField] private AudioClip checkpointClip;

    [Header("أصوات الخفاش (FlyingGuardian)")]
    [SerializeField] private AudioClip batAttackClip;
    [SerializeField] private AudioClip batHurtClip;
    [SerializeField] private AudioClip batDeathClip;
    [SerializeField] private AudioClip batThudClip;

    private AudioSource musicSource;
    private AudioSource sfxSource;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        SetupAudioSources();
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
        PlayMusicForScene(SceneManager.GetActiveScene());
    }

    void OnValidate()
    {
        if (musicSource != null) musicSource.volume = musicVolume;
        if (sfxSource != null) sfxSource.volume = sfxVolume;
    }

    private void SetupAudioSources()
    {
        // تحميل آخر مستوى صوت حفظه اللاعب من السلايدر
        musicVolume = PlayerPrefs.GetFloat(MUSIC_VOL_KEY, musicVolume);
        sfxVolume = PlayerPrefs.GetFloat(SFX_VOL_KEY, sfxVolume);

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.volume = musicVolume;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
        sfxSource.volume = sfxVolume;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlayMusicForScene(scene);
    }

    private void PlayMusicForScene(Scene scene)
    {
        // المشهد رقم 0 أو الذي اسمه MainMenu يشغّل موسيقى القوائم، وباقي المشاهد تشغّل موسيقى اللعب
        if (scene.buildIndex == 0 || scene.name == "MainMenu")
            PlayMusic(menuMusic);
        else
            PlayMusic(backgroundMusic);
    }

    public void PlayMusic(AudioClip clip)
    {
        if (musicSource == null) return;

        if (clip == null)
        {
            musicSource.Stop();
            return;
        }

        if (musicSource.clip == clip && musicSource.isPlaying) return;

        musicSource.clip = clip;
        musicSource.Play();
    }

    // دوال التحكم المباشر من السلايدر
    public void SetMusicVolume(float value)
    {
        musicVolume = (value <= 0.001f) ? 0f : Mathf.Clamp01(value);
        if (musicSource != null) musicSource.volume = musicVolume;

        PlayerPrefs.SetFloat(MUSIC_VOL_KEY, musicVolume);
        PlayerPrefs.Save();
    }

    public void SetSFXVolume(float value)
    {
        sfxVolume = (value <= 0.001f) ? 0f : Mathf.Clamp01(value);
        if (sfxSource != null) sfxSource.volume = sfxVolume;

        PlayerPrefs.SetFloat(SFX_VOL_KEY, sfxVolume);
        PlayerPrefs.Save();
    }

    public float GetMusicVolume() => musicVolume;
    public float GetSFXVolume() => sfxVolume;

    public void PlaySFX(AudioClip clip, float volumeScale = 1f)
    {
        if (clip == null || sfxSource == null || sfxVolume <= 0f) return;
        sfxSource.PlayOneShot(clip, volumeScale);
    }

    // دوال المؤثرات الصوتية لباقي سكربتات اللعبة
    public void PlayJump() => PlaySFX(jumpClip, 0.8f);
    public void PlayStomp() => PlaySFX(stompClip, 1f);
    public void PlayTeleport() => PlaySFX(teleportClip, 0.9f);
    public void PlayHurt() => PlaySFX(hurtClip, 1f);
    public void PlayDeathBuildup() => PlaySFX(deathBuildupClip, 1f);
    public void PlayExplosion() => PlaySFX(explosionClip, 1f);
    public void PlayCheckpoint() => PlaySFX(checkpointClip, 0.9f);
    public void PlayBatAttack() => PlaySFX(batAttackClip, 1f);
    public void PlayBatHurt() => PlaySFX(batHurtClip, 0.9f);
    public void PlayBatDeath() => PlaySFX(batDeathClip, 1f);
    public void PlayBatThud() => PlaySFX(batThudClip, 0.85f);
}
