HOW TO OPEN THE AGRIFARM PROJECT
=================================

1. Install Unity Hub (unity.com/download), then install Unity 6000.7.1f1
   (Unity Hub > Installs > Install Editor).

2. Unzip this file (right-click > Extract All).

3. Unity Hub > Add > Add project from disk > choose the unzipped "argfarm2" folder.
   The first opening takes 5-10 minutes. That is normal.

   If Unity shows an error about "unity-mcp" or "git": open Packages\manifest.json
   in Notepad, delete the line that contains com.coplaydev.unity-mcp, save, and go back to Unity.

4. Get the 5 free Asset Store packs (they are not in this zip because their licence
   doesn't allow sharing). Open each one on assetstore.unity.com, click "Add to My Assets":
     - European Forests - Realistic Trees   (MysticForge)
     - Country House FREE                   (Objective Environment)
     - Grass Flowers Pack Free              (Objective Environment)
     - Old Soviet Shop                      (Nikolay Fedorov)
     - FREE - Modular Character - Fantasy RPG Human Male   (Blink)

   Then in Unity: Window > Package Manager > My Assets > click each pack > Import.
   In the import window click "All", then UNTICK every folder called "HDRP", then Import.
   (Make sure the game is NOT in Play mode while importing.)

5. After all 5 packs are imported, run this menu once:
     AgriFarm > Realistic Terai > 1  Convert pack materials to URP
   (it fixes pink materials; do NOT run "2 Apply", everything is already placed).

6. Open Assets > Scenes > AgriFarmMain, press Play, click NEW GAME.

Controls: WASD walk, mouse look, Shift run, E use/plant/harvest, Q water,
F fertilise, 1-7 pick a seed, Esc pause menu (Settings is there).
