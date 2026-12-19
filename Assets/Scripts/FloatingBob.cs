using UnityEngine;

public class FloatingBob : MonoBehaviour
{
    [Header("إعدادات الحركة العمودية")]
    [SerializeField] private float floatHeight = 0.25f; // مسافة الارتفاع والانخفاض
    [SerializeField] private float floatSpeed = 3f;     // سرعة الحركة

    private Vector3 startPos;

    void Start()
    {
        startPos = transform.position;
    }

    void Update()
    {
        float newY = startPos.y + Mathf.Sin(Time.time * floatSpeed) * floatHeight;
        transform.position = new Vector3(startPos.x, newY, startPos.z);
    }
}
