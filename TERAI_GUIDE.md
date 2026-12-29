# Terai Region – Easy Guide (for showing your professor)

---

## Step 1 – Open the project

1. Open **Unity Hub**.
2. Click the project **argfarm2** (Unity 6000.7.1f1).
3. Wait for Unity to load (1–2 minutes).

## Step 2 – Open the main scene

1. In the **Project** window (bottom of the screen), open the folder `Assets` → `Scenes`.
2. Double-click **AgriFarmMain**.

You now see the whole game world. It has 3 regions: **Terai**, **Pahad** and **Himal**.

## Step 3 – Look at the Terai terrain (the ground)

1. In the **Hierarchy** (list on the left), click ▶ next to **Terrain**.
2. Click **Terai Terrain** once.
3. Move your mouse over the **Scene** view (big picture) and press **F**. The camera jumps to Terai.
4. Move the camera:

| Do this | What happens |
|---|---|
| Scroll the mouse wheel | Zoom in / out |
| Hold **Alt** + drag with left mouse | Rotate around |
| Hold **right mouse** + press **W A S D** | Fly around |

> **Careful:** when the terrain is selected, the Inspector shows painting brushes. Press **Q** (hand tool) first so a click does not paint on the ground.

## Step 4 – See every Terai object

In the **Hierarchy**, open these folders. **Double-click** any name to fly the camera to it.

| What | Where in the Hierarchy |
|---|---|
| Ground | `Terrain` → `Terai Terrain` |
| 25 farm fields | `Farming` → `Terai` → `Plots` |
| Seed shop & mart | `Farming` → `Terai` → `Market` |
| Farm fence | `Farming` → `Terai` → `Fence` |
| Houses + haystack | `Buildings` → `Terai` |
| 111 trees | `Vegetation` → `Terai` |
| River & canals (61 pieces) | `Environment` → `Water` → `Terai` |
| Rocks, bushes, flowers, bamboo (162) | `Environment` → `Regional Art` → `Terai` → `Rocks and plants` |
| Cart, barrels, pots, logs, buckets | `Environment` → `Regional Art` → `Terai` → `Village props` |
| Buffaloes, cows, pigs, chickens, dog | `Environment` → `Regional Art` → `Terai` → `Animals` |
| River grove with palm trees + **hand pump** | `Environment` → `Regional Art` → `Terai` → `Landmark` |
| Mountains far away | `Environment` → `Regional Art` → `Terai` → `Mountain backdrop` |
| Terai colour/light settings | `Lighting` → `Post Processing` → `Terai Volume` |
| The farmer (player) | `Player` → `Farmer` |

Click any object and look at the **Inspector** (right side) to see its details.

## Step 5 – See the imported asset files

In the **Project** window, open these folders:

| Folder | What is inside | Where it came from |
|---|---|---|
| `Assets/ThirdParty/PolyHaven/TerrainTextures` | Real photo textures for the ground (grass, dirt, rock) | Poly Haven, **CC0 free licence** |
| `Assets/ThirdParty/Kenney/NatureKit` | Trees, rocks, flowers, bushes, crops | Kenney, **CC0** |
| `Assets/ThirdParty/Kenney/SurvivalKit` and `FantasyTownKit` | Village props (cart, barrels, buckets, fences) | Kenney, **CC0** |
| `Assets/ThirdParty/Kenney/FoodKit` | Tomatoes, apples, cauliflower on the crops | Kenney, **CC0** |
| `Assets/ThirdParty/Kenney/CubePets` | Animals | Kenney, **CC0** |
| `Assets/ThirdParty/Kenney/AnimatedCharacters` | Farmer and villager characters with walk/run animation | Kenney, **CC0** |
| `Assets/ThirdParty/Kenney/Audio` | Footsteps, coins, button sounds | Kenney, **CC0** |
| `Assets/Terrain/TeraiTerrain.asset` | The Terai terrain data (its shape and paint) | Made in this project |

Every Kenney/Poly Haven folder has a **License.txt** and a **SOURCE.txt** (where it was downloaded from).

**Designed in this project (not downloaded):**

| Folder | What |
|---|---|
| `Assets/Art/Water` | Custom water shader (moving ripples, shine, foam) used on the Terai river |
| `Assets/Art/Weather` | Rain, snow, cloud and puddle materials |
| `Assets/Art/Crops` | Paddy water and soil-ridge materials |
| `Assets/Art/Regional` | Nature colour palette, buffalo colour, mountain backdrop |
| `Assets/Settings/AgriFarm` | Colour/light settings for each region |

## Step 6 – Explain the Terai terrain to your professor

You can say:

- **What Terai is:** "Terai is the flat, warm, low plain in southern Nepal. In my game it is the starting region, where rice, wheat, maize, mustard, lentil, sugarcane and tomato grow."
- **Size:** "The terrain is 300 m × 300 m. The tallest a hill can be is 160 m. The farm area is flat at 5 m high."
- **How the ground is painted:** "The terrain uses 4 texture layers: **grass**, **dirt**, **paddy** (wet rice-field green) and **mustard** (yellow fields). Grass and dirt are real photo textures from Poly Haven, with normal maps so the ground looks bumpy. A script paints them automatically by slope and height."
- **Shader:** "It uses Unity's URP Terrain Lit shader, so it gets shadows, light and fog."
- **Water:** "The river and canals use my own water shader with moving ripples, sun shine and foam."
- **Nature:** "Trees, bushes, bamboo, flowers and stones are Kenney low-poly models, placed by a script that keeps them out of the fields, houses and river."
- **Culture:** "There is a river grove with palm trees and a hand pump, which is common in Terai villages. The animals are buffaloes, cows, pigs and chickens, like a real Terai farm."
- **Risk:** "Terai's danger is **floods** in the monsoon. The player can dig drains to protect the farm."
- **Licences:** "All downloaded assets are CC0, which means free to use, even commercially."

## Step 7 – Show it running (best part)

1. Press **Play ▶** (top middle).
2. Click **New Game**. You start in Terai.

| Key | Action |
|---|---|
| W A S D | Walk |
| Shift | Run |
| Mouse | Look around |
| E | Use: shop / plant / harvest / talk |
| Q | Water a field |
| F | Fertilise |
| G | Protect the farm (dig drains in Terai) |
| 1–7 | Choose a seed |
| Esc | Pause menu (Settings is here) |
| U | Test money +Rs 500 (works inside Unity only) |

Things that only appear when the game is running: growing crops, rain and lightning, puddles and flood water, day and night with lamps, sounds, the animal pen, and the villager by the bus stop.

3. Press **Play ▶** again to stop.
