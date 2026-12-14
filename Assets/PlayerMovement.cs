using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("إعدادات الحركة والقفز")]
    [SerializeField] private float moveSpeed = 7f;
    [SerializeField] private float jumpForce = 12f;

    [Header("التحقق من ملامسة الأرض")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float checkRadius = 0.15f;
    [SerializeField] private LayerMask groundLayer;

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

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        defaultGravity = rb.gravityScale;
    }

    void Update()
    {
        moveInput = Input.GetAxisRaw("Horizontal");

        if (moveInput > 0)
            sr.flipX = false;
        else if (moveInput < 0)
            sr.flipX = true;

        // فحص ملامسة الأرض مع تجاهل جسم اللاعب نفسه
        Collider2D hit = Physics2D.OverlapCircle(groundCheck.position, checkRadius, groundLayer);
        isGrounded = (hit != null && hit.gameObject != gameObject);

        // مهلة تسامح لمنع تقطع الأنيميشن على المنحدرات والحواف
        if (isGrounded)
            coyoteGroundTimer = 0.15f;
        else
            coyoteGroundTimer -= Time.deltaTime;

        if (jumpTimer > 0f)
            jumpTimer -= Time.deltaTime;
        else if (isGrounded)
            isJumping = false;

        // القفز عند الضغط على Space
        if (Input.GetButtonDown("Jump") && isGrounded)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayJump();

            isJumping = true;
            jumpTimer = 0.15f;
            rb.gravityScale = defaultGravity;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
        }

        // تحديث متغيرات الأنيميشن والسرعة الرأسية للانتقال السلس بين الصعود والهبوط
        bool inAir = isJumping || coyoteGroundTimer <= 0f;
        anim.SetBool("isRunning", moveInput != 0 && !inAir);
        anim.SetBool("isJumping", inAir);
        anim.SetFloat("yVelocity", rb.linearVelocity.y);
    }

    void FixedUpdate()
    {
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
