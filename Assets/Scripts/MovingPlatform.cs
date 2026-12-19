using UnityEngine;

[RequireComponent(typeof(BoxCollider2D), typeof(Rigidbody2D))]
public class MovingPlatform : MonoBehaviour
{
    [Header("إعدادات الحركة")]
    [SerializeField] private Vector2 moveOffset = new Vector2(4f, 0f);
    [SerializeField] private float speed = 1.6f;
    [SerializeField] private float waitTimeAtEnds = 0.4f;

    private Rigidbody2D rb;
    private BoxCollider2D boxCol;
    private Vector2 startPos;
    private Vector2 endPos;
    private Vector2 targetPos;
    private float waitTimer;

    private Transform carrier;
    private Transform playerTransform;
    private Transform originalPlayerParent;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        boxCol = GetComponent<BoxCollider2D>();

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        GameObject carrierObj = new GameObject(name + "_Carrier");
        carrier = carrierObj.transform;
        carrier.localScale = Vector3.one;
    }

    void Start()
    {
        startPos = transform.position;
        endPos = startPos + moveOffset;
        targetPos = endPos;
        carrier.position = transform.position;
    }

    void FixedUpdate()
    {
        if (waitTimer > 0f)
        {
            waitTimer -= Time.fixedDeltaTime;
            return;
        }

        Vector2 currentPos = transform.position;
        Vector2 nextPos = Vector2.MoveTowards(currentPos, targetPos, speed * Time.fixedDeltaTime);
        Vector3 nextWorldPos = new Vector3(nextPos.x, nextPos.y, transform.position.z);

        transform.position = nextWorldPos;
        carrier.position = nextWorldPos;

        if (Vector2.Distance(nextPos, targetPos) < 0.01f)
        {
            targetPos = (targetPos == endPos) ? startPos : endPos;
            waitTimer = waitTimeAtEnds;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision) => CheckPlayerOnTop(collision);
    private void OnCollisionStay2D(Collision2D collision) => CheckPlayerOnTop(collision);

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (playerTransform != null && collision.transform == playerTransform)
            DetachPlayer();
    }

    private void CheckPlayerOnTop(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Player") || collision.gameObject.GetComponent<PlayerMovement>() != null)
        {
            if (collision.collider.bounds.min.y >= boxCol.bounds.max.y - 0.3f)
            {
                if (playerTransform != collision.transform)
                {
                    playerTransform = collision.transform;
                    if (playerTransform.parent != carrier)
                    {
                        originalPlayerParent = playerTransform.parent;
                        playerTransform.SetParent(carrier, true);
                    }
                }
            }
        }
    }

    private void DetachPlayer()
    {
        if (playerTransform != null && carrier != null && playerTransform.parent == carrier)
        {
            if (gameObject.scene.isLoaded)
                playerTransform.SetParent(originalPlayerParent, true);
        }
        playerTransform = null;
        originalPlayerParent = null;
    }

    private void OnDisable() => DetachPlayer();

    private void OnDestroy()
    {
        DetachPlayer();
        if (carrier != null)
            Destroy(carrier.gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = Application.isPlaying ? (Vector3)startPos : transform.position;
        Vector3 dest = origin + (Vector3)moveOffset;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(origin, dest);
        Gizmos.DrawWireSphere(dest, 0.2f);
    }
}
