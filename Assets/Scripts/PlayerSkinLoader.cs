using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(50)]
public class PlayerSkinLoader : MonoBehaviour
{
    private SpriteRenderer sr;
    private Animator anim;
    private SkinDefinition equippedSkin;
    private Sprite defaultSprite;
    private float targetWorldHeight = 1f;

    private readonly Dictionary<Sprite, Sprite> normalizedCache = new Dictionary<Sprite, Sprite>();

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();

        if (sr != null && sr.sprite != null)
        {
            defaultSprite = sr.sprite;
            if (sr.sprite.bounds.size.y > 0.01f)
            {
                targetWorldHeight = sr.sprite.bounds.size.y;
            }
        }
    }

    void OnEnable()
    {
        WardrobeSkinCatalog.OnSkinChanged += HandleSkinChanged;
    }

    void OnDisable()
    {
        WardrobeSkinCatalog.OnSkinChanged -= HandleSkinChanged;
    }

    void Start()
    {
        RefreshEquippedSkin();
    }

    void OnDestroy()
    {
        foreach (Sprite created in normalizedCache.Values)
        {
            if (created != null)
            {
                Destroy(created);
            }
        }
        normalizedCache.Clear();
    }

    private void HandleSkinChanged(SkinDefinition _)
    {
        RefreshEquippedSkin();
    }

    public void RefreshEquippedSkin()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (anim == null) anim = GetComponent<Animator>();

        equippedSkin = WardrobeSkinCatalog.GetSelectedSkin();

        if (equippedSkin == null || equippedSkin.IsDefault)
        {
            if (sr != null && defaultSprite != null)
            {
                sr.sprite = defaultSprite;
            }
            return;
        }

        ApplyCurrentFrame();
    }

    void LateUpdate()
    {
        if (equippedSkin == null || equippedSkin.IsDefault || sr == null)
            return;

        ApplyCurrentFrame();
    }

    private void ApplyCurrentFrame()
    {
        Sprite[] frames = SelectFramesForCurrentState();
        if (frames == null || frames.Length == 0)
            return;

        int index = 0;
        if (frames.Length > 1)
        {
            if (anim != null && anim.enabled)
            {
                AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);
                float normalized = state.normalizedTime % 1f;
                if (normalized < 0f) normalized += 1f;
                index = Mathf.FloorToInt(normalized * frames.Length) % frames.Length;
            }
            else
            {
                index = Mathf.FloorToInt(Time.unscaledTime * 10f) % frames.Length;
            }
        }

        Sprite chosen = GetSizeMatchedSprite(frames[index]);
        if (chosen != null)
        {
            sr.sprite = chosen;
        }
    }

    // Runtime PPU-normalization safeguard: if a skin sprite's world height mismatches the
    // default player's world height (e.g., imported at default 100 PPU), create and cache a
    // PPU-matched Sprite without touching root Transform.localScale or Collider2D.
    private Sprite GetSizeMatchedSprite(Sprite raw)
    {
        if (raw == null)
            return null;

        if (raw.texture != null && raw.texture.filterMode != FilterMode.Point)
        {
            raw.texture.filterMode = FilterMode.Point;
        }

        float rawWorldHeight = raw.bounds.size.y;
        if (rawWorldHeight <= 0.001f || Mathf.Abs(rawWorldHeight - targetWorldHeight) <= 0.05f)
            return raw;

        if (normalizedCache.TryGetValue(raw, out Sprite cached) && cached != null)
            return cached;

        float desiredPpu = raw.rect.height / Mathf.Max(0.01f, targetWorldHeight);
        Sprite normalized = Sprite.Create(
            raw.texture,
            raw.rect,
            new Vector2(0.5f, 0.5f),
            desiredPpu,
            0,
            SpriteMeshType.FullRect);
        normalizedCache[raw] = normalized;
        return normalized;
    }

    private Sprite[] SelectFramesForCurrentState()
    {
        if (anim != null && anim.enabled)
        {
            AnimatorStateInfo state = anim.GetCurrentAnimatorStateInfo(0);

            if (state.IsName("Run") && equippedSkin.RunSprites != null && equippedSkin.RunSprites.Length > 0)
                return equippedSkin.RunSprites;

            if (state.IsName("Jump") && equippedSkin.JumpSprites != null && equippedSkin.JumpSprites.Length > 0)
                return equippedSkin.JumpSprites;

            if (state.IsName("Fall") && equippedSkin.FallSprites != null && equippedSkin.FallSprites.Length > 0)
                return equippedSkin.FallSprites;
        }

        if (equippedSkin.IdleSprites != null && equippedSkin.IdleSprites.Length > 0)
            return equippedSkin.IdleSprites;

        if (equippedSkin.PreviewSprite != null)
            return new[] { equippedSkin.PreviewSprite };

        return null;
    }
}
