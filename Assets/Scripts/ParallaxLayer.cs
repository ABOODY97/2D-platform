using UnityEngine;

[DefaultExecutionOrder(100)]
public class ParallaxLayer : MonoBehaviour
{
    [Header("مرجع الكاميرا (تلقائي إلى Main Camera إذا تُرك فارغاً)")]
    [SerializeField] private Transform cameraTransform;

    [Header("معامل Parallax (0 = ثابت مع الكاميرا، 1 = يتحرك كالأرض)")]
    [SerializeField] private Vector2 parallaxFactor = new Vector2(0.3f, 0.08f);

    [Header("حركة تلقائية أفقية (مثل السحب - تتوقف عند Pause)")]
    [SerializeField] private float autoScrollSpeedX = 0f;

    [Header("خيارات التكرار والمحاذاة")]
    [SerializeField] private bool infiniteHorizontal = true;
    [SerializeField] private bool lockToCameraY = false;

    private SpriteRenderer spriteRenderer;
    private Vector3 startPos;
    private Vector3 cameraStartPos;
    private float baseX;
    private float initialOffsetY;
    private float scrollOffsetX;
    private float spriteWidth;
    private float boundsCenterOffsetX;
    private bool isInitialized = false;

    void Start()
    {
        if (cameraTransform == null)
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                cameraTransform = mainCam.transform;
            }
            else
            {
                Debug.LogWarning($"ParallaxLayer on '{gameObject.name}': No Camera.main or assigned cameraTransform found.");
                return;
            }
        }

        spriteRenderer = GetComponent<SpriteRenderer>();

        startPos = transform.position;
        cameraStartPos = cameraTransform.position;
        baseX = startPos.x;
        initialOffsetY = startPos.y - cameraStartPos.y;
        scrollOffsetX = 0f;

        if (infiniteHorizontal && spriteRenderer != null && spriteRenderer.sprite != null)
        {
            spriteWidth = spriteRenderer.bounds.size.x;
            boundsCenterOffsetX = spriteRenderer.bounds.center.x - transform.position.x;

            if (spriteWidth > 0.0001f)
            {
                SpawnHorizontalClones();
            }
        }

        isInitialized = true;
    }

    void LateUpdate()
    {
        if (!isInitialized || cameraTransform == null)
            return;

        // Uses scaled Time.deltaTime so cloud/auto-scroll freezes cleanly when Time.timeScale == 0 (PauseMenu)
        scrollOffsetX += autoScrollSpeedX * Time.deltaTime;

        float camDeltaX = cameraTransform.position.x - cameraStartPos.x;
        float camDeltaY = cameraTransform.position.y - cameraStartPos.y;

        float targetX = baseX + camDeltaX * (1f - parallaxFactor.x) + scrollOffsetX;
        float targetY = lockToCameraY
            ? (cameraTransform.position.y + initialOffsetY)
            : (startPos.y + camDeltaY * (1f - parallaxFactor.y));

        if (infiniteHorizontal && spriteWidth > 0.0001f)
        {
            float visualCenterX = targetX + boundsCenterOffsetX;
            float offsetFromCam = cameraTransform.position.x - visualCenterX;
            if (Mathf.Abs(offsetFromCam) >= spriteWidth)
            {
                float shift = Mathf.Sign(offsetFromCam) * Mathf.Floor(Mathf.Abs(offsetFromCam) / spriteWidth) * spriteWidth;
                baseX += shift;
                targetX += shift;
            }
        }

        transform.position = new Vector3(targetX, targetY, startPos.z);
    }

    private void SpawnHorizontalClones()
    {
        float localSpriteWidth = spriteRenderer.sprite.bounds.size.x;
        if (localSpriteWidth <= 0.0001f)
            return;

        CreateClone($"{gameObject.name}_Left", -localSpriteWidth);
        CreateClone($"{gameObject.name}_Right", localSpriteWidth);
    }

    private void CreateClone(string cloneName, float localOffsetX)
    {
        GameObject cloneObj = new GameObject(cloneName);
        cloneObj.transform.SetParent(transform, false);
        cloneObj.transform.localPosition = new Vector3(localOffsetX, 0f, 0f);
        cloneObj.transform.localRotation = Quaternion.identity;
        cloneObj.transform.localScale = Vector3.one;

        SpriteRenderer cloneRenderer = cloneObj.AddComponent<SpriteRenderer>();
        cloneRenderer.sprite = spriteRenderer.sprite;
        cloneRenderer.color = spriteRenderer.color;
        cloneRenderer.flipX = spriteRenderer.flipX;
        cloneRenderer.flipY = spriteRenderer.flipY;
        cloneRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
        cloneRenderer.sortingOrder = spriteRenderer.sortingOrder;
        cloneRenderer.sharedMaterial = spriteRenderer.sharedMaterial;
        cloneRenderer.maskInteraction = spriteRenderer.maskInteraction;
        cloneRenderer.drawMode = spriteRenderer.drawMode;
        cloneRenderer.size = spriteRenderer.size;
    }
}
