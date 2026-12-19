using UnityEngine;

public class HeartPickup : MonoBehaviour
{
    [Header("إعدادات استعادة الصحة")]
    [SerializeField] private float healAmount = 1f; // 1 = قلب كامل
    [SerializeField] private GameObject pickupEffectPrefab;

    [Header("حركة الطفو والنبض البصري")]
    [SerializeField] private float floatAmplitude = 0.18f;
    [SerializeField] private float floatSpeed = 3f;
    [SerializeField] private float pulseAmount = 0.06f;
    [SerializeField] private float pulseSpeed = 4f;

    private Vector3 startPos;
    private Vector3 baseScale;
    private bool isCollected = false;

    void Start()
    {
        startPos = transform.position;
        baseScale = transform.localScale;
    }

    void Update()
    {
        if (isCollected) return;

        // حركة طفو ناعمة للأعلى والأسفل
        float newY = startPos.y + Mathf.Sin(Time.time * floatSpeed) * floatAmplitude;
        transform.position = new Vector3(startPos.x, newY, startPos.z);

        // نبض خفيف للحجم لتمييزه كعنصر قابل للالتقاط
        float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
        transform.localScale = baseScale * pulse;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isCollected) return;

        PlayerHealth playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            // يلتقط القلب فقط إذا كانت قلوب اللاعب ناقصة
            if (playerHealth.Heal(healAmount))
            {
                isCollected = true;

                if (pickupEffectPrefab != null)
                    Instantiate(pickupEffectPrefab, transform.position, Quaternion.identity);

                Destroy(gameObject);
            }
        }
    }
}
