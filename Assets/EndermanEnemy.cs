using System.Collections;
using UnityEngine;

public class EndermanEnemy : MonoBehaviour
{
    [Header("إعدادات الاستفزاز والمطاردة")]
    [SerializeField] private float detectionRange = 8f;
    [SerializeField] private float chaseSpeed = 5.5f;
    [SerializeField] private float turnDelay = 0.35f;
    [SerializeField] private float acceleration = 20f;
    [SerializeField] private bool spriteFacesLeft = true;

    [Header("إدراك محور Y وتفادي القفز (Stomp Dodge)")]
    [SerializeField] private bool enableStompDodge = true;
    [SerializeField] private float minStompDetectY = 0.75f;
    [SerializeField] private float maxStompDetectY = 3.8f;
    [SerializeField] private float dodgeHorizontalRange = 2.3f;
    [SerializeField] private float dodgeCooldown = 2.5f;

    [Header("ملاحقة اللاعب على محور Y (القفز والتليبورت العلوي)")]
    [SerializeField] private float jumpChaseThresholdY = 1.3f;
    [SerializeField] private float jumpChaseRangeX = 5.5f;
    [SerializeField] private float jumpForce = 10.5f;
    [SerializeField] private float jumpCooldown = 1.2f;
    [SerializeField] private float verticalTeleportThresholdY = 4.5f;

    [Header("دماغ العدو (فحص الحواف والإنقاذ من السقوط)")]
    [SerializeField] private float ledgeCheckOffsetX = 0.65f;
    [SerializeField] private float ledgeCheckDistance = 2.5f;
    [SerializeField] private float groundCheckDistance = 0.75f;
    [SerializeField] private float fallRescueDelay = 0.4f;
    [SerializeField] private float fallYLimit = -8f;
    [SerializeField] private float nearestGroundSearchRange = 16f;

    [Header("إعدادات الانتقال الآني (Teleport) ومسافة الأمان")]
    [SerializeField] private float teleportTriggerDistance = 12f;
    [SerializeField] private float teleportAheadDistance = 9f;
    [SerializeField] private float enemySafeDistance = 2.5f;
    [SerializeField] private float minAvoidTeleportDist = 3.0f;
    [SerializeField] private float enemyAvoidCooldown = 1.0f;
    [SerializeField] private GameObject teleportEffectPrefab;
    [SerializeField] private LayerMask groundLayer;

    [Header("إعدادات الدعس وأنيميشن الموت (أسلوب BE2)")]
    [SerializeField] private float bounceForce = 7.5f;
    [SerializeField] private float minFallSpeedToStomp = -0.6f; // أقل سرعة هبوط مطلوبة لاحتساب الدعس
    [SerializeField] private float deathPopUpForce = 5.5f;
    [SerializeField] private float deathFallDuration = 1.2f;
    [SerializeField] private bool squashOnStomp = true;

    private Transform player;
    private Rigidbody2D playerRb;
    private SpriteRenderer playerSr;
    private Rigidbody2D rb;
    private Animator anim;
    private SpriteRenderer sr;
    private Collider2D mainBodyCollider;

    private bool isAggroed = false;
    private bool isDead = false;
    private bool isGrounded = false;
    private bool hasGroundAhead = true;

    private float teleportCooldown = 0f;
    private float enemyAvoidTimer = 0f;
    private float dodgeTimer = 0f;
    private float jumpTimer = 0f;
    private float lastTeleportTime = -10f;
    private float currentDir = 1f;
    private float turnTimer = 0f;
    private float fallTimer = 0f;
    private float defaultGravity = 1f;
    private Vector3 lastSafePosition;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        lastSafePosition = transform.position;

        // جلب الكولايدر الأساسي غير التريجر لقياس ارتفاع جسم العدو بدقة
        foreach (Collider2D col in GetComponents<Collider2D>())
        {
            if (!col.isTrigger)
            {
                mainBodyCollider = col;
                break;
            }
        }

        if (rb != null)
            defaultGravity = rb.gravityScale;

        PlayerMovement playerScript = FindFirstObjectByType<PlayerMovement>();
        if (playerScript != null)
        {
            player = playerScript.transform;
            playerRb = playerScript.GetComponent<Rigidbody2D>();
            playerSr = playerScript.GetComponent<SpriteRenderer>();
        }
    }

    void Update()
    {
        if (isDead || player == null) return;

        if (teleportCooldown > 0f)
            teleportCooldown -= Time.deltaTime;

        if (enemyAvoidTimer > 0f)
            enemyAvoidTimer -= Time.deltaTime;

        if (dodgeTimer > 0f)
            dodgeTimer -= Time.deltaTime;

        if (jumpTimer > 0f)
            jumpTimer -= Time.deltaTime;

        CheckGroundAndLedge();
        HandleFallRescue();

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

        if (TryDodgeStompAttempt(diffX, diffY))
            return;

        if (Mathf.Abs(diffX) > 0.6f)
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

        HandleYAxisChase(diffX, diffY);

        if ((Mathf.Abs(diffX) >= teleportTriggerDistance || diffY >= verticalTeleportThresholdY) && teleportCooldown <= 0f)
        {
            TeleportInFrontOfPlayer();
        }
    }

    void FixedUpdate()
    {
        if (isDead || player == null) return;

        if (!isAggroed)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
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

    // ================= منطق إدراك محور Y والتفادي =================

    private bool TryDodgeStompAttempt(float diffX, float diffY)
    {
        if (!enableStompDodge || dodgeTimer > 0f || playerRb == null) return false;

        bool isPlayerAboveInZone = diffY >= minStompDetectY && diffY <= maxStompDetectY;
        bool isHorizontallyClose = Mathf.Abs(diffX) <= dodgeHorizontalRange;
        bool isDescendingOrApex = playerRb.linearVelocity.y <= 0.8f;

        if (isPlayerAboveInZone && isHorizontallyClose && isDescendingOrApex)
        {
            float awayDir = (Mathf.Abs(diffX) > 0.05f) ? -Mathf.Sign(diffX) : -currentDir;
            Vector3 dodgePos = Vector3.zero;
            bool foundSpot = false;

            for (float dist = 3.0f; dist <= 6.0f; dist += 1f)
            {
                if (IsValidGroundPoint(player.position.x + (awayDir * dist), transform.position.y, out dodgePos, true))
                {
                    foundSpot = true;
                    break;
                }
            }

            if (!foundSpot)
            {
                for (float dist = 3.0f; dist <= 6.0f; dist += 1f)
                {
                    if (IsValidGroundPoint(player.position.x - (awayDir * dist), transform.position.y, out dodgePos, true))
                    {
                        foundSpot = true;
                        break;
                    }
                }
            }

            if (foundSpot)
            {
                dodgeTimer = dodgeCooldown;
                ExecuteTeleport(dodgePos);
                currentDir = Mathf.Sign(player.position.x - transform.position.x);
                turnTimer = 0f;
                return true;
            }
        }

        return false;
    }

    private void HandleYAxisChase(float diffX, float diffY)
    {
        if (isGrounded && jumpTimer <= 0f && diffY >= jumpChaseThresholdY && diffY < verticalTeleportThresholdY && Mathf.Abs(diffX) <= jumpChaseRangeX)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            jumpTimer = jumpCooldown;
        }
    }

    // ================= فحص الأرض والحواف والتليبورت =================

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

            if (!groundBelow)
                fallTimer += Time.deltaTime;
            else
                fallTimer = 0f;

            if (fallTimer >= fallRescueDelay || transform.position.y < fallYLimit)
            {
                RescueToNearestGround();
                fallTimer = 0f;
            }
        }
        else
        {
            fallTimer = 0f;
        }
    }

    private void RescueToNearestGround()
    {
        float searchRefY = Mathf.Max(transform.position.y, lastSafePosition.y);

        if (TryFindNearestGround(transform.position.x, searchRefY, nearestGroundSearchRange, out Vector3 safePos))
        {
            ExecuteTeleport(safePos);
        }
        else
        {
            ExecuteTeleport(lastSafePosition);
        }
    }

    private void TeleportInFrontOfPlayer()
    {
        float playerFacingDir = (playerSr != null && playerSr.flipX) ? -1f : 1f;
        Vector3 safePos = Vector3.zero;
        bool foundGround = false;

        for (float dist = teleportAheadDistance; dist >= 2.5f; dist -= 1f)
        {
            float candidateX = player.position.x + (playerFacingDir * dist);
            if (IsValidGroundPoint(candidateX, player.position.y, out safePos, true))
            {
                foundGround = true;
                break;
            }
        }

        if (!foundGround)
        {
            for (float dist = 3.5f; dist <= teleportAheadDistance; dist += 1f)
            {
                float candidateX = player.position.x - (playerFacingDir * dist);
                if (IsValidGroundPoint(candidateX, player.position.y, out safePos, true))
                {
                    foundGround = true;
                    break;
                }
            }
        }

        if (!foundGround)
        {
            teleportCooldown = 0.5f;
            return;
        }

        teleportCooldown = 1.5f;
        ExecuteTeleport(safePos);

        currentDir = Mathf.Sign(player.position.x - transform.position.x);
        turnTimer = 0f;
    }

    private void TryTeleportAwayFromEnemy(EndermanEnemy otherEnemy)
    {
        if (enemyAvoidTimer > 0f) return;

        if (TryFindNearestSafeSpotAwayFromEnemies(transform.position.x, transform.position.y, out Vector3 safePos))
        {
            enemyAvoidTimer = enemyAvoidCooldown;

            if (otherEnemy != null)
                otherEnemy.SetPeerTeleportGrace(0.25f);

            ExecuteTeleport(safePos);

            if (player != null)
            {
                currentDir = Mathf.Sign(player.position.x - transform.position.x);
                turnTimer = 0f;
            }
        }
        else
        {
            enemyAvoidTimer = 0.35f;
        }
    }

    public void SetPeerTeleportGrace(float duration)
    {
        enemyAvoidTimer = Mathf.Max(enemyAvoidTimer, duration);
    }

    private bool TryFindNearestSafeSpotAwayFromEnemies(float startX, float referenceY, out Vector3 safePos)
    {
        safePos = Vector3.zero;

        for (float offset = minAvoidTeleportDist; offset <= nearestGroundSearchRange; offset += 1f)
        {
            if (IsValidGroundPoint(startX + offset, referenceY, out safePos, true))
                return true;

            if (IsValidGroundPoint(startX - offset, referenceY, out safePos, true))
                return true;
        }

        return false;
    }

    private bool TryFindNearestGround(float startX, float referenceY, float maxRange, out Vector3 safePos)
    {
        safePos = Vector3.zero;

        for (float offset = 0f; offset <= maxRange; offset += 1f)
        {
            if (IsValidGroundPoint(startX + offset, referenceY, out safePos))
                return true;

            if (offset > 0f && IsValidGroundPoint(startX - offset, referenceY, out safePos))
                return true;
        }

        return false;
    }

    private bool IsValidGroundPoint(float x, float referenceY, out Vector3 safePos, bool avoidPlayer = false)
    {
        safePos = Vector3.zero;
        Vector2 rayOrigin = new Vector2(x, referenceY + 6f);
        RaycastHit2D hit = Physics2D.Raycast(rayOrigin, Vector2.down, 16f, groundLayer);

        if (hit.collider == null || hit.distance < 0.1f)
            return false;

        Vector3 candidate = new Vector3(x, hit.point.y + 0.55f, transform.position.z);

        if (Physics2D.OverlapCircle(candidate, 0.28f, groundLayer) != null)
            return false;

        // مسافة أمان كافية عن اللاعب حتى لا ينتقل العدو فوق رأس اللاعب مباشرة
        if (avoidPlayer && player != null && Vector2.Distance(candidate, player.position) < 3.2f)
            return false;

        float checkRadius = Mathf.Max(1.0f, enemySafeDistance);
        Collider2D[] overlaps = Physics2D.OverlapCircleAll(candidate, checkRadius);
        foreach (Collider2D col in overlaps)
        {
            if (col.gameObject == gameObject) continue;

            if (col.GetComponent<HazardZone>() != null && Vector2.Distance(candidate, col.ClosestPoint(candidate)) <= 1.0f)
                return false;

            EndermanEnemy otherEnemy = col.GetComponentInParent<EndermanEnemy>();
            if (otherEnemy != null && otherEnemy != this && !otherEnemy.isDead)
                return false;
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

        if (teleportEffectPrefab != null)
            Instantiate(teleportEffectPrefab, transform.position, Quaternion.identity);
    }

    // ================= التصادم والدعس والموت =================

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isDead) return;
        if (Time.time < lastTeleportTime + 0.2f) return;

        PlayerMovement playerScript = other.GetComponent<PlayerMovement>();
        if (playerScript != null)
        {
            Rigidbody2D otherRb = other.GetComponent<Rigidbody2D>();
            if (otherRb == null) return;

            // يجب أن يكون اللاعب هابطاً لأسفل فعلاً (وليس يمشي على الأرض حيث السرعة العمودية = 0)
            bool isFallingDown = otherRb.linearVelocity.y <= minFallSpeedToStomp;

            // مقارنة أسفل قدمي اللاعب بمركز جسم العدو
            float playerFeetY = other.bounds.min.y;
            float enemyCenterY = (mainBodyCollider != null) ? mainBodyCollider.bounds.center.y : transform.position.y;
            bool feetAboveEnemy = playerFeetY >= enemyCenterY;

            if (isFallingDown && feetAboveEnemy)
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

        foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
        {
            col.enabled = false;
        }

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
            sr.flipY = true;
            sr.sortingOrder += 5;
        }

        if (rb != null)
        {
            rb.gravityScale = Mathf.Max(defaultGravity, 2f);
            rb.linearVelocity = new Vector2(Random.Range(-1.2f, 1.2f), deathPopUpForce);
        }

        float elapsed = 0f;
        Color baseColor = (sr != null) ? sr.color : Color.white;

        while (elapsed < deathFallDuration)
        {
            if (sr != null)
            {
                float alpha = Mathf.Lerp(0.6f, 0f, elapsed / deathFallDuration);
                sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        Destroy(gameObject);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (isDead) return;

        EndermanEnemy otherEnemy = collision.gameObject.GetComponentInParent<EndermanEnemy>();
        if (otherEnemy != null && otherEnemy != this && !otherEnemy.isDead)
        {
            TryTeleportAwayFromEnemy(otherEnemy);
            return;
        }

        PlayerHealth playerHealth = collision.gameObject.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(1f);
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (isDead) return;

        EndermanEnemy otherEnemy = collision.gameObject.GetComponentInParent<EndermanEnemy>();
        if (otherEnemy != null && otherEnemy != this && !otherEnemy.isDead)
        {
            TryTeleportAwayFromEnemy(otherEnemy);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.down * groundCheckDistance);

        Vector3 ledgeStart = new Vector3(transform.position.x + (currentDir * ledgeCheckOffsetX), transform.position.y, 0f);
        Gizmos.color = hasGroundAhead ? Color.cyan : Color.red;
        Gizmos.DrawLine(ledgeStart, ledgeStart + Vector3.down * ledgeCheckDistance);

        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.45f);
        Gizmos.DrawWireSphere(transform.position, enemySafeDistance);

        if (enableStompDodge)
        {
            Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.7f);
            float centerY = transform.position.y + (minStompDetectY + maxStompDetectY) * 0.5f;
            float sizeY = maxStompDetectY - minStompDetectY;
            Gizmos.DrawWireCube(new Vector3(transform.position.x, centerY, 0f), new Vector3(dodgeHorizontalRange * 2f, sizeY, 0f));
        }
    }
}
