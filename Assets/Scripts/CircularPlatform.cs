using UnityEngine;

[RequireComponent(typeof(BoxCollider2D), typeof(Rigidbody2D))]
public class CircularPlatform : MonoBehaviour
{
    [Header("إعدادات الدوران الدائري")]
    [SerializeField] private Transform centerPoint;          // اختياري: اتركه فارغاً ليدور حول موقعه الابتدائي
    [SerializeField] private float radius = 4.0f;            // حجم الدائرة (نصف القطر)
    [SerializeField] private float speed = 0.75f;            // سرعة الدوران (قللها كلما كبّرت Radius)
    [SerializeField] private bool clockwise = true;          // مع أو عكس عقارب الساعة
    [SerializeField] private float startAngleDegrees = 0f;   // زاوية البداية (0، 90، 180، 270 لعمل عجلة)

    private Rigidbody2D rb;
    private BoxCollider2D boxCol;
    private Vector2 centerPos;
    private float currentAngleRad;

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
        centerPos = (centerPoint != null) ? (Vector2)centerPoint.position : (Vector2)transform.position;
        currentAngleRad = startAngleDegrees * Mathf.Deg2Rad;

        Vector2 initialPos = CalculateCirclePos(currentAngleRad);
        transform.position = new Vector3(initialPos.x, initialPos.y, transform.position.z);
        rb.position = initialPos;
        carrier.position = transform.position;
    }

    void FixedUpdate()
    {
        if (centerPoint != null)
            centerPos = centerPoint.position;

        float dir = clockwise ? -1f : 1f;
        currentAngleRad += dir * speed * Time.fixedDeltaTime;

        Vector2 nextPos = CalculateCirclePos(currentAngleRad);
        Vector3 nextWorldPos = new Vector3(nextPos.x, nextPos.y, transform.position.z);

        transform.position = nextWorldPos;
        carrier.position = nextWorldPos;
    }

    private Vector2 CalculateCirclePos(float angleRad)
    {
        return centerPos + new Vector2(Mathf.Cos(angleRad), Mathf.Sin(angleRad)) * radius;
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
        Vector3 center = (centerPoint != null)
            ? centerPoint.position
            : (Application.isPlaying ? (Vector3)centerPos : transform.position);

        Gizmos.color = Color.yellow;
        int segments = 36;
        Vector3 prevPoint = center + new Vector3(radius, 0f, 0f);

        for (int i = 1; i <= segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector3 nextPoint = center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
            Gizmos.DrawLine(prevPoint, nextPoint);
            prevPoint = nextPoint;
        }

        float rad = startAngleDegrees * Mathf.Deg2Rad;
        Vector3 startMarker = center + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * radius;
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(startMarker, 0.2f);
    }
}
