# Blinkstep — Project Context & Engineering Rules

## 1. Project Overview
- **Game Title:** Blinkstep (2D Pixel-Art Platformer)
- **Engine:** Unity 6.7 LTS (6000.7.0f1), URP 2D
- **Language:** C# (.NET / Unity 6 APIs)
- **Scripts Folder:** `Assets/Scripts/`
- **Editor Tools Folder:** `Assets/Editor/` (create if missing)

## 2. Scene & Build Index Architecture
- `0`: `MainMenu`
- `1`: `Level1`
- `2`: `Level2`
- `3`: `Level3`
- Planned levels: `Level4` through `Level10` (UI buttons already exist in `MainMenu > LevelsPanel`).

## 3. Core Systems & Existing Scripts
Always inspect the actual files inside `Assets/Scripts/` before modifying any system:
- **`PlayerMovement.cs`**: 2D movement and physics. Uses `Rigidbody2D.linearVelocity`.
- **`PlayerHealth.cs`**: Health, damage, invincibility frames, dramatic `DeathSequence`, respawn, and `Heal(float)`. Integrates with `DreamNoms.HeartSystem` (`HealthController`, `HeartEvents`, `HeartEffectSystem`).
- **`PlayerAbilities.cs`**:
  - Speed Boost (`Z` key): temporary speed multiplier with cooldown UI.
  - Heal (`X` key): restores 1 heart with cooldown UI; automatically disabled and hidden when Hardcore Mode is active.
- **`HardcoreMode.cs`**: Static `IsHardcoreActive`. Hooks `SceneManager.sceneLoaded` via `[RuntimeInitializeOnLoadMethod]`. On gameplay scenes: destroys `Checkpoint` and `HeartPickup`, hides Heart HUD, disables healing, and `HandleHardcoreDeath()` reloads Scene `1` (`Level1`).
- **`PauseMenu.cs`**: Lives on `PauseMenuCanvas` prefab (Sort Order `100`). Static `IsPaused`, manages `Time.timeScale`, `ESC` toggle, `PausePanel`, `OptionsPanel`, and `PauseButton`.
- **`MainMenuManager.cs`**: Manages Main Menu, level unlocking (`LevelsPanel`), and `OptionsPanel`.
- **`AudioManager.cs`**: Persistent `DontDestroyOnLoad` singleton (`AudioManager.Instance`) managing Music & SFX volumes and sound effects (`PlayHurt`, `PlayDeathBuildup`, `PlayExplosion`, `PlayCheckpoint`, `PlayTeleport`, `GetMusicVolume`, `SetMusicVolume`, `GetSFXVolume`, `SetSFXVolume`).
- **`UIPanelAnimator.cs`**: Code-driven Pop-in/Pop-out and fade animations using `CanvasGroup` and `Time.unscaledDeltaTime`.
- **`UIButtonEffect.cs`**: Hover/press scale feedback (`Time.unscaledDeltaTime`) + persistent 2D UI `AudioSource` respecting `SFXVolume`.
- **`CameraFollow.cs`**: Camera tracking with screen shake (`StartShake`, `StartEscalatingShake`, `ZoomPunch`).

## 4. Persistent `PlayerPrefs` Keys (DO NOT RENAME OR BREAK)
- `UnlockedLevel` (int)
- `GraphicsQuality` (int)
- `TargetFPS` (int index: 0=120, 1=60, 2=30)
- `VSyncEnabled` (int: 0 or 1)
- `MusicVolume` (float)
- `SFXVolume` (float)

## 5. Mandatory Coding Rules
1. **Unity 6 APIs Only**: Use `rb.linearVelocity` (NEVER obsolete `rb.velocity`), and `FindFirstObjectByType` / `FindObjectsByType` (NEVER obsolete `FindObjectOfType`).
2. **Pause Safety**: Every script reading gameplay input in `Update()` MUST start with `if (PauseMenu.IsPaused) return;`.
3. **Unscaled Time for UI**: All UI animations, transitions, and menu coroutines MUST use `Time.unscaledDeltaTime` and `WaitForSecondsRealtime` so they work while `Time.timeScale == 0f`.
4. **Hardcore Mode Compliance**: Any new health, checkpoint, respawn, or pickup feature MUST respect `HardcoreMode.IsHardcoreActive`.
5. **Serialization Safety**: NEVER rename or delete existing `[SerializeField]` fields in existing scripts without adding `[UnityEngine.Serialization.FormerlySerializedAs("oldName")]`—breaking field names wipes Inspector references across all scenes and prefabs.
6. **Null Safety**: Always null-check `AudioManager.Instance` and optional UI/component references before calling them.
7. **Clean Architecture**: Prefer small, modular, single-responsibility scripts that match the existing codebase style.

## 6. Strictly Forbidden Actions
- **NEVER manually edit `.unity`, `.prefab`, `.meta`, or `.asset` YAML files.**
- For any scene placement, Prefab modification, or Tilemap level generation, build an Editor utility script inside `Assets/Editor/` using official Unity Editor APIs (`EditorSceneManager`, `Undo`, `Tilemap.SetTile`, etc.) and provide clear manual steps if Inspector wiring is needed.
- **NEVER modify third-party asset packs** (`HeartSystem`, `Cainos`, `Saurabh_Studio`, `SimplePixelUI`, `Monsters Creatures Fantasy 2`, `Pixel Adventure 1`, `PlatformerTileset`, `2D Pixel Art Platformer Biome`).

## 7. Required Output After Every Task
When completing a task, always report concisely:
1. **Files Created**
2. **Files Modified** (with brief summary of changes)
3. **Unity Editor / Inspector Steps** (if any are required—prefer zero-setup solutions when possible)
4. **How to Test** (short verification steps)
