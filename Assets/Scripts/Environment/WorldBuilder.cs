// Builds the permanent 3D world: shapes of the land, houses, trees, grass, shops, water.
// It is used by the Editor menu "AgriFarm > Build Scene", so everything ends up saved in the scene.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class WorldGroups
{
    public Transform Environment, Terrains, Water, Buildings, Vegetation, Farming;
}

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]   // Task 11: these statics are caches/constants, safe to keep
public static class WorldBuilder
{
    public const float FarmY = 5f;            // height of the flat farmland
    public const float TerrainSize = 300f;    // metres, each region is a square
    public const float TerrainHeight = 160f;  // tallest point a terrain can have
    public const float RegionSpacing = 1000f; // the three regions are far apart

    public static readonly Color Wood = new Color(0.45f, 0.3f, 0.15f);
    public static Material Template;

    public static void ResetCache() { materials.Clear(); Template = null; }

    public static Vector3 OriginOf(RegionType t) { return new Vector3((int)t * RegionSpacing, 0f, 0f); }

    // ---------- Shape of the land ----------
    public static float Smooth(float a, float b, float x)
    {
        x = Mathf.Clamp01((x - a) / (b - a));
        return x * x * (3f - 2f * x);
    }

    // Layers of smooth random bumps added together: looks like real landscape.
    public static float Fbm(float x, float z, int octaves, float seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f, f = 1f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Mathf.PerlinNoise(x * f + seed * 17.1f + 500f, z * f + seed * 9.3f + 500f);
            norm += amp;
            amp *= 0.5f;
            f *= 2f;
        }
        return sum / norm;
    }

    public static float RiverX(float z) { return -60f + 6f * Mathf.Sin(z * 0.03f); }

    // The village road leaves the farm to the south and passes the customers' street spot.
    public static float RoadX(RegionType t, float z)
    {
        float amp = t == RegionType.Pahad ? 14f : t == RegionType.Himal ? 8f : 5f;
        float wave = t == RegionType.Pahad ? 0.04f : t == RegionType.Himal ? 0.045f : 0.05f;
        return 8.8f + amp * Mathf.Sin((z + 19f) * wave);
    }

    public static float RoadWeight(RegionType t, float x, float z)
    {
        if (z > -14f) return 0f;
        return 1f - Smooth(1.6f, 3.2f, Mathf.Abs(x - RoadX(t, z)));
    }

    // Height of the ground in metres at x, z (measured from the middle of the region).
    public static float HeightAt(RegionType t, float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        float open = Smooth(42f, 75f, r);   // 0 on the flat farmland, 1 far away
        float h = FarmY;

        if (t == RegionType.Terai)
        {
            float d = Mathf.Abs(x - RiverX(z));
            float bank = 1f - Smooth(3f, 14f, d);
            h += (Fbm(x * 0.015f, z * 0.015f, 3, 1f) - 0.5f) * 5f * open * (1f - bank);
            h -= 2.8f * (1f - Smooth(3f, 10f, d));                       // river bed
            // Low hills all around, so the edge of the world is not visible.
            h += (10f + 40f * Fbm(x * 0.02f + 11f, z * 0.02f + 4f, 3, 8f)) * Smooth(95f, 148f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)));
            float canal = Mathf.Abs(x + 24f);
            h -= 0.7f * (1f - Smooth(0.8f, 2.2f, canal)) * (1f - Smooth(40f, 48f, Mathf.Abs(z)));
        }
        else if (t == RegionType.Pahad)
        {
            float amp = open * (8f + 70f * Smooth(40f, 140f, r));
            float rise = amp * Fbm(x * 0.012f + 5f, z * 0.012f + 9f, 4, 2f);
            // Terraces: the slope is cut into flat steps with a short steep edge.
            const float Step = 2.4f;
            float level = Mathf.Floor(rise / Step), part = rise / Step - level;
            h += (level + Smooth(0.45f, 1f, part)) * Step;
        }
        else
        {
            float ridge = 1f - Mathf.Abs(2f * Fbm(x * 0.01f + 3f, z * 0.01f + 7f, 5, 3f) - 1f);
            h += open * (Smooth(35f, 150f, r) * (30f + 95f * ridge * ridge) + 4f * Fbm(x * 0.05f, z * 0.05f, 2, 4f));
        }
        return h;
    }

    // ---------- Small helpers ----------
    static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

    static void Kill(UnityEngine.Object o)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(o);
        else UnityEngine.Object.DestroyImmediate(o);
    }

    public static Transform Child(Transform parent, string name)
    {
        Transform t = new GameObject(name).transform;
        if (parent != null) t.SetParent(parent, false);
        return t;
    }

    public static Material Plain(Color color)
    {
        Material m;
        if (materials.TryGetValue(color, out m) && m != null) return m;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        m = Template != null ? new Material(Template) : new Material(shader);
        m.name = "AgriFarm " + color;
        m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
        materials[color] = m;
        return m;
    }

    public static Transform Shape(PrimitiveType type, string name, Vector3 position, Vector3 size, Color color,
                                  Transform parent = null, bool collide = true)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.position = position;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = Plain(color);
        if (!collide)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null) Kill(c);
        }
        if (parent != null) go.transform.SetParent(parent, true);
        return go.transform;
    }

    public static Transform Box(string name, Vector3 position, Vector3 size, Color color, Transform parent = null, bool collide = true)
    {
        return Shape(PrimitiveType.Cube, name, position, size, color, parent, collide);
    }

    // Turns the triangles from ModelMaker into something Unity can show.
    public static Transform Built(string name, List<Part> parts, Vector3 at, float size)
    {
        Transform root = new GameObject(name).transform;
        foreach (Part part in parts)
        {
            Vector3[] points = new Vector3[part.Points.Count];
            int[] order = new int[part.Points.Count];
            for (int i = 0; i < points.Length; i++)
            {
                P q = part.Points[i];
                points[i] = new Vector3(q.x, q.y, q.z);
                order[i] = i;
            }

            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = points;
            mesh.triangles = order;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            GameObject piece = new GameObject(name + " part");
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = Plain(new Color(part.R, part.G, part.B));
            piece.transform.SetParent(root, false);
        }
        root.position = at;
        root.localScale = new Vector3(size, size, size);
        return root;
    }

    // Uses your own 3D model if Assets/Resources has one with this name.
    // It is resized to the wanted height and stood on the ground.
    public static Transform Model(string name, Vector3 at, float height)
    {
        GameObject prefab = Resources.Load<GameObject>(name);
        if (prefab == null) return null;
        Transform t = UnityEngine.Object.Instantiate(prefab).transform;
        Renderer[] parts = t.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return t;
        Bounds box = Size(parts);
        t.localScale *= height / Mathf.Max(0.01f, box.size.y);
        box = Size(parts);
        t.position += at - new Vector3(box.center.x, box.min.y, box.center.z);
        return t;
    }

    static Bounds Size(Renderer[] parts)
    {
        Bounds box = parts[0].bounds;
        foreach (Renderer r in parts) box.Encapsulate(r.bounds);
        return box;
    }

    // ---------- The farmer ----------
    public static Transform BuildFarmer(Transform parent, Vector3 at)
    {
        Transform root = new GameObject("Farmer").transform;
        root.position = at;
        if (parent != null) root.SetParent(parent, true);

        Transform model = Model("farmer", at, 1.8f);
        if (model != null) { model.SetParent(root, true); return root; }

        Color shirt = new Color(0.85f, 0.2f, 0.2f), trousers = new Color(0.2f, 0.2f, 0.35f), skin = new Color(0.8f, 0.58f, 0.42f);
        Limb(root, "Leg", at + new Vector3(-0.2f, 0.7f, 0), new Vector3(0.25f, 0.7f, 0.3f), trousers);
        Limb(root, "Leg", at + new Vector3(0.2f, 0.7f, 0), new Vector3(0.25f, 0.7f, 0.3f), trousers);
        Shape(PrimitiveType.Capsule, "Body", at + new Vector3(0, 1.1f, 0), new Vector3(0.65f, 0.48f, 0.45f), shirt, root, false);
        Limb(root, "Arm", at + new Vector3(0.5f, 1.45f, 0), new Vector3(0.2f, 0.75f, 0.2f), skin);
        Limb(root, "Arm", at + new Vector3(-0.5f, 1.45f, 0), new Vector3(0.2f, 0.75f, 0.2f), skin);
        Shape(PrimitiveType.Sphere, "Head", at + new Vector3(0, 1.75f, 0), new Vector3(0.55f, 0.55f, 0.55f), skin, root, false);
        Box("Topi", at + new Vector3(0, 2.05f, 0), new Vector3(0.45f, 0.2f, 0.45f), new Color(0.15f, 0.15f, 0.2f), root, false);
        return root;
    }

    // A leg or arm hangs from a joint, so it can swing from the hip or shoulder.
    static void Limb(Transform root, string name, Vector3 joint, Vector3 size, Color color)
    {
        Transform pivot = new GameObject(name + " joint").transform;
        pivot.position = joint;
        Shape(PrimitiveType.Capsule, name, joint + Vector3.down * size.y / 2f, new Vector3(size.x, size.y / 2f, size.z), color, pivot, false);
        pivot.SetParent(root, true);
    }

    // ---------- One region ----------
    static readonly int[] PlotOrder = { 6, 7, 8, 11, 12, 13, 16, 17, 18, 0, 1, 2, 3, 5, 10, 15, 4, 9, 14, 19, 20, 21, 22, 23, 24 };

    public static RegionView BuildRegion(RegionType t, WorldGroups g)
    {
        Vector3 o = OriginOf(t);
        Func<float, float, float, Vector3> At = (x, y, z) => new Vector3(o.x + x, FarmY + y, o.z + z);

        Transform farming = Child(g.Farming, t.ToString());
        farming.position = o;
        RegionView view = farming.gameObject.AddComponent<RegionView>();
        view.Type = t;
        view.Template = Plain(Color.white);
        Template = view.Template;

        Transform buildings = Child(g.Buildings, t.ToString());
        Transform trees = Child(g.Vegetation, t.ToString());
        Transform water = Child(g.Water, t.ToString());

        // Where the player starts.
        view.Spawn = Child(farming, "Player Spawn");
        view.Spawn.position = At(0, 0.2f, -9);

        // The 25 plots: the farm shows only as many as you have bought.
        Transform plots = Child(farming, "Plots");
        for (int i = 0; i < RegionFarm.MaxPlots; i++)
        {
            int cell = PlotOrder[i];
            view.Soils[i] = Box("Plot " + (i + 1), At((cell % 5 - 2) * 3f, 0.05f, (cell / 5 - 2) * 3f),
                                new Vector3(2.5f, 0.1f, 2.5f), Color.gray, plots, false);
            view.Soils[i].gameObject.SetActive(i < 9);
        }

        // Fence around the fields, with the front left open as a gate.
        Transform fence = Child(farming, "Fence");
        for (float x = -8.5f; x <= 8.6f; x += 1.7f) Post(fence, At(x, 0.4f, 8.5f));
        for (float z = -6.8f; z <= 8.6f; z += 1.7f) { Post(fence, At(-8.5f, 0.4f, z)); Post(fence, At(8.5f, 0.4f, z)); }
        Box("Rail", At(0, 0.6f, 8.5f), new Vector3(17, 0.1f, 0.1f), Wood, fence, false);
        Box("Rail", At(-8.5f, 0.6f, 0.85f), new Vector3(0.1f, 0.1f, 15.3f), Wood, fence, false);
        Box("Rail", At(8.5f, 0.6f, 0.85f), new Vector3(0.1f, 0.1f, 15.3f), Wood, fence, false);

        Shape(PrimitiveType.Sphere, "Haystack", At(-10, 0.4f, 7), new Vector3(2.4f, 2.2f, 2.4f), new Color(0.85f, 0.7f, 0.25f), buildings);

        // Farmhouse plus a few neighbours.
        Transform proto = null;
        House(buildings, t, At(13, 0, 7), 0f, 1f, ref proto);
        float[,] neighbours = t == RegionType.Terai
            ? new float[,] { { 30, 25, -20, 1f }, { -32, 24, 30, 0.95f }, { 31, -27, 170, 1.05f }, { -30, -28, 200, 1f } }
            : t == RegionType.Pahad
            ? new float[,] { { 30, 26, -10, 1f }, { -33, 25, 25, 0.95f }, { 32, -28, 150, 1f } }
            : new float[,] { { 31, 26, 15, 1f }, { -32, -27, 190, 1f } };
        for (int i = 0; i < neighbours.GetLength(0); i++)
        {
            float x = neighbours[i, 0], z = neighbours[i, 1];
            House(buildings, t, new Vector3(o.x + x, HeightAt(t, x, z), o.z + z), neighbours[i, 2], neighbours[i, 3], ref proto);
        }

        // Shops and the bus stop.
        Transform market = Child(farming, "Market");
        view.SeedShop = Child(market, "Seed Shop");
        view.SeedShop.position = At(12, 0, -1);
        view.Mart = Child(market, "Mart");
        view.Mart.position = At(12, 0, -8);
        view.BusStop = Child(market, "Bus Stop");
        view.BusStop.position = At(-10, 0, -10);
        Stall(view.SeedShop, new Color(0.2f, 0.55f, 0.25f));
        Stall(view.Mart, new Color(0.8f, 0.25f, 0.2f));
        for (int i = 0; i < 4; i++)
            Shape(PrimitiveType.Capsule, "Sack", view.SeedShop.position + new Vector3(-0.2f, 1.35f, -1.05f + i * 0.7f),
                  new Vector3(0.5f, 0.28f, 0.5f), new Color(0.75f, 0.62f, 0.4f), view.SeedShop, false);
        // One ball for every item on the Mart shelf, so you can watch the stock go down.
        for (int i = 0; i < view.Shelf.Length; i++)
        {
            Vector3 at = view.Mart.position + new Vector3(-0.6f + (i % 3) * 0.4f, 1.22f, -1.15f + (i / 3) * 0.25f);
            view.Shelf[i] = Shape(PrimitiveType.Sphere, "Goods", at, new Vector3(0.28f, 0.28f, 0.24f), Color.white, view.Mart, false);
            view.Shelf[i].gameObject.SetActive(false);
        }
        Vector3 bus = view.BusStop.position;
        Box("Sign post", bus + Vector3.up, new Vector3(0.15f, 2, 0.15f), Wood, view.BusStop);
        Box("Sign", bus + new Vector3(0, 2.1f, 0), new Vector3(1.6f, 0.7f, 0.1f), new Color(0.15f, 0.35f, 0.7f), view.BusStop, false);
        Box("Bench", bus + new Vector3(0, 0.45f, 0.8f), new Vector3(1.8f, 0.15f, 0.5f), Wood, view.BusStop);

        // Region specials.
        if (t == RegionType.Terai) BuildWaterways(o, water);
        if (t == RegionType.Himal)
        {
            Color[] flags = { new Color(0.2f, 0.35f, 0.9f), Color.white, new Color(0.85f, 0.15f, 0.15f), Color.green, Color.yellow };
            Transform pennants = Child(buildings, "Prayer flags");
            for (int i = 0; i < 25; i++)
                Box("Prayer flag", At(-8.4f + i * 0.7f, 2.6f - 0.3f * Mathf.Sin(i / 24f * 3.14f), 10),
                    new Vector3(0.5f, 0.5f, 0.05f), flags[i % 5], pennants, false);
            Box("Flag pole", At(-9, 1.5f, 10), new Vector3(0.15f, 3, 0.15f), Wood, pennants);
            Box("Flag pole", At(9, 1.5f, 10), new Vector3(0.15f, 3, 0.15f), Wood, pennants);
        }

        // Forest.
        System.Random rnd = new System.Random(100 + (int)t);
        if (t == RegionType.Terai)
            Forest(t, o, trees, false, 110, 1, (x, z, h) => Mathf.Sqrt(x * x + z * z) > 46f && Mathf.Abs(x - RiverX(z)) > 14f && Mathf.Abs(x + 24f) > 5f && RoadWeight(t, x, z) < 0.01f && Mathf.Abs(x - RoadX(t, z)) > 5f);
        else if (t == RegionType.Pahad)
            Forest(t, o, trees, false, 150, 2, (x, z, h) => Mathf.Sqrt(x * x + z * z) > 44f && h > FarmY + 2f && Mathf.Abs(x - RoadX(t, z)) > 5f);
        else
            Forest(t, o, trees, true, 110, 3, (x, z, h) => Mathf.Sqrt(x * x + z * z) > 44f && h < FarmY + 48f && Mathf.Abs(x - RoadX(t, z)) > 5f);

        // Grass clumps near the farm.
        float dry = t == RegionType.Himal ? 0.7f : t == RegionType.Pahad ? 0.2f : 0f;
        List<Part> blades = ModelMaker.Grass(7 + (int)t, 50f, 2600, dry,
                                             (x, z) => HeightAt(t, x, z),
                                             (x, z) => GrassOk(t, x, z));
        Transform grass = Built("Grass", blades, new Vector3(o.x, 0, o.z), 1f);
        grass.SetParent(trees, true);
        foreach (MeshRenderer mr in grass.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;

        if (proto != null) Kill(proto.gameObject);
        return view;
    }

    static bool GrassOk(RegionType t, float x, float z)
    {
        if (Mathf.Sqrt(x * x + z * z) > 50f) return false;
        if (Mathf.Abs(x) < 10f && z > -8.5f && z < 9.5f) return false;       // fields
        if (x > 9f && x < 17f && z > -13f && z < 3f) return false;           // shops
        if (x > 10f && x < 17f && z > 4f && z < 10f) return false;           // house
        if (x > -12f && x < -8f && z > -12f && z < -8f) return false;        // bus stop
        if (RoadWeight(t, x, z) > 0.3f) return false;
        if (t == RegionType.Terai && (Mathf.Abs(x - RiverX(z)) < 10f || Mathf.Abs(x + 24f) < 3f)) return false;
        return true;
    }

    static void Post(Transform parent, Vector3 at) { Box("Post", at, new Vector3(0.18f, 0.8f, 0.18f), Wood, parent); }

    static void Stall(Transform stall, Color cloth)
    {
        Vector3 at = stall.position;
        Box("Counter", at + new Vector3(-0.2f, 0.5f, 0), new Vector3(1.4f, 1.1f, 3f), Wood, stall);
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
                Box("Pole", at + new Vector3(x * 1f, 1.4f, z * 1.6f), new Vector3(0.14f, 2.8f, 0.14f), Wood, stall, false);
        for (int i = 0; i < 7; i++)   // striped roof
            Box("Awning", at + new Vector3(0, 2.85f, -1.5f + i * 0.5f), new Vector3(2.5f, 0.12f, 0.5f), i % 2 == 0 ? cloth : Color.white, stall, false);
    }

    // The first house is built from triangles; the others are copies of it (they share one mesh).
    static void House(Transform parent, RegionType t, Vector3 at, float yaw, float scale, ref Transform proto)
    {
        Transform house = Model("house", at, 5f * scale);
        if (house == null)
        {
            if (proto == null)
            {
                bool hills = t != RegionType.Terai;
                Color roof = hills ? new Color(0.36f, 0.37f, 0.4f) : new Color(0.62f, 0.17f, 0.13f);   // slate or tin
                proto = Built("House", ModelMaker.House(roof.r, roof.g, roof.b, hills), new Vector3(0, -500f, 0), 1f);
                BoxCollider box = proto.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0, 2.5f, 0);
                box.size = new Vector3(5.3f, 5f, 4.1f);
            }
            house = UnityEngine.Object.Instantiate(proto);
            house.name = "House";
            house.position = new Vector3(at.x, at.y - 0.2f, at.z);
            house.localScale = new Vector3(scale, scale, scale);
        }
        house.rotation = Quaternion.Euler(0, yaw, 0);
        house.SetParent(parent, true);
    }

    // River and a small irrigation canal, as flat blue boxes sitting in the carved channels.
    static void BuildWaterways(Vector3 o, Transform parent)
    {
        Material blue = new Material(Plain(new Color(0.16f, 0.4f, 0.5f)));
        if (blue.HasProperty("_Smoothness")) blue.SetFloat("_Smoothness", 0.92f);
        if (blue.HasProperty("_Glossiness")) blue.SetFloat("_Glossiness", 0.92f);

        for (float z = -150f; z < 150f; z += 5f)
        {
            float x0 = RiverX(z), x1 = RiverX(z + 5f);
            Transform seg = Box("River", new Vector3(o.x + (x0 + x1) / 2f, 3.6f, o.z + z + 2.5f), new Vector3(13.5f, 0.1f, 5.8f), Color.blue, parent, false);
            seg.rotation = Quaternion.Euler(0, Mathf.Atan2(x1 - x0, 5f) * Mathf.Rad2Deg, 0);
            seg.GetComponent<Renderer>().sharedMaterial = blue;
        }
        Transform canal = Box("Irrigation canal", new Vector3(o.x - 24f, FarmY - 0.5f, o.z), new Vector3(2.4f, 0.1f, 86f), Color.blue, parent, false);
        canal.GetComponent<Renderer>().sharedMaterial = blue;
    }

    // Many trees from three shapes, each turned and sized differently.
    static void Forest(RegionType t, Vector3 o, Transform parent, bool pines, int count, int seed, Func<float, float, float, bool> allow)
    {
        Transform[] protos = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            protos[i] = Built(pines ? "Pine" : "Tree", pines ? ModelMaker.Pine(i + 1) : ModelMaker.Tree(i + 1), new Vector3(0, -500f, 0), 1f);
            CapsuleCollider trunk = protos[i].gameObject.AddComponent<CapsuleCollider>();
            trunk.radius = 0.35f;
            trunk.height = 4f;
            trunk.center = new Vector3(0, 2f, 0);
            // Far away trees disappear, which saves a lot of work.
            LODGroup lod = protos[i].gameObject.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.012f, protos[i].GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
        }

        System.Random rnd = new System.Random(seed * 31);
        int placed = 0;
        for (int tries = 0; tries < count * 60 && placed < count; tries++)
        {
            float x = ((float)rnd.NextDouble() * 2f - 1f) * 140f, z = ((float)rnd.NextDouble() * 2f - 1f) * 140f;
            float h = HeightAt(t, x, z);
            if (!allow(x, z, h)) continue;
            float size = 0.8f + (float)rnd.NextDouble() * 0.7f;
            Transform tree = UnityEngine.Object.Instantiate(protos[rnd.Next(3)], new Vector3(o.x + x, h - 0.1f, o.z + z),
                                                            Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0), parent);
            tree.localScale = new Vector3(size, size, size);
            tree.name = pines ? "Pine" : "Tree";
            placed++;
        }
        foreach (Transform p in protos) Kill(p.gameObject);
    }
}
