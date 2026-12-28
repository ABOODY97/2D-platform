using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelFinish : MonoBehaviour
{
    public static bool IsVictorySequenceActive { get; private set; } = false;

    [Header("رقم المرحلة الحالية (1 للمرحلة الأولى، 2 للثانية...)")]
    [SerializeField] private int currentLevelNumber = 1;
    [SerializeField] private float delayBeforeNextScene = 0.6f;

    [Header("إعدادات المشهد السينمائي للفوز")]
    [SerializeField] private float victoryDanceDuration = 1.8f;
    [SerializeField] private float cinematicZoomSize = 4.2f;
    [SerializeField] private float cinematicZoomDuration = 0.85f;
    [SerializeField] private Vector2 cinematicFocusOffset = new Vector2(0f, 1.35f);

    private bool levelCompleted = false;

    void Awake()
    {
        IsVictorySequenceActive = false;
    }

    void OnDestroy()
    {
        if (levelCompleted)
        {
            IsVictorySequenceActive = false;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (levelCompleted) return;

        // التحقق من أن الذي لمس البوابة هو اللاعب
        PlayerMovement pm = collision.GetComponent<PlayerMovement>() ?? collision.GetComponentInParent<PlayerMovement>();
        if (collision.CompareTag("Player") || pm != null)
        {
            levelCompleted = true;

            foreach (Collider2D col in GetComponents<Collider2D>())
                col.enabled = false;

            GameObject playerObj = pm != null ? pm.gameObject : collision.gameObject;
            StartCoroutine(CompleteLevelRoutine(playerObj));
        }
    }

    private IEnumerator CompleteLevelRoutine(GameObject playerObj)
    {
        IsVictorySequenceActive = true;

        // 1. إيقاف عداد السبيدرن فوراً لحظة لمس الجوهرة
        LevelRunTracker.PauseForVictory();

        // 2. فتح المرحلة التالية وحفظ التقدم في PlayerPrefs
        MainMenuManager.UnlockNextLevel(currentLevelNumber);

        // 3. قفل تحكم اللاعب ومنحه حماية كاملة أثناء الرقصة
        if (playerObj != null)
        {
            PlayerMovement pm = playerObj.GetComponent<PlayerMovement>();
            if (pm != null) pm.SetInputLocked(true);

            PlayerHealth ph = playerObj.GetComponent<PlayerHealth>();
            if (ph != null) ph.SetVictoryInvulnerable(true);
        }

        // 4. تشغيل صوت الوصول للنهاية وتأثير اختفاء الجوهرة
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayCheckpoint();

        StartCoroutine(PopAndHideGemRoutine());

        // 5. تقريب الكاميرا سينمائياً نحو اللاعب
        if (playerObj != null)
        {
            CameraFollow camFollow = FindFirstObjectByType<CameraFollow>();
            if (camFollow != null)
            {
                camFollow.StartCinematicZoom(
                    playerObj.transform,
                    cinematicZoomSize,
                    cinematicZoomDuration,
                    cinematicFocusOffset);
            }

            // 6. تشغيل رقصة الفوز مع قصاصات الاحتفال
            if (!playerObj.TryGetComponent(out VictoryDanceController danceController))
                danceController = playerObj.AddComponent<VictoryDanceController>();

            danceController.PlayDance(VictoryDanceController.GetSelectedDance(), spawnConfetti: true);
        }

        // انتظار مدة الرقصة بالزمن الحقيقي
        yield return new WaitForSecondsRealtime(victoryDanceDuration);

        // 7. تسجيل زمن الإنجاز وفتح شاشة ملخص المرحلة مع استمرار الرقصة بالخلفية
        int completedBuildIndex = SceneManager.GetActiveScene().buildIndex;
        int nextSceneIndex = currentLevelNumber + 1;
        bool hasNextLevel = nextSceneIndex < SceneManager.sceneCountInBuildSettings;
        bool isHardcore = HardcoreMode.IsHardcoreActive;

        LevelRunTracker.RecordLevelCompletion(completedBuildIndex, isHardcore, out float previousBest, out bool isNewRecord);
        LevelStarManager.RecordLevelStars(completedBuildIndex, out int starsEarned, out _);
        int totalStarsEarned = LevelStarManager.GetTotalStarsEarned();
        float runTime = LevelRunTracker.ElapsedTime;
        float bestTime = isNewRecord ? runTime : previousBest;
        int deaths = LevelRunTracker.DeathCount;

        LevelSummaryUI.Show(
            completedBuildIndex,
            nextSceneIndex,
            hasNextLevel,
            runTime,
            bestTime,
            isNewRecord,
            deaths,
            isHardcore,
            starsEarned,
            totalStarsEarned);
    }

    private IEnumerator PopAndHideGemRoutine()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        Vector3 startScale = transform.localScale;
        Vector3 peakScale = startScale * 1.45f;
        Color startColor = sr != null ? sr.color : Color.white;

        const float duration = 0.18f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            transform.localScale = Vector3.Lerp(startScale, peakScale, t);

            if (sr != null)
            {
                Color c = startColor;
                c.a = Mathf.Lerp(startColor.a, 0f, t);
                sr.color = c;
            }

            yield return null;
        }

        if (sr != null)
            sr.enabled = false;
    }
}
