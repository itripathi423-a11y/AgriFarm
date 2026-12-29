using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Realistic Terai: swaps the cartoon Terai art for the user's Asset Store packs.
// Nothing is deleted: old objects are only switched off (SetActive false), and
// "Revert to the old look" switches them back on and the new ones off.
// Only Terai is touched (plus the farmer, who is shared by every region).
public static class AgriFarmRealisticTerai
{
    const string Out = "Assets/Art/RealisticTerai";
    const string NewRoot = "Realistic Terai";      // under /Environment
    static readonly string[] PackFolders = { "Assets/ALP_Assets", "Assets/Blink", "Assets/Build01" };
    const string HousePrefab = "Assets/ALP_Assets/country house01/Prefabs/House_Prefab.prefab";
    const string HouseGreenPrefab = "Assets/ALP_Assets/country house01/Prefabs/House_Green_Prefab.prefab";
    const string ShopPrefab = "Assets/Build01/Build01_pfefab.prefab";
    const string CharPrefab = "Assets/Blink/Art/Characters/Stylized/Humans/Prefabs_Humans/HumanMale_Character_Free.prefab";
    const string TreeFolder = "Assets/Realistic Tree/Prefabs/URP/";
    const string GrassTex = "Assets/ALP_Assets/GrassFlowersFREE/Textures/GrassFlowers/";

    // ------------------------------------------------------------------ materials
    [MenuItem("AgriFarm/Realistic Terai/1  Convert pack materials to URP")]
    public static string ConvertMaterials()
    {
        Directory.CreateDirectory(Out);
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var log = new StringBuilder();
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", PackFolders))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null || m.shader == null) continue;
            string s = m.shader.name;
            bool autodesk = s.Contains("Autodesk Interactive");
            if (!(s == "Standard" || s == "Standard (Specular setup)" || autodesk || s.StartsWith("Legacy Shaders/"))) continue;
            log.AppendLine(path + " | " + s);

            Texture main = Tex(m, "_MainTex"), normal = Tex(m, "_BumpMap"), occ = Tex(m, "_OcclusionMap"),
                    metal = Tex(m, "_MetallicGlossMap"), emis = Tex(m, "_EmissionMap");
            Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            Color emisCol = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.3f;
            if (autodesk) gloss = 1f - gloss;               // Autodesk stores roughness
            float metallic = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            float bump = m.HasProperty("_BumpScale") ? m.GetFloat("_BumpScale") : 1f;
            float mode = m.HasProperty("_Mode") ? m.GetFloat("_Mode") : 0f;
            float cutoff = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff") : 0.5f;
            bool glass = path.ToLower().Contains("glass") || m.name.ToLower().Contains("glass");
            if (glass && mode < 2f) mode = 3f;
            Vector2 tiling = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 offset = m.HasProperty("_MainTex") ? m.GetTextureOffset("_MainTex") : Vector2.zero;

            m.shader = lit;
            m.SetTexture("_BaseMap", main); m.SetColor("_BaseColor", col);
            m.SetTextureScale("_BaseMap", tiling); m.SetTextureOffset("_BaseMap", offset);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
            if (metal != null) { m.SetTexture("_MetallicGlossMap", metal); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", Mathf.Clamp(gloss, 0f, 0.85f));
            if (occ != null) { m.SetTexture("_OcclusionMap", occ); m.EnableKeyword("_OCCLUSIONMAP"); }
            if (emis != null || emisCol.maxColorComponent > 0.01f)
            {
                if (emis != null) m.SetTexture("_EmissionMap", emis);
                m.SetColor("_EmissionColor", emisCol); m.EnableKeyword("_EMISSION");
            }
            if (mode >= 2f) Transparent(m, glass ? 0.25f : col.a);
            else if (mode >= 1f) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cutoff); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; m.SetOverrideTag("RenderType", "TransparentCutout"); }
            else { m.renderQueue = -1; }
            EditorUtility.SetDirty(m);
            n++;
        }
        File.AppendAllText(Out + "/original_materials.txt", log.ToString());
        AssetDatabase.SaveAssets();
        return n + " materials converted to URP Lit (originals listed in " + Out + "/original_materials.txt)";
    }

    static Texture Tex(Material m, string p) { return m.HasProperty(p) ? m.GetTexture(p) : null; }

    static void Transparent(Material m, float alpha)
    {
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 3000;
        var c = m.GetColor("_BaseColor"); c.a = Mathf.Clamp01(alpha); m.SetColor("_BaseColor", c);
    }

    // ------------------------------------------------------------------ helpers
    static Terrain TeraiTerrain() { return GameObject.Find("/Terrain/Terai Terrain").GetComponent<Terrain>(); }
    static RegionView Terai() { return Object.FindObjectsByType<RegionView>(FindObjectsInactive.Include).First(v => v.Type == RegionType.Terai); }

    static Transform NewGroup(string name)
    {
        var env = GameObject.Find("/Environment").transform;
        var root = env.Find(NewRoot);
        if (root == null) { root = new GameObject(NewRoot).transform; root.SetParent(env, false); Undo.RegisterCreatedObjectUndo(root.gameObject, "Realistic Terai"); }
        root.gameObject.SetActive(true);
        var g = root.Find(name);
        if (g != null) Undo.DestroyObjectImmediate(g.gameObject);   // our own generated group, rebuilt each time
        g = new GameObject(name).transform; g.SetParent(root, false);
        Undo.RegisterCreatedObjectUndo(g.gameObject, "Realistic Terai");
        return g;
    }

    static void Hide(GameObject go, List<string> log)
    {
        if (go == null || !go.activeSelf) return;
        Undo.RecordObject(go, "Realistic Terai hide");
        go.SetActive(false);
        if (go.GetComponent<RealisticTeraiHidden>() == null) Undo.AddComponent<RealisticTeraiHidden>(go);
        log.Add(Path(go.transform));
    }

    static string Path(Transform t) { return t.parent == null ? "/" + t.name : Path(t.parent) + "/" + t.name; }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }

    // Areas nothing big may cover: farm, stalls, bus stop, pen, villager, spawn, landmark, water.
    static List<Rect> Blocked(RegionView v, bool includeWater)
    {
        var list = new List<Rect>();
        System.Action<Bounds, float> add = (b, pad) => list.Add(Rect.MinMaxRect(b.min.x - pad, b.min.z - pad, b.max.x + pad, b.max.z + pad));
        add(BoundsOf(GameObject.Find("/Farming/Terai/Fence")), 2.5f);
        foreach (Transform c in GameObject.Find("/Farming/Terai/Market").transform) add(BoundsOf(c.gameObject), 2.5f);
        Vector3 o = v.transform.position;
        list.Add(Rect.MinMaxRect(o.x - 16 - 6, o.z + 4 - 5.5f, o.x - 16 + 6, o.z + 4 + 5.5f));     // animal pen (GameplayExtras)
        list.Add(Rect.MinMaxRect(o.x - 7 - 3, o.z - 13 - 3, o.x - 7 + 3, o.z - 13 + 3));           // villager
        list.Add(Rect.MinMaxRect(v.Spawn.position.x - 4, v.Spawn.position.z - 4, v.Spawn.position.x + 4, v.Spawn.position.z + 4));
        var lm = GameObject.Find("/Environment/Regional Art/Terai/Landmark");
        if (lm != null) foreach (Transform c in lm.transform) if (c.name == "Hand pump") add(BoundsOf(c.gameObject), 4f);
        if (includeWater) foreach (var r in GameObject.Find("/Environment/Water/Terai").GetComponentsInChildren<Renderer>()) add(r.bounds, 3f);
        return list;
    }

    static bool Clear(Rect r, List<Rect> blocked) { foreach (var b in blocked) if (b.Overlaps(r)) return false; return true; }

    static bool OnRoad(float x, float z) { return WorldBuilder.RoadWeight(RegionType.Terai, x, z) > 0.25f; }

    // footprint of a model placed at pos with yaw, from its local bounds
    static Rect Footprint(Bounds local, Vector3 pos, float yaw)
    {
        var q = Quaternion.Euler(0, yaw, 0);
        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (var cx in new[] { local.min.x, local.max.x })
            foreach (var cz in new[] { local.min.z, local.max.z })
            {
                var p = pos + q * new Vector3(cx, 0, cz);
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
            }
        return Rect.MinMaxRect(minX, minZ, maxX, maxZ);
    }

    static float LowestGround(Terrain t, Rect r)
    {
        float h = float.MaxValue;
        for (int i = 0; i <= 4; i++) for (int j = 0; j <= 4; j++)
                h = Mathf.Min(h, t.SampleHeight(new Vector3(Mathf.Lerp(r.xMin, r.xMax, i / 4f), 0, Mathf.Lerp(r.yMin, r.yMax, j / 4f))));
        return h + t.transform.position.y;
    }

    static Bounds PrefabLocalBounds(GameObject prefab)
    {
        var tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        tmp.transform.position = Vector3.zero; tmp.transform.rotation = Quaternion.identity;
        var b = BoundsOf(tmp); Object.DestroyImmediate(tmp); return b;
    }

    // ------------------------------------------------------------------ apply
    [MenuItem("AgriFarm/Realistic Terai/2  Apply realistic Terai")]
    public static string ApplyAll()
    {
        var sb = new StringBuilder();
        sb.AppendLine(ConvertMaterials());
        sb.AppendLine(Shop());
        sb.AppendLine(Houses());
        sb.AppendLine(Trees());
        sb.AppendLine(Grass());
        sb.AppendLine(People());
        sb.AppendLine(Look());
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return sb.ToString();
    }

    public static string Shop()
    {
        var v = Terai(); var t = TeraiTerrain(); var hidden = new List<string>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShopPrefab);
        var g = NewGroup("Shop");
        // The stalls stay where they are (the player buys there); the shop building stands right behind them.
        // Model front is local -Z; yaw 90 turns it to face -X, towards the stalls and the farm.
        Vector3 seed = v.SeedShop.position, mart = v.Mart.position;
        var local = PrefabLocalBounds(prefab);
        float yaw = 90f;
        float frontX = Mathf.Max(seed.x, mart.x) + 2.2f;
        var pos = new Vector3(frontX - local.min.z, 0, (seed.z + mart.z) * 0.5f + local.center.x);
        var foot = Footprint(local, pos, yaw);
        pos.y = LowestGround(t, foot) - 0.25f;
        var shop = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
        shop.name = "Village shop (Old Soviet Shop pack)";
        shop.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        var box = shop.AddComponent<BoxCollider>();            // the pack has no colliders
        box.center = new Vector3(local.center.x, 3.5f, local.center.z); box.size = new Vector3(local.size.x, 7f, local.size.z);

        // stall roofs and poles off, counters in the shop's own wood
        Material wood = AssetDatabase.FindAssets("Wood_planks01 t:Material", new[] { "Assets/Build01" }).Select(x => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(x))).FirstOrDefault();
        foreach (var stall in new[] { v.SeedShop, v.Mart })
            foreach (Transform c in stall)
            {
                if (c.name == "Awning" || c.name == "Pole") Hide(c.gameObject, hidden);
                else if (c.name == "Counter" && wood != null)
                {
                    var r = c.GetComponent<Renderer>(); Undo.RecordObject(r, "counter"); r.sharedMaterial = wood;
                }
            }
        SaveHidden(hidden);
        return "shop: placed at " + pos.ToString("0.0") + " facing the stalls, footprint " + foot.min.ToString("0") + ".." + foot.max.ToString("0") + "; " + hidden.Count + " stall poles/awnings hidden";
    }

    public static string Houses()
    {
        var v = Terai(); var t = TeraiTerrain(); var hidden = new List<string>();
        var blocked = Blocked(v, true);
        var shop = GameObject.Find("/Environment/" + NewRoot + "/Shop");
        if (shop != null) { var b = BoundsOf(shop); blocked.Add(Rect.MinMaxRect(b.min.x - 2, b.min.z - 2, b.max.x + 2, b.max.z + 2)); }
        var prefabs = new[] { AssetDatabase.LoadAssetAtPath<GameObject>(HousePrefab), AssetDatabase.LoadAssetAtPath<GameObject>(HouseGreenPrefab) };
        var local = PrefabLocalBounds(prefabs[0]);
        var report = new StringBuilder();
        int k = 0;
        foreach (Transform house in GameObject.Find("/Buildings/Terai").transform)
        {
            if (house.name != "House") continue;
            // remove an earlier realistic model (ours) before rebuilding
            foreach (Transform c in house.Cast<Transform>().ToArray()) if (c.name.StartsWith("Country house")) Undo.DestroyObjectImmediate(c.gameObject);
            float yaw = house.eulerAngles.y;
            Vector3 start = house.position, best = start; bool found = false;
            for (float rad = 0; rad <= 30f && !found; rad += 2f)
                for (int a = 0; a < (rad == 0 ? 1 : 16) && !found; a++)
                {
                    float ang = a * Mathf.PI * 2f / 16f;
                    var p = start + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * rad;
                    var f = Footprint(local, p, yaw);
                    if (!Clear(f, blocked) || OnRoad(f.center.x, f.center.y) || OnRoad(f.xMin, f.yMin) || OnRoad(f.xMax, f.yMax) || OnRoad(f.xMin, f.yMax) || OnRoad(f.xMax, f.yMin)) continue;
                    best = p; found = true;
                }
            var foot = Footprint(local, best, yaw);
            blocked.Add(Rect.MinMaxRect(foot.xMin - 2, foot.yMin - 2, foot.xMax + 2, foot.yMax + 2));
            Undo.RecordObject(house, "move house");
            house.position = new Vector3(best.x, LowestGround(t, foot) - 0.15f, best.z);
            foreach (Transform c in house) if (c.name == "House part") Hide(c.gameObject, hidden);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[k % 2], house);
            model.name = "Country house (Country House FREE pack)";
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
            Undo.RegisterCreatedObjectUndo(model, "house");
            report.Append("house " + k + ": " + (found ? (Vector3.Distance(start, best) < 0.1f ? "kept place" : "moved " + Vector3.Distance(start, best).ToString("0") + " m to clear space") : "NO CLEAR SPACE, kept place") + "; ");
            k++;
        }
        // cartoon props/animals now inside a house or the shop get switched off
        var art = GameObject.Find("/Environment/Regional Art/Terai");
        var inner = new List<Rect>();
        foreach (Transform house in GameObject.Find("/Buildings/Terai").transform) if (house.name == "House") inner.Add(Footprint(local, house.position, house.eulerAngles.y));
        if (shop != null) { var b = BoundsOf(shop); inner.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z)); }
        int props = 0;
        foreach (var grp in new[] { "Village props", "Animals" })
        {
            var gt = art != null ? art.transform.Find(grp) : null; if (gt == null) continue;
            foreach (Transform c in gt) if (c.gameObject.activeSelf && inner.Any(r => r.Contains(new Vector2(c.position.x, c.position.z)))) { Hide(c.gameObject, hidden); props++; }
        }
        SaveHidden(hidden);
        return "houses: " + k + " replaced. " + report + props + " props/animals inside buildings hidden";
    }

    public static string Trees()
    {
        var v = Terai(); var t = TeraiTerrain(); var hidden = new List<string>();
        var veg = GameObject.Find("/Vegetation/Terai");
        // old tree spots are already clear of fields and houses: reuse them
        var spots = veg.transform.Cast<Transform>().Where(c => c.name == "Tree").Select(c => c.position).ToList();
        var blocked = Blocked(v, true);
        foreach (Transform house in GameObject.Find("/Buildings/Terai").transform) { var b = BoundsOf(house.gameObject); blocked.Add(Rect.MinMaxRect(b.min.x - 3, b.min.z - 3, b.max.x + 3, b.max.z + 3)); }
        var shop = GameObject.Find("/Environment/" + NewRoot + "/Shop");
        if (shop != null) { var b = BoundsOf(shop); blocked.Add(Rect.MinMaxRect(b.min.x - 3, b.min.z - 3, b.max.x + 3, b.max.z + 3)); }
        var o = v.transform.position;
        // keep the village centre open: farm, stalls, spawn and the player's camera view
        blocked.Add(Rect.MinMaxRect(o.x - 26f, o.z - 34f, o.x + 36f, o.z + 18f));
        // plus extra spots closer to the village, so the farm is framed by trees
        var extra = new System.Random(99);
        for (int i = 0; i < 600; i++)
        {
            float ang = (float)extra.NextDouble() * Mathf.PI * 2f, rad = Mathf.Lerp(30f, 100f, (float)extra.NextDouble());
            var q = o + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * rad; spots.Add(q);
        }
        spots = spots.Where(p => Clear(Rect.MinMaxRect(p.x - 2.5f, p.z - 2.5f, p.x + 2.5f, p.z + 2.5f), blocked) && !OnRoad(p.x, p.z))
                     .OrderBy(p => (p - o).sqrMagnitude).ToList();
        var chosen = new List<Vector3>();
        foreach (var p in spots) { if (chosen.Count >= 60) break; if (chosen.All(c => (c - p).sqrMagnitude > 8f * 8f)) chosen.Add(p); }

        string[] willow = Enumerable.Range(1, 8).Select(i => TreeFolder + "Weeping Willow/Weeping_Willow " + i + ".prefab").ToArray();
        string[] mixed = Enumerable.Range(1, 8).Select(i => TreeFolder + "Ash/Ash " + i + ".prefab")
                         .Concat(Enumerable.Range(1, 8).Select(i => TreeFolder + "Chestnut/Chestnut " + i + ".prefab")).ToArray();
        var g = NewGroup("Trees");
        var rnd = new System.Random(4242);
        int w = 0, m = 0;
        foreach (var p in chosen)
        {
            bool nearRiver = Mathf.Abs(p.x - WorldBuilder.RiverX(p.z)) < 28f;
            string path = nearRiver ? willow[rnd.Next(willow.Length)] : mixed[rnd.Next(mixed.Length)];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (prefab == null) continue;
            var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, g);
            float y = t.SampleHeight(p) + t.transform.position.y - 0.2f;
            tree.transform.SetPositionAndRotation(new Vector3(p.x, y, p.z), Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0));
            tree.transform.localScale = Vector3.one * (1.5f + (float)rnd.NextDouble() * 0.7f);
            var col = tree.AddComponent<CapsuleCollider>();             // the pack has no colliders: a trunk to bump into
            col.center = new Vector3(0, 2f, 0); col.radius = 0.45f; col.height = 4f;
            if (nearRiver) w++; else m++;
        }
        // old cartoon trees, bushes, flowers, bamboo, Kenney palms and the combined grass mesh off
        foreach (Transform c in veg.transform) Hide(c.gameObject, hidden);
        var art = GameObject.Find("/Environment/Regional Art/Terai");
        if (art != null)
        {
            var rp = art.transform.Find("Rocks and plants"); if (rp != null) Hide(rp.gameObject, hidden);
            var lm = art.transform.Find("Landmark"); if (lm != null) foreach (Transform c in lm) if (c.name != "Hand pump") Hide(c.gameObject, hidden);
        }
        SaveHidden(hidden);
        return "trees: " + chosen.Count + " realistic trees (" + w + " willows by the river, " + m + " ash/chestnut); " + hidden.Count + " cartoon objects hidden";
    }

    public static string Grass()
    {
        var v = Terai(); var t = TeraiTerrain(); var td = t.terrainData;
        Undo.RegisterCompleteObjectUndo(td, "Terai grass");
        var protos = new List<DetailPrototype>();
        System.Action<string, float, float, float, float, Color, Color> add = (file, minW, maxW, minH, maxH, healthy, dry) =>
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(GrassTex + file);
            if (tex == null) return;
            protos.Add(new DetailPrototype
            {
                prototypeTexture = tex, renderMode = DetailRenderMode.Grass, usePrototypeMesh = false, useInstancing = false,
                minWidth = minW, maxWidth = maxW, minHeight = minH, maxHeight = maxH, noiseSpread = 0.35f,
                healthyColor = healthy, dryColor = dry, alignToGround = 0.6f
            });
        };
        add("grass01.tga", 0.7f, 1.3f, 0.45f, 0.9f, new Color(0.72f, 0.82f, 0.55f), new Color(0.78f, 0.74f, 0.5f));
        add("grass02.tga", 0.7f, 1.3f, 0.5f, 1.0f, new Color(0.66f, 0.8f, 0.5f), new Color(0.8f, 0.76f, 0.52f));
        add("grassFlower01.tga", 0.45f, 0.7f, 0.4f, 0.65f, Color.white, new Color(0.9f, 0.88f, 0.8f));
        add("grassFlower03.tga", 0.45f, 0.7f, 0.4f, 0.65f, Color.white, new Color(0.9f, 0.88f, 0.8f));
        add("grassFlower05.tga", 0.45f, 0.7f, 0.4f, 0.65f, Color.white, new Color(0.9f, 0.88f, 0.8f));
        add("grassFlower07.tga", 0.45f, 0.7f, 0.4f, 0.65f, Color.white, new Color(0.9f, 0.88f, 0.8f));
        foreach (var p in protos)
        {
            // grass textures need alpha cut-out; make sure they import with alpha
            var imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(p.prototypeTexture)) as TextureImporter;
            if (imp != null && (!imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp)) { imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
        }
        td.detailPrototypes = protos.ToArray();
        const int res = 512;
        td.SetDetailResolution(res, 32);
        td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        var blocked = Blocked(v, true);
        foreach (Transform house in GameObject.Find("/Buildings/Terai").transform) { var b = BoundsOf(house.gameObject); blocked.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z)); }
        var shop = GameObject.Find("/Environment/" + NewRoot + "/Shop");
        if (shop != null) { var b = BoundsOf(shop); blocked.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z)); }
        // the farm plots themselves (fence rect is padded; plots must stay bare)
        int aw = td.alphamapWidth; var alpha = td.GetAlphamaps(0, 0, aw, aw);
        int layers = td.alphamapLayers;
        var maps = protos.Select(_ => new int[res, res]).ToArray();
        Vector3 tp = t.transform.position; Vector3 size = td.size;
        var rnd = new System.Random(77);
        long total = 0;
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float wx = tp.x + (x + 0.5f) / res * size.x, wz = tp.z + (y + 0.5f) / res * size.z;
                var pt = new Vector2(wx, wz);
                bool skip = false;
                foreach (var b in blocked) if (b.Contains(pt)) { skip = true; break; }
                if (skip || OnRoad(wx, wz)) continue;
                int ax = Mathf.Clamp((int)((float)x / res * aw), 0, aw - 1), ay = Mathf.Clamp((int)((float)y / res * aw), 0, aw - 1);
                float grassW = alpha[ay, ax, 0];                       // layer 0 = Terai_grass
                if (grassW < 0.45f) continue;                            // dirt, paddy, mustard stay bare
                float steep = td.GetSteepness((x + 0.5f) / res, (y + 0.5f) / res);
                if (steep > 32f) continue;
                float patch = Mathf.PerlinNoise(wx * 0.045f + 11f, wz * 0.045f + 7f);
                int dense = Mathf.RoundToInt(grassW * Mathf.Lerp(1f, 4f, patch));
                maps[0][y, x] = dense; maps[1][y, x] = Mathf.Max(0, dense - 2);
                total += dense + Mathf.Max(0, dense - 2);
                float fl = Mathf.PerlinNoise(wx * 0.08f + 40f, wz * 0.08f + 3f);
                if (protos.Count > 2 && fl > 0.62f && rnd.NextDouble() < 0.5) { int which = 2 + rnd.Next(protos.Count - 2); maps[which][y, x] += 1; total++; }
            }
        for (int i = 0; i < protos.Count; i++) td.SetDetailLayer(0, 0, i, maps[i]);
        td.wavingGrassStrength = 0.3f; td.wavingGrassAmount = 0.35f; td.wavingGrassSpeed = 0.35f; td.wavingGrassTint = new Color(0.85f, 0.9f, 0.75f);
        Undo.RecordObject(t, "grass distance");
        t.detailObjectDistance = 85f; t.detailObjectDensity = 1f; t.drawTreesAndFoliage = true;
        EditorUtility.SetDirty(td); AssetDatabase.SaveAssets();
        return "grass: " + protos.Count + " grass/flower types painted on the Terai terrain (" + total.ToString("N0") + " clumps, drawn within 85 m), waving in the wind";
    }

    public static string People()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPrefab);
        if (prefab == null) return "people: character prefab missing";
        Directory.CreateDirectory(Out);
        var walkCtrl = Controller(Out + "/RealisticFarmer.controller", true);
        var idleCtrl = Controller(Out + "/RealisticVillager.controller", false);
        var hidden = new List<string>();

        // farmer
        var farmer = GameObject.Find("Farmer").transform;
        foreach (Transform c in farmer.Cast<Transform>().ToArray()) if (c.name == "FarmerModel (realistic)") Undo.DestroyObjectImmediate(c.gameObject);
        var old = farmer.Find("FarmerModel");
        float targetH = old != null ? BoundsOf(old.gameObject).size.y : 2.1f;
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, farmer);
        model.name = "FarmerModel (realistic)";
        Dress(model, true);
        model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;
        float h = BoundsOf(model).size.y; if (h > 0.1f) model.transform.localScale = Vector3.one * (targetH / h);
        var an = model.GetComponentInChildren<Animator>();
        an.runtimeAnimatorController = walkCtrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var fa = an.gameObject.GetComponent<FarmerAnimator>();
        if (fa == null) fa = an.gameObject.AddComponent<FarmerAnimator>();
        fa.body = farmer;
        Undo.RegisterCreatedObjectUndo(model, "farmer");
        if (old != null) Hide(old.gameObject, hidden);

        // villager: a new prefab of our own, used only in Terai (GameplayExtras reads ExtrasAssets.villagerTerai)
        var vill = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        vill.name = "Villager (realistic)";
        Dress(vill, false);
        float vh = BoundsOf(vill).size.y; if (vh > 0.1f) vill.transform.localScale = Vector3.one * (targetH * 0.97f / vh);
        var va = vill.GetComponentInChildren<Animator>(); va.runtimeAnimatorController = idleCtrl; va.applyRootMotion = false;
        var vp = PrefabUtility.SaveAsPrefabAsset(vill, Out + "/Villager_Realistic.prefab");
        Object.DestroyImmediate(vill);
        var ex = Resources.Load<ExtrasAssets>("ExtrasAssets");
        if (ex != null) { Undo.RecordObject(ex, "villager"); ex.villagerTerai = vp; EditorUtility.SetDirty(ex); }
        AssetDatabase.SaveAssets();
        SaveHidden(hidden);
        return "people: farmer now uses the Blink character (idle/walk/run from its own animations, height " + targetH.ToString("0.0") + " m); Terai villager prefab " + Out + "/Villager_Realistic.prefab";
    }

    // armour bits off so he reads as a villager, not a knight
    static void Dress(GameObject go, bool farmer)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.name;
            if (n == "Starter_Helmet" || n == "Starter_Shoulders" || n == "Starter_Gloves") r.gameObject.SetActive(false);
            if (n == "Hands") r.gameObject.SetActive(true);
            if (!farmer && (n == "TopKnot" || n == "Beard3")) r.gameObject.SetActive(false);
        }
    }

    static AnimationClip Clip(string file, string name)
    {
        var path = "Assets/Blink/Art/Animations/Movement/" + file + ".fbx";
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
    }

    static AnimatorController Controller(string path, bool locomotion)
    {
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null) AssetDatabase.DeleteAsset(path);   // our own generated file
        var c = AnimatorController.CreateAnimatorControllerAtPath(path);
        c.AddParameter("Speed", AnimatorControllerParameterType.Float);
        var sm = c.layers[0].stateMachine;
        if (!locomotion) { var s = sm.AddState("Idle"); s.motion = Clip("Idle", "Idle"); sm.defaultState = s; return c; }
        var tree = new BlendTree { name = "Locomotion", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(tree, c);
        tree.AddChild(Clip("Idle", "Idle"), 0f);
        tree.AddChild(Clip("WalkForward", "WalkForward"), 4.5f);
        tree.AddChild(Clip("RunForward", "RunForward"), 8f);
        var st = sm.AddState("Locomotion"); st.motion = tree; sm.defaultState = st;
        EditorUtility.SetDirty(c);
        return c;
    }

    public static string Look()
    {
        var vol = GameObject.Find("/Lighting/Post Processing/Terai Volume").GetComponent<UnityEngine.Rendering.Volume>();
        var prof = vol.sharedProfile;
        Undo.RecordObject(prof, "Terai look");
        var log = new StringBuilder();
        foreach (var comp in prof.components)
        {
            if (comp is UnityEngine.Rendering.Universal.ColorAdjustments ca)
            {
                log.Append("saturation " + ca.saturation.value + " -> -6; ");
                ca.saturation.Override(-6f); ca.contrast.Override(6f);
            }
            if (comp is UnityEngine.Rendering.Universal.WhiteBalance wb) { log.Append("temperature " + wb.temperature.value + " -> 7; "); wb.temperature.Override(7f); }
        }
        if (!prof.TryGet<UnityEngine.Rendering.Universal.LiftGammaGain>(out var lgg)) lgg = prof.Add<UnityEngine.Rendering.Universal.LiftGammaGain>();
        lgg.gamma.Override(new Vector4(1f, 1f, 0.97f, -0.02f));
        EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets();
        return "look: Terai colour toned down (" + log + "warmer, slightly softer midtones)";
    }

    // ------------------------------------------------------------------ revert
    static string HiddenLog { get { return Out + "/hidden_objects.txt"; } }
    static void SaveHidden(List<string> paths) { if (paths.Count == 0) return; Directory.CreateDirectory(Out); File.AppendAllLines(HiddenLog, paths); }

    [MenuItem("AgriFarm/Realistic Terai/Revert to the old look")]
    public static string Revert()
    {
        int on = 0;
        foreach (var mark in Object.FindObjectsByType<RealisticTeraiHidden>(FindObjectsInactive.Include))
        {
            var go = mark.gameObject;
            Undo.RecordObject(go, "revert"); go.SetActive(true);
            Undo.DestroyObjectImmediate(mark); on++;
        }
        var root = GameObject.Find("/Environment/" + NewRoot); if (root != null) { Undo.RecordObject(root, "revert"); root.SetActive(false); }
        foreach (Transform house in GameObject.Find("/Buildings/Terai").transform)
            foreach (Transform c in house) if (c.name.StartsWith("Country house")) { Undo.RecordObject(c.gameObject, "revert"); c.gameObject.SetActive(false); }
        var rf = GameObject.Find("Farmer/FarmerModel (realistic)"); if (rf != null) { Undo.RecordObject(rf, "revert"); rf.SetActive(false); }
        var ex = Resources.Load<ExtrasAssets>("ExtrasAssets"); if (ex != null) { Undo.RecordObject(ex, "revert"); ex.villagerTerai = null; EditorUtility.SetDirty(ex); }
        var td = TeraiTerrain().terrainData; Undo.RegisterCompleteObjectUndo(td, "revert grass");
        for (int i = 0; i < td.detailPrototypes.Length; i++) td.SetDetailLayer(0, 0, i, new int[td.detailResolution, td.detailResolution]);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        return on + " old objects back on; realistic objects off; grass cleared. (Houses that moved stay where they are; the colour change stays.)";
    }

}
