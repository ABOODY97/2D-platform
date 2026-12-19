using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public class UIPanelAnimator : MonoBehaviour
{
    [Header("إعدادات الأنيميشن")]
    [SerializeField] private float openDuration = 0.18f;      // سرعة الفتح
    [SerializeField] private float closeDuration = 0.14f;     // سرعة الإغلاق
    [SerializeField] private float closedScale = 0.85f;       // حجم اللوحة عند الاختفاء

    [Header("اختياري: الإطار الداخلي فقط")]
    [SerializeField] private RectTransform contentToScale;    // اتركه فارغاً لتكبير اللوحة كاملة، أو اسحب القالب الداخلي ليتكبر وحده بينما تتلاشى الخلفية

    private CanvasGroup canvasGroup;
    private Transform targetTransform;
    private Vector3 originalScale;
    private Coroutine currentRoutine;
    private bool isInitialized = false;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        if (isInitialized) return;

        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        targetTransform = (contentToScale != null) ? contentToScale : transform;
        originalScale = targetTransform.localScale;
        isInitialized = true;
    }

    public void Open(Action onComplete = null)
    {
        EnsureInitialized();
        gameObject.SetActive(true);

        if (currentRoutine != null)
            StopCoroutine(currentRoutine);

        currentRoutine = StartCoroutine(AnimateOpen(onComplete));
    }

    public void Close(Action onComplete = null)
    {
        EnsureInitialized();

        if (!gameObject.activeInHierarchy)
        {
            onComplete?.Invoke();
            return;
        }

        if (currentRoutine != null)
            StopCoroutine(currentRoutine);

        currentRoutine = StartCoroutine(AnimateClose(onComplete));
    }

    private IEnumerator AnimateOpen(Action onComplete)
    {
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = true;

        float elapsed = 0f;
        Vector3 startScale = originalScale * closedScale;

        canvasGroup.alpha = 0f;
        targetTransform.localScale = startScale;

        while (elapsed < openDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / openDuration);

            // منحنى EaseOutBack يعطي نبضة لطيفة عند ظهور القائمة
            float c1 = 1.70158f;
            float c3 = c1 + 1f;
            float scaleT = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);

            canvasGroup.alpha = t;
            targetTransform.localScale = Vector3.LerpUnclamped(startScale, originalScale, scaleT);

            yield return null;
        }

        canvasGroup.alpha = 1f;
        targetTransform.localScale = originalScale;
        canvasGroup.interactable = true;

        currentRoutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator AnimateClose(Action onComplete)
    {
        // منع النقر المتكرر على الأزرار أثناء حركة الإغلاق
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        float elapsed = 0f;
        float startAlpha = canvasGroup.alpha;
        Vector3 startScale = targetTransform.localScale;
        Vector3 endScale = originalScale * closedScale;

        while (elapsed < closeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / closeDuration);
            float easeIn = t * t;

            canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
            targetTransform.localScale = Vector3.Lerp(startScale, endScale, easeIn);

            yield return null;
        }

        canvasGroup.alpha = 0f;
        targetTransform.localScale = originalScale;
        gameObject.SetActive(false);

        currentRoutine = null;
        onComplete?.Invoke();
    }
}
