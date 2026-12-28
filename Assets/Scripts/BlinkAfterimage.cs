using UnityEngine;

public class BlinkAfterimage : MonoBehaviour
{
    private SpriteRenderer sr;
    private Color startColor;
    private float lifetime = 0.18f;
    private float elapsed = 0f;
    private bool useUnscaledTime = false;

    public static BlinkAfterimage Spawn(SpriteRenderer source, Color tint, float duration = 0.18f, bool useUnscaledTime = false)
    {
        if (source == null || source.sprite == null)
            return null;

        GameObject ghostObj = new GameObject("BlinkAfterimage");
        ghostObj.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        ghostObj.transform.localScale = source.transform.lossyScale;

        SpriteRenderer ghostSr = ghostObj.AddComponent<SpriteRenderer>();
        ghostSr.sprite = source.sprite;
        ghostSr.flipX = source.flipX;
        ghostSr.flipY = source.flipY;
        ghostSr.sortingLayerID = source.sortingLayerID;
        ghostSr.sortingOrder = source.sortingOrder - 1;
        ghostSr.sharedMaterial = source.sharedMaterial;
        ghostSr.color = tint;

        BlinkAfterimage afterimage = ghostObj.AddComponent<BlinkAfterimage>();
        afterimage.sr = ghostSr;
        afterimage.startColor = tint;
        afterimage.lifetime = Mathf.Max(0.01f, duration);
        afterimage.elapsed = 0f;
        afterimage.useUnscaledTime = useUnscaledTime;

        return afterimage;
    }

    void Update()
    {
        elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / lifetime);

        if (sr != null)
        {
            Color c = startColor;
            c.a = Mathf.Lerp(startColor.a, 0f, t);
            sr.color = c;
        }

        if (elapsed >= lifetime)
        {
            Destroy(gameObject);
        }
    }
}
