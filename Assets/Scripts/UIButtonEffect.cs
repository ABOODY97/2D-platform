using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UIButtonEffect : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler,
    IPointerClickHandler
{
    [Header("إعدادات التكبير والضغط")]
    [SerializeField] private float hoverScale = 1.12f;      // حجم الزر عند تمرير الفأرة
    [SerializeField] private float pressScale = 0.94f;      // انضغاط خفيف لحظة النقر
    [SerializeField] private float animationSpeed = 14f;    // سرعة النعومة

    [Header("أصوات الزر")]
    [SerializeField] private AudioClip clickSound;          // صوت النقرة (أساسي)
    [SerializeField] private AudioClip hoverSound;          // صوت التمرير (اختياري)
    [SerializeField] [Range(0f, 1f)] private float volumeMultiplier = 1f;

    private Vector3 originalScale;
    private Vector3 targetScale;
    private Button button;
    private bool isPointerOver = false;

    private static AudioSource sharedUISource;

    void Awake()
    {
        originalScale = transform.localScale;
        targetScale = originalScale;
        button = GetComponent<Button>();
    }

    void OnEnable()
    {
        isPointerOver = false;
        targetScale = originalScale;
        transform.localScale = originalScale;
    }

    void OnDisable()
    {
        // إعادة الحجم الطبيعي فور إخفاء اللوحة حتى لا يعلق الزر مكبّراً
        isPointerOver = false;
        targetScale = originalScale;
        transform.localScale = originalScale;
    }

    void Update()
    {
        if (transform.localScale != targetScale)
        {
            // unscaledDeltaTime يعمل حتى عندما يكون Time.timeScale = 0 في قائمة الإيقاف
            transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * animationSpeed);

            if ((transform.localScale - targetScale).sqrMagnitude < 0.00001f)
            {
                transform.localScale = targetScale;
            }
        }
    }

    public void CopySettingsFrom(UIButtonEffect source)
    {
        if (source == null || source == this)
            return;

        hoverScale = source.hoverScale;
        pressScale = source.pressScale;
        animationSpeed = source.animationSpeed;
        clickSound = source.clickSound;
        hoverSound = source.hoverSound;
        volumeMultiplier = source.volumeMultiplier;
    }

    private bool IsInteractable()
    {
        return button == null || button.interactable;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!IsInteractable()) return;

        isPointerOver = true;
        targetScale = originalScale * hoverScale;
        PlayUISound(hoverSound);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerOver = false;
        targetScale = originalScale;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!IsInteractable()) return;

        targetScale = originalScale * pressScale;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!IsInteractable()) return;

        targetScale = isPointerOver ? (originalScale * hoverScale) : originalScale;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!IsInteractable()) return;

        PlayUISound(clickSound);
    }

    private void PlayUISound(AudioClip clip)
    {
        if (clip == null) return;

        float sfxVolume = (AudioManager.Instance != null)
            ? AudioManager.Instance.GetSFXVolume()
            : PlayerPrefs.GetFloat("SFXVolume", 0.85f);

        float finalVolume = Mathf.Clamp01(sfxVolume * volumeMultiplier);
        if (finalVolume <= 0.001f) return;

        EnsureAudioSource();
        sharedUISource.PlayOneShot(clip, finalVolume);
    }

    private static void EnsureAudioSource()
    {
        if (sharedUISource != null) return;

        GameObject audioObj = new GameObject("UI_AudioSource");
        DontDestroyOnLoad(audioObj);

        sharedUISource = audioObj.AddComponent<AudioSource>();
        sharedUISource.playOnAwake = false;
        sharedUISource.spatialBlend = 0f; // صوت 2D واضح في كل الشاشة
        sharedUISource.ignoreListenerPause = true;
    }
}
