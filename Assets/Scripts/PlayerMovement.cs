using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("إعدادات الحركة والقفز")]
    [SerializeField] private float moveSpeed = 7f;
    [SerializeField] private float jumpForce = 12f;

    [Header("تحسينات القفز (Coyote Time & Jump Buffer)")]
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("التحقق من ملامسة الأرض")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float checkRadius = 0.15f;
    [SerializeField] private LayerMask groundLayer;

    public bool IsGrounded => isGrounded;
    public float FacingDirection => (sr != null && sr.flipX) ? -1f : 1f;
    public float MoveSpeed => moveSpeed;
    public float DefaultGravity => defaultGravity;
    public bool IsDashing { get; set; }
    public bool IsInputLocked { get; private set; }

    public void SetInputLocked(bool locked)
    {
        IsInputLocked = locked;
        if (locked)
        {
            moveInput = 0f;
            coyoteCounter = 0f;
            jumpBufferCounter = 0f;
        }
    }

    private Rigidbody2D rb;
    private Animator anim;
    private SpriteRenderer sr;

    private float moveInput;
    private bool isGrounded;
    private bool wasGrounded;
    private bool isJumping;

    private float defaultGravity;
    private float jumpTimer;
    private float coyoteGroundTimer;
    private float coyoteCounter;
    private float jumpBufferCounter;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        if (rb != null)
            defaultGravity = rb.gravityScale;

        // Auto-attach Blink/Dash and Skin Loader for zero-setup across all levels
        if (!TryGetComponent<PlayerBlinkDash>(out _))
            gameObject.AddComponent<PlayerBlinkDash>();

        if (!TryGetComponent<PlayerSkinLoader>(out _))
            gameObject.AddComponent<PlayerSkinLoader>();
    }

    void Start()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (anim == null) anim = GetComponent<Animator>();
        if (sr == null) sr = GetComponent<SpriteRenderer>();

        if (rb != null)
            defaultGravity = rb.gravityScale;
    }

    void Update()
    {
        if (PauseMenu.IsPaused || IsInputLocked) return;

        moveInput = Input.GetAxisRaw("Horizontal");

        if (!IsDashing && sr != null)
        {
            if (moveInput > 0)
                sr.flipX = false;
            else if (moveInput < 0)
                sr.flipX = true;
        }

        // فحص ملامسة الأرض مع تجاهل جسم اللاعب نفسه
        if (groundCheck != null)
        {
            Collider2D hit = Physics2D.OverlapCircle(groundCheck.position, checkRadius, groundLayer);
            isGrounded = (hit != null && hit.gameObject != gameObject);
        }

        // مهلة تسامح لمنع تقطع الأنيميشن على المنحدرات والحواف
        if (isGrounded)
            coyoteGroundTimer = 0.15f;
        else
            coyoteGroundTimer -= Time.deltaTime;

        if (jumpTimer > 0f)
            jumpTimer -= Time.deltaTime;
        else if (isGrounded)
            isJumping = false;

        // Coyote Time (لا يُعاد تعبئته أثناء لحظة القفز لمنع القفز المزدوج)
        if (isGrounded && !isJumping)
            coyoteCounter = coyoteTime;
        else
            coyoteCounter = Mathf.Max(0f, coyoteCounter - Time.deltaTime);

        // Jump Buffering
        if (Input.GetButtonDown("Jump"))
            jumpBufferCounter = jumpBufferTime;
        else
            jumpBufferCounter = Mathf.Max(0f, jumpBufferCounter - Time.deltaTime);

        // القفز عند الضغط على Space مع دعم Coyote Time و Jump Buffering
        if (!IsDashing && jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayJump();

            isJumping = true;
            jumpTimer = 0.15f;
            coyoteCounter = 0f;
            jumpBufferCounter = 0f;
            if (rb != null)
            {
                rb.gravityScale = defaultGravity;
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            }
        }

        // تحديث متغيرات الأنيميشن والسرعة الرأسية للانتقال السلس بين الصعود والهبوط
        if (anim != null && rb != null)
        {
            bool inAir = isJumping || coyoteGroundTimer <= 0f;
            anim.SetBool("isRunning", moveInput != 0 && !inAir);
            anim.SetBool("isJumping", inAir);
            anim.SetFloat("yVelocity", rb.linearVelocity.y);
        }
    }

    void FixedUpdate()
    {
        if (IsDashing || IsInputLocked)
        {
            wasGrounded = isGrounded;
            return;
        }
        // 1. تثبيت اللاعب عند التوقف فوق المنحدر
        if (moveInput == 0 && isGrounded && !isJumping)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = Vector2.zero;
            wasGrounded = isGrounded;
            return;
        }

        rb.gravityScale = defaultGravity;

        // 2. إبقاء اللاعب ملتصقاً بالأرض عند عبور قمة المنحدر دون قفز
        if (!isJumping && wasGrounded && !isGrounded)
        {
            rb.linearVelocity = new Vector2(moveInput * moveSpeed, -moveSpeed - 2f);
            wasGrounded = isGrounded;
            return;
        }

        // 3. الحركة الأفقية
        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);
        wasGrounded = isGrounded;
    }
        // ترسم دائرة فحص الأرض في نافذة Scene فقط لتسهيل الضبط (خضراء على الأرض، حمراء في الجو)
    void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;

        Gizmos.color = isGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(groundCheck.position, checkRadius);
    }

}
