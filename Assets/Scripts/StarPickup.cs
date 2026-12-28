using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider2D))]
public class StarPickup : MonoBehaviour
{
    [Header("رقم النجمة داخل المرحلة (0 أو 1 أو 2)")]
    [Range(0, 2)]
    [SerializeField] private int starIndex = 0;

    [Header("إعدادات الحركة الخفيفة")]
    [SerializeField] private float bobSpeed = 3.2f;
    [SerializeField] private float bobAmplitude = 0.16f;
    [SerializeField] private float pulseSpeed = 4.2f;
    [SerializeField] private float pulseAmplitude = 0.08f;

    public int StarIndex => starIndex;

    private SpriteRenderer sr;
    private Collider2D triggerCol;
    private Vector3 basePosition;
    private Vector3 baseScale;
    private float bobOffset;
    private bool collected = false;

    private static Material cachedParticleMaterial;
    private static Texture2D cachedPixelTex;

    void Awake()
    {
        starIndex = Mathf.Clamp(starIndex, 0, 2);
        sr = GetComponent<SpriteRenderer>();
        triggerCol = GetComponent<Collider2D>();

        if (triggerCol != null)
            triggerCol.isTrigger = true;

        if (sr != null && sr.sprite == null)
        {
            sr.sprite = LevelStarManager.GetPixelStarSprite();
        }
    }

    void Start()
    {
        basePosition = transform.position;
        baseScale = transform.localScale;
        bobOffset = starIndex * 1.15f;

        if (LevelStarManager.IsStarCollectedThisRun(starIndex))
        {
            collected = true;
            gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (collected || PauseMenu.IsPaused || LevelFinish.IsVictorySequenceActive)
            return;

        float t = Time.time + bobOffset;
        float yOffset = Mathf.Sin(t * bobSpeed) * bobAmplitude;
        float scaleMul = 1f + Mathf.Sin(t * pulseSpeed) * pulseAmplitude;

        transform.position = basePosition + new Vector3(0f, yOffset, 0f);
        transform.localScale = baseScale * scaleMul;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected || PauseMenu.IsPaused || LevelFinish.IsVictorySequenceActive)
            return;

        bool isPlayer = other.CompareTag("Player")
                        || other.GetComponent<PlayerMovement>() != null
                        || other.GetComponentInParent<PlayerMovement>() != null;

        if (!isPlayer)
            return;

        collected = true;
        if (triggerCol != null)
            triggerCol.enabled = false;

        LevelStarManager.CollectStar(starIndex);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayCheckpoint();

        SpawnPickupBurst(transform.position);
        gameObject.SetActive(false);
    }

    private void SpawnPickupBurst(Vector3 pos)
    {
        GameObject burstObj = new GameObject("StarPickupBurst");
        burstObj.transform.position = pos;

        ParticleSystem ps = burstObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.gravityModifier = 0.6f;
        main.stopAction = ParticleSystemStopAction.Destroy;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.94f, 0.48f, 1f),
            new Color(1f, 0.72f, 0.15f, 1f));

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;

        ParticleSystemRenderer psr = burstObj.GetComponent<ParticleSystemRenderer>();
        psr.sharedMaterial = GetParticleMaterial();
        psr.sortingOrder = (sr != null ? sr.sortingOrder : 5) + 5;

        ps.Play();
    }

    private static Material GetParticleMaterial()
    {
        if (cachedParticleMaterial != null)
            return cachedParticleMaterial;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            cachedParticleMaterial = new Material(shader);
            if (cachedPixelTex == null)
            {
                cachedPixelTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                cachedPixelTex.filterMode = FilterMode.Point;
                cachedPixelTex.SetPixel(0, 0, Color.white);
                cachedPixelTex.Apply();
            }
            cachedParticleMaterial.mainTexture = cachedPixelTex;
        }

        return cachedParticleMaterial;
    }
}
