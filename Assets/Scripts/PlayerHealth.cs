using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using DreamNoms.HeartSystem;
using DreamNoms.HeartSystem.EventSystem;
using DreamNoms.HeartSystem.Effect;

public class PlayerHealth : MonoBehaviour
{
    [Header("ربط نظام القلوب (HeartContainer)")]
    [SerializeField] private HealthController healthController;
    [SerializeField] private HeartEvents heartEvents;
    [SerializeField] private HeartEffectSystem heartEffectSystem;

    [Header("تأثيرات القلوب (من Create > Heart Effects)")]
    [SerializeField] private HeartEffectSO damageBlinkEffect;
    [SerializeField] private HeartEffectSO lowHealthBlinkEffect;

    [Header("إعدادات اهتزاز القلوب عند الكسر")]
    [SerializeField] private float uiShakeDuration = 0.2f;
    [SerializeField] private float uiShakeStrength = 10f;

    [Header("إعدادات الضرر والعودة للـ Checkpoint")]
    [SerializeField] private float invincibilityTime = 1.2f;
    [SerializeField] private float hurtBounceForce = 6f;
    [SerializeField] private Transform respawnPoint;

    [Header("إعدادات الموت الدرامي والانفجار")]
    [SerializeField] private GameObject deathBloodPrefab;
    [SerializeField] private float deathBuildupDuration = 0.85f;
    [SerializeField] private float startShakeIntensity = 0.05f;
    [SerializeField] private float endShakeIntensity = 0.45f;
    [SerializeField] private float explosionShakeIntensity = 0.65f;
    [SerializeField] private float restartDelay = 1.0f;

    private bool isInvincible = false;
    private bool isDead = false;
    private bool isLowHealth = false;
    private float missingHealth = 0f;

    public bool IsDead => isDead;
    public bool IsDashInvulnerable { get; private set; }
    public bool IsVictoryInvulnerable { get; private set; }

    public void SetDashInvulnerable(bool active)
    {
        IsDashInvulnerable = active;
    }

    public void SetVictoryInvulnerable(bool active)
    {
        IsVictoryInvulnerable = active;
    }

    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private PlayerMovement playerMovement;
    private Animator anim;
    private CameraFollow cameraFollow;

    private RectTransform heartsRect;
    private Vector2 heartsOriginalPos;
    private Coroutine uiFeedbackCoroutine;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        playerMovement = GetComponent<PlayerMovement>();
        anim = GetComponent<Animator>();
        cameraFollow = FindFirstObjectByType<CameraFollow>();

        if (healthController == null || !healthController.gameObject.scene.IsValid())
            healthController = FindFirstObjectByType<HealthController>();

        if (heartEvents == null || !heartEvents.gameObject.scene.IsValid())
            heartEvents = FindFirstObjectByType<HeartEvents>();

        if (heartEffectSystem == null || !heartEffectSystem.gameObject.scene.IsValid())
            heartEffectSystem = FindFirstObjectByType<HeartEffectSystem>();

        if (respawnPoint == null)
        {
            GameObject rp = GameObject.Find("RespawnPoint");
            if (rp != null) respawnPoint = rp.transform;
        }

        if (healthController != null)
        {
            heartsRect = healthController.GetComponent<RectTransform>();
            if (heartsRect != null)
                heartsOriginalPos = heartsRect.anchoredPosition;
        }
    }

    private void OnEnable()
    {
        if (heartEvents == null) return;

        heartEvents.OnDeath += HandleDeath;
        heartEvents.OnEnteredLowHealth += HandleLowHealthEnter;
        heartEvents.OnExitLowHealth += HandleLowHealthExit;
    }

    private void OnDisable()
    {
        if (heartEvents == null) return;

        heartEvents.OnDeath -= HandleDeath;
        heartEvents.OnEnteredLowHealth -= HandleLowHealthEnter;
        heartEvents.OnExitLowHealth -= HandleLowHealthExit;
    }

    public void TakeDamage(float amount, bool forceRespawn = false)
    {
        if (IsVictoryInvulnerable)
            return;

        if (IsDashInvulnerable && !forceRespawn)
            return;

        if (HardcoreMode.IsHardcoreActive){
            LevelRunTracker.NotifyPlayerDeath();
            HardcoreMode.HandleHardcoreDeath();
            return;}

        if (isDead) return;
        if (isInvincible && !forceRespawn) return;
        if (healthController == null) return;

        healthController.TakeDamage(amount);
        missingHealth += amount;

        if (isDead) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayHurt();

        if (cameraFollow != null)
        {
            cameraFollow.StartShake(0.15f, 0.2f);
            cameraFollow.ZoomPunch(-0.25f);
        }

        if (uiFeedbackCoroutine != null)
            StopCoroutine(uiFeedbackCoroutine);
        uiFeedbackCoroutine = StartCoroutine(HeartBreakFeedback());

        if (forceRespawn)
        {
            TeleportToRespawn();
        }
        else if (rb != null)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, hurtBounceForce);
        }

        StopCoroutine(nameof(InvincibilityFlash));
        StartCoroutine(InvincibilityFlash());
    }

    private void HandleDeath()
    {
        if (isDead) return;
        isDead = true;
        isLowHealth = false;
        LevelRunTracker.NotifyPlayerDeath();

        StopAllCoroutines();
        if (heartsRect != null) heartsRect.anchoredPosition = heartsOriginalPos;
        if (heartEffectSystem != null) heartEffectSystem.StopAllEffects();

        StartCoroutine(DeathSequence());
    }

    private IEnumerator DeathSequence()
    {
        if (playerMovement != null) playerMovement.enabled = false;
        if (anim != null) anim.enabled = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }
        if (sr != null) sr.enabled = true;

        if (cameraFollow != null)
            cameraFollow.StartEscalatingShake(deathBuildupDuration, startShakeIntensity, endShakeIntensity);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayDeathBuildup();

        Vector3 deathPos = transform.position;
        Color originalColor = (sr != null) ? sr.color : Color.white;
        float elapsed = 0f;

        while (elapsed < deathBuildupDuration)
        {
            float t = elapsed / deathBuildupDuration;

            Vector2 playerShake = Random.insideUnitCircle * Mathf.Lerp(0.02f, 0.16f, t);
            transform.position = deathPos + new Vector3(playerShake.x, playerShake.y, 0f);

            if (sr != null)
                sr.color = Color.Lerp(originalColor, Color.red, t);

            elapsed += Time.deltaTime;
            yield return null;
        }

        transform.position = deathPos;
        if (sr != null) sr.enabled = false;

        if (deathBloodPrefab != null)
            Instantiate(deathBloodPrefab, deathPos, Quaternion.identity);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayExplosion();

        if (cameraFollow != null)
            cameraFollow.StartShake(0.25f, explosionShakeIntensity);

        yield return new WaitForSeconds(restartDelay);

        if (HardcoreMode.IsHardcoreActive)
        {
            HardcoreMode.HandleHardcoreDeath();
        }
        else
        {
            SceneTransitionManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    private void HandleLowHealthEnter()
    {
        isLowHealth = true;
        if (heartEffectSystem != null && lowHealthBlinkEffect != null)
            heartEffectSystem.BeginEffect(lowHealthBlinkEffect);
    }

    private void HandleLowHealthExit()
    {
        isLowHealth = false;
        if (heartEffectSystem != null && lowHealthBlinkEffect != null)
            heartEffectSystem.StopEffect(lowHealthBlinkEffect);
    }

    private void TeleportToRespawn()
    {
        if (rb != null) rb.linearVelocity = Vector2.zero;
        if (respawnPoint != null) transform.position = respawnPoint.position;
    }

    private IEnumerator HeartBreakFeedback()
    {
        if (heartEffectSystem != null && damageBlinkEffect != null)
            heartEffectSystem.BeginEffect(damageBlinkEffect);

        float elapsed = 0f;
        while (elapsed < uiShakeDuration)
        {
            if (heartsRect != null)
            {
                Vector2 randomOffset = Random.insideUnitCircle * uiShakeStrength;
                heartsRect.anchoredPosition = heartsOriginalPos + randomOffset;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (heartsRect != null)
            heartsRect.anchoredPosition = heartsOriginalPos;

        if (heartEffectSystem != null && damageBlinkEffect != null)
            heartEffectSystem.StopEffect(damageBlinkEffect);

        if (isLowHealth && heartEffectSystem != null && lowHealthBlinkEffect != null)
            heartEffectSystem.BeginEffect(lowHealthBlinkEffect);
    }

    private IEnumerator InvincibilityFlash()
    {
        isInvincible = true;
        float elapsed = 0f;

        while (elapsed < invincibilityTime)
        {
            if (sr != null) sr.enabled = !sr.enabled;
            yield return new WaitForSeconds(0.1f);
            elapsed += 0.1f;
        }

        if (sr != null) sr.enabled = true;
        isInvincible = false;
    }

    public bool Heal(float amount)
    {
        if (isDead || healthController == null) return false;

        // 1. منع الشفاء إذا لم يفقد اللاعب أي قلب
        if (missingHealth <= 0.01f) return false;

        // 2. فحص إضافي عبر Reflection للمتغيرات والخصائص الخاصة والعامة
        if (IsAtFullHealth())
        {
            missingHealth = 0f;
            return false;
        }

        var hcType = healthController.GetType();
        var healMethod = hcType.GetMethod("Heal", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                      ?? hcType.GetMethod("AddHealth", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                      ?? hcType.GetMethod("RestoreHealth", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        if (healMethod != null)
            healMethod.Invoke(healthController, new object[] { amount });
        else
            healthController.TakeDamage(-amount);

        missingHealth = Mathf.Max(0f, missingHealth - amount);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayCheckpoint();

        return true;
    }

    private bool IsAtFullHealth()
    {
        var hcType = healthController.GetType();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        float current = -1f;
        float max = -1f;

        string[] currentNames = { "CurrentHealth", "currentHealth", "Health", "health", "CurrentHearts", "currentHearts" };
        string[] maxNames = { "MaxHealth", "maxHealth", "MaxHearts", "maxHearts" };

        foreach (string name in currentNames)
        {
            var prop = hcType.GetProperty(name, flags);
            if (prop != null) { current = System.Convert.ToSingle(prop.GetValue(healthController)); break; }

            var field = hcType.GetField(name, flags);
            if (field != null) { current = System.Convert.ToSingle(field.GetValue(healthController)); break; }
        }

        foreach (string name in maxNames)
        {
            var prop = hcType.GetProperty(name, flags);
            if (prop != null) { max = System.Convert.ToSingle(prop.GetValue(healthController)); break; }

            var field = hcType.GetField(name, flags);
            if (field != null) { max = System.Convert.ToSingle(field.GetValue(healthController)); break; }
        }

        if (current >= 0f && max > 0f)
            return current >= max - 0.01f;

        return false;
    }
}
