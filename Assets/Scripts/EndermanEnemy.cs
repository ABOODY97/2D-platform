using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EndermanEnemy : MonoBehaviour
{
    private static readonly List<EndermanEnemy> activeEnemies = new List<EndermanEnemy>();

    [Header("إعدادات الاستفزاز والمطاردة المتوازنة")]
    [SerializeField] private float detectionRange = 8.5f;
    [SerializeField] private float chaseSpeed = 4.8f;
    [SerializeField] private float turnDelay = 0.25f;
    [SerializeField] private float acceleration = 22f;
    [SerializeField] private bool spriteFacesLeft = true;

    [Header("قفزة الخطوات الصغيرة (لعدم التعليق عند الدرجات)")]
    [SerializeField] private float stepJumpThresholdY = 0.65f;
    [SerializeField] private float maxStepJumpHeightY = 2.2f;
    [SerializeField] private float stepJumpRangeX = 4.2f;
    [SerializeField] private float stepJumpForce = 7.4f;
    [SerializeField] private float stepJumpCooldown = 2.2f;

    [Header("مهارة التليبورت التكتيكي مع تحذير بصري")]
    [SerializeField] private bool enableTacticalBlink = true;
    [SerializeField] private float minBlinkRange = 4.5f;
    [SerializeField] private float maxBlinkRange = 9.0f;
    [SerializeField] private float blinkTelegraphTime = 0.45f; // مدة التحذير قبل الانتقال التكتيكي فقط
    [SerializeField] private float blinkCooldown = 4.5f;
    [SerializeField] private Color telegraphColor = new Color(0.75f, 0.3f, 1f, 1f);
    [SerializeField] private float maxSameLevelHeightDiff = 1.4f;

    [Header("مسافة الأمان والانتقال الفوري بين نفس النوع")]
    [SerializeField] private float enemySafeDistance = 2.2f;    // مسافة الأمان بين كل عدو وآخر
    [SerializeField] private float separationMinRange = 2.4f;   // أقل مسافة للانتقال القريب
    [SerializeField] private float separationMaxRange = 3.8f;   // أقصى مسافة للانتقال القريب (لا يبتعد)
    [SerializeField] private float separationCooldown = 0.35f;  // حماية ضد التكرار السريع على المنصات الضيقة

    [Header("دماغ العدو (فحص الحواف والإنقاذ من السقوط)")]
    [SerializeField] private float ledgeCheckOffsetX = 0.65f;
    [SerializeField] private float ledgeCheckDistance = 2.5f;
    [SerializeField] private float groundCheckDistance = 0.75f;
    [SerializeField] private float fallRescueDelay = 0.4f;
    [SerializeField] private float fallYLimit = -8f;
    [SerializeField] private float nearestGroundSearchRange = 14f;
    [SerializeField] private GameObject teleportEffectPrefab;
    [SerializeField] private LayerMask groundLayer;

    [Header("إعدادات الدعس وأنيميشن الموت")]
    [SerializeField] private float bounceForce = 7.8f;
    [SerializeField] private float minFallSpeedToStomp = -0.5f;
    [SerializeField] private float deathPopUpForce = 5.5f;
    [SerializeField] private float deathFallDuration = 1.2f;
    [SerializeField] private bool squashOnStomp = true;

    private Transform player;
    private SpriteRenderer playerSr;
    private Rigidbody2D rb;
    private Animator anim;
    private SpriteRenderer sr;
    private Collider2D mainBodyCollider;
    private Coroutine blinkCoroutine;

    private bool isAggroed = false;
    private bool isDead = false;
    private bool isGrounded = false;
    private bool hasGroundAhead = true;
    private bool isPreparingBlink = false;

    public bool IsDead => isDead;

    private float blinkTimer = 1.5f;
    private float stepJumpTimer = 0f;
    private float separationTimer = 0f;
    private float lastTeleportTime = -10f;
    private float currentDir = 1f;
    private float turnTimer = 0f;
    private float fallTimer = 0f;
    private float defaultGravity = 1f;
    private Color originalSpriteColor = Color.white;
    private Vector3 lastSafePosition;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        foreach (Collider2D col in GetComponents<Collider2D>())
        {
            if (!col.isTrigger)
            {
                mainBodyCollider = col;
                break;
            }
        }
    }

    void OnEnable()
    {
        if (!activeEnemies.Contains(this))
            activeEnemies.Add(this);
    }

    void OnDisable()
    {
        activeEnemies.Remove(this);
    }

    void Start()
    {
        lastSafePosition = transform.position;

        if (sr != null)
            originalSpriteColor = sr.color;

        if (rb != null)
            defaultGravity = rb.gravityScale;

        // منع التصادم الفيزيائي بين أعداء EndermanEnemy من نفس النوع
        IgnoreSameTypeCollisions();

        PlayerMovement playerScript = FindFirstObjectByType<PlayerMovement>();
        if (playerScript != null)
        {
            player = playerScript.transform;
            playerSr = playerScript.GetComponent<SpriteRenderer>();
        }
    }

    private void IgnoreSameTypeCollisions()
    {
        if (mainBodyCollider == null) return;

        for (int i = 0; i < activeEnemies.Count; i++)
        {
            EndermanEnemy other = activeEnemies[i];
            if (other == null || other == this || other.mainBodyCollider == null) continue;
            Physics2D.IgnoreCollision(mainBodyCollider, other.mainBodyCollider, true);
        }
    }

    void Update()
    {
        if (isDead || player == null) return;

        if (blinkTimer > 0f) blinkTimer -= Time.deltaTime;
        if (stepJumpTimer > 0f) stepJumpTimer -= Time.deltaTime;
        if (separationTimer > 0f) separationTimer -= Time.deltaTime;

        CheckGroundAndLedge();
        HandleFallRescue();

        // فحص مسافة الأمان مع نفس النوع والانتقال الفوري بدون تهيئة
        if (HandleEnemySeparation()) return;

        if (isPreparingBlink) return;

        float distanceToPlayer = Vector2.Distance(transform.position, player.position);

        if (!isAggroed)
        {
            if (distanceToPlayer <= detectionRange)
            {
                isAggroed = true;
                currentDir = Mathf.Sign(player.position.x - transform.position.x);
                if (anim != null) anim.SetBool("isChasing", true);
            }
            return;
        }

        float diffX = player.position.x - transform.position.x;
        float diffY = player.position.y - transform.position.y;
        float absDiffX = Mathf.Abs(diffX);

        // تحديث الاتجاه نحو اللاعب بتأخير بسيط وعادل
        if (absDiffX > 0.5f)
        {
            float targetDir = Mathf.Sign(diffX);
            if (targetDir != currentDir)
            {
                turnTimer += Time.deltaTime;
                if (turnTimer >= turnDelay)
                {
                    currentDir = targetDir;
                    turnTimer = 0f;
                }
            }
            else
            {
                turnTimer = 0f;
            }
        }

        // 1. قفزة صغيرة فقط لصعود الدرجات المنخفضة القريبة
        if (isGrounded && stepJumpTimer <= 0f && diffY >= stepJumpThresholdY && diffY <= maxStepJumpHeightY && absDiffX <= stepJumpRangeX)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, stepJumpForce);
            stepJumpTimer = stepJumpCooldown;
        }

        // 2. تليبورت تكتيكي مع تحذير بصري عندما يكون اللاعب في مدى متوسط على نفس المستوى
        if (enableTacticalBlink && isGrounded && blinkTimer <= 0f &&
            absDiffX >= minBlinkRange && absDiffX <= maxBlinkRange &&
            Mathf.Abs(diffY) <= maxSameLevelHeightDiff)
        {
            blinkCoroutine = StartCoroutine(TelegraphedBlinkRoutine());
        }
    }

    void FixedUpdate()
    {
        if (isDead || player == null) return;

        if (!isAggroed || isPreparingBlink)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (anim != null) anim.SetBool("isChasing", false);
            return;
        }

        if (isGrounded && !hasGroundAhead)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            if (anim != null) anim.SetBool("isChasing", false);

            if (sr != null)
                sr.flipX = spriteFacesLeft ? (currentDir > 0f) : (currentDir < 0f);

            return;
        }

        if (anim != null) anim.SetBool("isChasing", true);

        float targetSpeed = currentDir * chaseSpeed;
        float newVelocityX = Mathf.MoveTowards(rb.linearVelocity.x, targetSpeed, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector2(newVelocityX, rb.linearVelocity.y);

        if (sr != null && Mathf.Abs(newVelocityX) > 0.1f)
        {
            sr.flipX = spriteFacesLeft ? (newVelocityX > 0f) : (newVelocityX < 0f);
        }
    }

    // ================= مسافة الأمان والانتقال الفوري =================

    private bool HandleEnemySeparation()
    {
        if (separationTimer > 0f || enemySafeDistance <= 0f) return false;

        bool tooCloseToSameType = false;

        for (int i = 0; i < activeEnemies.Count; i++)
        {
            EndermanEnemy other = activeEnemies[i];
            if (other == null || other == this || other.isDead) continue;

            if (Vector2.Distance(transform.position, other.transform.position) < enemySafeDistance)
            {
                tooCloseToSameType = true;
                break;
            }
        }

        if (!tooCloseToSameType) return false;

        // إلغاء أي تحذير تليبورت تكتيكي جارٍ والانتقال فوراً بدون وقت تهيئة
        if (isPreparingBlink)
        {
            if (blinkCoroutine != null)
            {
                StopCoroutine(blinkCoroutine);
                blinkCoroutine = null;
            }
            isPreparingBlink = false;
            if (sr != null) sr.color = originalSpriteColor;
        }

        if (TryFindCloseSeparationSpot(out Vector3 targetSpot))
        {
            ExecuteTeleport(targetSpot);
            separationTimer = separationCooldown;

            if (player != null)
            {
                currentDir = Mathf.Sign(player.position.x - transform.position.x);
                turnTimer = 0f;
            }
            return true;
        }

        // تأخير بسيط قبل إعادة المحاولة إذا كانت المنصة ضيقة جداً
        separationTimer = 0.15f;
        return false;
    }

    private bool TryFindCloseSeparationSpot(out Vector3 safePos)
    {
        safePos = Vector3.zero;
        float minDist = Mathf.Max(enemySafeDistance + 0.25f, separationMinRange);
        float maxDist = Mathf.Max(minDist + 0.6f, separationMaxRange);

        // المحاولة 1: نقطة عشوائية قريبة جداً على نفس الارتفاع
        for (int i = 0; i < 14; i++)
        {
            float dir = (Random.value < 0.5f) ? -1f : 1f;
            float dist = Random.Range(minDist, maxDist);
            float candidateX = transform.position.x + (dir * dist);

            if (IsValidGroundPoint(candidateX, transform.position.y, out safePos, true, true))
                return true;
        }

        // المحاولة 2 (احتياطية للمنصات المتدرجة أو الضيقة): سماح بفارق ارتفاع بسيط ومسافة أوسع قليلاً
        for (int i = 0; i < 10; i++)
        {
            float dir = (Random.value < 0.5f) ? -1f : 1f;
            float dist = Random.Range(minDist, maxDist + 1.2f);
            float candidateX = transform.position.x + (dir * dist);

            if (IsValidGroundPoint(candidateX, transform.position.y, out safePos, true, false))
                return true;
        }

        return false;
    }

    // ================= التليبورت التكتيكي مع التحذير =================

    private IEnumerator TelegraphedBlinkRoutine()
    {
        isPreparingBlink = true;
        blinkTimer = blinkCooldown;

        // مرحلة التحذير: يتوقف العدو ويومض قبل الانتقال ليعطي اللاعب فرصة للرد
        if (sr != null) sr.color = telegraphColor;
        yield return new WaitForSeconds(blinkTelegraphTime);
        if (sr != null) sr.color = originalSpriteColor;

        if (isDead || player == null)
        {
            isPreparingBlink = false;
            blinkCoroutine = null;
            yield break;
        }

        float playerFacing = (playerSr != null && playerSr.flipX) ? -1f : 1f;
        Vector3 targetSpot = Vector3.zero;
        bool foundSpot = false;

        // يحاول الظهور على مسافة عادلة (3.2 إلى 4.5 وحدة) أمام اللاعب على نفس المنصة
        for (float dist = 3.2f; dist <= 4.5f; dist += 0.6f)
        {
            if (IsValidGroundPoint(player.position.x + (playerFacing * dist), transform.position.y, out targetSpot, true, true))
            {
                foundSpot = true;
                break;
            }
        }

        // أو خلفه بمسافة آمنة إذا لم تتوفر مساحة أمامه
        if (!foundSpot)
        {
            for (float dist = 3.2f; dist <= 4.5f; dist += 0.6f)
            {
                if (IsValidGroundPoint(player.position.x - (playerFacing * dist), transform.position.y, out targetSpot, true, true))
                {
                    foundSpot = true;
                    break;
                }
            }
        }

        if (foundSpot)
        {
            ExecuteTeleport(targetSpot);
            currentDir = Mathf.Sign(player.position.x - transform.position.x);
            turnTimer = 0f;
        }

        isPreparingBlink = false;
        blinkCoroutine = null;
    }

    // ================= فحص الأرض والحواف والإنقاذ =================

    private void CheckGroundAndLedge()
    {
        isGrounded = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);

        Vector2 ledgeOrigin = new Vector2(transform.position.x + (currentDir * ledgeCheckOffsetX), transform.position.y);
        hasGroundAhead = Physics2D.Raycast(ledgeOrigin, Vector2.down, ledgeCheckDistance, groundLayer);

        if (isGrounded)
        {
            bool leftSafe = Physics2D.Raycast(new Vector2(transform.position.x - 0.3f, transform.position.y), Vector2.down, ledgeCheckDistance, groundLayer);
            bool rightSafe = Physics2D.Raycast(new Vector2(transform.position.x + 0.3f, transform.position.y), Vector2.down, ledgeCheckDistance, groundLayer);
            if (leftSafe && rightSafe)
            {
                lastSafePosition = transform.position;
            }
        }
    }

    private void HandleFallRescue()
    {
        if (!isGrounded && rb.linearVelocity.y < -1f)
        {
            bool groundBelow = Physics2D.Raycast(transform.position, Vector2.down, 8f, groundLayer);
            fallTimer = groundBelow ? 0f : fallTimer + Time.deltaTime;

            if (fallTimer >= fallRescueDelay || transform.position.y < fallYLimit)
            {
                float searchRefY = Mathf.Max(transform.position.y, lastSafePosition.y);
                if (TryFindNearestGround(transform.position.x, searchRefY, nearestGroundSearchRange, out Vector3 safePos))
                    ExecuteTeleport(safePos);
                else
                    ExecuteTeleport(lastSafePosition);

                fallTimer = 0f;
            }
        }
        else
        {
            fallTimer = 0f;
        }
    }

    private bool TryFindNearestGround(float startX, float referenceY, float maxRange, out Vector3 safePos)
    {
        safePos = Vector3.zero;
        for (float offset = 0f; offset <= maxRange; offset += 1f)
        {
            if (IsValidGroundPoint(startX + offset, referenceY, out safePos)) return true;
            if (offset > 0f && IsValidGroundPoint(startX - offset, referenceY, out safePos)) return true;
        }
        return false;
    }

    private bool IsValidGroundPoint(float x, float referenceY, out Vector3 safePos, bool avoidPlayer = false, bool lockToSameHeight = false)
    {
        safePos = Vector3.zero;
        float rayOffsetUp = lockToSameHeight ? 1.5f : 6f;
        float rayDist = lockToSameHeight ? 5f : 16f;

        RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, referenceY + rayOffsetUp), Vector2.down, rayDist, groundLayer);
        if (hit.collider == null || hit.distance < 0.1f) return false;

        Vector3 candidate = new Vector3(x, hit.point.y + 0.55f, transform.position.z);

        if (lockToSameHeight && Mathf.Abs(candidate.y - transform.position.y) > maxSameLevelHeightDiff)
            return false;

        if (Physics2D.OverlapCircle(candidate, 0.28f, groundLayer) != null)
            return false;

        // مسافة أمان لا تقل عن 2.5 وحدة عن اللاعب حتى لا يظهر فوقه فجأة
        if (avoidPlayer && player != null && Vector2.Distance(candidate, player.position) < 2.5f)
            return false;

        // فحص مسافة الأمان اللحظية مع كل الأعداء من نفس النوع
        for (int i = 0; i < activeEnemies.Count; i++)
        {
            EndermanEnemy other = activeEnemies[i];
            if (other == null || other == this || other.isDead) continue;

            if (Vector2.Distance(candidate, other.transform.position) < enemySafeDistance)
                return false;
        }

        // تجنّب السبايكس ومناطق الخطر
        Collider2D[] hazardOverlaps = Physics2D.OverlapCircleAll(candidate, 1.0f);
        for (int i = 0; i < hazardOverlaps.Length; i++)
        {
            if (hazardOverlaps[i].gameObject == gameObject) continue;
            if (hazardOverlaps[i].GetComponent<HazardZone>() != null) return false;
        }

        safePos = candidate;
        return true;
    }

    private void ExecuteTeleport(Vector3 targetPosition)
    {
        lastTeleportTime = Time.time;

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayTeleport();

        if (teleportEffectPrefab != null)
            Instantiate(teleportEffectPrefab, transform.position, Quaternion.identity);

        rb.linearVelocity = Vector2.zero;
        transform.position = targetPosition;
        rb.position = targetPosition;

        if (teleportEffectPrefab != null)
            Instantiate(teleportEffectPrefab, transform.position, Quaternion.identity);
    }

    // ================= الدعس والموت والتصادم =================

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isDead) return;
        if (Time.time < lastTeleportTime + 0.2f) return;

        PlayerMovement playerScript = other.GetComponent<PlayerMovement>();
        if (playerScript != null)
        {
            Rigidbody2D otherRb = other.GetComponent<Rigidbody2D>();
            if (otherRb == null) return;

            bool isFallingDown = otherRb.linearVelocity.y <= minFallSpeedToStomp;
            float playerFeetY = other.bounds.min.y;
            float enemyCenterY = (mainBodyCollider != null) ? mainBodyCollider.bounds.center.y : transform.position.y;

            if (isFallingDown && playerFeetY >= enemyCenterY)
            {
                otherRb.linearVelocity = new Vector2(otherRb.linearVelocity.x, bounceForce);
                Die();
            }
        }
    }

    public void Die()
    {
        if (isDead) return;
        isDead = true;
        EnemyStompHintIndicator.NotifyEnemyStompKilled();
        isPreparingBlink = false;
        StopAllCoroutines();

        foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
            col.enabled = false;

        if (teleportEffectPrefab != null)
            Instantiate(teleportEffectPrefab, transform.position, Quaternion.identity);

        CameraFollow cam = FindFirstObjectByType<CameraFollow>();
        if (cam != null)
        {
            cam.StartShake(0.12f, 0.16f);
            cam.ZoomPunch(-0.2f);
        }

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayStomp();

        StartCoroutine(DeathAnimationRoutine());
    }

    private IEnumerator DeathAnimationRoutine()
    {
        if (anim != null) anim.enabled = false;
        Vector3 originalScale = transform.localScale;

        if (squashOnStomp)
        {
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = 0f;
            }
            transform.localScale = new Vector3(originalScale.x * 1.35f, originalScale.y * 0.5f, originalScale.z);
            yield return new WaitForSeconds(0.08f);
            transform.localScale = originalScale;
        }

        if (sr != null)
        {
            sr.color = originalSpriteColor;
            sr.flipY = true;
            sr.sortingOrder += 5;
        }

        if (rb != null)
        {
            rb.gravityScale = Mathf.Max(defaultGravity, 2f);
            rb.linearVelocity = new Vector2(Random.Range(-1.2f, 1.2f), deathPopUpForce);
        }

        float elapsed = 0f;
        while (elapsed < deathFallDuration)
        {
            if (sr != null)
            {
                float alpha = Mathf.Lerp(0.6f, 0f, elapsed / deathFallDuration);
                sr.color = new Color(originalSpriteColor.r, originalSpriteColor.g, originalSpriteColor.b, alpha);
            }
            elapsed += Time.deltaTime;
            yield return null;
        }

        Destroy(gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (isDead) return;

        PlayerHealth playerHealth = collision.gameObject.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(1f);
        }
    }
}
