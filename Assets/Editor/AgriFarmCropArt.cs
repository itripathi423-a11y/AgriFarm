using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Builds Assets/Resources/CropArtLibrary.asset from the Kenney Nature Kit and Food Kit models.
// Re-runnable: it only rewrites that one asset and its two materials.
public static class AgriFarmCropArt
{
    const string N = "Assets/ThirdParty/Kenney/NatureKit/";
    const string F = "Assets/ThirdParty/Kenney/FoodKit/";
    const string LibPath = "Assets/Resources/CropArtLibrary.asset";

    [MenuItem("AgriFarm/Crop Art/Rebuild crop art library")]
    static void Menu() { Debug.Log(Build()); }

    static GameObject M(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path + ".fbx");

    static float Height(GameObject g)
    {
        var i = (GameObject)Object.Instantiate(g); var rs = i.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); Object.DestroyImmediate(i);
        return Mathf.Max(0.01f, b.size.y);
    }
    static float Size(GameObject g)
    {
        var i = (GameObject)Object.Instantiate(g); var rs = i.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); Object.DestroyImmediate(i);
        return Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.y, b.size.z));
    }

    // stage model names (Nature Kit) and target heights in metres
    static CropArtEntry E(string crop, string[] st, float[] h, int plants = 9, string produce = null, float produceSize = 0.15f, int produceCount = 0, float produceHeight = 0.5f, Color? ripe = null, float ripeAmount = 0f, bool paddy = false)
    {
        var e = new CropArtEntry { crop = crop, plants = plants, ripeTint = ripe ?? Color.white, ripeAmount = ripeAmount, paddy = paddy, produceCount = produceCount, produceHeight = produceHeight };
        for (int i = 0; i < 4; i++)
        {
            var g = M(N + st[i]);
            if (g == null) { Debug.LogWarning("Crop art: missing " + st[i]); return null; }
            e.stages[i] = g; e.scales[i] = h[i] / Height(g);
        }
        if (produce != null) { var p = M(F + produce); if (p != null) { e.produce = p; e.produceScale = produceSize / Size(p); } }
        return e;
    }

    public static string Build()
    {
        var gold = new Color(0.93f, 0.76f, 0.3f);
        var list = new List<CropArtEntry>
        {
            E("Rice",        new[]{"crops_wheatStageA","crops_wheatStageA","crops_wheatStageB","crops_wheatStageB"}, new[]{0.18f,0.5f,0.85f,1.0f}, ripe: new Color(0.88f,0.78f,0.35f), ripeAmount: 0.75f, paddy: true),
            E("Wheat",       new[]{"crops_wheatStageA","crops_wheatStageA","crops_wheatStageB","crops_wheatStageB"}, new[]{0.18f,0.55f,0.9f,1.1f}, ripe: gold, ripeAmount: 0.85f),
            E("Barley",      new[]{"crops_wheatStageA","crops_wheatStageA","crops_wheatStageB","crops_wheatStageB"}, new[]{0.18f,0.5f,0.8f,0.95f}, ripe: new Color(0.86f,0.78f,0.5f), ripeAmount: 0.8f),
            E("Millet",      new[]{"crops_wheatStageA","crops_wheatStageA","crops_wheatStageB","crops_wheatStageB"}, new[]{0.18f,0.55f,0.95f,1.15f}, ripe: new Color(0.62f,0.33f,0.16f), ripeAmount: 0.7f),
            E("Maize",       new[]{"crops_cornStageA","crops_cornStageB","crops_cornStageC","crops_cornStageD"}, new[]{0.25f,0.8f,1.4f,1.75f}),
            E("Sugarcane",   new[]{"crops_bambooStageA","crops_bambooStageA","crops_bambooStageB","crops_bambooStageB"}, new[]{0.3f,1.0f,1.8f,2.2f}),
            E("Mustard",     new[]{"crops_leafsStageA","crops_leafsStageB","flower_yellowA","flower_yellowC"}, new[]{0.15f,0.4f,0.7f,0.9f}),
            E("Buckwheat",   new[]{"crops_leafsStageA","crops_leafsStageB","flower_purpleA","flower_purpleC"}, new[]{0.15f,0.4f,0.7f,0.85f}, ripe: new Color(0.95f,0.85f,0.88f), ripeAmount: 0.6f),
            E("Lentil",      new[]{"crops_leafsStageA","crops_leafsStageB","plant_bushSmall","plant_bushSmall"}, new[]{0.12f,0.3f,0.42f,0.45f}, ripe: new Color(0.7f,0.6f,0.3f), ripeAmount: 0.45f),
            E("Soybean",     new[]{"crops_leafsStageA","crops_leafsStageB","plant_bushSmall","plant_bushSmall"}, new[]{0.12f,0.32f,0.5f,0.55f}, ripe: new Color(0.78f,0.75f,0.35f), ripeAmount: 0.55f),
            E("Tomato",      new[]{"crops_leafsStageA","crops_leafsStageB","plant_bushSmall","plant_bushSmall"}, new[]{0.12f,0.35f,0.55f,0.6f}, produce: "tomato", produceSize: 0.13f, produceCount: 3, produceHeight: 0.4f),
            E("Potato",      new[]{"crops_leafsStageA","crops_leafsStageB","plant_bushSmall","crop_turnip"}, new[]{0.12f,0.3f,0.45f,0.35f}, ripe: new Color(0.62f,0.5f,0.3f), ripeAmount: 0.5f),
            E("Ginger",      new[]{"crops_leafsStageA","crops_leafsStageB","plant_flatTall","plant_flatTall"}, new[]{0.12f,0.35f,0.7f,0.85f}, ripe: new Color(0.7f,0.65f,0.3f), ripeAmount: 0.3f),
            E("Cauliflower", new[]{"crops_leafsStageA","crops_leafsStageB","crops_leafsStageB","crops_leafsStageB"}, new[]{0.12f,0.3f,0.42f,0.45f}, produce: "cauliflower", produceSize: 0.32f, produceCount: 1, produceHeight: 0.18f),
            E("Apple",       new[]{"plant_bushSmall","plant_bush","tree_small","tree_small"}, new[]{0.35f,0.8f,1.5f,1.7f}, plants: 4, produce: "apple", produceSize: 0.14f, produceCount: 5, produceHeight: 1.1f),
        };
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        var lib = AssetDatabase.LoadAssetAtPath<CropArtLibrary>(LibPath);
        if (lib == null) { lib = ScriptableObject.CreateInstance<CropArtLibrary>(); AssetDatabase.CreateAsset(lib, LibPath); }
        lib.crops = list.Where(e => e != null).ToArray();
        lib.paddyWater = Mat("Assets/Art/Crops/PaddyWater.mat", new Color(0.35f, 0.5f, 0.55f, 0.55f), true, 0.92f);
        lib.furrow = Mat("Assets/Art/Crops/Furrow.mat", new Color(0.4f, 0.28f, 0.16f), false, 0.05f);
        EditorUtility.SetDirty(lib); AssetDatabase.SaveAssets();
        return $"Crop art library: {lib.crops.Length}/15 crops at {LibPath}";
    }

    static Material Mat(string path, Color c, bool transparent, float smooth)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art/Crops")) AssetDatabase.CreateFolder("Assets/Art", "Crops");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
        if (transparent)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
        }
        EditorUtility.SetDirty(m); return m;
    }
}
