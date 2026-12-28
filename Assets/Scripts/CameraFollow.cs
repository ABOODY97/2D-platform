using System.Collections;
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("إعدادات التتبع الأساسية")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(0f, 1.5f, -10f);
    [SerializeField] private float smoothTimeX = 0.16f; // سرعة اللحاق أفقياً
    [SerializeField] private float smoothTimeY = 0.28f; // أهدأ رأسياً لتنعيم القفزات

    [Header("1. النظر للأمام (Look-Ahead)")]
    [SerializeField] private float lookAheadDistance = 2.2f;
    [SerializeField] private float lookAheadSmoothTime = 0.3f;

    [Header("2. الزوم الديناميكي (Dynamic Zoom)")]
    [SerializeField] private float runZoomOut = 0.45f;      // توسعة خفيفة عند الركض
    [SerializeField] private float fallZoomOut = 0.65f;     // توسعة إضافية عند السقوط السريع
    [SerializeField] private float zoomSmoothTime = 0.4f;

    [Header("3. حدود الكاميرا (اختياري)")]
    [SerializeField] private bool useMinYLimit = false;
    [SerializeField] private float minY = -1.5f;

    private Camera cam;
    private Rigidbody2D targetRb;
    private SpriteRenderer targetSr;

    private Vector3 smoothPosition;
    private float velX, velY;
    private float currentLookAheadX;
    private float lookAheadVel;

    private float baseOrthoSize = 5f;
    private float currentOrthoSize = 5f;
    private float currentZoomVel;
    private float zoomPunchOffset = 0f;

    private Vector3 shakeOffset = Vector3.zero;
    private Coroutine shakeCoroutine;

    private bool isCinematicZoomActive = false;
    private Transform cinematicTarget;
    private Vector2 cinematicFocusOffset;
    private float cinematicTargetOrthoSize = 4.2f;
    private float cinematicDuration = 0.85f;
    private float cinematicElapsed = 0f;
    private Vector3 cinematicStartPos;
    private float cinematicStartOrthoSize = 5f;

    void Start()
    {
        cam = GetComponent<Camera>();
        if (cam != null)
        {
            baseOrthoSize = cam.orthographicSize;
            currentOrthoSize = baseOrthoSize;
        }

        if (target != null)
        {
            targetRb = target.GetComponent<Rigidbody2D>();
            targetSr = target.GetComponent<SpriteRenderer>();
            smoothPosition = new Vector3(target.position.x + offset.x, target.position.y + offset.y, -10f);
        }
        else
        {
            smoothPosition = transform.position;
        }
    }

    void LateUpdate()
    {
        if (isCinematicZoomActive)
        {
            if (cinematicTarget == null)
            {
                ClearCinematicZoom();
            }
            else
            {
                cinematicElapsed += Time.unscaledDeltaTime;
                float t = cinematicDuration > 0.001f ? Mathf.Clamp01(cinematicElapsed / cinematicDuration) : 1f;
                float eased = 1f - Mathf.Pow(1f - t, 3f); // Cubic ease-out

                Vector3 goalPos = new Vector3(
                    cinematicTarget.position.x + cinematicFocusOffset.x,
                    cinematicTarget.position.y + cinematicFocusOffset.y,
                    -10f);

                transform.position = Vector3.Lerp(cinematicStartPos, goalPos, eased);

                if (cam != null && cam.orthographic)
                {
                    cam.orthographicSize = Mathf.Lerp(cinematicStartOrthoSize, cinematicTargetOrthoSize, eased);
                }

                return;
            }
        }

        if (target == null) return;

        // 1. إزاحة النظر للأمام حسب اتجاه وجه اللاعب
        float facingDir = (targetSr != null && targetSr.flipX) ? -1f : 1f;
        float targetLookAhead = facingDir * lookAheadDistance;
        currentLookAheadX = Mathf.SmoothDamp(currentLookAheadX, targetLookAhead, ref lookAheadVel, lookAheadSmoothTime);

        // 2. تتبع ناعم بفيزياء SmoothDamp وفصل المحور الأفقي عن الرأسي
        float desiredX = target.position.x + offset.x + currentLookAheadX;
        float desiredY = target.position.y + offset.y;

        if (useMinYLimit && desiredY < minY)
            desiredY = minY;

        float newX = Mathf.SmoothDamp(smoothPosition.x, desiredX, ref velX, smoothTimeX);
        float newY = Mathf.SmoothDamp(smoothPosition.y, desiredY, ref velY, smoothTimeY);
        smoothPosition = new Vector3(newX, newY, -10f);

        transform.position = smoothPosition + shakeOffset;

        // 3. الزوم الديناميكي + نبضة الصدمة الفورية
        if (cam != null && cam.orthographic)
        {
            float speedZoom = 0f;
            if (targetRb != null)
            {
                if (Mathf.Abs(targetRb.linearVelocity.x) > 1f)
                    speedZoom += runZoomOut;

                if (targetRb.linearVelocity.y < -6f)
                    speedZoom += fallZoomOut;
            }

            float targetSize = baseOrthoSize + speedZoom;
            currentOrthoSize = Mathf.SmoothDamp(currentOrthoSize, targetSize, ref currentZoomVel, zoomSmoothTime);

            // عودة سريعة بعد نبضة الزوم (Zoom Punch)
            zoomPunchOffset = Mathf.Lerp(zoomPunchOffset, 0f, 10f * Time.deltaTime);

            cam.orthographicSize = currentOrthoSize + zoomPunchOffset;
        }
    }

    public void StartCinematicZoom(Transform focusTarget, float targetOrthoSize, float duration, Vector2 focusOffset)
    {
        if (focusTarget == null) return;

        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
            shakeCoroutine = null;
        }
        shakeOffset = Vector3.zero;

        if (cam == null) cam = GetComponent<Camera>();

        cinematicTarget = focusTarget;
        cinematicTargetOrthoSize = targetOrthoSize;
        cinematicDuration = Mathf.Max(0.01f, duration);
        cinematicFocusOffset = focusOffset;
        cinematicElapsed = 0f;
        cinematicStartPos = transform.position;
        cinematicStartOrthoSize = (cam != null && cam.orthographic) ? cam.orthographicSize : baseOrthoSize;
        isCinematicZoomActive = true;
    }

    public void ClearCinematicZoom()
    {
        isCinematicZoomActive = false;
        cinematicTarget = null;
        smoothPosition = transform.position;
        if (cam != null && cam.orthographic)
            currentOrthoSize = cam.orthographicSize;
    }

    // نبضة زوم فورية (سالب = تقريب خاطف عند الضربة، موجب = تبعيد خاطف)
    public void ZoomPunch(float amount)
    {
        zoomPunchOffset = amount;
    }

    // اهتزاز يشتد تدريجياً (مستخدم في تسلسل الموت)
    public void StartEscalatingShake(float duration, float startIntensity, float endIntensity)
    {
        if (shakeCoroutine != null)
            StopCoroutine(shakeCoroutine);

        shakeCoroutine = StartCoroutine(EscalatingShakeRoutine(duration, startIntensity, endIntensity));
    }

    // صدمة اهتزاز سريعة (للانفجار أو الضرر أو الدعس)
    public void StartShake(float duration, float intensity)
    {
        if (shakeCoroutine != null)
            StopCoroutine(shakeCoroutine);

        shakeCoroutine = StartCoroutine(EscalatingShakeRoutine(duration, intensity, 0f));
    }

    private IEnumerator EscalatingShakeRoutine(float duration, float startIntensity, float endIntensity)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            float currentIntensity = Mathf.Lerp(startIntensity, endIntensity, t);

            Vector2 randomPoint = Random.insideUnitCircle * currentIntensity;
            shakeOffset = new Vector3(randomPoint.x, randomPoint.y, 0f);

            elapsed += Time.deltaTime;
            yield return null;
        }

        shakeOffset = Vector3.zero;
    }
}
