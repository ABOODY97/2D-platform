using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

[Serializable]
public class SkinManifest
{
    public string displayName;
    public int requiredStars = -1;
    public string unlockCondition;
}

[Serializable]
public class SkinCatalogIndex
{
    public string[] folders;
}

public class SkinDefinition
{
    public string Id;
    public string DisplayName;
    public int RequiredStars;
    public string UnlockCondition = string.Empty;
    public bool Requires100Percent => string.Equals(UnlockCondition, "complete100", StringComparison.OrdinalIgnoreCase);
    public bool IsDefault;
    public Sprite PreviewSprite;
    public Sprite[] IdleSprites;
    public Sprite[] RunSprites;
    public Sprite[] JumpSprites;
    public Sprite[] FallSprites;
}

public static class WardrobeSkinCatalog
{
    public const string SelectedSkinPrefKey = "Wardrobe_SelectedSkin";
    public const string ResourcesRoot = "Skins";

    public static event Action<SkinDefinition> OnSkinChanged;

    private static List<SkinDefinition> cachedSkins;
    private static bool isLoaded = false;

    public static IReadOnlyList<SkinDefinition> Skins
    {
        get
        {
            EnsureLoaded();
            return cachedSkins;
        }
    }

    public static void Reload()
    {
        isLoaded = false;
        cachedSkins = null;
        EnsureLoaded();
    }

    private static void EnsureLoaded()
    {
        if (isLoaded && cachedSkins != null)
            return;

        cachedSkins = new List<SkinDefinition>();
        isLoaded = true;

        List<string> folderNames = DiscoverSkinFolders();
        for (int i = 0; i < folderNames.Count; i++)
        {
            string folderId = folderNames[i];
            SkinDefinition def = LoadSkinFromFolder(folderId, i);
            if (def != null)
            {
                cachedSkins.Add(def);
            }
        }
    }

    private static List<string> DiscoverSkinFolders()
    {
        List<string> folders = new List<string>();

#if UNITY_EDITOR
        string absoluteRoot = Path.Combine(Application.dataPath, "Resources", ResourcesRoot);
        if (Directory.Exists(absoluteRoot))
        {
            string[] dirs = Directory.GetDirectories(absoluteRoot);
            Array.Sort(dirs, (a, b) => string.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase));
            foreach (string dir in dirs)
            {
                string name = Path.GetFileName(dir);
                if (!string.IsNullOrEmpty(name))
                    folders.Add(name);
            }
            return folders;
        }
#endif

        TextAsset catalogAsset = Resources.Load<TextAsset>($"{ResourcesRoot}/catalog");
        if (catalogAsset != null && !string.IsNullOrWhiteSpace(catalogAsset.text))
        {
            try
            {
                SkinCatalogIndex index = JsonUtility.FromJson<SkinCatalogIndex>(catalogAsset.text);
                if (index != null && index.folders != null)
                {
                    folders.AddRange(index.folders.Where(f => !string.IsNullOrWhiteSpace(f)));
                    folders.Sort(StringComparer.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"WardrobeSkinCatalog: Failed to parse catalog.json. {ex.Message}");
            }
        }

        return folders;
    }

    private static SkinDefinition LoadSkinFromFolder(string folderId, int sortedIndex)
    {
        string resourcePath = $"{ResourcesRoot}/{folderId}";

        string displayName = DeriveDisplayName(folderId);
        int requiredStars = DeriveDefaultRequiredStars(sortedIndex);
        string unlockCondition = string.Empty;

        TextAsset manifestAsset = Resources.Load<TextAsset>($"{resourcePath}/skin");
        if (manifestAsset != null && !string.IsNullOrWhiteSpace(manifestAsset.text))
        {
            try
            {
                SkinManifest manifest = JsonUtility.FromJson<SkinManifest>(manifestAsset.text);
                if (manifest != null)
                {
                    if (!string.IsNullOrWhiteSpace(manifest.displayName))
                        displayName = manifest.displayName.Trim();

                    if (manifest.requiredStars >= 0)
                        requiredStars = manifest.requiredStars;

                    if (!string.IsNullOrWhiteSpace(manifest.unlockCondition))
                        unlockCondition = manifest.unlockCondition.Trim();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"WardrobeSkinCatalog: Invalid skin.json in '{folderId}'. {ex.Message}");
            }
        }

        Sprite[] allSprites = Resources.LoadAll<Sprite>(resourcePath);
        if (allSprites == null)
            allSprites = Array.Empty<Sprite>();

        Sprite preview = null;
        List<Sprite> idle = new List<Sprite>();
        List<Sprite> run = new List<Sprite>();
        List<Sprite> jump = new List<Sprite>();
        List<Sprite> fall = new List<Sprite>();

        foreach (Sprite s in allSprites)
        {
            if (s == null) continue;
            string texName = s.texture != null ? NormalizeKey(s.texture.name) : string.Empty;
            string spriteName = NormalizeKey(s.name);

            if (preview == null && (texName == "preview" || spriteName == "preview" || spriteName.StartsWith("preview")))
            {
                preview = s;
                continue;
            }

            if (MatchesSheet(texName, spriteName, "doublejump") || MatchesSheet(texName, spriteName, "walljump"))
                continue;

            if (MatchesSheet(texName, spriteName, "idle"))
                idle.Add(s);
            else if (MatchesSheet(texName, spriteName, "run"))
                run.Add(s);
            else if (MatchesSheet(texName, spriteName, "jump"))
                jump.Add(s);
            else if (MatchesSheet(texName, spriteName, "fall"))
                fall.Add(s);
        }

        idle.Sort(CompareSpriteOrder);
        run.Sort(CompareSpriteOrder);
        jump.Sort(CompareSpriteOrder);
        fall.Sort(CompareSpriteOrder);

        if (preview == null)
        {
            if (idle.Count > 0)
                preview = idle[0];
            else if (allSprites.Length > 0)
                preview = allSprites[0];
        }

        bool isDefault = sortedIndex == 0 || folderId.EndsWith("_Default", StringComparison.OrdinalIgnoreCase);

        return new SkinDefinition
        {
            Id = folderId,
            DisplayName = displayName,
            RequiredStars = Mathf.Max(0, requiredStars),
            UnlockCondition = unlockCondition,
            IsDefault = isDefault,
            PreviewSprite = preview,
            IdleSprites = idle.Count > 0 ? idle.ToArray() : (preview != null ? new[] { preview } : Array.Empty<Sprite>()),
            RunSprites = run.ToArray(),
            JumpSprites = jump.ToArray(),
            FallSprites = fall.ToArray()
        };
    }

    public static SkinDefinition GetSelectedSkin()
    {
        EnsureLoaded();
        if (cachedSkins.Count == 0)
            return null;

        string savedId = PlayerPrefs.GetString(SelectedSkinPrefKey, string.Empty);
        if (!string.IsNullOrEmpty(savedId))
        {
            SkinDefinition match = cachedSkins.FirstOrDefault(s => string.Equals(s.Id, savedId, StringComparison.OrdinalIgnoreCase));
            if (match != null && IsUnlocked(match))
                return match;
        }

        SkinDefinition defaultSkin = cachedSkins.FirstOrDefault(s => string.Equals(s.Id, "01_Default", StringComparison.OrdinalIgnoreCase));
        if (defaultSkin != null && IsUnlocked(defaultSkin))
            return defaultSkin;

        return cachedSkins.FirstOrDefault(IsUnlocked) ?? cachedSkins[0];
    }

    public static bool IsUnlocked(SkinDefinition skin)
    {
        if (skin == null)
            return false;

        if (skin.Requires100Percent)
            return LevelStarManager.IsGameComplete100Percent();

        return LevelStarManager.GetTotalStarsEarned() >= skin.RequiredStars;
    }

    public static bool TryEquipSkin(string skinId)
    {
        EnsureLoaded();
        SkinDefinition skin = cachedSkins.FirstOrDefault(s => string.Equals(s.Id, skinId, StringComparison.OrdinalIgnoreCase));
        if (skin == null || !IsUnlocked(skin))
            return false;

        PlayerPrefs.SetString(SelectedSkinPrefKey, skin.Id);
        PlayerPrefs.Save();
        OnSkinChanged?.Invoke(skin);
        return true;
    }

    public static Sprite GetPreviewSprite(SkinDefinition skin)
    {
        if (skin == null)
            return null;

        if (skin.PreviewSprite != null)
            return skin.PreviewSprite;

        if (skin.IdleSprites != null && skin.IdleSprites.Length > 0)
            return skin.IdleSprites[0];

        return null;
    }

    private static string DeriveDisplayName(string folderId)
    {
        string stripped = Regex.Replace(folderId, @"^\d+_", string.Empty);
        stripped = stripped.Replace('_', ' ').Trim();
        // Insert spaces in camelCase / PascalCase if none present
        stripped = Regex.Replace(stripped, @"(?<=[a-z])(?=[A-Z])", " ");
        return string.IsNullOrEmpty(stripped) ? folderId : stripped;
    }

    private static int DeriveDefaultRequiredStars(int sortedIndex)
    {
        switch (sortedIndex)
        {
            case 0: return 0;
            case 1: return 2;
            case 2: return 4;
            case 3: return 6;
            default: return 6 + (sortedIndex - 3) * 2;
        }
    }

    private static string NormalizeKey(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        // Strip trailing dimensions in parentheses e.g. "(32x32)" and non-alphanumerics
        string noParens = Regex.Replace(raw, @"\([^)]*\)", string.Empty);
        return Regex.Replace(noParens, @"[^a-zA-Z0-9]", string.Empty).ToLowerInvariant();
    }

    private static bool MatchesSheet(string normalizedTexName, string normalizedSpriteName, string target)
    {
        return normalizedTexName == target
               || normalizedTexName.StartsWith(target)
               || normalizedSpriteName == target
               || normalizedSpriteName.StartsWith(target);
    }

    private static int CompareSpriteOrder(Sprite a, Sprite b)
    {
        int na = ExtractTrailingNumber(a.name);
        int nb = ExtractTrailingNumber(b.name);
        if (na != nb) return na.CompareTo(nb);
        return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
    }

    private static int ExtractTrailingNumber(string s)
    {
        Match m = Regex.Match(s, @"(\d+)$");
        return m.Success && int.TryParse(m.Groups[1].Value, out int n) ? n : 0;
    }
}
