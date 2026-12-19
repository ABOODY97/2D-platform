using System.Collections;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
public class DisappearingPlatform : MonoBehaviour
{
    [Header("إعدادات المؤقت والاهتزاز")]
    [SerializeField] private float disappearDelay = 0.8f;   // الوقت قبل الاختفاء بعد لمس اللاعب
    [SerializeField] private float respawnDelay = 3.0f;     // الوقت قبل عودة المنصة
    [SerializeField] private float shakeIntensity = 0.06f;  // قوة الاهتزاز التحذيري

    [Header("إعدادات الشريط الأبيض المتقطع")]
    [SerializeField] private Color outlineColor = Color.white;
    [SerializeField] private float outlineWidth = 0.07f;
    [SerializeField] private float dashDensity = 2.5f;      // عدد الشرطات (زِد الرقم لشرطات أصغر)

    private SpriteRenderer sr;
    private BoxCollider2D boxCol;
    private LineRenderer outlineRenderer;
    private Texture2D dashTexture;
    private Material dashMaterial;

    private Vector3 originalPos;
    private Color originalColor;
    private bool isTriggered = false;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        boxCol = GetComponent<BoxCollider2D>();
        originalPos = transform.position;
        originalColor = sr.color;

        CreateDashedOutline();
    }

    void FixedUpdate()
    {
        // فحص مستمر لسطح المنصة العلوي حتى يتفعّل الاختفاء فور الهبوط ولو لم يتحرك اللاعب
        CheckPlayerStandingOnTop();
    }

    private void CreateDashedOutline()
    {
        GameObject outlineObj = new GameObject("DashedOutline");
        outlineObj.transform.SetParent(transform, false);

        outlineRenderer = outlineObj.AddComponent<LineRenderer>();
        outlineRenderer.useWorldSpace = true;
        outlineRenderer.loop = true;
        outlineRenderer.positionCount = 4;
        outlineRenderer.startWidth = outlineWidth;
        outlineRenderer.endWidth = outlineWidth;
        outlineRenderer.startColor = outlineColor;
        outlineRenderer.endColor = outlineColor;
        outlineRenderer.textureMode = LineTextureMode.Tile;
        outlineRenderer.textureScale = new Vector2(dashDensity, 1f);
        outlineRenderer.numCornerVertices = 0;

        outlineRenderer.sortingLayerID = sr.sortingLayerID;
        outlineRenderer.sortingOrder = sr.sortingOrder;

        dashTexture = new Texture2D(8, 1, TextureFormat.RGBA32, false);
        dashTexture.filterMode = FilterMode.Point;
        dashTexture.wrapMode = TextureWrapMode.Repeat;

        for (int i = 0; i < 8; i++)
            dashTexture.SetPixel(i, 0, i < 4 ? Color.white : Color.clear);
        dashTexture.Apply();

        dashMaterial = new Material(Shader.Find("Sprites/Default"));
        dashMaterial.mainTexture = dashTexture;
        outlineRenderer.material = dashMaterial;

        UpdateOutlineCorners();
        outlineRenderer.enabled = false;
    }

    private void UpdateOutlineCorners()
    {
        Vector2 offset = boxCol.offset;
        Vector2 half = boxCol.size * 0.5f;

        Vector3 bl = transform.TransformPoint(new Vector3(offset.x - half.x, offset.y - half.y, 0f));
        Vector3 tl = transform.TransformPoint(new Vector3(offset.x - half.x, offset.y + half.y, 0f));
        Vector3 tr = transform.TransformPoint(new Vector3(offset.x + half.x, offset.y + half.y, 0f));
        Vector3 br = transform.TransformPoint(new Vector3(offset.x + half.x, offset.y - half.y, 0f));

        outlineRenderer.SetPosition(0, bl);
        outlineRenderer.SetPosition(1, tl);
        outlineRenderer.SetPosition(2, tr);
        outlineRenderer.SetPosition(3, br);
    }

    private void CheckPlayerStandingOnTop()
    {
        if (isTriggered || !boxCol.enabled) return;

        Bounds b = boxCol.bounds;
        Vector2 checkCenter = new Vector2(b.center.x, b.max.y + 0.06f);
        Vector2 checkSize = new Vector2(b.size.x * 0.94f, 0.14f);

        Collider2D[] hits = Physics2D.OverlapBoxAll(checkCenter, checkSize, 0f);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D hit = hits[i];
            if (hit == null || hit == boxCol || hit.isTrigger) continue;

            if (IsPlayerCollider(hit))
            {
                Rigidbody2D playerRb = hit.attachedRigidbody;
                // يتفعّل عند الهبوط أو الوقوف فوق المنصة (وليس عند القفز صعوداً من أسفلها)
                if (playerRb == null || playerRb.linearVelocity.y <= 0.5f)
                {
                    TriggerDisappear();
                    return;
                }
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D collision) => TryTriggerFromCollision(collision);
    private void OnCollisionStay2D(Collision2D collision) => TryTriggerFromCollision(collision);

    private void TryTriggerFromCollision(Collision2D collision)
    {
        if (isTriggered) return;
        if (!IsPlayerCollider(collision.collider)) return;

        bool landedOnTop = false;
        int count = collision.contactCount;

        for (int i = 0; i < count; i++)
        {
            ContactPoint2D contact = collision.GetContact(i);
            // تصادم عمودي + جسم اللاعب أعلى من مركز المنصة
            if (Mathf.Abs(contact.normal.y) > 0.5f && collision.collider.bounds.center.y > boxCol.bounds.center.y)
            {
                landedOnTop = true;
                break;
            }
        }

        if (landedOnTop)
        {
            TriggerDisappear();
        }
    }

    private bool IsPlayerCollider(Collider2D col)
    {
        if (col == null) return false;
        if (col.CompareTag("Player")) return true;
        if (col.attachedRigidbody != null && col.attachedRigidbody.CompareTag("Player")) return true;
        return col.GetComponentInParent<PlayerMovement>() != null;
    }

    private void TriggerDisappear()
    {
        if (isTriggered) return;
        isTriggered = true;
        StartCoroutine(DisappearRoutine());
    }

    private IEnumerator DisappearRoutine()
    {
        originalPos = transform.position;
        float elapsed = 0f;

        // 1. مرحلة الاهتزاز والوميض الفوري منذ أول إطار للملامسة
        while (elapsed < disappearDelay)
        {
            Vector2 shake = Random.insideUnitCircle * shakeIntensity;
            transform.position = originalPos + new Vector3(shake.x, shake.y, 0f);

            float flash = Mathf.PingPong((elapsed * 12f) + 0.8f, 1f);
            sr.color = Color.Lerp(originalColor, new Color(1f, 1f, 1f, 0.45f), flash);

            elapsed += Time.deltaTime;
            yield return null;
        }

        // 2. إخفاء المنصة وإظهار الشريط الأبيض المتقطع على حوافها
        transform.position = originalPos;
        sr.color = originalColor;
        UpdateOutlineCorners();

        sr.enabled = false;
        boxCol.enabled = false;
        outlineRenderer.enabled = true;

        // 3. الانتظار ثم وميض سريع قبل العودة
        float warnTime = Mathf.Min(0.6f, respawnDelay * 0.3f);
        yield return new WaitForSeconds(respawnDelay - warnTime);

        float blinkElapsed = 0f;
        while (blinkElapsed < warnTime)
        {
            outlineRenderer.enabled = !outlineRenderer.enabled;
            yield return new WaitForSeconds(0.1f);
            blinkElapsed += 0.1f;
        }

        // 4. عودة المنصة للعمل
        outlineRenderer.enabled = false;
        sr.enabled = true;
        boxCol.enabled = true;
        isTriggered = false;
    }

    private void OnDestroy()
    {
        if (dashMaterial != null) Destroy(dashMaterial);
        if (dashTexture != null) Destroy(dashTexture);
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider2D col = boxCol != null ? boxCol : GetComponent<BoxCollider2D>();
        if (col == null) return;

        Bounds b = col.bounds;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(new Vector3(b.center.x, b.max.y + 0.06f, 0f), new Vector3(b.size.x * 0.94f, 0.14f, 0f));
    }
}
