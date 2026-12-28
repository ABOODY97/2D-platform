using UnityEngine;
using UnityEngine.SceneManagement;

public class EnemyStompHintIndicator : MonoBehaviour
{
    private static EnemyStompHintIndicator instance;

    [SerializeField] private float detectionRange = 9f;
    [SerializeField] private float bobSpeed = 6f;
    [SerializeField] private float bobAmplitude = 0.14f;
    [SerializeField] private float headOffsetY = 0.45f;

    private bool isActiveOnLevel1 = false;
    private bool stompCompletedThisSession = false;
    private bool hasHandledInitialScene = false;
    private bool isCurrentlyShowing = false;

    private Transform playerTransform;
    private EndermanEnemy[] endermanEnemies;
    private FlyingGuardian[] flyingGuardians;
    private float refreshTimer = 0f;
    private float bobPhase = 0f;

    private GameObject arrowObj;
    private SpriteRenderer arrowSr;
    private Sprite arrowSprite;

    private const float RefreshInterval = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        if (instance != null)
            return;

        EnemyStompHintIndicator existing = FindFirstObjectByType<EnemyStompHintIndicator>();
        if (existing != null)
        {
            instance = existing;
            DontDestroyOnLoad(existing.gameObject);
            return;
        }

        GameObject obj = new GameObject("EnemyStompHintIndicator");
        EnemyStompHintIndicator created = obj.AddComponent<EnemyStompHintIndicator>();
        instance = created;
        DontDestroyOnLoad(obj);
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);
        BuildArrow();
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        if (!hasHandledInitialScene)
        {
            HandleSceneChanged(SceneManager.GetActiveScene());
        }
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    public static void NotifyEnemyStompKilled()
    {
        if (instance == null || !instance.isActiveOnLevel1)
            return;

        instance.stompCompletedThisSession = true;
        instance.HideCue();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        HandleSceneChanged(scene);
    }

    private void HandleSceneChanged(Scene scene)
    {
        hasHandledInitialScene = true;
        BuildArrow();

        if (scene.buildIndex == 0)
        {
            // Reset stomp tutorial state when returning to MainMenu
            stompCompletedThisSession = false;
            isActiveOnLevel1 = false;
            ClearCaches();
            HideCue();
            return;
        }

        isActiveOnLevel1 = (scene.buildIndex == 1);

        if (!isActiveOnLevel1 || stompCompletedThisSession)
        {
            ClearCaches();
            HideCue();
            return;
        }

        RefreshReferences();
        HideCue();
    }

    void Update()
    {
        if (!isActiveOnLevel1 || stompCompletedThisSession)
        {
            HideCue();
            return;
        }

        if (PauseMenu.IsPaused || LevelSummaryUI.IsOpen || SceneTransitionManager.IsTransitioning || LevelFinish.IsVictorySequenceActive)
        {
            HideCue();
            return;
        }

        refreshTimer -= Time.deltaTime;
        if (playerTransform == null || refreshTimer <= 0f)
        {
            RefreshReferences();
        }

        if (playerTransform == null)
        {
            HideCue();
            return;
        }

        Transform nearestEnemy = FindNearestAliveStompableEnemy(playerTransform.position, detectionRange);
        if (nearestEnemy == null)
        {
            HideCue();
            return;
        }

        // Advance bobbing with scaled Time.deltaTime so it freezes cleanly when paused
        bobPhase += Time.deltaTime * bobSpeed;
        float bobOffset = Mathf.Sin(bobPhase) * bobAmplitude;

        Vector2 anchor = GetEnemyHeadAnchor(nearestEnemy);
        if (arrowObj != null)
        {
            arrowObj.transform.position = new Vector3(anchor.x, anchor.y + bobOffset, 0f);
            if (!arrowObj.activeSelf)
                arrowObj.SetActive(true);
        }

        if (!isCurrentlyShowing)
        {
            isCurrentlyShowing = true;
            LevelOneOnboardingUI.SetStompHintActive(true);
        }
    }

    private void HideCue()
    {
        if (arrowObj != null && arrowObj.activeSelf)
            arrowObj.SetActive(false);

        if (isCurrentlyShowing)
        {
            isCurrentlyShowing = false;
            LevelOneOnboardingUI.SetStompHintActive(false);
        }
    }

    private void ClearCaches()
    {
        playerTransform = null;
        endermanEnemies = null;
        flyingGuardians = null;
        refreshTimer = 0f;
    }

    private void RefreshReferences()
    {
        PlayerMovement player = FindFirstObjectByType<PlayerMovement>();
        playerTransform = player != null ? player.transform : null;

        endermanEnemies = FindObjectsByType<EndermanEnemy>(FindObjectsSortMode.None);
        flyingGuardians = FindObjectsByType<FlyingGuardian>(FindObjectsSortMode.None);
        refreshTimer = RefreshInterval;
    }

    private Transform FindNearestAliveStompableEnemy(Vector3 playerPos, float maxDist)
    {
        Transform best = null;
        float bestDistSqr = maxDist * maxDist;

        if (endermanEnemies != null)
        {
            for (int i = 0; i < endermanEnemies.Length; i++)
            {
                EndermanEnemy enemy = endermanEnemies[i];
                if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy)
                    continue;

                float distSqr = (enemy.transform.position - playerPos).sqrMagnitude;
                if (distSqr <= bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    best = enemy.transform;
                }
            }
        }

        if (flyingGuardians != null)
        {
            for (int i = 0; i < flyingGuardians.Length; i++)
            {
                FlyingGuardian enemy = flyingGuardians[i];
                if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy)
                    continue;

                float distSqr = (enemy.transform.position - playerPos).sqrMagnitude;
                if (distSqr <= bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    best = enemy.transform;
                }
            }
        }

        return best;
    }

    private Vector2 GetEnemyHeadAnchor(Transform enemyTransform)
    {
        SpriteRenderer enemySr = enemyTransform.GetComponent<SpriteRenderer>();
        if (enemySr != null)
        {
            Bounds b = enemySr.bounds;
            return new Vector2(b.center.x, b.max.y + headOffsetY);
        }

        Collider2D enemyCol = enemyTransform.GetComponent<Collider2D>();
        if (enemyCol != null)
        {
            Bounds b = enemyCol.bounds;
            return new Vector2(b.center.x, b.max.y + headOffsetY);
        }

        return new Vector2(enemyTransform.position.x, enemyTransform.position.y + 1.1f);
    }

    private void BuildArrow()
    {
        if (arrowObj != null)
            return;

        arrowObj = new GameObject("EnemyStompArrow");
        arrowObj.transform.SetParent(transform, false);
        arrowObj.transform.localScale = Vector3.one * 0.9f;

        arrowSr = arrowObj.AddComponent<SpriteRenderer>();
        arrowSr.sprite = GetOrCreateArrowSprite();
        arrowSr.sortingOrder = 50;

        arrowObj.SetActive(false);
    }

    private Sprite GetOrCreateArrowSprite()
    {
        if (arrowSprite != null)
            return arrowSprite;

        // 11x10 crisp pixel-art downward arrow (O = dark outline, Y = gold fill)
        string[] pattern =
        {
            ".....O.....", // y = 0 (tip)
            "....OYO....", // y = 1
            "...OYYYO...", // y = 2
            "..OYYYYYO..", // y = 3
            ".OYYYYYYYO.", // y = 4
            "OOOOOOOOOOO", // y = 5
            "...OYYYO...", // y = 6
            "...OYYYO...", // y = 7
            "...OYYYO...", // y = 8
            "...OOOOO..."  // y = 9 (top)
        };

        int height = pattern.Length;
        int width = pattern[0].Length;

        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color transparent = new Color(0f, 0f, 0f, 0f);
        Color outline = new Color(0.05f, 0.08f, 0.12f, 0.95f);
        Color fill = new Color(1f, 0.86f, 0.25f, 1f);

        for (int y = 0; y < height; y++)
        {
            string row = pattern[y];
            for (int x = 0; x < width; x++)
            {
                char c = row[x];
                Color pixel = c == 'Y' ? fill : (c == 'O' ? outline : transparent);
                tex.SetPixel(x, y, pixel);
            }
        }

        tex.Apply();
        arrowSprite = Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0f), 16f);
        return arrowSprite;
    }
}
