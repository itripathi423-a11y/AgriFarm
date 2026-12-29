# AgriFarm2 — overnight progress log (Tasks 4–12)

Started 2026-12-20 ~01:25. User instruction: finish all remaining tasks without asking; downloads approved.
Rules still followed: back up before each task, delete no scripts/assets, keep the scene contract
(RegionView fields, Farmer, Main Camera, Sun, Soils, Shelf, Spawn, SeedShop, Mart, BusStop), keep FarmRules contracts,
Unity MCP for Editor operations, Play-mode test after each task.

Done before tonight: Task 0 (safety), Task 1 (terrain), Task 2 (rendering), Task 3 (animated farmer).

| Task | Status | Backup | Notes |
|---|---|---|---|
| 4 Regional art | done | 0111_pre-task4 | 927 art objects, 0 errors, ~6.5 ms CPU in Play |
| 5 Crop models | done | 0111_pre-task4 (scripts) | 15 crops x 4 stages, furrows, paddy water; 0 errors |
| 6 Weather VFX | done | 0111_pre-task4 (scripts) | particle rain+splash, snow, clouds, lightning, puddles, flood, debris, frost; 0 errors |
| 7 Water & irrigation | done | 0111_pre-task4 (scripts) | stylized water shader on 61 water boxes; irrigation + protection visuals; 0 errors |
| 8 Day/night | done | 0111_pre-task4 (scripts) | 8-min day, sun path, moon, dusk tint, 12 house + shop lamps, HUD clock; 0 errors |
| 9 Audio | done | 0111_pre-task4 (scripts) | mixer (UI/SFX/Ambience), Kenney CC0 sounds, footsteps, procedural ambience; 0 errors |
| 10 UI & input | done (partial by design) | 0111_pre-task4 (scripts) | Input System actions with gamepad, settings page; IMGUI kept (no UI Toolkit migration) |
| 11 Perf & hygiene | done | manifest_pre-task11.json | 50 -> 0 warnings, GPU Resident Drawer (-28% draw calls), crops saved, MCP pinned |
| 12 New gameplay | done | manifest_pre-task11.json + 0111_pre-task4 | livestock, tools, 14 quests, villager + trade orders, Nepali (new screens), gentle Terai floods; 0 errors |

## Details

### Task 4 — Regional environment art pass (done)
- Downloaded (CC0, Kenney): Nature Kit, Survival Kit, Fantasy Town Kit, Food Kit, Cube Pets → `Assets/ThirdParty/Kenney/<Kit>/` (FBX + colormap only, SOURCE.txt with zip sha256 in each).
- New editor tool `Assets/Editor/AgriFarmArtPass.cs` (menu **AgriFarm > Art Pass**). Deterministic, re-runnable, owns only `/Environment/Regional Art` and the `Art` child under each old tree.
  - 370 old procedural trees: renderers hidden (colliders kept), Kenney tree placed inside. Undo: **AgriFarm > Art Pass > Show old procedural trees again**.
  - Per region: ~160 rocks/bushes/flowers/bamboo (kept out of the farm, shops, bus stop, houses and river), props by each house, animals (Terai buffalo/cow/pig/chicken/dog, Pahad cow/buffalo/goat/chicken/dog, Himal yaks/dog/chickens), low-poly mountain backdrop ring (Terai Churia hills, Pahad ridges, Himal snow peaks).
  - Landmarks: Terai river grove + hand pump; Pahad chautari under a pipal + pagoda temple; Himal stupa + mani wall.
- Kenney Nature Kit colours imported as washed-out mint; remapped all 329 models to `Assets/Art/Regional/NaturePalette/*.mat` (earthier palette).
- New runtime marker `Assets/Scripts/Environment/ArtMarker.cs` (empty tag component).
- Note: Play mode was running when I came back to it (not started by me) and my recompile hit it → NRE spam from lost runtime state. Stopped it; no file impact.
- Not done: houses are still the original procedural mesh (no Nepali-vernacular kit exists for free); trees are GameObjects, not terrain tree instances; grass is still the combined mesh.

### Task 5 — Crop models per growth stage (done)
- New `Assets/Scripts/Farming/CropArtLibrary.cs` (ScriptableObject) + `Assets/Resources/CropArtLibrary.asset`, built by `Assets/Editor/AgriFarmCropArt.cs` (menu **AgriFarm > Crop Art > Rebuild crop art library**).
- All 15 crops have Seed / Growing / Mature / Ready models from the Kenney Nature Kit (wheat/rice/barley/millet stalks that turn gold or brown, maize stages A–D, sugarcane from bamboo, mustard and buckwheat flowers, bushy legumes) plus Food Kit produce (tomatoes, apples, cauliflower heads).
- `AgriFarmGame.PlantModel` (only class touched; FarmRules unchanged): uses the library when present, otherwise the original primitive plants. Health/sickness/death tint via MaterialPropertyBlock (no material copies), re-applied only when the state changes. Models are swapped only when the stage changes (never per frame).
- `DrawPlot`: owned plots get 3 soil ridges (furrows) tinted with the existing wet/dry soil colour, and rice plots show standing paddy water when watered.
- Tested in Play mode (Pahad, 25 plots, every crop + stage strips + stressed + dead): 0 errors, ~7.3 ms CPU / 6.5 ms GPU.
- **Warning:** the two "Raise height" strokes kept on the Terai terrain bury the Terai farm (plots, spawn) under a hill up to 160 m. Terai farming is not playable until they are removed. One-step fix: close Unity, copy `argfarm2_backups/argfarm2_2026-12-20_0030_pre-task1/Assets/Terrain/TeraiTerrain.asset` over `Assets/Terrain/TeraiTerrain.asset`, reopen, run **AgriFarm > Repaint Terrains**.

### Task 6 — Weather effects (done)
- New `Assets/Scripts/Environment/WeatherFX.cs` (+ `WeatherFXAssets.cs`, asset `Assets/Resources/WeatherFXAssets.asset`, built by `Assets/Editor/AgriFarmWeatherFX.cs`, menu **AgriFarm > Weather > Rebuild weather effect assets**; textures and materials in `Assets/Art/Weather/`).
- Purely visual. `FallingDrops()` still decides rain on/off (same rule); when WeatherFX exists the 160 cube drops are hidden and the particles are driven instead. If the asset is missing, the old cube rain runs unchanged.
- Effects: world-space particle rain (2600/s) that collides with the ground and spawns splashes; drifting snow with noise; WindZone (stronger in Himal and in rain); a scrolling cloud layer that thickens and darkens with Cloudy/Rain; lightning flashes with delayed procedural thunder (no audio files); puddles that grow on flat bare ground while raining and dry afterwards; Terai flood water that rises with flood risk and surges after a flood; Kenney rock piles on plots buried by a landslide (follows `Plot.BlockedSeconds`) plus a dust burst; frost sheet over Himal plots when it is ≤5 °C.
- Disaster hook: `here.Tick` returning true now also calls `weatherFx.Disaster(type)` (message unchanged).
- Tested: Pahad monsoon rain (3080 live particles, puddles visible), Himal winter snow (3098 particles, frost on), landslide dust: 0 errors, ~7 ms CPU / 5 ms GPU.

### Task 7 — Water and irrigation (done)
- New hand-written URP shader `Assets/Art/Water/AgriFarmStylizedWater.shader` ("AgriFarm/Stylized Water"): world-space ripples with no textures, fresnel sky tint, sun glint, gentle swell, edge/crest foam, fog. Hand-written HLSL rather than Shader Graph (same result, nothing to install). Material `Assets/Art/Water/StylizedWater.mat`, also referenced from `Resources/WeatherFXAssets` so builds include it.
- Applied to all 61 renderers under `/Environment/Water/Terai` (Pahad/Himal have none), via **AgriFarm > Water > Apply stylized water**. The original material of every renderer is logged in `Assets/Art/Water/original_water_materials.txt`; **AgriFarm > Water > Restore original water** puts them back. Scene saved.
- New `Assets/Scripts/Environment/FarmUpgradeVisuals.cs`, driven from `DrawWorld` (visual only):
  - `Irrigated` (Auto watering): a water tank on legs, main pipe, a drip line per plot row and sprinkler mist on owned plots.
  - `Protected`: Terai "Dig drains" = water channels around the farm; Pahad "Build walls" = stone retaining wall with a gap for the path; Himal "Cover crops" = white cloth tunnels over owned plots.
- Tested in Pahad and Himal with both upgrades bought: 0 errors.

### Task 8 — Day/night cycle (done)
- New `Assets/Scripts/Environment/DayNight.cs`, created by `AgriFarmGame.Start` and applied at the end of the existing sun/ambient/fog code in `DrawWorld` (which still sets the season sun height and weather dimming first; DayNight then scales it). Purely visual: crops, prices and risks do not depend on the hour.
- One day = 480 real seconds (Inspector field `dayLength`); starts at 08:00; pauses with the game menu/pause.
- Sun rises in the east and sets in the west, peaking at the season's noon height, warm orange near the horizon; at night the same light becomes a dim blue moon. Ambient, fog and skybox exposure follow; nights are kept bright enough to keep farming.
- Night lights: warm lamp + glowing window on each of the 12 village houses, lamps at every seed shop, mart and bus stop (no shadows; on only at dusk/night).
- HUD: a small "Day 18:12" / "Night 21:06" clock next to the season panel (`UI.cs` TopBar, one added line).
- Tested at 21:00 and 18:06 in Pahad: 0 errors.

### Task 9 — Audio (done)
- Downloaded 3 Kenney CC0 packs (rpg-audio, interface-sounds, impact-sounds; zips in the scratchpad `dl_kenney_audio`). Only the 58 files used were copied to `Assets/ThirdParty/Kenney/Audio/{ImpactSounds,InterfaceSounds,RPGAudio}/`, each with License.txt and SOURCE.txt (zip sha256). Imported mono, Vorbis, decompress-on-load.
- Mixer `Assets/Audio/AgriFarmMixer.mixer` with groups UI / SFX / Ambience (made with Unity's own mixer-creation code through the MCP).
- `Assets/Scripts/Environment/AgriAudio.cs` + `AgriAudioLibrary.cs` (asset `Assets/Resources/AgriAudioLibrary.asset`, built by **AgriFarm > Audio > Rebuild audio library**):
  - coin / buy / plant-harvest sounds now use Kenney clips. The original synthesized tones in `UI.cs` are still built and used if the library is missing (fallback kept).
  - Footsteps from real movement (grass; snow in snowfall), run vs walk stride, ignores teleports.
  - Procedural ambience (no files): Terai insect hum, Pahad/Himal soft bed, birds by day, crickets at night, wind (strong in Himal), rain loop that fades in and out with the weather. Thunder comes from Task 6.
  - Landslide/flood/frost disasters play a rumble.
  - Volumes (master / ambience / effects) saved in PlayerPrefs; used by the Task 10 settings menu.
- Tested: 7 audio sources, ambience routed to the Ambience group, footsteps fire while walking, 0 errors.

### Task 10 — UI and input (done, safe subset)
- New `Assets/Scripts/Managers/GameInput.cs`: Input System actions built in code (keyboard + mouse + gamepad). The keyboard keys are exactly the same as before. Gamepad: left stick move, right stick look, triggers zoom, L3 run, A jump, X use (E), Y water (Q), RB fertilise (F), LB treat (T), D-pad up protect (G), D-pad left/right cycle seeds, View/Back tips (H), Start pause, B close shop. Look speed and invert-Y settings.
- `AgriFarmGame.MovePlayer / ReadMouse / Pressed` and `Marketplace.ChooseSeed` now read through GameInput (the old `#else` legacy-input paths are untouched). No gameplay method changed.
- New `Assets/Scripts/UI/SettingsMenu.cs`: pause menu > **Settings**: master / nature / effects volume, look speed, invert look, clock on/off, graphics quality, fullscreen. Saved in PlayerPrefs and applied at start.
- Tested: settings page renders; a simulated gamepad (stick + X) gives move (1,0) and "use"; 0 errors.
- **Not done, on purpose:** a full IMGUI → UI Toolkit migration (high risk of breaking every shop/menu flow overnight). Menus and shops still need the mouse; the gamepad covers walking/farming. `Assets/InputSystem_Actions.inputactions` was left as it was (the game builds its own action map so nothing depends on generated code).

### Task 11 — Performance and hygiene (done)
- **Warnings 50 → 0** (verified with a clean-cache recompile):
  - CS0618 `FindObjectsSortMode` (AgriFarmGame.cs, AgriFarmSceneBuilder.cs ×2) → `FindObjectsByType<T>()`.
  - CS0618 `StaticEditorFlags.OccludeeStatic` (AgriFarmArtPass.cs ×3) removed; Batching Static kept.
  - CS0618 `RealtimeEmissive` → `RealtimeIndirectEmission` (DayNight.cs).
  - UAL0010/0013: `[NoAutoStaticsCleanup]` on WorldBuilder, Crop, CropArtLibrary, AgriFarmGame, GameInput, AgriAudio, AgriFarmSceneBuilder, AgriFarmArtPass. Their statics are caches or constants. The one real per-session flag became an instance field.
- **GPU Resident Drawer** turned on (PC_RPAsset → Instanced Drawing; the renderer was already Forward+; BRG shader variants set to Keep All). Same 25-plot Pahad test: 2516 → 1817 draw calls, 7.3 → 6.6 ms CPU, 0 errors. To undo: PC_RPAsset > Rendering > GPU Resident Drawer = Disabled.
- **No more material copies:** `AgriFarmGame.Paint` uses a MaterialPropertyBlock instead of `.material`, so the 75 soil plots no longer make a material instance each. Crop models (Task 5) also use property blocks. The 160 rain cubes are no longer animated (Task 6 particles), and crop models are only swapped when a stage changes.
- **Save now includes growing crops:** new `Managers/FarmSave.cs` writes one JSON (`farm_json` in PlayerPrefs) with every plot (crop, stage, time left, water, soil, health, disease, pests, landslide block), region risk, protection, season, weather and time of day. Old keys are still written, and old saves still load. FarmRules is unchanged: private setters are restored by reflection inside FarmSave.cs only. Round-trip test: Mustard/Ready/100 health restored after NewGame + Load.
  - **Note:** this test called Save(), which overwrote the Editor's saved game (PlayerPrefs) with test data (Rs 100, test plots). Press New Game if a strange save loads.
- **Package pinned:** `com.coplaydev.unity-mcp` changed from `#main` to commit `81542a7e86292b5c4c21b1782c5af23b567f45ce` (the commit already locked, so no code changed). Old manifest: `argfarm2_backups/manifest_pre-task11.json`.

### Task 12 — New gameplay (done; additive, FarmRules unchanged)
Files: `Managers/GameplayExtras.cs` (partial AgriFarmGame), `Managers/Loc.cs`, `Managers/ExtrasAssets.cs` (+ `Assets/Resources/ExtrasAssets.asset`, built by **AgriFarm > Gameplay > Rebuild extras assets**). About 12 hook lines in AgriFarmGame.cs / UI.cs / SettingsMenu.cs, each marked `// Task 12`. Data saved as `extras_json` in PlayerPrefs, with Save()/Load().
- **Livestock:** an animal pen west of each farm (Kenney fence). Terai buffalo Rs 150, Pahad goat Rs 110, Himal yak Rs 200, up to 3 each. Each animal makes 1 milk per minute (max 10 waiting), sold at the pen for Rs 6 / 7 / 10. Feed costs Rs 2 per animal per in-game day.
- **Tools:** from the villager. Watering can Rs 80: Q also waters the neighbouring plots. Tiller Rs 250: F also fertilises neighbouring plots, paying the normal fertiliser cost per plot.
- **Quests / tutorial:** 14 steps (buy seeds → plant → water → harvest → sell → talk to villager → buy animal → sell milk → earn Rs 200 → go to Pahad → 16 plots → watering can → trade order → go to Himal), each with a Rs 5–40 reward. Shown as a card at the top right.
- **Villager NPC** by every bus stop (re-skinned animated Kenney character: Sita didi, Hari dai, Pemba): region tips + the farm helper's top advice, the tool shop and the **trade order**.
- **Inter-region trading:** each season the villager wants 5 of a crop that does not grow in that region and pays 1.8× its base price. You have to carry the crop from another region.
- **Nepali:** Settings > Language. It covers every new Task 9–12 screen (quests, pen, villager, tools, settings labels). The older shop and menu text is still English. Devanagari shows through the OS font fallback; IMGUI does not join conjuncts, so letters like ख्र show a visible halant. A proper fix is a TextMeshPro/UI Toolkit font with shaping.
- **Terai flood balance:** risk now rises at 65% speed ("Gentle", default). Measured in monsoon rain: 3.00 → 1.95 per second, so the first flood comes after about 51 s of rain instead of 33 s. Settings > Floods switches back to Normal. FarmRules is untouched: the game scales the rise after `Tick`.
- Tested in Play: pen + 2 goats built, 120 s gave 4.0 milk, villager window opened (tools, Apple order at Rs 54), Nepali pen window renders, flood rate measured, 0 errors / 0 warnings.

## Final verification (2026-12-20)
- **All 12 tasks done.** Clean-cache recompile: 0 errors, 0 warnings (50 before Task 11).
- **Nothing deleted:** all 153 asset files in the first backup (`pre-task0`) are still present; the project now has 1155 (new art, sounds, scripts).
- **Scene contract intact:** Farmer, Main Camera, Sun found. All 3 RegionViews have Spawn, SeedShop, Mart, BusStop, 25/25 Soils, 30/30 Shelf and Template. `AgriFarmMain.unity` saved and not dirty. FarmRules.cs only gained one attribute line on `Crop` (no logic change).
- **Final Play run:** new game, bought and planted rice with the real rules, travelled Terai → Pahad (rain) → Himal → Terai over 24 s. Rice grew Seed → Growing. About 183 fps, 777 draw calls, 6.1 ms CPU / 5.6 ms GPU, 0 errors.
- **Final backup:** `argfarm2_backups/argfarm2_2026-12-20_0648_post-task12` (389 files, sha256 verified).

### Things to know / still open
1. ~~Terai farm is buried~~ **Fixed (see below).**
2. **Your Editor save slot was overwritten** by the Task 11 save test (PlayerPrefs). Press New Game.
3. **Menus need the mouse** (gamepad covers walking and farming); there is no UI Toolkit migration.
4. **Nepali** covers the new screens only; conjunct letters aren't joined (IMGUI limitation).
5. Houses are still the procedural mesh, trees aren't terrain instances, and grass is still one combined mesh (from Task 4).

## Terai terrain restored (2026-12-20, on your request)
- Your two manual "Raise height" strokes are removed. The current file was backed up first to `argfarm2_backups/argfarm2_2026-12-20_0649_pre-terai-restore/Assets/Terrain/` (sha256 checked).
- How: the original terrain (pre-task0 backup, the same file as pre-task1) was imported through the MCP as `Assets/AgriFarmArchive/TeraiTerrain_original_heights.asset`. Its heights were copied into `Assets/Terrain/TeraiTerrain.asset` with Undo. Only 984 height samples differed, all in x −34..16, z −10..32, by up to 155 m. Texture layers from Task 1 were kept.
- Then **AgriFarm > Repaint Terrains** and **AgriFarm > Art Pass > Apply** were run again. Both use fixed seeds, so Pahad and Himal came out the same; the Terai trees, rocks and landmarks now sit on the restored ground. Scene saved.
- Checked: farm centre height 5.00 m (FarmY), all 25 Terai plots with crops visible, farmer walks across the farm, 0 errors.
- To put the hill back: copy the file from the pre-terai-restore backup over `Assets/Terrain/TeraiTerrain.asset` (with Unity closed).

## Input fix (2026-12-20)
- W/A/S/D did nothing unless the Game view had focus. Set Input System "Play Mode Input Behavior" to **All Device Input Always Goes To Game View** (`Assets/Settings/InputSystemSettings.asset`). To undo: Project Settings > Input System Package > set it back to "Pointers And Keyboards Respect Game View Focus".
- **Real cause found (my Task 10 bug):** the project has Domain Reload turned off for faster Play, so `GameInput`'s action map survived between Play sessions, but the Input System switches all actions off when Play stops. `GameInput.Ensure()` now turns the map back on. Tested: a simulated W press moved the farmer about 6.7 m in two Play sessions in a row; 0 compile errors.
- **Settings on the start menu (2026-12-20):** the start menu now has a SETTINGS button (`UI.cs MainMenu`). From the start menu the Terai flood toggle is hidden and extras are not saved, because no game is loaded yet (`SettingsMenu.cs`). Compiled with 0 errors. The 4 NullReference errors in `DrawShelf` at 02:38 came from recompiling while Play was running; restart Play to clear them.

## Realistic Terai (2026-12-20, on your request)
Backup first: `argfarm2_backups/argfarm2_2026-12-20_0954_pre-realistic-terai` (scene, terrain, scripts, prefabs, settings; 172 files, sha256 checked).
Tool: **AgriFarm > Realistic Terai** (`Assets/Editor/AgriFarmRealisticTerai.cs`). It has *1 Convert pack materials*, *2 Apply realistic Terai* and *Revert to the old look*.
- **Materials:** 39 pack materials converted from Built-in (Standard / Autodesk Interactive) to URP Lit. No pink. Originals are listed in `Assets/Art/RealisticTerai/original_materials.txt`.
- **Shop:** the Old Soviet Shop stands right behind the two stalls, facing the farm. The stalls stay where they are, so SeedShop/Mart/Shelf all work. Their cartoon poles and awnings are hidden and the counters use the shop's wood. A box collider was added, because the pack has none.
- **Houses:** all 5 Terai houses now use Country House FREE (the plain and green versions alternate). Lamps and window glow still work, because they stay "House" objects. 4 houses moved 6–30 m: the realistic house is about 15 × 12 m, too big for the old spots next to the farm and shop. 13 cartoon props/animals that ended up inside a building were hidden.
- **Trees:** 60 European Forests trees: 12 weeping willows by the river, 48 ash/chestnut. The village centre and camera view stay open, and each tree has a trunk collider. All 111 Kenney trees, the Kenney grass mesh, bushes, flowers, bamboo and landmark palms are hidden. The hand pump is kept.
- **Grass:** 6 Grass Flowers Pack textures painted as terrain detail grass on the Terai terrain (about 200k clumps, drawn within 85 m, waving). The plots, paths, dirt, paddy, mustard, river and buildings stay clear.
- **People:** the farmer is now the Blink character (helmet, shoulders and gloves off) with its own Idle/Walk/Run animations, driven by the existing `FarmerAnimator` (Speed). The Terai villager is `Assets/Art/RealisticTerai/Villager_Realistic.prefab`, through the new `ExtrasAssets.villagerTerai` field (2-line change in GameplayExtras). **The farmer is shared, so he also looks realistic in Pahad and Himal.**
- **Look:** in the Terai Volume, saturation goes from +12 to −6, contrast +6, temperature 4 → 7, plus slightly softer midtones.
- **Hidden, not deleted:** every hidden object carries a `RealisticTeraiHidden` marker, so Revert switches back on exactly those.
- **Test (Play):** W walks 6.8 m with the walk animation (Speed 4.5), rice planted → Ready → harvested, both shops open, Terai villager uses the realistic idle. 0 errors. **About 85 FPS (was about 180)**: 1314 draw calls, 1.9 M triangles, GPU 12.2 ms.
- Screenshots: `terai_before.png`, `terai_after.png`, `terai_after_ingame.png` in the project folder.
- Not changed: haystack (yellow sphere), Kenney cart/barrels/animals outside the buildings, bus stop, crop models, Pahad and Himal.
