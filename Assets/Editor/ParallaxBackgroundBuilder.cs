using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ParallaxBackgroundBuilder
{
    private const string RootName = "ParallaxBackground";
    private const string HdBackgroundFolder = "Assets/Textures/Backgrounds";
    private const string LegacyBgAssetPath = "Assets/PlatformerTileset/Images/BG1.png";

    private static readonly string[] SupportedExtensions = { ".png", ".jpg", ".jpeg" };

    [MenuItem("Blinkstep/Add Parallax Background to Scene")]
    public static void AddParallaxBackgroundToScene()
    {
        bool usingHdLayers = false;
        Sprite skySprite = null;
        Sprite mountainsSprite = null;
        Sprite treesSprite = null;

        // 1. Prioritize HD textures in Assets/Textures/Backgrounds/
        string skyPath = FindTexturePath(HdBackgroundFolder, "BG_Sky");
        string mountainsPath = FindTexturePath(HdBackgroundFolder, "BG_Mountains");
        string treesPath = FindTexturePath(HdBackgroundFolder, "BG_Trees");

        if (skyPath != null || mountainsPath != null || treesPath != null)
        {
            usingHdLayers = true;

            if (skyPath != null)
                skySprite = ConfigureSpriteTexture(skyPath, IsPngPath(skyPath));

            if (mountainsPath != null)
                mountainsSprite = ConfigureSpriteTexture(mountainsPath, IsPngPath(mountainsPath));

            if (treesPath != null)
                treesSprite = ConfigureSpriteTexture(treesPath, IsPngPath(treesPath));
        }
        else
        {
            // Fallback to legacy BG1 sliced sprite sheet
            Sprite[] legacySprites = LoadLegacyBackgroundSprites();
            if (legacySprites == null || legacySprites.Length == 0)
            {
                EditorUtility.DisplayDialog(
                    "Parallax Background Sprites Not Found",
                    $"Could not find HD textures in '{HdBackgroundFolder}' (BG_Sky, BG_Mountains, BG_Trees) or fallback '{LegacyBgAssetPath}'.",
                    "OK");
                return;
            }

            skySprite = FindSpriteByName(legacySprites, "BG1_0");
            mountainsSprite = FindSpriteByName(legacySprites, "BG1_1");
            treesSprite = FindSpriteByName(legacySprites, "BG1_2");
        }

        if (skySprite == null && mountainsSprite == null && treesSprite == null)
        {
            EditorUtility.DisplayDialog(
                "Parallax Background Layers Missing",
                usingHdLayers
                    ? $"Found texture files in '{HdBackgroundFolder}', but failed to load their Sprite assets."
                    : "Found BG1 texture, but none of the expected slices (BG1_0, BG1_1, BG1_2) were found.",
                "OK");
            return;
        }

        // 2. Prompt before replacing an existing ParallaxBackground
        Scene activeScene = SceneManager.GetActiveScene();
        GameObject existing = activeScene.GetRootGameObjects()
            .FirstOrDefault(go => go.name == RootName);

        if (existing != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "Parallax Background Exists",
                $"A '{RootName}' GameObject already exists in this scene. Replace it?",
                "Replace",
                "Cancel");

            if (!replace)
                return;
        }

        // 3. Build under a single Undo group
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Add Parallax Background");
        int undoGroup = Undo.GetCurrentGroup();

        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }

        Camera cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
        Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
        float orthoSize = (cam != null && cam.orthographic) ? cam.orthographicSize : 8f;

        // Add vertical margin to cover CameraFollow dynamic zoom (runZoomOut + fallZoomOut) and screen shake
        float viewHeight = (orthoSize + 1.5f) * 2f;
        float viewWidth = viewHeight * (16f / 9f);

        GameObject root = new GameObject(RootName);
        root.transform.position = new Vector3(camPos.x, camPos.y, 0f);
        Undo.RegisterCreatedObjectUndo(root, "Add Parallax Background");

        Transform camTransform = cam != null ? cam.transform : null;
        int createdCount = 0;

        if (skySprite != null)
        {
            float targetHeight = viewHeight * 1.15f;
            float minWidth = usingHdLayers ? (viewWidth * 1.15f) : (viewWidth * 0.75f);
            float autoScroll = usingHdLayers ? -0.3f : -0.35f;

            CreateLayer(
                root.transform,
                "Layer_0_Sky",
                skySprite,
                sortingOrder: -50,
                parallaxFactor: new Vector2(0.08f, 0f),
                autoScrollSpeedX: autoScroll,
                lockToCameraY: true,
                targetHeight: targetHeight,
                minWidth: minWidth,
                yOffset: 0f,
                cameraTransform: camTransform);
            createdCount++;
        }

        if (mountainsSprite != null)
        {
            float targetHeight = usingHdLayers ? (viewHeight * 1.12f) : (viewHeight * 0.85f);
            float minWidth = usingHdLayers ? (viewWidth * 1.12f) : (viewWidth * 0.75f);
            float yOffset = usingHdLayers ? (-viewHeight * 0.04f) : (-viewHeight * 0.12f);

            CreateLayer(
                root.transform,
                "Layer_1_Mountains",
                mountainsSprite,
                sortingOrder: -35,
                parallaxFactor: new Vector2(0.28f, 0.08f),
                autoScrollSpeedX: 0f,
                lockToCameraY: false,
                targetHeight: targetHeight,
                minWidth: minWidth,
                yOffset: yOffset,
                cameraTransform: camTransform);
            createdCount++;
        }

        if (treesSprite != null)
        {
            float targetHeight = usingHdLayers ? (viewHeight * 1.05f) : (viewHeight * 0.65f);
            float minWidth = usingHdLayers ? (viewWidth * 1.05f) : (viewWidth * 0.75f);
            float yOffset = usingHdLayers ? (-viewHeight * 0.14f) : (-viewHeight * 0.24f);

            CreateLayer(
                root.transform,
                "Layer_2_Trees",
                treesSprite,
                sortingOrder: -20,
                parallaxFactor: new Vector2(0.55f, 0.14f),
                autoScrollSpeedX: 0f,
                lockToCameraY: false,
                targetHeight: targetHeight,
                minWidth: minWidth,
                yOffset: yOffset,
                cameraTransform: camTransform);
            createdCount++;
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(activeScene);
        Selection.activeGameObject = root;

        string sourceLabel = usingHdLayers ? HdBackgroundFolder : LegacyBgAssetPath;
        Debug.Log($"[ParallaxBackgroundBuilder] Added '{RootName}' with {createdCount} layers from '{sourceLabel}' to '{activeScene.name}'.");
    }

    private static string FindTexturePath(string folder, string baseName)
    {
        foreach (string ext in SupportedExtensions)
        {
            string candidate = $"{folder}/{baseName}{ext}";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(candidate) != null)
                return candidate;
        }

        return null;
    }

    private static bool IsPngPath(string assetPath)
    {
        return assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
    }

    private static Sprite ConfigureSpriteTexture(string assetPath, bool isPng)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer != null)
        {
            bool changed = false;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }

            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                changed = true;
            }

            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                changed = true;
            }

            if (importer.maxTextureSize != 2048)
            {
                importer.maxTextureSize = 2048;
                changed = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }

            if (isPng && !importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
    }

    private static Sprite[] LoadLegacyBackgroundSprites()
    {
        Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(LegacyBgAssetPath)
            .OfType<Sprite>()
            .ToArray();

        if (sprites.Length > 0)
            return sprites;

        string[] guids = AssetDatabase.FindAssets("BG1 t:Texture2D");
        if (guids.Length == 0)
            return Array.Empty<Sprite>();

        string assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        return AssetDatabase.LoadAllAssetsAtPath(assetPath)
            .OfType<Sprite>()
            .ToArray();
    }

    private static Sprite FindSpriteByName(Sprite[] sprites, string targetName)
    {
        Sprite exact = sprites.FirstOrDefault(s => s.name == targetName);
        if (exact != null)
            return exact;

        return sprites.FirstOrDefault(s => string.Equals(s.name, targetName, StringComparison.OrdinalIgnoreCase));
    }

    private static void CreateLayer(
        Transform parent,
        string layerName,
        Sprite sprite,
        int sortingOrder,
        Vector2 parallaxFactor,
        float autoScrollSpeedX,
        bool lockToCameraY,
        float targetHeight,
        float minWidth,
        float yOffset,
        Transform cameraTransform)
    {
        GameObject layerObj = new GameObject(layerName);
        layerObj.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(layerObj, "Add Parallax Background");

        SpriteRenderer sr = layerObj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;

        float scaleY = targetHeight / Mathf.Max(sprite.bounds.size.y, 0.001f);
        float scaleX = minWidth / Mathf.Max(sprite.bounds.size.x, 0.001f);
        float uniformScale = Mathf.Max(scaleY, scaleX);

        layerObj.transform.localScale = new Vector3(uniformScale, uniformScale, 1f);

        // Compensate for non-centered sprite pivots (e.g., legacy BG1 slices use bottom-left pivot 0,0)
        Vector3 boundsCenter = sprite.bounds.center;
        layerObj.transform.localPosition = new Vector3(
            -boundsCenter.x * uniformScale,
            yOffset - boundsCenter.y * uniformScale,
            0f);

        ParallaxLayer parallax = layerObj.AddComponent<ParallaxLayer>();
        SerializedObject so = new SerializedObject(parallax);
        so.FindProperty("cameraTransform").objectReferenceValue = cameraTransform;
        so.FindProperty("parallaxFactor").vector2Value = parallaxFactor;
        so.FindProperty("autoScrollSpeedX").floatValue = autoScrollSpeedX;
        so.FindProperty("infiniteHorizontal").boolValue = true;
        so.FindProperty("lockToCameraY").boolValue = lockToCameraY;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
