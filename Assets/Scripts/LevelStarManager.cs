using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelStarManager : MonoBehaviour
{
    public static LevelStarManager Instance { get; private set; }

    public static int CollectedCount
    {
        get
        {
            if (Instance == null) return 0;
            int mask = Instance.collectedMask;
            int count = 0;
            if ((mask & 1) != 0) count++;
            if ((mask & 2) != 0) count++;
            if ((mask & 4) != 0) count++;
            return count;
        }
    }

    public static int CollectedMask => Instance != null ? Instance.collectedMask : 0;

    private int collectedMask = 0;
    private int trackedBuildIndex = -1;
    private bool pendingExplicitReset = false;
    private bool hasHandledInitialScene = false;

    private static Sprite cachedPixelStarSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoInitialize()
    {
        EnsureInstance();
    }

    private static LevelStarManager EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        LevelStarManager existing = FindFirstObjectByType<LevelStarManager>();
        if (existing != null)
        {
            Instance = existing;
            DontDestroyOnLoad(existing.gameObject);
            return existing;
        }

        GameObject obj = new GameObject("LevelStarManager");
        LevelStarManager created = obj.AddComponent<LevelStarManager>();
        Instance = created;
        DontDestroyOnLoad(obj);
        return created;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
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
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        HandleSceneChanged(scene);
    }

    private void HandleSceneChanged(Scene scene)
    {
        hasHandledInitialScene = true;

        if (scene.buildIndex <= 0)
        {
            collectedMask = 0;
            trackedBuildIndex = 0;
            pendingExplicitReset = false;
            return;
        }

        // Preserve collected run stars on same-scene normal death reload;
        // reset on explicit restart/replay/main menu/hardcore reset or when switching levels.
        if (pendingExplicitReset || trackedBuildIndex != scene.buildIndex)
        {
            collectedMask = 0;
        }

        pendingExplicitReset = false;
        trackedBuildIndex = scene.buildIndex;
    }

    public static bool CollectStar(int starIndex)
    {
        if (starIndex < 0 || starIndex > 2)
        {
            Debug.LogWarning($"LevelStarManager: Invalid starIndex {starIndex} (expected 0..2).");
            return false;
        }

        LevelStarManager manager = EnsureInstance();
        int bit = 1 << starIndex;
        if ((manager.collectedMask & bit) != 0)
            return false;

        manager.collectedMask |= bit;
        return true;
    }

    public static bool IsStarCollectedThisRun(int starIndex)
    {
        if (starIndex < 0 || starIndex > 2 || Instance == null)
            return false;

        return (Instance.collectedMask & (1 << starIndex)) != 0;
    }

    public static void ResetRunStars()
    {
        LevelStarManager manager = EnsureInstance();
        manager.pendingExplicitReset = true;
        manager.collectedMask = 0;
    }

    public static string GetStarsKey(int buildIndex)
    {
        return $"LevelStars_L{buildIndex}";
    }

    public static int GetStarsForLevel(int buildIndex)
    {
        if (buildIndex <= 0)
            return 0;

        return Mathf.Clamp(PlayerPrefs.GetInt(GetStarsKey(buildIndex), 0), 0, 3);
    }

    public static void RecordLevelStars(int buildIndex, out int earnedThisRun, out int bestForLevel)
    {
        EnsureInstance();
        earnedThisRun = CollectedCount;
        int saved = GetStarsForLevel(buildIndex);
        bestForLevel = Mathf.Max(saved, earnedThisRun);

        if (bestForLevel > saved && buildIndex > 0)
        {
            PlayerPrefs.SetInt(GetStarsKey(buildIndex), bestForLevel);
            PlayerPrefs.Save();
        }
    }

    public static int GetTotalStarsEarned()
    {
        int total = 0;
        int sceneCount = SceneManager.sceneCountInBuildSettings;
        for (int i = 1; i < sceneCount; i++)
        {
            total += GetStarsForLevel(i);
        }
        return total;
    }

    public static int GetTotalPossibleStars()
    {
        int levelCount = Mathf.Max(0, SceneManager.sceneCountInBuildSettings - 1);
        return levelCount * 3;
    }

    public static bool IsGameComplete100Percent()
    {
        int sceneCount = SceneManager.sceneCountInBuildSettings;
        if (sceneCount <= 1)
            return false;

        for (int i = 1; i < sceneCount; i++)
        {
            if (GetStarsForLevel(i) < 3)
                return false;
        }

        return true;
    }

    public static Sprite GetPixelStarSprite()
    {
        if (cachedPixelStarSprite != null)
            return cachedPixelStarSprite;

        // Crisp 13x13 pixel-art star (O = dark outline, Y = bright gold fill, H = highlight)
        string[] pattern =
        {
            "......O......",
            ".....OHO.....",
            ".....OYO.....",
            "....OYYYO....",
            "OOOOOYYOOOOOO",
            ".OYYYYHYYYYO.",
            "..OYYYYYYYO..",
            "...OYYYYYO...",
            "..OYYOYOYYO..",
            "..OYO.O.OYO..",
            ".OYO.....OYO.",
            ".OO.......OO.",
            "............."
        };

        int height = pattern.Length;
        int width = pattern[0].Length;

        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color transparent = new Color(0f, 0f, 0f, 0f);
        Color outline = new Color(0.28f, 0.16f, 0.02f, 1f);
        Color gold = new Color(1f, 0.84f, 0.22f, 1f);
        Color highlight = new Color(1f, 0.96f, 0.68f, 1f);

        for (int y = 0; y < height; y++)
        {
            // Reverse Y because pattern[0] is the top row visually
            string row = pattern[height - 1 - y];
            for (int x = 0; x < width; x++)
            {
                char c = row[x];
                Color col = transparent;
                if (c == 'O') col = outline;
                else if (c == 'Y') col = gold;
                else if (c == 'H') col = highlight;
                tex.SetPixel(x, y, col);
            }
        }

        tex.Apply();
        cachedPixelStarSprite = Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 13f);
        return cachedPixelStarSprite;
    }
}
