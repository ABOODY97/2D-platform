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

        // 3. الانتقال للمرحلة التالية إذا كانت مضافة في Build Profiles، أو العودة للقائمة الرئيسية
        int nextSceneIndex = currentLevelNumber + 1;
        if (nextSceneIndex < SceneManager.sceneCountInBuildSettings)
        {
            SceneTransitionManager.LoadScene(nextSceneIndex);
        }
        else
        {
            SceneTransitionManager.LoadScene(0); // العودة إلى MainMenu بعد إنهاء آخر مرحلة مبنية
        }
    }
}
