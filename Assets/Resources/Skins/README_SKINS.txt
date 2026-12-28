BLINKSTEP WARDROBE SKINS — HOW TO ADD NEW SKINS (e.g., Nano Banana)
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
       "displayName": "Cyber Knight",
       "requiredStars": 10
   }

   To require 100% completion (all built levels cleared with 3/3 stars):
   {
       "displayName": "Ghost",
       "requiredStars": 0,
       "unlockCondition": "complete100"
   }

   If skin.json is omitted, the name is derived from the folder name and
   the star cost scales automatically.

4. Run the Unity menu item:
   Blinkstep > Setup & Refresh Wardrobe Skins
   This configures Point filtering, Uncompressed Sprite import settings,
   slices horizontal strips automatically, and updates catalog.json for builds.
