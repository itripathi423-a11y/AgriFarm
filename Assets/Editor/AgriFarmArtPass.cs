using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Task 4: regional environment art pass. Additive and non-destructive:
//  - old procedural tree meshes are only hidden (renderers off), their colliders stay;
//  - everything new goes under /Environment/Regional Art/<Region>, which this pass owns and rebuilds;
//  - it never touches plots, shops, the bus stop, the spawn, houses or RegionView.
// Run from AgriFarm > Art Pass, or call AgriFarmArtPass.Apply() via MCP.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]   // Task 11: these statics are caches/constants, safe to keep
public static class AgriFarmArtPass
{
    const string K = "Assets/ThirdParty/Kenney/";
    const string ArtDir = "Assets/Art/Regional";
    const string RootName = "Regional Art";
    static readonly string[] Regions = { "Terai", "Pahad", "Himal" };

    [MenuItem("AgriFarm/Art Pass/Apply regional art (keeps everything else)")]
    static void ApplyMenu()
    {
        if (!EditorUtility.DisplayDialog("Regional art pass", "Rebuilds only /Environment/Regional Art and hides old tree meshes (colliders kept). Continue?", "Apply", "Cancel")) return;
        Debug.Log(Apply());
    }

    [MenuItem("AgriFarm/Art Pass/Show old procedural trees again")]
    static void RestoreMenu() { Debug.Log(ShowOldTrees(true)); }

    public static string ShowOldTrees(bool show)
    {
        int n = 0;
        foreach (var r in Regions)
        {
            var veg = GameObject.Find("/Vegetation/" + r);
            if (veg == null) continue;
            foreach (Transform t in veg.transform)
            {
                if (t.name == "Grass") continue;
                foreach (var mr in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr.transform.IsChildOf(t) && mr.GetComponentInParent<ArtMarker>() != null) continue;
                    Undo.RecordObject(mr, "Tree visibility"); mr.enabled = show; n++;
                }
                var art = t.Find("Art");
                if (art != null) { Undo.RecordObject(art.gameObject, "Tree art"); art.gameObject.SetActive(!show); }
            }
        }
        return (show ? "Showed " : "Hid ") + n + " old tree renderers";
    }

    // ------------------------------------------------------------------

    class Zone
    {
        public int index; public string name; public Vector3 origin; public Terrain terrain;
        public List<Bounds> blocked = new List<Bounds>();
        public List<Bounds> water = new List<Bounds>();
        public Transform root;
    }

    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Refused: exit Play mode first.";
        var report = new System.Text.StringBuilder();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Regional art pass");
        EnsureFolder("Assets/Art"); EnsureFolder(ArtDir);

        var env = GameObject.Find("/Environment");
        if (env == null) return "Refused: /Environment missing.";
        var old = env.transform.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);   // only our own group
        var artRoot = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(artRoot, "art root");
        artRoot.transform.SetParent(env.transform, false);

        var views = Object.FindObjectsByType<RegionView>();
        foreach (var rv in views.OrderBy(v => (int)v.Type))
        {
            var z = MakeZone(rv, artRoot.transform);
            if (z == null) { report.AppendLine(rv.Type + ": skipped (no terrain)"); continue; }
            int trees = SwapTrees(z);
            int scatter = Scatter(z);
            int props = VillageProps(z);
            int animals = Animals(z);
            string land = Landmark(z);
            Backdrop(z);
            report.AppendLine($"{z.name}: {trees} trees re-skinned, {scatter} rocks/plants, {props} props, {animals} animals, landmark: {land}, backdrop ring");
        }
        EditorSceneManager.MarkSceneDirty(artRoot.scene);
        AssetDatabase.SaveAssets();
        return report.ToString();
    }

    static Zone MakeZone(RegionView rv, Transform artRoot)
    {
        var z = new Zone { index = (int)rv.Type, name = rv.Type.ToString() };
        z.origin = new Vector3(z.index * 1000f, 0, 0);
        var tg = GameObject.Find("/Terrain/" + z.name + " Terrain");
        if (tg == null) return null;
        z.terrain = tg.GetComponent<Terrain>();
        z.root = new GameObject(z.name).transform; z.root.SetParent(artRoot, false);

        // The farm: plots, fence, shops, bus stop and spawn, plus a margin.
        var farm = new Bounds(rv.Spawn.position, Vector3.zero);
        foreach (var t in new[] { rv.Spawn, rv.SeedShop, rv.Mart, rv.BusStop }) farm.Encapsulate(t.position);
        foreach (var s in rv.Soils) if (s != null) farm.Encapsulate(s.position);
        var farming = GameObject.Find("/Farming/" + z.name);
        if (farming != null) foreach (var r in farming.GetComponentsInChildren<Renderer>()) if ((r.bounds.center - rv.Spawn.position).sqrMagnitude < 40 * 40) farm.Encapsulate(r.bounds);
        farm.Expand(new Vector3(14, 0, 14));
        z.blocked.Add(Flat(farm));
        var b = GameObject.Find("/Buildings/" + z.name);
        if (b != null) foreach (Transform h in b.transform) foreach (var r in h.GetComponentsInChildren<Renderer>()) { var bb = r.bounds; bb.Expand(new Vector3(7, 0, 7)); z.blocked.Add(Flat(bb)); }
        var w = GameObject.Find("/Environment/Water/" + z.name);
        if (w != null) foreach (var r in w.GetComponentsInChildren<Renderer>()) { var bb = r.bounds; bb.Expand(new Vector3(5, 0, 5)); z.water.Add(Flat(bb)); }
        return z;
    }

    static Bounds Flat(Bounds b) { var c = b.center; c.y = 0; var s = b.size; s.y = 1000; return new Bounds(c, s); }

    static bool Free(Zone z, Vector3 p, bool allowNearWater = false)
    {
        p.y = 0;
        foreach (var b in z.blocked) if (b.Contains(p)) return false;
        if (!allowNearWater) foreach (var b in z.water) if (b.Contains(p)) return false;
        return true;
    }

    static float Ground(Zone z, Vector3 p) => z.terrain.SampleHeight(p) + z.terrain.transform.position.y;

    static float Slope(Zone z, Vector3 p)
    {
        var t = z.terrain; var d = t.terrainData; var lp = p - t.transform.position;
        return d.GetSteepness(lp.x / d.size.x, lp.z / d.size.z);
    }

    static GameObject Model(string path)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(K + path + ".fbx");
        if (go == null) Debug.LogWarning("Art pass: missing model " + path);
        return go;
    }

    static GameObject Place(string path, Transform parent, Vector3 pos, float yaw, float scale, bool shadows = true, bool isStatic = true, Material tint = null)
    {
        var src = Model(path); if (src == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
        go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var ps = parent.lossyScale; go.transform.localScale = new Vector3(scale / ps.x, scale / ps.y, scale / ps.z);
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (tint != null) r.sharedMaterials = Enumerable.Repeat(tint, r.sharedMaterials.Length).ToArray();
        }
        if (isStatic) foreach (var t in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
        go.AddComponent<ArtMarker>();
        return go;
    }

    static Vector3 Extent(GameObject src)
    {
        var i = (GameObject)Object.Instantiate(src); var rs = i.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        Object.DestroyImmediate(i); return Vector3.Max(b.size, Vector3.one * 0.01f);
    }

    static readonly Dictionary<string, Vector3> extents = new Dictionary<string, Vector3>();
    static Vector3 E(string path) { if (!extents.TryGetValue(path, out var e)) { var m = Model(path); e = m ? Extent(m) : Vector3.one; extents[path] = e; } return e; }
    static float H(string path) => E(path).y;                                  // scale by height (trees, props, animals)
    static float S(string path) { var e = E(path); return Mathf.Max(e.x, e.y, e.z); }   // scale by largest side (rocks, plants)

    // ---------------- trees ----------------

    static readonly string[][] TreeSets =
    {
        new[] { "NatureKit/tree_palmTall", "NatureKit/tree_palmDetailedTall", "NatureKit/tree_palmBend", "NatureKit/tree_default", "NatureKit/tree_oak", "NatureKit/tree_fat", "NatureKit/tree_detailed", "NatureKit/tree_default" },
        new[] { "NatureKit/tree_oak", "NatureKit/tree_detailed", "NatureKit/tree_default", "NatureKit/tree_fat", "NatureKit/tree_tall", "NatureKit/tree_default_dark", "NatureKit/tree_oak_dark", "NatureKit/tree_simple" },
        new[] { "NatureKit/tree_pineTallA_detailed", "NatureKit/tree_pineTallB_detailed", "NatureKit/tree_pineTallC_detailed", "NatureKit/tree_pineTallD_detailed", "NatureKit/tree_pineRoundA", "NatureKit/tree_pineRoundC", "NatureKit/tree_pineDefaultA", "NatureKit/tree_pineDefaultB" },
    };
    static readonly Vector2[] TreeHeight = { new Vector2(7f, 11f), new Vector2(6f, 9.5f), new Vector2(6.5f, 12f) };

    static int SwapTrees(Zone z)
    {
        var veg = GameObject.Find("/Vegetation/" + z.name); if (veg == null) return 0;
        var rnd = new System.Random(101 + z.index);
        int n = 0;
        foreach (Transform t in veg.transform)
        {
            if (t.name == "Grass") continue;
            var oldArt = t.Find("Art"); if (oldArt != null) Undo.DestroyObjectImmediate(oldArt.gameObject);
            foreach (var mr in t.GetComponentsInChildren<MeshRenderer>(true)) { Undo.RecordObject(mr, "hide tree"); mr.enabled = false; }
            string path = TreeSets[z.index][rnd.Next(TreeSets[z.index].Length)];
            float want = Mathf.Lerp(TreeHeight[z.index].x, TreeHeight[z.index].y, (float)rnd.NextDouble());
            var holder = new GameObject("Art"); Undo.RegisterCreatedObjectUndo(holder, "tree art");
            holder.transform.SetParent(t, false);
            var p = t.position; p.y = Ground(z, p) - 0.05f;
            var go = Place(path, holder.transform, p, (float)rnd.NextDouble() * 360f, want / H(path));
            if (go != null) n++;
        }
        return n;
    }

    // ---------------- rocks, bushes, flowers, bamboo ----------------

    struct Kind { public string[] paths; public int count; public Vector2 size; public float maxSlope; public bool water; public bool shadows; public float minR; }

    static Kind[][] ScatterSets()
    {
        return new[]
        {
            new[] { // Terai
                new Kind { paths = new[]{"NatureKit/crops_bambooStageB","NatureKit/crops_bambooStageA"}, count = 22, size = new Vector2(4f, 7f), maxSlope = 20, shadows = true, minR = 30 },
                new Kind { paths = new[]{"NatureKit/plant_bushLarge","NatureKit/plant_bush","NatureKit/plant_bushDetailed"}, count = 40, size = new Vector2(0.9f, 1.8f), maxSlope = 30, shadows = true, minR = 22 },
                new Kind { paths = new[]{"NatureKit/flower_yellowA","NatureKit/flower_yellowB","NatureKit/flower_redA","NatureKit/flower_purpleA"}, count = 70, size = new Vector2(0.35f, 0.6f), maxSlope = 25, shadows = false, minR = 18 },
                new Kind { paths = new[]{"NatureKit/stone_smallA","NatureKit/stone_smallC","NatureKit/stone_smallFlatA","NatureKit/stone_smallE"}, count = 30, size = new Vector2(0.4f, 1.0f), maxSlope = 40, water = true, shadows = true, minR = 20 },
            },
            new[] { // Pahad
                new Kind { paths = new[]{"NatureKit/stone_largeA","NatureKit/stone_largeC","NatureKit/stone_largeE","NatureKit/stone_tallA","NatureKit/stone_tallC"}, count = 30, size = new Vector2(1.5f, 4f), maxSlope = 60, shadows = true, minR = 30 },
                new Kind { paths = new[]{"NatureKit/plant_bushLarge","NatureKit/plant_bush","NatureKit/plant_bushDetailed","NatureKit/plant_bushTriangle"}, count = 50, size = new Vector2(0.9f, 1.8f), maxSlope = 40, shadows = true, minR = 22 },
                new Kind { paths = new[]{"NatureKit/flower_redA","NatureKit/flower_redB","NatureKit/flower_redC","NatureKit/flower_purpleB"}, count = 60, size = new Vector2(0.35f, 0.6f), maxSlope = 35, shadows = false, minR = 18 },
                new Kind { paths = new[]{"NatureKit/stone_smallB","NatureKit/stone_smallD","NatureKit/stone_smallFlatB"}, count = 25, size = new Vector2(0.4f, 1.0f), maxSlope = 50, water = true, shadows = true, minR = 20 },
            },
            new[] { // Himal
                new Kind { paths = new[]{"NatureKit/stone_largeB","NatureKit/stone_largeD","NatureKit/stone_largeF","NatureKit/stone_tallB","NatureKit/stone_tallE","NatureKit/stone_tallH"}, count = 55, size = new Vector2(1.5f, 5f), maxSlope = 70, shadows = true, minR = 26 },
                new Kind { paths = new[]{"NatureKit/stone_tallA","NatureKit/stone_tallC","NatureKit/stone_largeA","NatureKit/stone_largeC"}, count = 25, size = new Vector2(1.2f, 3f), maxSlope = 70, shadows = true, minR = 30 },
                new Kind { paths = new[]{"NatureKit/plant_bushSmall","NatureKit/plant_bushTriangle","NatureKit/grass_large"}, count = 45, size = new Vector2(0.4f, 0.9f), maxSlope = 35, shadows = false, minR = 20 },
                new Kind { paths = new[]{"NatureKit/stone_smallA","NatureKit/stone_smallG","NatureKit/stone_smallH"}, count = 30, size = new Vector2(0.4f, 1.0f), maxSlope = 60, water = true, shadows = true, minR = 18 },
            },
        };
    }

    static int Scatter(Zone z)
    {
        var parent = new GameObject("Rocks and plants").transform; parent.SetParent(z.root, false);
        var rnd = new System.Random(202 + z.index); int n = 0;
        foreach (var k in ScatterSets()[z.index])
        {
            int placed = 0, tries = 0;
            // Plants grow in small clumps; rocks are loose.
            while (placed < k.count && tries++ < k.count * 40)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = Mathf.Lerp(k.minR, 138f, Mathf.Sqrt((float)rnd.NextDouble()));
                var p = z.origin + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (Mathf.Abs(p.x - z.origin.x) > 140 || Mathf.Abs(p.z) > 140) continue;
                if (!Free(z, p, k.water)) continue;
                if (Slope(z, p) > k.maxSlope) continue;
                int clump = k.shadows && k.size.y > 3 ? 1 : 1 + rnd.Next(3);
                for (int c = 0; c < clump && placed < k.count; c++)
                {
                    var q = p + new Vector3((float)rnd.NextDouble() * 3 - 1.5f, 0, (float)rnd.NextDouble() * 3 - 1.5f);
                    if (!Free(z, q, k.water)) continue;
                    string path = k.paths[rnd.Next(k.paths.Length)];
                    float want = Mathf.Lerp(k.size.x, k.size.y, (float)rnd.NextDouble());
                    // sink big rocks into slopes so no side floats
                    q.y = Ground(z, q) - 0.08f - (want > 1.2f ? want * 0.35f * Mathf.Clamp01(Slope(z, q) / 45f) + want * 0.1f : 0f);
                    if (Place(path, parent, q, (float)rnd.NextDouble() * 360f, want / S(path), k.shadows) != null) { placed++; n++; }
                }
            }
        }
        return n;
    }

    // ---------------- village props ----------------

    static readonly string[][] PropSets =
    {
        new[] { "SurvivalKit/barrel", "SurvivalKit/box-large", "SurvivalKit/resource-wood", "NatureKit/log_stack", "FantasyTownKit/cart", "NatureKit/pot_large", "SurvivalKit/bucket", "NatureKit/pot_small" },
        new[] { "SurvivalKit/resource-wood", "NatureKit/log_stack", "SurvivalKit/barrel", "NatureKit/pot_large", "FantasyTownKit/cart", "SurvivalKit/box", "SurvivalKit/bucket", "NatureKit/pot_small" },
        new[] { "SurvivalKit/resource-wood", "NatureKit/log_stack", "NatureKit/log_stack", "SurvivalKit/resource-stone-large", "SurvivalKit/barrel", "SurvivalKit/box", "NatureKit/pot_large", "SurvivalKit/resource-stone" },
    };
    static readonly float[] PropSize = { 0.9f, 1.0f, 1.1f, 1.0f, 1.3f, 0.8f, 0.45f, 0.5f };

    static int VillageProps(Zone z)
    {
        var parent = new GameObject("Village props").transform; parent.SetParent(z.root, false);
        var b = GameObject.Find("/Buildings/" + z.name); if (b == null) return 0;
        var rnd = new System.Random(303 + z.index); int n = 0;
        foreach (Transform h in b.transform)
        {
            if (!h.name.StartsWith("House")) continue;
            var rs = h.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
            var hb = rs[0].bounds; foreach (var r in rs) hb.Encapsulate(r.bounds);
            int count = 3 + rnd.Next(3);
            for (int i = 0; i < count; i++)
            {
                // Along the side and back walls (never in front of the door, which faces the farm).
                float side = rnd.Next(2) == 0 ? -1 : 1;
                Vector3 toFarm = (z.origin - hb.center); toFarm.y = 0; toFarm.Normalize();
                Vector3 across = Vector3.Cross(Vector3.up, toFarm);
                Vector3 p = hb.center + across * side * (hb.extents.magnitude * 0.55f + 1.2f) - toFarm * ((float)rnd.NextDouble() * hb.extents.magnitude * 0.8f);
                var flatFarm = z.blocked[0]; var pf = p; pf.y = 0; if (flatFarm.Contains(pf)) continue;
                p.y = Ground(z, p);
                int k = rnd.Next(PropSets[z.index].Length);
                string path = PropSets[z.index][k];
                if (Place(path, parent, p, (float)rnd.NextDouble() * 360f, PropSize[k] / H(path)) != null) n++;
            }
        }
        return n;
    }

    // ---------------- animals ----------------

    static Material Tinted(string name, Color c)
    {
        string path = ArtDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(K + "CubePets/Textures/colormap.png");
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, enableInstancing = true };
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.1f);
        AssetDatabase.CreateAsset(m, path); return m;
    }

    static int Animals(Zone z)
    {
        var parent = new GameObject("Animals").transform; parent.SetParent(z.root, false);
        var rnd = new System.Random(404 + z.index);
        var buffalo = Tinted("Animal_Buffalo", new Color(0.33f, 0.33f, 0.36f));
        var yak = Tinted("Animal_Yak", new Color(0.32f, 0.24f, 0.2f));
        var list = new List<(string path, float size, Material tint, string label)>();
        if (z.index == 0) { for (int i = 0; i < 3; i++) list.Add(("CubePets/animal-cow", 1.5f, buffalo, "Buffalo")); list.Add(("CubePets/animal-cow", 1.4f, null, "Cow")); for (int i = 0; i < 2; i++) list.Add(("CubePets/animal-pig", 0.8f, null, "Pig")); for (int i = 0; i < 5; i++) list.Add(("CubePets/animal-chick", 0.35f, null, "Chicken")); list.Add(("CubePets/animal-dog", 0.7f, null, "Dog")); }
        if (z.index == 1) { for (int i = 0; i < 2; i++) list.Add(("CubePets/animal-cow", 1.35f, null, "Cow")); list.Add(("CubePets/animal-cow", 1.45f, buffalo, "Buffalo")); for (int i = 0; i < 4; i++) list.Add(("CubePets/animal-chick", 0.35f, null, "Chicken")); list.Add(("CubePets/animal-dog", 0.7f, null, "Dog")); for (int i = 0; i < 3; i++) list.Add(("CubePets/animal-deer", 0.9f, null, "Goat")); }
        if (z.index == 2) { for (int i = 0; i < 4; i++) list.Add(("CubePets/animal-cow", 1.55f, yak, "Yak")); list.Add(("CubePets/animal-dog", 0.75f, null, "Dog")); for (int i = 0; i < 2; i++) list.Add(("CubePets/animal-chick", 0.35f, null, "Chicken")); }
        int n = 0;
        foreach (var a in list)
        {
            for (int tries = 0; tries < 200; tries++)
            {
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2f, r = 26f + (float)rnd.NextDouble() * 30f;
                var p = z.origin + new Vector3(Mathf.Cos(ang) * r, 0, Mathf.Sin(ang) * r);
                if (!Free(z, p) || Slope(z, p) > 14f) continue;
                p.y = Ground(z, p);
                var go = Place(a.path, parent, p, (float)rnd.NextDouble() * 360f, a.size / H(a.path), true, false, a.tint);
                if (go != null) { go.name = a.label; n++; }
                break;
            }
        }
        return n;
    }

    // ---------------- landmarks ----------------

    static Material Flat(string name, Color c, float smooth = 0.1f, float metal = 0f)
    {
        string path = ArtDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, enableInstancing = true };
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
        AssetDatabase.CreateAsset(m, path); return m;
    }

    static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, float yaw = 0, bool keepCollider = false)
    {
        var go = GameObject.CreatePrimitive(type); go.name = name;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go.transform;
    }

    static Mesh Pyramid()
    {
        string path = ArtDir + "/Pyramid.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        var top = new Vector3(0, 1, 0);
        var c = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < 4; i++) { int s = v.Count; v.Add(c[i]); v.Add(top); v.Add(c[(i + 1) % 4]); t.Add(s); t.Add(s + 1); t.Add(s + 2); }
        { int s = v.Count; v.AddRange(c); t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 }); }
        mesh = new Mesh { name = "Pyramid" }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path); return mesh;
    }

    static Transform Roof(string name, Transform parent, Vector3 pos, Vector3 scale, Material m, float yaw = 45)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = Pyramid(); go.AddComponent<MeshRenderer>().sharedMaterial = m;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go.transform;
    }

    static Vector3 Spot(Zone z, Vector3 want, float radius)
    {
        // Nearest free, fairly flat point to the wanted spot.
        for (float r = 0; r < 60; r += 2)
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f; var p = want + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                bool ok = Free(z, p) && Slope(z, p) < 12;
                for (int j = 0; ok && j < 8; j++) { var q = p + Quaternion.Euler(0, j * 45, 0) * Vector3.forward * radius; ok = Free(z, q); }
                if (ok) { p.y = Ground(z, p); return p; }
            }
        want.y = Ground(z, want); return want;
    }

    static string Landmark(Zone z)
    {
        var lm = new GameObject("Landmark").transform; lm.SetParent(z.root, false);
        var stone = Flat("Stone_Grey", new Color(0.55f, 0.54f, 0.5f));
        if (z.index == 0)
        {
            // River grove: palms, bamboo and a stone hand-pump by the water.
            var near = z.water.Count > 0 ? z.water.OrderBy(w => (w.center - z.origin).sqrMagnitude).First().center : z.origin + new Vector3(-40, 0, 40);
            var c = Spot(z, near + (z.origin - near).normalized * 12f, 5f);
            var rnd = new System.Random(7);
            for (int i = 0; i < 9; i++)
            {
                var p = c + Quaternion.Euler(0, i * 40 + rnd.Next(20), 0) * Vector3.forward * (4 + (float)rnd.NextDouble() * 5);
                if (!Free(z, p, true)) continue; p.y = Ground(z, p) - 0.05f;
                string path = i % 3 == 0 ? "NatureKit/crops_bambooStageB" : (i % 2 == 0 ? "NatureKit/tree_palmDetailedTall" : "NatureKit/tree_palmTall");
                Place(path, lm, p, rnd.Next(360), (i % 3 == 0 ? 6f : 10f + (float)rnd.NextDouble() * 3) / H(path));
            }
            var pump = new GameObject("Hand pump").transform; pump.SetParent(lm, false);
            var iron = Flat("Iron_Dark", new Color(0.18f, 0.2f, 0.22f), 0.4f, 0.6f);
            Prim(PrimitiveType.Cube, "Slab", pump, c + new Vector3(0, 0.05f, 0), new Vector3(1.6f, 0.15f, 1.6f), stone);
            Prim(PrimitiveType.Cylinder, "Pipe", pump, c + new Vector3(0, 0.6f, 0), new Vector3(0.18f, 0.5f, 0.18f), iron);
            Prim(PrimitiveType.Cube, "Spout", pump, c + new Vector3(0, 0.85f, 0.2f), new Vector3(0.1f, 0.1f, 0.4f), iron);
            Prim(PrimitiveType.Cube, "Handle", pump, c + new Vector3(0, 1.15f, -0.3f), new Vector3(0.06f, 0.06f, 0.8f), iron).rotation = Quaternion.Euler(-20, 0, 0);
            return "river grove with hand pump at " + c.ToString("F0");
        }
        if (z.index == 1)
        {
            // Chautari (stone resting platform) under a big pipal tree, and a small pagoda temple.
            var c = Spot(z, z.origin + new Vector3(-6, 0, 34), 5f);
            var ch = new GameObject("Chautari").transform; ch.SetParent(lm, false);
            var stone2 = Flat("Stone_Warm", new Color(0.62f, 0.58f, 0.5f));
            Prim(PrimitiveType.Cylinder, "Platform low", ch, c + new Vector3(0, 0.25f, 0), new Vector3(8f, 0.25f, 8f), stone2, 0, true);
            Prim(PrimitiveType.Cylinder, "Platform high", ch, c + new Vector3(0, 0.7f, 0), new Vector3(5.5f, 0.2f, 5.5f), stone2, 0, true);
            Place("NatureKit/tree_oak", ch, c + new Vector3(0, 0.85f, 0), 30, 13f / H("NatureKit/tree_oak"));
            var tc = Spot(z, z.origin + new Vector3(-34, 0, -4), 4f);
            var t = new GameObject("Pagoda temple").transform; t.SetParent(lm, false);
            var brick = Flat("Brick_Red", new Color(0.55f, 0.24f, 0.17f));
            var wood = Flat("Wood_Dark", new Color(0.28f, 0.17f, 0.1f));
            var tile = Flat("Roof_Copper", new Color(0.62f, 0.38f, 0.2f), 0.35f, 0.4f);
            var gold = Flat("Gold", new Color(0.95f, 0.72f, 0.25f), 0.7f, 1f);
            Prim(PrimitiveType.Cube, "Plinth 1", t, tc + new Vector3(0, 0.3f, 0), new Vector3(6.5f, 0.6f, 6.5f), brick, 0, true);
            Prim(PrimitiveType.Cube, "Plinth 2", t, tc + new Vector3(0, 0.85f, 0), new Vector3(5f, 0.5f, 5f), brick, 0, true);
            Prim(PrimitiveType.Cube, "Shrine", t, tc + new Vector3(0, 2.1f, 0), new Vector3(3.2f, 2f, 3.2f), brick, 0, true);
            Prim(PrimitiveType.Cube, "Door", t, tc + new Vector3(0, 1.8f, 1.61f), new Vector3(0.9f, 1.4f, 0.05f), wood);
            Roof("Roof 1", t, tc + new Vector3(0, 3.1f, 0), new Vector3(6.4f, 1.3f, 6.4f), tile);
            Prim(PrimitiveType.Cube, "Upper", t, tc + new Vector3(0, 4.2f, 0), new Vector3(2f, 1.2f, 2f), wood);
            Roof("Roof 2", t, tc + new Vector3(0, 4.8f, 0), new Vector3(4.2f, 1.2f, 4.2f), tile);
            Prim(PrimitiveType.Cylinder, "Finial", t, tc + new Vector3(0, 6.3f, 0), new Vector3(0.2f, 0.45f, 0.2f), gold);
            Prim(PrimitiveType.Sphere, "Finial top", t, tc + new Vector3(0, 6.85f, 0), Vector3.one * 0.35f, gold);
            return "chautari at " + c.ToString("F0") + ", pagoda temple at " + tc.ToString("F0");
        }
        {
            // Stupa (chorten) and mani wall.
            var c = Spot(z, z.origin + new Vector3(-24, 0, 30), 5f);
            var s = new GameObject("Stupa").transform; s.SetParent(lm, false);
            var white = Flat("Lime_White", new Color(0.93f, 0.93f, 0.9f));
            var gold = Flat("Gold", new Color(0.95f, 0.72f, 0.25f), 0.7f, 1f);
            var red = Flat("Stupa_Red", new Color(0.6f, 0.12f, 0.1f));
            Prim(PrimitiveType.Cube, "Base 1", s, c + new Vector3(0, 0.4f, 0), new Vector3(7f, 0.8f, 7f), white, 0, true);
            Prim(PrimitiveType.Cube, "Base 2", s, c + new Vector3(0, 1.1f, 0), new Vector3(5.6f, 0.6f, 5.6f), white, 0, true);
            Prim(PrimitiveType.Cube, "Base 3", s, c + new Vector3(0, 1.6f, 0), new Vector3(4.4f, 0.4f, 4.4f), white, 0, true);
            Prim(PrimitiveType.Sphere, "Dome", s, c + new Vector3(0, 2.6f, 0), new Vector3(4.2f, 3.2f, 4.2f), white, 0, true);
            Prim(PrimitiveType.Cube, "Harmika", s, c + new Vector3(0, 4.5f, 0), new Vector3(1.4f, 0.9f, 1.4f), gold);
            for (int i = 0; i < 6; i++) Prim(PrimitiveType.Cylinder, "Spire ring " + i, s, c + new Vector3(0, 5.15f + i * 0.32f, 0), new Vector3(1.1f - i * 0.15f, 0.14f, 1.1f - i * 0.15f), gold);
            Prim(PrimitiveType.Cube, "Umbrella", s, c + new Vector3(0, 7.2f, 0), new Vector3(0.9f, 0.12f, 0.9f), red);
            Prim(PrimitiveType.Sphere, "Top", s, c + new Vector3(0, 7.5f, 0), Vector3.one * 0.35f, gold);
            var mc = Spot(z, c + new Vector3(10, 0, -2), 4f);
            var mani = new GameObject("Mani wall").transform; mani.SetParent(lm, false);
            var slate = Flat("Slate", new Color(0.32f, 0.34f, 0.38f));
            float yaw = Quaternion.LookRotation(c - mc).eulerAngles.y + 90;
            Prim(PrimitiveType.Cube, "Wall", mani, mc + new Vector3(0, 0.6f, 0), new Vector3(9f, 1.2f, 1.1f), stone, yaw, true);
            Prim(PrimitiveType.Cube, "Cap", mani, mc + new Vector3(0, 1.27f, 0), new Vector3(9.3f, 0.15f, 1.3f), slate, yaw);
            var carved = Flat("Mani_Stones", new Color(0.78f, 0.74f, 0.62f));
            for (int i = -3; i <= 3; i++) Prim(PrimitiveType.Cube, "Mani stone", mani, mc + Quaternion.Euler(0, yaw, 0) * new Vector3(i * 1.2f, 0.7f, 0.57f) , new Vector3(0.8f, 0.6f, 0.05f), carved, yaw);
            return "stupa at " + c.ToString("F0") + ", mani wall at " + mc.ToString("F0");
        }
    }

    // ---------------- mountain backdrop ----------------

    static void Backdrop(Zone z)
    {
        // A faceted low-poly ring of hills (Terai), ridges (Pahad) or snow peaks (Himal) beyond the terrain edge.
        float rIn = z.index == 0 ? 300 : 330, rOut = z.index == 0 ? 420 : 470;
        float minH = new[] { 18f, 55f, 140f }[z.index], maxH = new[] { 45f, 150f, 380f }[z.index];
        float snow = new[] { 9999f, 125f, 175f }[z.index];
        int seg = 120;
        var rnd = new System.Random(505 + z.index); float off = (float)rnd.NextDouble() * 100f;
        var heights = new float[seg];
        for (int i = 0; i < seg; i++)
        {
            float a = i / (float)seg;
            float n = Mathf.PerlinNoise(off + a * 9f, 0.3f) * 0.65f + Mathf.PerlinNoise(off + a * 31f, 7.1f) * 0.35f;
            heights[i] = Mathf.Lerp(minH, maxH, Mathf.Pow(n, z.index == 2 ? 1.6f : 1.2f)) * (0.85f + (float)rnd.NextDouble() * 0.3f);
        }
        var vr = new List<Vector3>(); var tr = new List<int>(); var ts = new List<int>();
        void Tri(Vector3 a, Vector3 b, Vector3 c, bool isSnow) { int s = vr.Count; vr.Add(a); vr.Add(b); vr.Add(c); (isSnow ? ts : tr).AddRange(new[] { s, s + 1, s + 2 }); }
        for (int i = 0; i < seg; i++)
        {
            int j = (i + 1) % seg;
            float a0 = i * Mathf.PI * 2f / seg, a1 = j * Mathf.PI * 2f / seg, am = (a0 + (j == 0 ? Mathf.PI * 2f : a1)) * 0.5f;
            Vector3 D(float a) => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            float rPeak = Mathf.Lerp(rIn, rOut, 0.45f + 0.1f * Mathf.Sin(i * 1.7f));
            Vector3 in0 = D(a0) * rIn + Vector3.down * 20, in1 = D(a1) * rIn + Vector3.down * 20;
            Vector3 out0 = D(a0) * rOut + Vector3.down * 20, out1 = D(a1) * rOut + Vector3.down * 20;
            Vector3 p0 = D(a0) * rPeak + Vector3.up * heights[i], p1 = D(a1) * rPeak + Vector3.up * heights[j];
            Vector3 pm = D(am) * (rPeak + 6) + Vector3.up * (Mathf.Max(heights[i], heights[j]) * 1.04f);
            // front faces toward the farm, split at the snow line
            Face(in0, p0, pm, in1, p1, snow, Tri);
            Tri(out1, p1, pm, false); Tri(pm, p0, out0, false); Tri(out1, pm, out0, false);
        }
        var mesh = new Mesh { name = "Backdrop_" + z.name, indexFormat = IndexFormat.UInt32, subMeshCount = 2 };
        mesh.SetVertices(vr); mesh.SetTriangles(tr, 0); mesh.SetTriangles(ts, 1); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string path = ArtDir + "/Backdrop_" + z.name + ".asset";
        var oldMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (oldMesh != null) { oldMesh.Clear(); EditorUtility.CopySerialized(mesh, oldMesh); mesh = oldMesh; } else AssetDatabase.CreateAsset(mesh, path);
        var rock = Flat("Backdrop_" + z.name + "_Rock", new[] { new Color(0.34f, 0.44f, 0.4f), new Color(0.27f, 0.36f, 0.33f), new Color(0.45f, 0.45f, 0.5f) }[z.index], 0.05f);
        var snowMat = Flat("Backdrop_Snow", new Color(0.95f, 0.97f, 1f), 0.25f);
        var go = new GameObject("Mountain backdrop"); go.transform.SetParent(z.root, false); go.transform.position = z.origin;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = new[] { rock, snowMat }; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
    }

    static void Face(Vector3 in0, Vector3 p0, Vector3 pm, Vector3 in1, Vector3 p1, float snow, System.Action<Vector3, Vector3, Vector3, bool> tri)
    {
        // Two slopes from the inner foot to the ridge; parts above the snow line are white.
        Slope(in0, p0, pm, snow, tri); Slope(in0, pm, in1, snow, tri); Slope(in1, pm, p1, snow, tri);
    }

    static void Slope(Vector3 a, Vector3 b, Vector3 c, float snow, System.Action<Vector3, Vector3, Vector3, bool> tri)
    {
        var v = new[] { a, b, c }.OrderBy(p => p.y).ToArray();
        if (v[2].y <= snow) { tri(a, b, c, false); return; }
        if (v[0].y >= snow) { tri(a, b, c, true); return; }
        // cut the triangle horizontally at the snow line
        Vector3 L(Vector3 p, Vector3 q) => Vector3.Lerp(p, q, (snow - p.y) / (q.y - p.y));
        Vector3 n = Vector3.Cross(b - a, c - a);
        void T(Vector3 x, Vector3 y, Vector3 w, bool s) { if (Vector3.Dot(Vector3.Cross(y - x, w - x), n) < 0) tri(x, w, y, s); else tri(x, y, w, s); }
        if (v[1].y <= snow)
        {
            var m1 = L(v[0], v[2]); var m2 = L(v[1], v[2]);
            T(m1, m2, v[2], true); T(v[0], v[1], m2, false); T(v[0], m2, m1, false);
        }
        else
        {
            var m1 = L(v[0], v[1]); var m2 = L(v[0], v[2]);
            T(v[0], m1, m2, false); T(m1, v[1], v[2], true); T(m1, v[2], m2, true);
        }
    }

    static void EnsureFolder(string p)
    {
        if (AssetDatabase.IsValidFolder(p)) return;
        int i = p.LastIndexOf('/'); AssetDatabase.CreateFolder(p.Substring(0, i), p.Substring(i + 1));
    }
}
