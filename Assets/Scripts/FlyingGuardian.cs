using System.Collections;
using UnityEngine;

public class FlyingGuardian : MonoBehaviour
{
    private enum GuardianState { Guarding, Chasing, Attacking, Hurt, Returning }

    [Header("نظام الصحة ومقدار الضرر")]
    [SerializeField] private float maxHealth = 2f;                 // صحة الخفاش (مثلاً 2 = يموت بدعستين أو طلقتين)
    [SerializeField] private float stompDamage = 1f;               // مقدار الضرر الذي يسببه دعس اللاعب على الخفاش
    [SerializeField] private float contactDamage = 0.5f;           // ضرر ملامسة جسم الخفاش العادية
    [SerializeField] private float attackDamage = 1f;              // ضرر هجمة الانقضاض والعضّ
    [SerializeField] private float hurtStunDuration = 0.35f;       // مدة تراجع الخفاش عند إصابته
    [SerializeField] private float hurtKnockbackForce = 4.5f;

    [Header("تقنية الهجوم الانقضاضي (BatAttack)")]
    [SerializeField] private float attackRange = 2.6f;             // مسافة بدء الهجوم (الدائرة الحمراء في Scene)
    [SerializeField] private float attackCooldown = 1.8f;          // مهلة الانتظار بين كل هجمة وأخرى
    [SerializeField] private float attackWindupTime = 0.32f;       // زمن التحضير وضم الأجنحة قبل الاندفاع
    [SerializeField] private float attackLungeDuration = 0.25f;    // مدة الاندفاع والضربة
    [SerializeField] private float attackRecoveryTime = 0.25f;     // زمن الاستعادة بعد الهجوم
    [SerializeField] private float attackLungeSpeed = 10.5f;       // سرعة الاندفاع نحو اللاعب
    [SerializeField] private float attackHitRadius = 0.85f;        // نطاق إصابة العضّة أثناء الاندفاع

    [Header("نطاق الحراسة والدورية")]
    [SerializeField] private float territoryRadius = 6f;
    [SerializeField] private float patrolWidth = 1.8f;
    [SerializeField] private float patrolHeight = 0.6f;
    [SerializeField] private float patrolSpeed = 2f;

    [Header("إعدادات المطاردة والعودة")]
    [SerializeField] private float chaseSpeed = 4.8f;
    [SerializeField] private float returnSpeed = 3.5f;
    [SerializeField] private float acceleration = 12f;
    [SerializeField] private float knockbackOnHit = 4f;
    [SerializeField] private bool spriteFacesLeft = false;

    [Header("إعدادات الدعس والموت الفيزيائي (السقوط وبقاء الجثة)")]
    [SerializeField] private float bounceForce = 8.5f;
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float highAltitudeThreshold = 2.5f;
    [SerializeField] private float corpseGroundOffset = 0.45f;
    [SerializeField] private float deathGravityScale = 3f;
    [SerializeField] private float fallDestroyYLimit = -20f;
    [SerializeField] private GameObject deathEffectPrefab;

    [Header("صوت رفرفة الأجنحة (اختياري - عبر Animation Event)")]
    [SerializeField] private AudioSource localAudioSource;
    [SerializeField] private AudioClip wingFlapClip;
    [Range(0f, 2.5f)] [SerializeField] private float flapMaxVolume = 1f;
    [SerializeField] private float flapHearDistance = 8f;

    private GuardianState currentState = GuardianState.Guarding;
    private Vector3 homePosition;
    private float currentHealth;
    private float patrolAngle = 0f;
    private float attackCooldownTimer = 0f;
    private float hurtInvincibilityTimer = 0f;
    private bool isDead = false;

    public bool IsDead => isDead;

    private Color originalColor = Color.white;
    private Coroutine activeActionCoroutine;

    private Transform player;
    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private Animator anim;

    void Start()
    {
        homePosition = transform.position;
        currentHealth = maxHealth;

        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();

        if (localAudioSource == null)
            localAudioSource = GetComponent<AudioSource>();

        if (sr != null)
            originalColor = sr.color;

        if (rb != null)
            rb.gravityScale = 0f;

        PlayerMovement playerScript = FindFirstObjectByType<PlayerMovement>();
        if (playerScript != null)
            player = playerScript.transform;
    }

    void Update()
    {
        if (isDead || player == null) return;

        if (attackCooldownTimer > 0f)
            attackCooldownTimer -= Time.deltaTime;

        if (hurtInvincibilityTimer > 0f)
            hurtInvincibilityTimer -= Time.deltaTime;

        // لا نغيّر الحالة أثناء تنفيذ هجوم أو أثناء التضرر
        if (currentState == GuardianState.Attacking || currentState == GuardianState.Hurt)
            return;

        float playerDistFromHome = Vector2.Distance(player.position, homePosition);
        float distToPlayer = Vector2.Distance(transform.position, player.position);

        switch (currentState)
        {
            case GuardianState.Guarding:
                if (playerDistFromHome <= territoryRadius)
                    currentState = GuardianState.Chasing;
                break;

            case GuardianState.Chasing:
                if (playerDistFromHome > territoryRadius * 1.25f)
                {
                    currentState = GuardianState.Returning;
                }
                else if (distToPlayer <= attackRange && attackCooldownTimer <= 0f)
                {
                    StartAttack();
                }
                break;

            case GuardianState.Returning:
                if (playerDistFromHome <= territoryRadius)
                    currentState = GuardianState.Chasing;
                else if (Vector2.Distance(transform.position, homePosition) < 0.35f)
                    currentState = GuardianState.Guarding;
                break;
        }
    }

    void FixedUpdate()
    {
        if (isDead) return;

        // أثناء الهجوم أو التضرر، الـ Coroutine يتحكم بسرعة الخفاش مباشرة
        if (currentState == GuardianState.Attacking || currentState == GuardianState.Hurt)
            return;

        Vector2 desiredVelocity = Vector2.zero;

        switch (currentState)
        {
            case GuardianState.Guarding:
                patrolAngle += patrolSpeed * Time.fixedDeltaTime;
                Vector2 targetHoverPos = new Vector2(
                    homePosition.x + Mathf.Cos(patrolAngle) * patrolWidth,
                    homePosition.y + Mathf.Sin(patrolAngle * 2f) * patrolHeight
                );
                Vector2 toHover = targetHoverPos - rb.position;
                desiredVelocity = toHover * 3f;
                break;

            case GuardianState.Chasing:
                if (player != null)
                {
                    Vector2 dirToPlayer = ((Vector2)player.position - rb.position).normalized;
                    float flapWave = Mathf.Sin(Time.time * 8f) * 0.6f;
                    desiredVelocity = dirToPlayer * chaseSpeed + new Vector2(0f, flapWave);
                }
                break;

            case GuardianState.Returning:
                Vector2 dirHome = ((Vector2)homePosition - rb.position).normalized;
                desiredVelocity = dirHome * returnSpeed;
                break;
        }

        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, desiredVelocity, acceleration * Time.fixedDeltaTime);
        UpdateFacing(rb.linearVelocity.x);
    }

    private void UpdateFacing(float dirX)
    {
        if (sr != null && Mathf.Abs(dirX) > 0.15f)
        {
            sr.flipX = spriteFacesLeft ? (dirX > 0f) : (dirX < 0f);
        }
    }

    // تُستدعى اختيارياً من Animation Event داخل BatFly في إطار نزول الجناح
    public void PlayWingFlap()
    {
        if (isDead || player == null || localAudioSource == null || wingFlapClip == null) return;

        float dist = Vector2.Distance(transform.position, player.position);
        if (dist <= flapHearDistance)
        {
            float volume = Mathf.Lerp(flapMaxVolume, flapMaxVolume * 0.15f, dist / flapHearDistance);
            localAudioSource.pitch = Random.Range(0.9f, 1.1f);
            localAudioSource.PlayOneShot(wingFlapClip, volume);
        }
    }


    // ================= نظام الهجوم الانقضاضي =================

    private void StartAttack()
    {
        currentState = GuardianState.Attacking;
        if (activeActionCoroutine != null)
            StopCoroutine(activeActionCoroutine);

        activeActionCoroutine = StartCoroutine(AttackRoutine());
    }

    private IEnumerator AttackRoutine()
    {
        // توجيه الخفاش نحو اللاعب وتشغيل أنيميشن وصوت الهجوم (تنبيه صوتي قبل الاندفاع)
        Vector2 dirToPlayer = (player != null) ? ((Vector2)player.position - rb.position).normalized : Vector2.right;
        UpdateFacing(dirToPlayer.x);

        if (anim != null && HasParameter("Attack"))
            anim.SetTrigger("Attack");

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayBatAttack();

        // 1. مرحلة التحضير (تراجع خفيف للخلف وللأعلى لبناء الإحساس بالانقضاض)
        Vector2 windupVel = (-dirToPlayer * 1.6f) + Vector2.up * 1.2f;
        float elapsed = 0f;
        while (elapsed < attackWindupTime)
        {
            if (isDead) yield break;
            rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, windupVel, 8f * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        // تحديث الاتجاه في لحظة الانطلاق لضمان دقة الانقضاض
        if (player != null)
            dirToPlayer = ((Vector2)player.position - rb.position).normalized;
        UpdateFacing(dirToPlayer.x);

        // 2. مرحلة الاندفاع وإلحاق الضرر
        bool hasDealtDamage = false;
        elapsed = 0f;
        while (elapsed < attackLungeDuration)
        {
            if (isDead) yield break;

            rb.linearVelocity = dirToPlayer * attackLungeSpeed;

            if (!hasDealtDamage)
            {
                Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, attackHitRadius);
                foreach (Collider2D hit in hits)
                {
                    PlayerHealth ph = hit.GetComponent<PlayerHealth>();
                    if (ph != null)
                    {
                        ph.TakeDamage(attackDamage);
                        hasDealtDamage = true;
                        break;
                    }
                }
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        // 3. مرحلة الاستعادة وتهدئة السرعة قبل العودة للمطاردة
        elapsed = 0f;
        while (elapsed < attackRecoveryTime)
        {
            if (isDead) yield break;
            rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, Vector2.zero, 7f * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        attackCooldownTimer = attackCooldown;
        currentState = GuardianState.Chasing;
        activeActionCoroutine = null;
    }

    // ================= نظام صحة الخفاش وتلقي الضرر =================

    // دالة عامة جاهزة للاستدعاء من الدعس أو من أسلحة اللاعب (سيوف/طلقات) لاحقاً
    public void TakeDamage(float damage, Vector2 hitSourcePosition)
    {
        if (isDead || hurtInvincibilityTimer > 0f) return;

        currentHealth -= damage;
        hurtInvincibilityTimer = 0.25f;

        if (currentHealth <= 0f)
        {
            Die();
            return;
        }

        // إلغاء الهجوم الحالي إذا تضرر الخفاش
        if (activeActionCoroutine != null)
            StopCoroutine(activeActionCoroutine);

        activeActionCoroutine = StartCoroutine(HurtRoutine(hitSourcePosition));
    }

    private IEnumerator HurtRoutine(Vector2 hitSourcePosition)
    {
        currentState = GuardianState.Hurt;

        if (anim != null)
        {
            if (HasParameter("Attack")) anim.ResetTrigger("Attack");
            if (HasParameter("Hurt")) anim.SetTrigger("Hurt");
        }

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayBatHurt();

        CameraFollow cam = FindFirstObjectByType<CameraFollow>();
        if (cam != null)
            cam.StartShake(0.08f, 0.1f);

        // ارتداد الخفاش بعيداً عن مصدر الضربة مع وميض أحمر سريع
        Vector2 knockDir = ((Vector2)transform.position - hitSourcePosition).normalized;
        if (knockDir == Vector2.zero) knockDir = Vector2.down;
        rb.linearVelocity = knockDir * hurtKnockbackForce;

        if (sr != null) sr.color = new Color(1f, 0.45f, 0.45f, 1f);

        float elapsed = 0f;
        while (elapsed < hurtStunDuration)
        {
            if (isDead) yield break;
            rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, Vector2.zero, 6f * Time.deltaTime);
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (sr != null) sr.color = originalColor;

        // إعطاء مهلة صغيرة قبل الهجمة التالية بعد التضرر
        attackCooldownTimer = Mathf.Max(attackCooldownTimer, 0.6f);
        currentState = GuardianState.Chasing;
        activeActionCoroutine = null;
    }

    // ================= التصادم والدعس =================

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isDead) return;
        TryStomp(other.gameObject, true);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (isDead || currentState == GuardianState.Hurt) return;

        if (TryStomp(collision.gameObject, false))
            return;

        PlayerHealth playerHealth = collision.gameObject.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            float dmg = (currentState == GuardianState.Attacking) ? attackDamage : contactDamage;
            playerHealth.TakeDamage(dmg);

            Vector2 pushAway = (transform.position - collision.transform.position).normalized;
            rb.linearVelocity = pushAway * knockbackOnHit;
        }
    }

    private bool TryStomp(GameObject otherObj, bool fromHeadZone)
    {
        PlayerMovement playerScript = otherObj.GetComponent<PlayerMovement>();
        if (playerScript == null) return false;

        Rigidbody2D playerRb = otherObj.GetComponent<Rigidbody2D>();
        if (playerRb == null) return false;

        bool isAboveBat = otherObj.transform.position.y > transform.position.y + (fromHeadZone ? -0.1f : 0.25f);
        bool isFallingOrLanding = playerRb.linearVelocity.y <= 1.5f;

        if (isAboveBat && isFallingOrLanding)
        {
            playerRb.linearVelocity = new Vector2(playerRb.linearVelocity.x, bounceForce);
            TakeDamage(stompDamage, otherObj.transform.position);
            return true;
        }

        return false;
    }

    // ================= الموت الفيزيائي وبقاء الجثة =================

    public void Die()
    {
        if (isDead) return;
        isDead = true;
        EnemyStompHintIndicator.NotifyEnemyStompKilled();

        if (activeActionCoroutine != null)
            StopCoroutine(activeActionCoroutine);

        if (sr != null)
            sr.color = originalColor;

        foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
            col.enabled = false;

        if (deathEffectPrefab != null)
            Instantiate(deathEffectPrefab, transform.position, Quaternion.identity);

        CameraFollow cam = FindFirstObjectByType<CameraFollow>();
        if (cam != null)
        {
            cam.StartShake(0.12f, 0.16f);
            cam.ZoomPunch(-0.2f);
        }

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayBatDeath();

        RaycastHit2D lowCheck = Physics2D.Raycast(transform.position, Vector2.down, highAltitudeThreshold, groundLayer);
        bool isHighAltitude = (lowCheck.collider == null);

        StartCoroutine(DeathFallAndLandRoutine(isHighAltitude));
    }

    private IEnumerator DeathFallAndLandRoutine(bool isHighAltitude)
    {
        bool deathAnimTriggered = !isHighAltitude;

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = deathGravityScale;
        }

        if (anim != null)
        {
            if (HasParameter("Attack")) anim.ResetTrigger("Attack");
            if (HasParameter("Hurt")) anim.ResetTrigger("Hurt");

            if (isHighAltitude && HasParameter("Fall"))
            {
                anim.SetTrigger("Fall");
            }
            else if (HasParameter("Die"))
            {
                if (HasParameter("Fall")) anim.ResetTrigger("Fall");
                anim.SetTrigger("Die");
            }
        }

        while (true)
        {
            yield return new WaitForFixedUpdate();

            if (transform.position.y < fallDestroyYLimit)
            {
                Destroy(gameObject);
                yield break;
            }

            float fallStep = (rb != null) ? Mathf.Abs(rb.linearVelocity.y) * Time.fixedDeltaTime : 0.1f;
            Vector2 rayOrigin = (Vector2)transform.position + Vector2.up * 0.25f;
            float rayLength = 0.25f + corpseGroundOffset + fallStep + 0.15f;

            RaycastHit2D hit = Physics2D.Raycast(rayOrigin, Vector2.down, rayLength, groundLayer);

            if (hit.collider != null && hit.distance > 0.01f)
            {
                float distFromCenter = transform.position.y - hit.point.y;

                if (distFromCenter <= corpseGroundOffset + fallStep)
                {
                    transform.position = new Vector3(transform.position.x, hit.point.y + corpseGroundOffset, transform.position.z);

                    if (rb != null)
                    {
                        rb.linearVelocity = Vector2.zero;
                        rb.gravityScale = 0f;
                        rb.simulated = false;
                    }

                    if (AudioManager.Instance != null)
                        AudioManager.Instance.PlayBatThud();

                    if (!deathAnimTriggered && anim != null)
                    {
                        deathAnimTriggered = true;
                        if (HasParameter("Fall")) anim.ResetTrigger("Fall");
                        if (HasParameter("Die"))
                            anim.SetTrigger("Die");
                    }

                    yield break;
                }
            }
        }
    }

    private bool HasParameter(string paramName)
    {
        if (anim == null) return false;
        foreach (AnimatorControllerParameter param in anim.parameters)
        {
            if (param.name == paramName) return true;
        }
        return false;
    }

    // أصفر = الحراسة | أحمر = نطاق الهجوم | بنفسجي = حد السقوط العالي | أخضر = سطح الجثة
    void OnDrawGizmosSelected()
    {
        Vector3 center = Application.isPlaying ? homePosition : transform.position;
        Gizmos.color = new Color(1f, 0.85f, 0f, 0.7f);
        Gizmos.DrawWireSphere(center, territoryRadius);

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.down * highAltitudeThreshold);

        Vector3 groundLineCenter = transform.position + Vector3.down * corpseGroundOffset;
        Gizmos.color = Color.green;
        Gizmos.DrawLine(groundLineCenter + Vector3.left * 0.6f, groundLineCenter + Vector3.right * 0.6f);
    }
}
