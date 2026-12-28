using UnityEngine;
using UnityEngine.UI;

public enum VictoryDanceType
{
    HappyHop = 0,
    SpinJump = 1,
    PowerFloat = 2,
    MoonwalkGroove = 3,
    Random = 4
}

public class VictoryDanceController : MonoBehaviour
{
    public const string SelectedDancePrefKey = "Wardrobe_SelectedDance";

    public bool IsDancing { get; private set; } = false;

    private static Material cachedParticleMaterial;
    private static Sprite cachedPixelSprite;

    private SpriteRenderer sr;
    private Image uiImage;
    private RectTransform rectTransform;
    private Rigidbody2D rb;
    private Animator anim;

    private bool hasSavedBaseState = false;
    private Vector3 basePosition;
    private Vector3 baseScale;
    private Quaternion baseRotation;
    private Color baseColor = Color.white;
    private bool baseFlipX = false;
    private float currentFlipSign = 1f;
    private float motionScale = 1f;
    private RigidbodyType2D savedBodyType = RigidbodyType2D.Dynamic;
    private float savedGravityScale = 1f;
    private AnimatorUpdateMode savedAnimatorUpdateMode = AnimatorUpdateMode.Normal;

    private VictoryDanceType activeDance = VictoryDanceType.HappyHop;
    private float danceElapsed = 0f;
    private float afterimageTimer = 0f;
    private int lastFlipCycle = -1;
    private float lastSlideDir = 1f;

    private GameObject confettiObj;
    private ParticleSystem confettiSystem;

    void Awake()
    {
        CacheComponents();
    }

    private void CacheComponents()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (uiImage == null) uiImage = GetComponent<Image>();
        if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (anim == null) anim = GetComponent<Animator>();
    }

    public static VictoryDanceType GetSelectedDance()
    {
        int saved = PlayerPrefs.GetInt(SelectedDancePrefKey, (int)VictoryDanceType.Random);
        if (saved < (int)VictoryDanceType.HappyHop || saved > (int)VictoryDanceType.Random)
            return VictoryDanceType.Random;

        return (VictoryDanceType)saved;
    }

    public void PlayDance(VictoryDanceType dance, bool spawnConfetti = true, float motionScale = 1f)
    {
        CacheComponents();
        this.motionScale = Mathf.Max(0.01f, motionScale);

        if (!hasSavedBaseState)
        {
            basePosition = rectTransform != null ? (Vector3)rectTransform.anchoredPosition : transform.position;
            baseScale = transform.localScale;
            baseRotation = transform.localRotation;

            if (sr != null)
            {
                baseColor = sr.color;
                baseFlipX = sr.flipX;
            }
            else if (uiImage != null)
            {
                baseColor = uiImage.color;
                baseFlipX = false;
            }

            if (rb != null)
            {
                savedBodyType = rb.bodyType;
                savedGravityScale = rb.gravityScale;
            }

            if (anim != null)
            {
                savedAnimatorUpdateMode = anim.updateMode;
            }

            hasSavedBaseState = true;
        }
        else
        {
            // Reset transform/color cleanly before switching dance (e.g., Wardrobe preview)
            ApplyPositionOffset(Vector3.zero);
            transform.localScale = baseScale;
            transform.localRotation = baseRotation;
            SetVisualColor(baseColor);
            SetVisualFlipX(baseFlipX);
        }

        currentFlipSign = 1f;

        if (dance == VictoryDanceType.Random)
        {
            int idx = UnityEngine.Random.Range(0, 4);
            activeDance = (VictoryDanceType)idx;
        }
        else
        {
            activeDance = dance;
        }

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }

        if (anim != null)
        {
            anim.updateMode = AnimatorUpdateMode.UnscaledTime;
            if (HasAnimatorParam(anim, "isRunning")) anim.SetBool("isRunning", false);
            if (HasAnimatorParam(anim, "isJumping")) anim.SetBool("isJumping", false);
            if (HasAnimatorParam(anim, "yVelocity")) anim.SetFloat("yVelocity", 0f);
        }

        danceElapsed = 0f;
        afterimageTimer = 0f;
        lastFlipCycle = -1;
        lastSlideDir = 1f;
        IsDancing = true;

        if (spawnConfetti)
        {
            SpawnOrRestartConfetti();
        }
    }

    public void StopDance()
    {
        if (!IsDancing && !hasSavedBaseState)
            return;

        IsDancing = false;

        if (hasSavedBaseState)
        {
            ApplyPositionOffset(Vector3.zero);
            transform.localScale = baseScale;
            transform.localRotation = baseRotation;

            SetVisualColor(baseColor);
            SetVisualFlipX(baseFlipX);

            if (rb != null)
            {
                rb.bodyType = savedBodyType;
                rb.gravityScale = savedGravityScale;
            }

            if (anim != null)
            {
                anim.updateMode = savedAnimatorUpdateMode;
            }

            hasSavedBaseState = false;
        }

        currentFlipSign = 1f;
        DestroyConfetti();
    }

    private void ApplyPositionOffset(Vector3 offset)
    {
        if (rectTransform != null)
            rectTransform.anchoredPosition = (Vector2)basePosition + (Vector2)(offset * motionScale);
        else
            transform.position = basePosition + (offset * motionScale);
    }

    private void SetVisualFlipX(bool flip)
    {
        if (sr != null)
            sr.flipX = flip;
        else
            currentFlipSign = flip ? -1f : 1f;
    }

    private void SetVisualColor(Color c)
    {
        if (sr != null)
            sr.color = c;
        else if (uiImage != null)
            uiImage.color = c;
    }

    void OnDisable()
    {
        StopDance();
    }

    void Update()
    {
        if (!IsDancing)
            return;

        // Uses unscaledDeltaTime so the dance keeps animating even when LevelSummaryUI sets Time.timeScale = 0
        float dt = Time.unscaledDeltaTime;
        danceElapsed += dt;

        switch (activeDance)
        {
            case VictoryDanceType.HappyHop:
                AnimateHappyHop();
                break;
            case VictoryDanceType.SpinJump:
                AnimateSpinJump();
                break;
            case VictoryDanceType.PowerFloat:
                AnimatePowerFloat(dt);
                break;
            case VictoryDanceType.MoonwalkGroove:
                AnimateMoonwalkGroove();
                break;
        }
    }

    private void AnimateHappyHop()
    {
        float freq = 2.6f;
        float cycle = danceElapsed * freq;
        float frac = cycle - Mathf.Floor(cycle);
        int hopIndex = Mathf.FloorToInt(cycle);

        // Bouncy hop arc
        float hopY = Mathf.Abs(Mathf.Sin(frac * Mathf.PI)) * 0.55f;

        // Crisp squash at takeoff/landing, stretch at apex
        float scaleX = 1f;
        float scaleY = 1f;
        if (frac < 0.14f || frac > 0.86f)
        {
            scaleX = 1.2f;
            scaleY = 0.82f;
        }
        else
        {
            float stretch = Mathf.Sin(frac * Mathf.PI);
            scaleX = Mathf.Lerp(1f, 0.88f, stretch);
            scaleY = Mathf.Lerp(1f, 1.16f, stretch);
        }

        float tilt = Mathf.Sin(danceElapsed * freq * Mathf.PI) * 9f;

        ApplyPositionOffset(new Vector3(0f, hopY, 0f));
        transform.localScale = new Vector3(baseScale.x * scaleX * currentFlipSign, baseScale.y * scaleY, baseScale.z);
        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, tilt);

        int flipCycle = hopIndex / 2;
        if (flipCycle != lastFlipCycle)
        {
            lastFlipCycle = flipCycle;
            SetVisualFlipX((flipCycle % 2 == 1) ? !baseFlipX : baseFlipX);
        }
    }

    private void AnimateSpinJump()
    {
        const float cycleDuration = 1.15f;
        float t = (danceElapsed % cycleDuration) / cycleDuration;

        float offsetY = 0f;
        float scaleX = 1f;
        float scaleY = 1f;
        float zAngle = 0f;

        if (t < 0.16f)
        {
            // Anticipation crouch
            float crouchT = t / 0.16f;
            scaleX = Mathf.Lerp(1f, 1.26f, crouchT);
            scaleY = Mathf.Lerp(1f, 0.72f, crouchT);
        }
        else if (t < 0.74f)
        {
            // Celebratory leap + smooth 360 spin
            float airT = (t - 0.16f) / 0.58f;
            offsetY = Mathf.Sin(airT * Mathf.PI) * 1.15f;
            zAngle = airT * 360f;
            scaleX = 0.9f;
            scaleY = 1.14f;
        }
        else
        {
            // Bouncy landing settle
            float landT = (t - 0.74f) / 0.26f;
            float bounce = Mathf.Sin(landT * Mathf.PI);
            scaleX = Mathf.Lerp(1f, 1.24f, bounce);
            scaleY = Mathf.Lerp(1f, 0.76f, bounce);
        }

        ApplyPositionOffset(new Vector3(0f, offsetY, 0f));
        transform.localScale = new Vector3(baseScale.x * scaleX * currentFlipSign, baseScale.y * scaleY, baseScale.z);
        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, zAngle);
    }

    private void AnimatePowerFloat(float dt)
    {
        float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(danceElapsed / 0.35f));
        float bob = Mathf.Sin(danceElapsed * 3.2f) * 0.16f;
        float targetY = lift * 0.65f + bob;

        float breath = 1f + Mathf.Sin(danceElapsed * 4.5f) * 0.06f;
        float tilt = Mathf.Sin(danceElapsed * 2.2f) * 6f;

        ApplyPositionOffset(new Vector3(0f, targetY, 0f));
        transform.localScale = new Vector3(baseScale.x * breath * currentFlipSign, baseScale.y * (2f - breath), baseScale.z);
        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, tilt);

        float pulse = (Mathf.Sin(danceElapsed * 6f) + 1f) * 0.5f;
        Color cyanGlow = new Color(0.45f, 0.95f, 1f, 1f);
        SetVisualColor(Color.Lerp(baseColor, cyanGlow, pulse * 0.55f));

        if (sr != null)
        {
            afterimageTimer -= dt;
            if (afterimageTimer <= 0f)
            {
                BlinkAfterimage.Spawn(sr, new Color(0.35f, 0.9f, 1f, 0.5f), 0.25f, useUnscaledTime: true);
                afterimageTimer = 0.12f;
            }
        }
    }

    private void AnimateMoonwalkGroove()
    {
        float wave = Mathf.Sin(danceElapsed * 3.8f);
        float deriv = Mathf.Cos(danceElapsed * 3.8f);
        float slideX = wave * 0.55f;
        float microHop = Mathf.Abs(Mathf.Sin(danceElapsed * 7.6f)) * 0.12f;

        float pulse = Mathf.Abs(Mathf.Sin(danceElapsed * 7.6f));
        float scaleX = Mathf.Lerp(1.1f, 0.94f, pulse);
        float scaleY = Mathf.Lerp(0.9f, 1.08f, pulse);
        float lean = deriv * 10f;

        float currentDir = deriv >= 0f ? 1f : -1f;
        // Face opposite to slide direction for moonwalk feel
        SetVisualFlipX(currentDir > 0f);

        ApplyPositionOffset(new Vector3(slideX, microHop, 0f));
        transform.localScale = new Vector3(baseScale.x * scaleX * currentFlipSign, baseScale.y * scaleY, baseScale.z);
        transform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, lean);

        if (currentDir != lastSlideDir)
        {
            lastSlideDir = currentDir;
            if (confettiSystem != null)
            {
                confettiSystem.Emit(4);
            }
        }
    }

    private void SpawnOrRestartConfetti()
    {
        if (confettiSystem == null)
        {
            confettiObj = new GameObject("VictoryConfetti");
            confettiObj.transform.position = basePosition + Vector3.up * 0.5f;

            confettiSystem = confettiObj.AddComponent<ParticleSystem>();
            confettiSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = confettiSystem.main;
            main.useUnscaledTime = true;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
            main.gravityModifier = 0.85f;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.35f, 0.92f, 1f), 0f),
                    new GradientColorKey(new Color(1f, 0.85f, 0.25f), 0.25f),
                    new GradientColorKey(new Color(1f, 0.42f, 0.48f), 0.5f),
                    new GradientColorKey(new Color(0.45f, 1f, 0.62f), 0.75f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f)
                });
            main.startColor = new ParticleSystem.MinMaxGradient(grad);

            ParticleSystem.EmissionModule emission = confettiSystem.emission;
            emission.rateOverTime = 8f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });

            ParticleSystem.ShapeModule shape = confettiSystem.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 42f;
            shape.radius = 0.35f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.ColorOverLifetimeModule colOverLife = confettiSystem.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient fadeGrad = new Gradient();
            fadeGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = new ParticleSystem.MinMaxGradient(fadeGrad);

            ParticleSystem.RotationOverLifetimeModule rotOverLife = confettiSystem.rotationOverLifetime;
            rotOverLife.enabled = true;
            rotOverLife.z = new ParticleSystem.MinMaxCurve(-5f, 5f);

            ParticleSystemRenderer psr = confettiObj.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = GetParticleMaterial();
            psr.sortingOrder = (sr != null ? sr.sortingOrder : 0) + 15;
        }
        else
        {
            confettiObj.transform.position = basePosition + Vector3.up * 0.5f;
            confettiSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        confettiSystem.Play();
    }

    private void DestroyConfetti()
    {
        if (confettiObj != null)
        {
            Destroy(confettiObj);
            confettiObj = null;
            confettiSystem = null;
        }
    }

    private static Material GetParticleMaterial()
    {
        if (cachedParticleMaterial != null)
            return cachedParticleMaterial;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            cachedParticleMaterial = new Material(shader);
            cachedParticleMaterial.mainTexture = GetPixelTexture();
        }

        return cachedParticleMaterial;
    }

    private static Texture2D GetPixelTexture()
    {
        if (cachedPixelSprite != null && cachedPixelSprite.texture != null)
            return cachedPixelSprite.texture;

        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        cachedPixelSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        return tex;
    }

    private static bool HasAnimatorParam(Animator animator, string paramName)
    {
        if (animator == null) return false;
        AnimatorControllerParameter[] parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].name == paramName)
                return true;
        }
        return false;
    }
}
