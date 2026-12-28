using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class StarPlacementTool
{
    private const string RootName = "LevelStars";

    [MenuItem("Blinkstep/Add 3 Collectible Stars to Scene")]
    public static void AddThreeStarsToScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        GameObject existing = activeScene.GetRootGameObjects()
            .FirstOrDefault(go => go.name == RootName);

        if (existing != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "LevelStars Exists",
                $"A '{RootName}' GameObject already exists in '{activeScene.name}'. Replace it with 3 fresh stars?",
                "Replace",
                "Cancel");

            if (!replace)
                return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Add 3 Collectible Stars");
        int undoGroup = Undo.GetCurrentGroup();

        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }

        Camera cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
        Vector3 basePos = cam != null ? new Vector3(cam.transform.position.x, cam.transform.position.y, 0f) : Vector3.zero;

        GameObject root = new GameObject(RootName);
        root.transform.position = basePos;
        Undo.RegisterCreatedObjectUndo(root, "Add 3 Collectible Stars");

        Sprite starSprite = LevelStarManager.GetPixelStarSprite();
        float[] xOffsets = { -3f, 0f, 3f };

        for (int i = 0; i < 3; i++)
        {
            GameObject starObj = new GameObject($"Star_{i}");
            starObj.transform.SetParent(root.transform, false);
            starObj.transform.localPosition = new Vector3(xOffsets[i], 0f, 0f);
            starObj.transform.localScale = Vector3.one * 0.85f;
            Undo.RegisterCreatedObjectUndo(starObj, "Add 3 Collectible Stars");

            SpriteRenderer sr = starObj.AddComponent<SpriteRenderer>();
            sr.sprite = starSprite;
            sr.sortingOrder = 12;

            CircleCollider2D col = starObj.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.52f;

            StarPickup pickup = starObj.AddComponent<StarPickup>();
            SerializedObject so = new SerializedObject(pickup);
            so.FindProperty("starIndex").intValue = i;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(activeScene);
        Selection.activeGameObject = root;

        Debug.Log($"[StarPlacementTool] Added '{RootName}' with 3 collectible stars (Star_0, Star_1, Star_2) to '{activeScene.name}'.");
    }
}
