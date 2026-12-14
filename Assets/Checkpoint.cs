using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    [Header("مرجع نقطة العودة")]
    [SerializeField] private Transform respawnPoint;

    [Header("ألوان حالة العلم")]
    [SerializeField] private Color inactiveColor = Color.white;
    [SerializeField] private Color activeColor = Color.green;

    private SpriteRenderer sr;
    private bool isActivated = false;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.color = inactiveColor;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // التفعيل مرة واحدة فقط عند ملامسة اللاعب
        if (!isActivated && other.CompareTag("Player"))
        {
            isActivated = true;
            if (AudioManager.Instance != null)
                AudioManager.Instance.PlayCheckpoint();

            // تغيير لون العلم للأخضر لتأكيد الحفظ بصرياً
            if (sr != null)
            {
                sr.color = activeColor;
            }

            // نقل نقطة العودة إلى موقع العلم مع رفع بسيط لمنع تداخل اللاعب مع الأرض
            if (respawnPoint != null)
            {
                respawnPoint.position = transform.position + new Vector3(0f, 0.5f, 0f);
            }
        }
    }
}