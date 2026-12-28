using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class WardrobeSkinSetupTool
{
    private const string SkinsRootAssetPath = "Assets/Resources/Skins";
    private const string PixelAdventureCharsPath = "Assets/Pixel Adventure 1/Free/Main Characters";
    private const string DefaultPlayerSpritePath = "Assets/Simple 2D Platformer BE2/Sprites/Player.png";

    private static readonly (string FolderId, string DisplayName, int RequiredStars, string SourceFolder)[] StarterSkins =
    {
        ("02_MaskDude", "Mask Dude", 0, "Mask Dude"),
        ("03_NinjaFrog", "Ninja Frog", 0, "Ninja Frog"),
        ("04_PinkMan", "Pink Man", 0, "Pink Man"),
        ("05_VirtualGuy", "Virtual Guy", 0, "Virtual Guy")
    };

    [MenuItem("Blinkstep/Setup & Refresh Wardrobe Skins")]
    public static void SetupAndRefreshSkins()
    {
        EnsureFolder("Assets/Resources");
        EnsureFolder(SkinsRootAssetPath);

        string absSkinsRoot = Path.Combine(Application.dataPath, "Resources", "Skins");

        // 1. Copy 01_Default (read-only from existing player sprite) only if missing
        string defaultFolderAsset = $"{SkinsRootAssetPath}/01_Default";
        string defaultFolderAbs = Path.Combine(absSkinsRoot, "01_Default");
        if (!Directory.Exists(defaultFolderAbs))
        {
            Directory.CreateDirectory(defaultFolderAbs);
            string srcDefaultAbs = ToAbsolutePath(DefaultPlayerSpritePath);
            if (File.Exists(srcDefaultAbs))
            {
                File.Copy(srcDefaultAbs, Path.Combine(defaultFolderAbs, "preview.png"), overwrite: false);
            }
            WriteManifest(defaultFolderAbs, "Blinkstep Classic", 0);
        }

        // 2. Copy the 4 Pixel Adventure characters (read-only) only if their folders don't already exist
        foreach (var starter in StarterSkins)
        {
            string dstFolderAbs = Path.Combine(absSkinsRoot, starter.FolderId);
            if (Directory.Exists(dstFolderAbs))
                continue;

            string srcFolderAbs = Path.Combine(Application.dataPath, "Pixel Adventure 1", "Free", "Main Characters", starter.SourceFolder);
            if (!Directory.Exists(srcFolderAbs))
            {
                Debug.LogWarning($"[WardrobeSkinSetupTool] Source character folder not found: {srcFolderAbs}");
                continue;
            }

            Directory.CreateDirectory(dstFolderAbs);
            foreach (string pngFile in Directory.GetFiles(srcFolderAbs, "*.png"))
            {
                string fileName = Path.GetFileName(pngFile);
                File.Copy(pngFile, Path.Combine(dstFolderAbs, fileName), overwrite: false);
            }

            WriteManifest(dstFolderAbs, starter.DisplayName, starter.RequiredStars);
        }

        AssetDatabase.Refresh();

        // 3. Configure TextureImporter & slice sprite sheets for every skin folder via official Unity APIs
        string[] skinDirs = Directory.GetDirectories(absSkinsRoot);
        Array.Sort(skinDirs, (a, b) => string.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase));

        List<string> catalogFolders = new List<string>();
        foreach (string dirAbs in skinDirs)
        {
            string folderName = Path.GetFileName(dirAbs);
            catalogFolders.Add(folderName);

            foreach (string pngAbs in Directory.GetFiles(dirAbs, "*.png"))
            {
                string assetPath = $"{SkinsRootAssetPath}/{folderName}/{Path.GetFileName(pngAbs)}";
                bool isDefaultPreview = folderName == "01_Default"
                                        && string.Equals(Path.GetFileName(pngAbs), "preview.png", StringComparison.OrdinalIgnoreCase);
                ConfigureSkinTexture(assetPath, isDefaultPreview);
            }
        }

        // 4. Write catalog.json (sorted folder list for compiled builds) & README_SKINS.txt
        SkinCatalogIndex index = new SkinCatalogIndex { folders = catalogFolders.ToArray() };
        File.WriteAllText(Path.Combine(absSkinsRoot, "catalog.json"), JsonUtility.ToJson(index, true));
        WriteReadme(absSkinsRoot);

        AssetDatabase.Refresh();
        WardrobeSkinCatalog.Reload();

        Debug.Log($"[WardrobeSkinSetupTool] Synced {catalogFolders.Count} Wardrobe skin folders under '{SkinsRootAssetPath}'.");
    }

    private static void ConfigureSkinTexture(string assetPath, bool isDefaultPreview)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
            return;

        // Read actual texture dimensions cleanly
        int texWidth = 0;
        int texHeight = 0;
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        if (tex != null)
        {
            texWidth = tex.width;
            texHeight = tex.height;
        }

        bool needsSave = false;

        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            needsSave = true;
        }

        if (importer.filterMode != FilterMode.Point)
        {
            importer.filterMode = FilterMode.Point;
            needsSave = true;
        }

        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            needsSave = true;
        }

        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            needsSave = true;
        }

        if (!importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            needsSave = true;
        }

        if (importer.maxTextureSize < 2048)
        {
            importer.maxTextureSize = 2048;
            needsSave = true;
        }

        // Special handling for 01_Default/preview.png: match existing Player.png first frame slice
        if (isDefaultPreview)
        {
            Sprite defaultSubSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DefaultPlayerSpritePath);
            if (defaultSubSprite != null)
            {
                Rect targetRect = defaultSubSprite.rect;
                if (importer.spriteImportMode != SpriteImportMode.Multiple)
                {
                    importer.spriteImportMode = SpriteImportMode.Multiple;
                    needsSave = true;
                }

                int ppu = Mathf.Max(1, Mathf.RoundToInt(defaultSubSprite.pixelsPerUnit));
                if (Mathf.Abs(importer.spritePixelsToUnits - ppu) > 0.01f)
                {
                    importer.spritePixelsToUnits = ppu;
                    needsSave = true;
                }

                if (needsSave)
                {
                    importer.SaveAndReimport();
                }

                ApplySingleFrameSlice(importer, "preview_0", targetRect, ppu, needsSave);
                return;
            }
        }

        // Horizontal strip slicing (e.g., Pixel Adventure 1 32x32 or custom 64x64 strips: width = N * height)
        if (texWidth > texHeight && texHeight > 0 && texWidth % texHeight == 0)
        {
            int frameSize = texHeight;
            int frameCount = texWidth / frameSize;
            string baseName = Path.GetFileNameWithoutExtension(assetPath);

            if (importer.spriteImportMode != SpriteImportMode.Multiple)
            {
                importer.spriteImportMode = SpriteImportMode.Multiple;
                needsSave = true;
            }

            if (Mathf.Abs(importer.spritePixelsToUnits - frameSize) > 0.01f)
            {
                importer.spritePixelsToUnits = frameSize;
                needsSave = true;
            }

            // Persist base TextureImporter settings (especially PPU) BEFORE initializing SpriteDataProvider
            // so dataProvider.Apply() does not revert PPU back to a cached value (e.g., 100).
            if (needsSave)
            {
                importer.SaveAndReimport();
            }

            ApplyHorizontalStripSlice(importer, baseName, frameSize, frameCount, forceSave: needsSave);
            return;
        }

        // Single-frame custom skin PNG (e.g., Nano Banana output)
        if (importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.spriteImportMode = SpriteImportMode.Single;
            needsSave = true;
        }

        int singlePpu = texHeight > 0 ? texHeight : 32;
        if (Mathf.Abs(importer.spritePixelsToUnits - singlePpu) > 0.01f)
        {
            importer.spritePixelsToUnits = singlePpu;
            needsSave = true;
        }

        if (needsSave)
        {
            importer.SaveAndReimport();
        }
    }

    private static void ApplyHorizontalStripSlice(TextureImporter importer, string baseName, int frameSize, int frameCount, bool forceSave)
    {
        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        dataProvider.InitSpriteEditorDataProvider();

        SpriteRect[] existing = dataProvider.GetSpriteRects();
        bool rectsMatch = existing != null && existing.Length == frameCount;
        if (rectsMatch)
        {
            for (int i = 0; i < frameCount; i++)
            {
                Rect expectedRect = new Rect(i * frameSize, 0, frameSize, frameSize);
                if (existing[i].rect != expectedRect)
                {
                    rectsMatch = false;
                    break;
                }
            }
        }

        if (rectsMatch && !forceSave)
            return;

        SpriteRect[] rects = new SpriteRect[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            GUID id = (existing != null && i < existing.Length) ? existing[i].spriteID : GUID.Generate();
            rects[i] = new SpriteRect
            {
                name = $"{baseName}_{i}",
                rect = new Rect(i * frameSize, 0, frameSize, frameSize),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                spriteID = id
            };
        }

        dataProvider.SetSpriteRects(rects);
        dataProvider.Apply();
        importer.spritePixelsToUnits = frameSize;
        importer.SaveAndReimport();
    }

    private static void ApplySingleFrameSlice(TextureImporter importer, string sliceName, Rect targetRect, int ppu, bool forceSave)
    {
        SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        dataProvider.InitSpriteEditorDataProvider();

        SpriteRect[] existing = dataProvider.GetSpriteRects();
        if (existing != null && existing.Length == 1 && existing[0].rect == targetRect && !forceSave)
            return;

        GUID id = (existing != null && existing.Length >= 1) ? existing[0].spriteID : GUID.Generate();
        SpriteRect[] rects =
        {
            new SpriteRect
            {
                name = sliceName,
                rect = targetRect,
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                spriteID = id
            }
        };

        dataProvider.SetSpriteRects(rects);
        dataProvider.Apply();
        importer.spritePixelsToUnits = ppu;
        importer.SaveAndReimport();
    }

    private static void WriteManifest(string folderAbs, string displayName, int requiredStars)
    {
        SkinManifest manifest = new SkinManifest
        {
            displayName = displayName,
            requiredStars = requiredStars
        };
        File.WriteAllText(Path.Combine(folderAbs, "skin.json"), JsonUtility.ToJson(manifest, true));
    }

    private static void WriteReadme(string absSkinsRoot)
    {
        string text =
@"BLINKSTEP WARDROBE SKINS — HOW TO ADD NEW SKINS (e.g., Nano Banana)
==================================================================

1. Create a new folder inside Assets/Resources/Skins/ with a numeric prefix:
   Example: Assets/Resources/Skins/06_CyberKnight/

   Folders are always displayed in strict sorted alphabetical/numeric order.

2. Add your PNG sprites inside that folder:
   - preview.png       (Optional square portrait; falls back to first Idle frame)
   - Idle.png          (Horizontal strip where width = N * height, OR single frame PNG)
   - Run.png           (Optional horizontal strip)
   - Jump.png          (Optional horizontal strip)
   - Fall.png          (Optional horizontal strip)

3. (Optional) Add skin.json inside the folder:
   {
       ""displayName"": ""Cyber Knight"",
       ""requiredStars"": 10
   }

   To require 100% completion (all built levels cleared with 3/3 stars):
   {
       ""displayName"": ""Ghost"",
       ""requiredStars"": 0,
       ""unlockCondition"": ""complete100""
   }

   If skin.json is omitted, the name is derived from the folder name and
   the star cost scales automatically.

4. Run the Unity menu item:
   Blinkstep > Setup & Refresh Wardrobe Skins
   This configures Point filtering, Uncompressed Sprite import settings,
   slices horizontal strips automatically, and updates catalog.json for builds.
";
        File.WriteAllText(Path.Combine(absSkinsRoot, "README_SKINS.txt"), text);
    }

    private static void EnsureFolder(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath))
            return;

        string parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
        string folderName = Path.GetFileName(assetPath);
        if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folderName))
        {
            AssetDatabase.CreateFolder(parent, folderName);
        }
    }

    private static string ToAbsolutePath(string assetPath)
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        return Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
    }
}
