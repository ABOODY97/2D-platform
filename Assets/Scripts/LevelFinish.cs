using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelFinish : MonoBehaviour
{
    [Header("رقم المرحلة الحالية (1 للمرحلة الأولى، 2 للثانية...)")]
    [SerializeField] private int currentLevelNumber = 1;
    [SerializeField] private float delayBeforeNextScene = 0.6f;

    private bool levelCompleted = false;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (levelCompleted) return;

        // التحقق من أن الذي لمس البوابة هو اللاعب
        if (collision.CompareTag("Player") || collision.GetComponent<PlayerMovement>() != null)
        {
            levelCompleted = true;
            StartCoroutine(CompleteLevelRoutine());
        }
    }

    private IEnumerator CompleteLevelRoutine()
    {
        // 1. فتح المرحلة التالية وحفظ التقدم في PlayerPrefs
        MainMenuManager.UnlockNextLevel(currentLevelNumber);

        // 2. تشغيل صوت الوصول للنهاية
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayCheckpoint();

        yield return new WaitForSeconds(delayBeforeNextScene);

        // 3. تسجيل زمن الإنجاز وفتح شاشة ملخص المرحلة
        int completedBuildIndex = SceneManager.GetActiveScene().buildIndex;
        int nextSceneIndex = currentLevelNumber + 1;
        bool hasNextLevel = nextSceneIndex < SceneManager.sceneCountInBuildSettings;
        bool isHardcore = HardcoreMode.IsHardcoreActive;

        LevelRunTracker.RecordLevelCompletion(completedBuildIndex, isHardcore, out float previousBest, out bool isNewRecord);
        float runTime = LevelRunTracker.ElapsedTime;
        float bestTime = isNewRecord ? runTime : previousBest;
        int deaths = LevelRunTracker.DeathCount;

        LevelSummaryUI.Show(completedBuildIndex, nextSceneIndex, hasNextLevel, runTime, bestTime, isNewRecord, deaths, isHardcore);
    }
}
