// Adds the menu  AgriFarm > Build Scene.
// It builds the whole world ONCE and saves it as a normal scene, so everything shows up
// in the Hierarchy while you are editing (no more empty Hierarchy).
//
// SAFETY (Task 0):
// - Nothing is ever built automatically: the old "build on first Editor load" hook is gone.
// - Building only happens from the menu, after two confirmations.
// - Nothing is deleted: before a rebuild, the existing scene is copied and the old generated
//   folders are MOVED to Assets/AgriFarmArchive/<date-time>/. If archiving fails, the build stops.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]   // Task 11: these statics are caches/constants, safe to keep
public static class AgriFarmSceneBuilder
{
    const string ScenePath = "Assets/Scenes/AgriFarmMain.unity";
    const int HeightRes = 257, AlphaRes = 512;
    const string ArchiveRoot = "Assets/AgriFarmArchive";
    static readonly string[] GeneratedFolders = { "Assets/Art/Generated", "Assets/Materials/Generated", "Assets/Textures/Generated", "Assets/Terrain" };

    // The only way to build. There is deliberately no automatic build on Editor start-up.
    [MenuItem("AgriFarm/Build Scene")]
    public static void Build() { BuildScene(); }

    static void BuildScene()
    {
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("AgriFarm", "Stop Play mode first.", "OK"); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorUtility.DisplayDialog("AgriFarm", "Wait until Unity finishes compiling or importing.", "OK"); return; }

        bool sceneExists = File.Exists(ScenePath);
        List<string> existing = new List<string>();
        foreach (string f in GeneratedFolders) if (AssetDatabase.IsValidFolder(f)) existing.Add(f);
        bool rebuild = sceneExists || existing.Count > 0;

        if (!EditorUtility.DisplayDialog("AgriFarm: build scene",
            rebuild
                ? "A built AgriFarm world already exists.\n\nBuilding again creates a NEW world and replaces " + ScenePath + ".\n\nNothing will be deleted: the current scene and generated folders will be moved to " + ArchiveRoot + "/<date-time>/ first.\n\nContinue?"
                : "This creates the scene " + ScenePath + " (3 regions, terrain, houses, trees, shops, player, camera, sun).\n\nIt takes about a minute.",
            rebuild ? "Continue..." : "Build", "Cancel")) return;

        // Second, explicit confirmation for anything that replaces existing work.
        if (rebuild && !EditorUtility.DisplayDialog("AgriFarm: confirm rebuild",
            "Are you sure?\n\nThe world in " + ScenePath + " will be REPLACED by a newly generated one.\nAny changes you made by hand to that scene will only exist in the archived copy.",
            "Yes, archive and rebuild", "Cancel")) return;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // Archive before touching anything. If this fails, nothing has been changed yet.
        string archive = null;
        if (rebuild && !ArchivePrevious(sceneExists, existing, out archive))
        {
            EditorUtility.DisplayDialog("AgriFarm", "Could not archive the existing world, so nothing was built and nothing was changed.\n\nSee the Console for details.", "OK");
            return;
        }

        try
        {
            EditorUtility.DisplayProgressBar("AgriFarm", "Preparing folders", 0.02f);
            PrepareFolders();
            WorldBuilder.ResetCache();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Empty objects that keep the Hierarchy tidy.
            Transform environment = Group("Environment");
            WorldGroups g = new WorldGroups();
            g.Environment = environment;
            g.Terrains = Group("Terrain");
            g.Buildings = Group("Buildings");
            g.Vegetation = Group("Vegetation");
            Transform playerGroup = Group("Player");
            g.Farming = Group("Farming");
            Transform lighting = Group("Lighting");
            Transform ui = Group("UI");
            Transform managers = Group("Managers");
            g.Water = WorldBuilder.Child(environment, "Water");

            RegionView[] views = new RegionView[3];
            for (int r = 0; r < 3; r++)
            {
                RegionType type = (RegionType)r;
                EditorUtility.DisplayProgressBar("AgriFarm", "Sculpting " + type + " terrain", 0.1f + r * 0.25f);
                MakeTerrain(type, g.Terrains);
                EditorUtility.DisplayProgressBar("AgriFarm", "Building " + type + " village and forest", 0.2f + r * 0.25f);
                views[r] = WorldBuilder.BuildRegion(type, g);
            }

            EditorUtility.DisplayProgressBar("AgriFarm", "Sky, sun, player and camera", 0.9f);

            // Sky and sun.
            Material sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_AtmosphereThickness", 1f);
            sky.SetFloat("_Exposure", 1.25f);
            AssetDatabase.CreateAsset(sky, "Assets/Materials/Generated/AgriFarmSky.mat");
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.68f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.55f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0028f;
            RenderSettings.fogColor = new Color(0.62f, 0.76f, 0.9f);

            GameObject sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(lighting, false);
            sunObject.transform.rotation = Quaternion.Euler(52, -35, 0);
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.8f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            // The farmer, with a character controller so he cannot walk through things.
            Vector3 start = views[0].Spawn.position;
            Transform farmer = WorldBuilder.BuildFarmer(playerGroup, start);
            CharacterController body = farmer.gameObject.AddComponent<CharacterController>();
            body.height = 1.9f;
            body.radius = 0.35f;
            body.center = new Vector3(0, 0.95f, 0);
            body.slopeLimit = 60f;
            body.stepOffset = 0.6f;

            // The camera.
            GameObject camObject = new GameObject("Main Camera");
            camObject.tag = "MainCamera";
            camObject.transform.SetParent(playerGroup, false);
            camObject.transform.position = start + new Vector3(0, 4, -8);
            Camera cam = camObject.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            cam.fieldOfView = 60f;
            camObject.AddComponent<AudioListener>();

            // The game manager and the (code-drawn) user interface.
            GameObject manager = new GameObject("AgriFarmGame");
            manager.transform.SetParent(managers, false);
            AgriFarmGame game = manager.AddComponent<AgriFarmGame>();
            game.Regions = views;
            game.Player = farmer;
            game.Cam = cam;
            game.Sun = sun;
            GameObject hud = new GameObject("HUD, menus and shops (drawn by AgriFarmGame)");
            hud.transform.SetParent(ui, false);

            EditorUtility.DisplayProgressBar("AgriFarm", "Saving meshes and materials", 0.95f);
            SaveGeneratedAssets();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeGameObject = farmer.gameObject;
            EditorUtility.ClearProgressBar();
            string kept = archive != null ? "\n\nThe previous world was kept in\n" + archive : "";
            Debug.Log("AgriFarm: scene built." + kept.Replace("\n\n", " ").Replace("\n", " "));
            EditorUtility.DisplayDialog("AgriFarm", "Done. The scene is saved as\n" + ScenePath + kept + "\n\nPress Play to try it.", "OK");
        }
        catch (System.Exception e)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogError("AgriFarm Build Scene failed: " + e);
            EditorUtility.DisplayDialog("AgriFarm", "Something went wrong. Copy the red text from the Console and send it to me.\n\n" + e.Message, "OK");
        }
    }

    static Transform Group(string name)
    {
        return new GameObject(name).transform;
    }

    static void PrepareFolders()
    {
        string[] folders =
        {
            "Assets/Art", "Assets/Materials", "Assets/Prefabs", "Assets/Scenes", "Assets/Animations", "Assets/Audio", "Assets/Textures",
        };
        foreach (string f in folders) Folder(f);
        // Nothing is deleted here. ArchivePrevious() has already moved any earlier build away;
        // if a generated folder is somehow still present, stop instead of mixing or overwriting files.
        foreach (string old in GeneratedFolders)
            if (AssetDatabase.IsValidFolder(old) && AssetDatabase.FindAssets("", new[] { old }).Length > 0)
                throw new System.InvalidOperationException("AgriFarm: " + old + " still contains files; refusing to overwrite them.");
        Folder("Assets/Art/Generated");
        Folder("Assets/Materials/Generated");
        Folder("Assets/Textures/Generated");
        Folder("Assets/Terrain");
        AssetDatabase.Refresh();
    }

    // Copies the current scene and moves the generated folders into Assets/AgriFarmArchive/<date-time>/.
    // Moving keeps every asset's GUID, so the archived scene copy still shows the old world.
    static bool ArchivePrevious(bool sceneExists, List<string> folders, out string archive)
    {
        archive = ArchiveRoot + "/" + System.DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
        try
        {
            Folder(ArchiveRoot);
            Folder(archive);
            if (sceneExists && !AssetDatabase.CopyAsset(ScenePath, archive + "/" + Path.GetFileName(ScenePath)))
            {
                Debug.LogError("AgriFarm: could not copy " + ScenePath + " to " + archive);
                return false;
            }
            foreach (string f in folders)
            {
                string target = archive + "/" + f.Substring("Assets/".Length).Replace('/', '_');
                string error = AssetDatabase.MoveAsset(f, target);
                if (!string.IsNullOrEmpty(error))
                {
                    Debug.LogError("AgriFarm: could not move " + f + " to " + target + ": " + error);
                    return false;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AgriFarm: previous world archived in " + archive);
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError("AgriFarm: archiving failed: " + e);
            return false;
        }
    }

    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // Anything made by code (meshes, materials) is saved as a real asset so the scene keeps it.
    static void SaveGeneratedAssets()
    {
        HashSet<Object> done = new HashSet<Object>();
        int n = 0;
        foreach (Renderer r in Object.FindObjectsByType<Renderer>())
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(m)) || !done.Add(m)) continue;
                AssetDatabase.CreateAsset(m, "Assets/Materials/Generated/Mat" + (n++) + ".mat");
            }
        foreach (MeshFilter f in Object.FindObjectsByType<MeshFilter>())
        {
            Mesh mesh = f.sharedMesh;
            if (mesh == null || !string.IsNullOrEmpty(AssetDatabase.GetAssetPath(mesh)) || !done.Add(mesh)) continue;
            AssetDatabase.CreateAsset(mesh, "Assets/Art/Generated/Mesh" + (n++) + ".asset");
        }
    }

    // ---------- Terrain ----------
    static void MakeTerrain(RegionType type, Transform parent)
    {
        Vector3 o = WorldBuilder.OriginOf(type);
        const float Size = WorldBuilder.TerrainSize, Tall = WorldBuilder.TerrainHeight;

        TerrainData data = new TerrainData();
        data.heightmapResolution = HeightRes;
        data.size = new Vector3(Size, Tall, Size);
        float[,] heights = new float[HeightRes, HeightRes];
        for (int zi = 0; zi < HeightRes; zi++)
            for (int xi = 0; xi < HeightRes; xi++)
            {
                float x = -Size / 2f + xi * Size / (HeightRes - 1), z = -Size / 2f + zi * Size / (HeightRes - 1);
                heights[zi, xi] = Mathf.Clamp01(WorldBuilder.HeightAt(type, x, z) / Tall);
            }
        data.SetHeights(0, 0, heights);
        // Save the TerrainData as an asset BEFORE adding layers and paint: only a TerrainData that is
        // already an asset saves its alpha map textures (otherwise the paint is lost on reload).
        AssetDatabase.CreateAsset(data, "Assets/Terrain/" + type + "Terrain.asset");

        TerrainLayer[] layers = MakeLayers(type);
        data.terrainLayers = layers;
        data.alphamapResolution = AlphaRes;
        data.SetAlphamaps(0, 0, Paint(type, layers.Length));
        EditorUtility.SetDirty(data);

        GameObject terrain = Terrain.CreateTerrainGameObject(data);
        terrain.name = type + " Terrain";
        terrain.transform.SetParent(parent, false);
        terrain.transform.position = new Vector3(o.x - Size / 2f, 0, o.z - Size / 2f);
        Terrain t = terrain.GetComponent<Terrain>();
        t.heightmapPixelError = 6f;
        t.basemapDistance = 250f;
        t.drawInstanced = true;
    }

    // The layer weights for the whole terrain of one region.
    static float[,,] Paint(RegionType type, int layerCount)
    {
        const float Size = WorldBuilder.TerrainSize;
        float[,,] maps = new float[AlphaRes, AlphaRes, layerCount];
        for (int zi = 0; zi < AlphaRes; zi++)
            for (int xi = 0; xi < AlphaRes; xi++)
            {
                float x = -Size / 2f + (xi + 0.5f) * Size / AlphaRes, z = -Size / 2f + (zi + 0.5f) * Size / AlphaRes;
                float[] w = Weights(type, x, z);
                for (int l = 0; l < layerCount; l++) maps[zi, xi, l] = w[l];
            }
        return maps;
    }

    // ---------- Repaint only (non-destructive) ----------
    // Recomputes the ground paint (grass, dirt, paddy, rock, snow...) of the three EXISTING terrains.
    // Heights, terrain layers, trees, houses and the scene are not touched; nothing is deleted.
    [MenuItem("AgriFarm/Repaint Terrains (keeps everything else)")]
    static void RepaintMenu()
    {
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("AgriFarm", "Stop Play mode first.", "OK"); return; }
        if (!EditorUtility.DisplayDialog("AgriFarm: repaint terrains",
            "This recomputes the ground paint of the Terai, Pahad and Himal terrains (Assets/Terrain/*Terrain.asset).\n\nHeights, layers, trees, houses and the scene are not changed. Nothing is deleted.",
            "Repaint", "Cancel")) return;
        string report = RepaintTerrains();
        EditorUtility.DisplayDialog("AgriFarm", report, "OK");
    }

    // No dialogs, so it can also be run by tools. Returns a short report; throws nothing.
    public static string RepaintTerrains()
    {
        if (EditorApplication.isPlaying) return "Not repainted: stop Play mode first.";
        System.Text.StringBuilder report = new System.Text.StringBuilder();
        foreach (RegionType type in new[] { RegionType.Terai, RegionType.Pahad, RegionType.Himal })
        {
            string path = "Assets/Terrain/" + type + "Terrain.asset";
            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if (data == null) { report.AppendLine(type + ": skipped, " + path + " not found."); continue; }
            if (data.alphamapLayers != 4 || data.alphamapResolution != AlphaRes)
            {
                report.AppendLine(type + ": skipped, expected 4 layers at " + AlphaRes + " (found " + data.alphamapLayers + " at " + data.alphamapResolution + ").");
                continue;
            }
            Undo.RegisterCompleteObjectUndo(data, "Repaint " + type + " terrain");
            data.SetAlphamaps(0, 0, Paint(type, 4));
            EditorUtility.SetDirty(data);
            report.AppendLine(type + ": repainted.");
        }
        AssetDatabase.SaveAssets();
        Debug.Log("AgriFarm repaint:\n" + report);
        return report.ToString();
    }

    // ---------- What colour is the ground here ----------
    static void Blend(float[] w, int layer, float amount)
    {
        amount = Mathf.Clamp01(amount);
        for (int i = 0; i < w.Length; i++) w[i] *= 1f - amount;
        w[layer] += amount;
    }

    static float Slope(RegionType t, float x, float z)
    {
        float dx = (WorldBuilder.HeightAt(t, x + 1.2f, z) - WorldBuilder.HeightAt(t, x - 1.2f, z)) / 2.4f;
        float dz = (WorldBuilder.HeightAt(t, x, z + 1.2f) - WorldBuilder.HeightAt(t, x, z - 1.2f)) / 2.4f;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    static float[] Weights(RegionType t, float x, float z)
    {
        float[] w = { 1f, 0f, 0f, 0f };
        float r = Mathf.Sqrt(x * x + z * z);
        float n = WorldBuilder.Fbm(x * 0.08f, z * 0.08f, 3, 6f);
        float yard = (1f - WorldBuilder.Smooth(9.5f, 11.5f, Mathf.Abs(x))) * (1f - WorldBuilder.Smooth(9.5f, 11.5f, Mathf.Abs(z - 0.5f)));
        float road = WorldBuilder.RoadWeight(t, x, z);

        if (t == RegionType.Terai)           // 0 grass, 1 dirt, 2 paddy, 3 mustard
        {
            float d = Mathf.Abs(x - WorldBuilder.RiverX(z));
            Blend(w, 1, 0.55f * WorldBuilder.Smooth(0.6f, 0.75f, n));
            float fields = WorldBuilder.Smooth(50f, 58f, r) * (1f - WorldBuilder.Smooth(120f, 132f, r)) * WorldBuilder.Smooth(14f, 20f, d);
            int strip = Mathf.FloorToInt((x * 0.8f + z) / 16f);
            Blend(w, (strip & 1) == 0 ? 2 : 3, fields * 0.92f);
            Blend(w, 1, 0.8f * yard);
            Blend(w, 1, 1f - WorldBuilder.Smooth(5f, 13f, d));                                   // sandy river banks
            Blend(w, 1, (1f - WorldBuilder.Smooth(1.5f, 3.2f, Mathf.Abs(x + 24f))) * (Mathf.Abs(z) < 44f ? 1f : 0f));   // canal
            Blend(w, 1, road);
        }
        else if (t == RegionType.Pahad)      // 0 grass, 1 dirt, 2 rock, 3 terrace crops
        {
            float slope = Slope(t, x, z), rise = WorldBuilder.HeightAt(t, x, z) - WorldBuilder.FarmY;
            Blend(w, 1, 0.45f * WorldBuilder.Smooth(0.62f, 0.78f, n));
            Blend(w, 3, 0.75f * WorldBuilder.Smooth(46f, 60f, r) * (1f - WorldBuilder.Smooth(0.12f, 0.3f, slope)) * WorldBuilder.Smooth(0.5f, 3f, rise));
            Blend(w, 2, WorldBuilder.Smooth(0.55f, 1.3f, slope));
            Blend(w, 2, WorldBuilder.Smooth(34f, 52f, rise) * 0.8f);
            Blend(w, 1, 0.8f * yard);
            Blend(w, 1, road);
        }
        else                                  // 0 dry grass, 1 dirt, 2 rock, 3 snow
        {
            float slope = Slope(t, x, z), rise = WorldBuilder.HeightAt(t, x, z) - WorldBuilder.FarmY;
            Blend(w, 1, 0.5f * WorldBuilder.Smooth(0.55f, 0.72f, n));
            Blend(w, 2, Mathf.Max(WorldBuilder.Smooth(0.35f, 0.9f, slope), WorldBuilder.Smooth(8f, 28f, rise) * 0.7f));
            Blend(w, 3, WorldBuilder.Smooth(34f, 46f, rise + 12f * (n - 0.5f)) * (1f - WorldBuilder.Smooth(1.0f, 1.7f, slope)));
            Blend(w, 1, 0.8f * yard);
            Blend(w, 1, road);
        }
        float sum = w[0] + w[1] + w[2] + w[3];
        for (int i = 0; i < 4; i++) w[i] /= sum;
        return w;
    }

    // ---------- Ground pictures ----------
    // If you put your own pictures in Assets/Textures (grass.png, dirt.png, rock.png, snow.png,
    // dry_grass.png, paddy.png, mustard.png, terrace.png) they are used instead of the made-up ones.
    static TerrainLayer[] MakeLayers(RegionType t)
    {
        string[] names = t == RegionType.Terai ? new[] { "grass", "dirt", "paddy", "mustard" }
                       : t == RegionType.Pahad ? new[] { "grass", "dirt", "rock", "terrace" }
                       : new[] { "dry_grass", "dirt", "rock", "snow" };
        TerrainLayer[] layers = new TerrainLayer[4];
        for (int i = 0; i < 4; i++)
        {
            TerrainLayer layer = new TerrainLayer();
            layer.name = t + " " + names[i];
            layer.diffuseTexture = GroundPicture(names[i]);
            layer.tileSize = new Vector2(names[i] == "rock" || names[i] == "snow" ? 14f : 9f, names[i] == "rock" || names[i] == "snow" ? 14f : 9f);
            layer.smoothness = 0.05f;
            AssetDatabase.CreateAsset(layer, "Assets/Terrain/" + t + "_" + names[i] + ".terrainlayer");
            layers[i] = layer;
        }
        return layers;
    }

    static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

    static Texture2D GroundPicture(string name)
    {
        Texture2D found;
        if (pictures.TryGetValue(name, out found) && found != null) return found;

        foreach (string ext in new[] { ".png", ".jpg", ".jpeg", ".tga" })
        {
            Texture2D own = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/" + name + ext);
            if (own != null) { pictures[name] = own; return own; }
        }

        Color a, b;
        switch (name)
        {
            case "grass": a = new Color(0.20f, 0.42f, 0.13f); b = new Color(0.36f, 0.58f, 0.2f); break;
            case "dry_grass": a = new Color(0.45f, 0.43f, 0.24f); b = new Color(0.62f, 0.56f, 0.34f); break;
            case "dirt": a = new Color(0.36f, 0.26f, 0.16f); b = new Color(0.55f, 0.42f, 0.28f); break;
            case "rock": a = new Color(0.30f, 0.30f, 0.32f); b = new Color(0.55f, 0.54f, 0.52f); break;
            case "snow": a = new Color(0.82f, 0.86f, 0.92f); b = new Color(1f, 1f, 1f); break;
            case "paddy": a = new Color(0.13f, 0.4f, 0.12f); b = new Color(0.3f, 0.6f, 0.18f); break;
            case "mustard": a = new Color(0.78f, 0.66f, 0.08f); b = new Color(0.95f, 0.85f, 0.2f); break;
            default: a = new Color(0.26f, 0.45f, 0.14f); b = new Color(0.45f, 0.58f, 0.22f); break;   // terrace
        }
        const int Size = 256, Cells = 16;
        System.Random rnd = new System.Random(name.GetHashCode() & 0xFFFF);
        float[,] low = new float[Cells, Cells], fine = new float[Size / 4, Size / 4];
        for (int x = 0; x < Cells; x++) for (int y = 0; y < Cells; y++) low[x, y] = (float)rnd.NextDouble();
        for (int x = 0; x < Size / 4; x++) for (int y = 0; y < Size / 4; y++) fine[x, y] = (float)rnd.NextDouble();

        Color[] pixels = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                // Smooth blotches that wrap around, so the picture tiles without seams.
                float fx = x * Cells / (float)Size, fy = y * Cells / (float)Size;
                int ix = (int)fx, iy = (int)fy;
                float u = fx - ix, v = fy - iy;
                float lo = Mathf.Lerp(Mathf.Lerp(low[ix, iy], low[(ix + 1) % Cells, iy], u), Mathf.Lerp(low[ix, (iy + 1) % Cells], low[(ix + 1) % Cells, (iy + 1) % Cells], u), v);
                float speck = fine[x / 4, y / 4] * 0.6f + (float)rnd.NextDouble() * 0.4f;
                float k = Mathf.Clamp01(lo * 0.65f + speck * 0.35f);
                pixels[y * Size + x] = Color.Lerp(a, b, k);
            }
        Texture2D picture = new Texture2D(Size, Size, TextureFormat.RGB24, true);
        picture.SetPixels(pixels);
        picture.Apply();
        string path = "Assets/Textures/Generated/" + name + ".png";
        File.WriteAllBytes(path, picture.EncodeToPNG());
        Object.DestroyImmediate(picture);
        AssetDatabase.ImportAsset(path);
        Texture2D saved = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        pictures[name] = saved;
        return saved;
    }
}
