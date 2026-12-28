using System.Collections;
using UnityEngine;

public class PlayerBlinkDash : MonoBehaviour
{
    [Header("إعدادات Blink / Dash (Shift)")]
    [SerializeField] private float dashSpeed = 19f;
    [SerializeField] private float dashDuration = 0.14f;
    [SerializeField] private float dashCooldown = 1.0f;
    [SerializeField] private float afterimageInterval = 0.03f;

    [Header("تأثيرات الظل والوميض والكاميرا")]
    [SerializeField] private Color afterimageColor = new Color(0.35f, 0.9f, 1f, 0.65f);
    [SerializeField] private float afterimageLifetime = 0.18f;
    [SerializeField] private Color readyFlashColor = new Color(0.55f, 0.95f, 1f, 1f);
    [SerializeField] private float readyFlashDuration = 0.08f;
    [SerializeField] private float cameraZoomPunch = -0.12f;

    [Header("شريط التبريد أسفل اللاعب (World-Space)")]
    [SerializeField] private Color barBgColor = new Color(0.05f, 0.08f, 0.12f, 0.85f);
    [SerializeField] private Color barFillColor = new Color(0.35f, 0.92f, 1f, 1f);

    private const float BarBgWidth = 0.96f;
    private const float BarBgHeight = 0.12f;
    private const float BarFillMaxWidth = 0.88f;
    private const float BarFillHeight = 0.06f;

    private static Sprite cachedPixelSprite;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private PlayerMovement playerMovement;
    private PlayerHealth playerHealth;
    private CameraFollow cameraFollow;

    private bool isDashing = false;
    private bool canAirDash = true;
    private float dashTimer = 0f;
    private float cooldownTimer = 0f;
    private float afterimageTimer = 0f;
    private float dashDirection = 1f;
    private float savedGravityScale = 1f;

    private Coroutine readyFlashCoroutine;
    private bool isFlashingReady = false;
    private Color colorBeforeReadyFlash = Color.white;

    private GameObject barRoot;
    private Transform barFillTransform;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        playerMovement = GetComponent<PlayerMovement>();
        playerHealth = GetComponent<PlayerHealth>();
    }

    void Start()
    {
        cameraFollow = FindFirstObjectByType<CameraFollow>();
        if (rb != null)
            savedGravityScale = rb.gravityScale;

        BuildCooldownBar();
    }

    void Update()
    {
        if (PauseMenu.IsPaused) return;

        if (LevelFinish.IsVictorySequenceActive || (playerMovement != null && playerMovement.IsInputLocked))
        {
            if (isDashing)
                EndDash();

            SetBarVisible(false);
            return;
        }

        if (playerHealth != null && playerHealth.IsDead)
        {
            if (isDashing)
                EndDash();

            SetBarVisible(false);
            return;
        }

        bool grounded = playerMovement != null && playerMovement.IsGrounded;
        if (!isDashing && grounded)
        {
            canAirDash = true;
        }

        // Update dash cooldown and world-space bar
        if (cooldownTimer > 0f)
        {
            cooldownTimer = Mathf.Max(0f, cooldownTimer - Time.deltaTime);

            if (cooldownTimer > 0f)
            {
                float progress = 1f - (cooldownTimer / Mathf.Max(0.001f, dashCooldown));
                UpdateCooldownBar(progress);
            }
            else
            {
                SetBarVisible(false);
                TriggerReadyFlash();
            }
        }

        // Handle active dash
        if (isDashing)
        {
            dashTimer -= Time.deltaTime;
            afterimageTimer -= Time.deltaTime;

            if (afterimageTimer <= 0f)
            {
                BlinkAfterimage.Spawn(sr, afterimageColor, afterimageLifetime);
                afterimageTimer = afterimageInterval;
            }

            if (dashTimer <= 0f)
            {
                EndDash();
            }

            return;
        }

        // Trigger Blink/Dash with LeftShift or RightShift
        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
        {
            if (cooldownTimer > 0f)
                return;

            if (!grounded)
            {
                if (!canAirDash)
                    return;

                canAirDash = false;
            }

            StartDash();
        }
    }

    void FixedUpdate()
    {
        if (isDashing && rb != null)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);
        }
    }

    private void StartDash()
    {
        float inputX = Input.GetAxisRaw("Horizontal");
        if (Mathf.Abs(inputX) > 0.01f)
            dashDirection = Mathf.Sign(inputX);
        else
            dashDirection = playerMovement != null ? playerMovement.FacingDirection : 1f;

        if (sr != null)
            sr.flipX = dashDirection < 0f;

        if (rb != null)
            savedGravityScale = (playerMovement != null && playerMovement.DefaultGravity > 0f)
                ? playerMovement.DefaultGravity
                : rb.gravityScale;

        isDashing = true;
        dashTimer = dashDuration;
        cooldownTimer = dashCooldown;
        afterimageTimer = afterimageInterval;

        if (playerMovement != null)
            playerMovement.IsDashing = true;

        if (playerHealth != null)
            playerHealth.SetDashInvulnerable(true);

        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);
        }

        BlinkAfterimage.Spawn(sr, afterimageColor, afterimageLifetime);
        UpdateCooldownBar(0f);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayTeleport();

        if (cameraFollow != null && Mathf.Abs(cameraZoomPunch) > 0.001f)
            cameraFollow.ZoomPunch(cameraZoomPunch);
    }

    private void EndDash()
    {
        isDashing = false;

        if (playerMovement != null)
            playerMovement.IsDashing = false;

        if (playerHealth != null)
            playerHealth.SetDashInvulnerable(false);

        if (rb != null)
        {
            rb.gravityScale = savedGravityScale > 0f ? savedGravityScale : 1f;
            float maxExitSpeed = playerMovement != null ? playerMovement.MoveSpeed : 7f;
            float clampedX = Mathf.Clamp(rb.linearVelocity.x, -maxExitSpeed, maxExitSpeed);
            rb.linearVelocity = new Vector2(clampedX, rb.linearVelocity.y);
        }
    }

    private void TriggerReadyFlash()
    {
        if (sr == null || (playerHealth != null && playerHealth.IsDead))
            return;

        if (readyFlashCoroutine != null)
        {
            StopCoroutine(readyFlashCoroutine);
            if (isFlashingReady && sr.color == readyFlashColor)
                sr.color = colorBeforeReadyFlash;
        }

        readyFlashCoroutine = StartCoroutine(ReadyFlashRoutine());
    }

    private IEnumerator ReadyFlashRoutine()
    {
        isFlashingReady = true;
        colorBeforeReadyFlash = sr.color;
        sr.color = readyFlashColor;

        float elapsed = 0f;
        while (elapsed < readyFlashDuration)
        {
            if (playerHealth != null && playerHealth.IsDead)
            {
                isFlashingReady = false;
                readyFlashCoroutine = null;
                yield break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // Only restore if no other system (e.g., Speed Boost or DeathSequence) changed the tint meanwhile
        if (sr != null && sr.color == readyFlashColor)
            sr.color = colorBeforeReadyFlash;

        isFlashingReady = false;
        readyFlashCoroutine = null;
    }

    private void BuildCooldownBar()
    {
        if (barRoot != null)
            return;

        Sprite pixelSprite = GetPixelSprite();
        int baseOrder = sr != null ? sr.sortingOrder : 0;

        Collider2D col = GetComponent<Collider2D>();
        float worldFootOffsetY = col != null ? -(col.bounds.extents.y + 0.18f) : -0.65f;

        float invScaleX = 1f / Mathf.Max(Mathf.Abs(transform.lossyScale.x), 0.001f);
        float invScaleY = 1f / Mathf.Max(Mathf.Abs(transform.lossyScale.y), 0.001f);

        barRoot = new GameObject("DashCooldownBar");
        barRoot.transform.SetParent(transform, false);
        barRoot.transform.localPosition = new Vector3(0f, worldFootOffsetY * invScaleY, 0f);
        barRoot.transform.localRotation = Quaternion.identity;
        barRoot.transform.localScale = new Vector3(invScaleX, invScaleY, 1f);

        GameObject bgObj = new GameObject("Background");
        bgObj.transform.SetParent(barRoot.transform, false);
        bgObj.transform.localPosition = Vector3.zero;
        bgObj.transform.localScale = new Vector3(BarBgWidth, BarBgHeight, 1f);
        SpriteRenderer bgSr = bgObj.AddComponent<SpriteRenderer>();
        bgSr.sprite = pixelSprite;
        bgSr.color = barBgColor;
        bgSr.sortingLayerID = sr != null ? sr.sortingLayerID : 0;
        bgSr.sortingOrder = baseOrder + 5;

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(barRoot.transform, false);
        barFillTransform = fillObj.transform;
        SpriteRenderer fillSr = fillObj.AddComponent<SpriteRenderer>();
        fillSr.sprite = pixelSprite;
        fillSr.color = barFillColor;
        fillSr.sortingLayerID = sr != null ? sr.sortingLayerID : 0;
        fillSr.sortingOrder = baseOrder + 6;

        UpdateCooldownBar(0f);
        barRoot.SetActive(false);
    }

    private void UpdateCooldownBar(float normalizedProgress)
    {
        if (barRoot == null || barFillTransform == null)
            return;

        if (!barRoot.activeSelf)
            barRoot.SetActive(true);

        float clamped = Mathf.Clamp01(normalizedProgress);
        float currentWidth = BarFillMaxWidth * clamped;
        barFillTransform.localScale = new Vector3(currentWidth, BarFillHeight, 1f);
        barFillTransform.localPosition = new Vector3(-BarFillMaxWidth * 0.5f + currentWidth * 0.5f, 0f, 0f);
    }

    private void SetBarVisible(bool visible)
    {
        if (barRoot != null && barRoot.activeSelf != visible)
            barRoot.SetActive(visible);
    }

    private static Sprite GetPixelSprite()
    {
        if (cachedPixelSprite != null)
            return cachedPixelSprite;

        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();

        cachedPixelSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        return cachedPixelSprite;
    }

    void OnDisable()
    {
        if (isDashing)
            EndDash();

        if (readyFlashCoroutine != null)
        {
            StopCoroutine(readyFlashCoroutine);
            readyFlashCoroutine = null;
        }

        if (isFlashingReady && sr != null && sr.color == readyFlashColor)
            sr.color = colorBeforeReadyFlash;

        isFlashingReady = false;
        SetBarVisible(false);
    }
}
