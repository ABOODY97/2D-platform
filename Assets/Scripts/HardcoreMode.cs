using UnityEngine;
using UnityEngine.SceneManagement;

public class HardcoreMode : MonoBehaviour
{
    public static bool IsHardcoreActive = false;
    private static bool isInitialized = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (isInitialized) return;
        isInitialized = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsHardcoreActive) return;

        // تجاهل القائمة الرئيسية
        if (scene.buildIndex == 0 || scene.name == "MainMenu") return;

        RemoveAllCheckpoints();
        RemoveAllExtraHearts();
        HideHeartHUD();
    }

    private static void RemoveAllCheckpoints()
    {
        Checkpoint[] checkpoints = FindObjectsByType<Checkpoint>(FindObjectsSortMode.None);
        foreach (Checkpoint cp in checkpoints)
        {
            Destroy(cp.gameObject);
        }
    }

    private static void RemoveAllExtraHearts()
    {
        HeartPickup[] hearts = FindObjectsByType<HeartPickup>(FindObjectsSortMode.None);
        foreach (HeartPickup heart in hearts)
        {
            Destroy(heart.gameObject);
        }
    }

    private static void HideHeartHUD()
    {
        // 1. إخفاء مكوّنات واجهة القلوب التابعة لـ HeartSystem قبل تشغيل Start()
        MonoBehaviour[] allScripts = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        foreach (MonoBehaviour script in allScripts)
        {
            if (script == null) continue;
            if (script.GetComponent<Canvas>() != null || script.GetComponent<PlayerMovement>() != null) continue;

            string typeName = script.GetType().Name;
            if (typeName == "HeartContainer" || typeName == "HealthBarController" || typeName == "HealthBarHUDTester")
            {
                script.gameObject.SetActive(false);
            }
        }

        // 2. احتياطياً: إخفاء أي حاوية قلوب داخل الـ Canvas بالاسم (مع حماية أيقونة مهارة الشفاء)
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true))
            {
                if (child == canvas.transform) continue;

                string lowerName = child.name.ToLower();
                if ((lowerName.Contains("heart") || lowerName.Contains("healthbar")) &&
                    !lowerName.Contains("heal") && !lowerName.Contains("ability") && !lowerName.Contains("skill"))
                {
                    child.gameObject.SetActive(false);
                }
            }
        }
    }

    public static void HandleHardcoreDeath()
    {
        if (IsHardcoreActive)
        {
            LevelRunTracker.ResetRunForExplicitRestart();
            SceneTransitionManager.LoadScene(1); // العودة الفورية إلى المرحلة الأولى
        }
    }
}
