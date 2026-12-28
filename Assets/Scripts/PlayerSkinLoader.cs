using UnityEngine;

[DefaultExecutionOrder(50)]
public class PlayerSkinLoader : MonoBehaviour
{
    private SpriteRenderer sr;
    private Animator anim;
    private SkinDefinition equippedSkin;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
    }

    void Start()
    {
        equippedSkin = WardrobeSkinCatalog.GetSelectedSkin();
        if (equippedSkin == null || equippedSkin.IsDefault)
        {
            // Leave the default player's original Animator sprites completely untouched
            enabled = false;
            return;
        }
    }

    void LateUpdate()
    {
        if (equippedSkin == null || equippedSkin.IsDefault || sr == null)
            return;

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

        Sprite chosen = frames[index];
        if (chosen != null)
        {
            sr.sprite = chosen;
        }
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
