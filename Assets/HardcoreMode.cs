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

    public static void HandleHardcoreDeath()
    {
        if (IsHardcoreActive)
        {
            SceneManager.LoadScene(1); // العودة الفورية إلى المرحلة الأولى
        }
    }
}
