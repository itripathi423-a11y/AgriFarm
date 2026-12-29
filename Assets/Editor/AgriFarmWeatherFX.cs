using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the textures, materials and Resources/WeatherFXAssets.asset used by WeatherFX. Re-runnable.
public static class AgriFarmWeatherFX
{
    const string Dir = "Assets/Art/Weather";

    [MenuItem("AgriFarm/Weather/Rebuild weather effect assets")]
    static void Menu() { Debug.Log(Build()); }

    public static string Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Art")) AssetDatabase.CreateFolder("Assets", "Art");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Art", "Weather");
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");

        var dot = Tex("SoftDot", 64, (x, y) => { float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f; float a = Mathf.Clamp01(1f - d); return new Color(1, 1, 1, a * a); });
        var streak = Tex("RainStreak", 64, (x, y) => { float a = Mathf.Clamp01(1f - Mathf.Abs(x - 0.5f) * 4f) * Mathf.Sin(y * Mathf.PI); return new Color(1, 1, 1, a); });
        var cloud = Tex("Clouds", 256, (x, y) =>
        {
            float n = 0f, amp = 0.5f, f = 4f;
            for (int o = 0; o < 5; o++) { n += amp * Tile(x, y, f, o); amp *= 0.5f; f *= 2f; }
            float a = Mathf.SmoothStep(0.42f, 0.72f, n);
            return new Color(1, 1, 1, a);
        }, true);

        var lib = AssetDatabase.LoadAssetAtPath<WeatherFXAssets>("Assets/Resources/WeatherFXAssets.asset");
        if (lib == null) { lib = ScriptableObject.CreateInstance<WeatherFXAssets>(); AssetDatabase.CreateAsset(lib, "Assets/Resources/WeatherFXAssets.asset"); }
        lib.rain = Particle("Rain", streak, new Color(1, 1, 1, 0.7f));
        lib.dot = Particle("Dot", dot, Color.white);
        lib.clouds = Unlit("Clouds", cloud, Color.white, new Vector2(3, 3));
        lib.frost = Unlit("Frost", dot, new Color(0.92f, 0.96f, 1f, 0.5f), Vector2.one, null);
        lib.puddle = Lit("Puddle", new Color(0.13f, 0.15f, 0.17f, 0.65f), 0.95f);
        lib.floodWater = Lit("FloodWater", new Color(0.4f, 0.34f, 0.22f, 0.78f), 0.85f);
        lib.debris = new[]
        {
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/stone_largeA.fbx"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/stone_largeC.fbx"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/rock_smallC.fbx"),
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Kenney/NatureKit/stone_smallE.fbx"),
        };
        // the frost uses a plain white texture so the whole quad is covered
        lib.frost.SetTexture("_BaseMap", Texture2D.whiteTexture);
        EditorUtility.SetDirty(lib); AssetDatabase.SaveAssets();
        return "Weather FX assets built in " + Dir + " and Assets/Resources/WeatherFXAssets.asset";
    }

    // tileable value noise
    static float Tile(float x, float y, float f, int o)
    {
        float px = x * f, py = y * f; int x0 = Mathf.FloorToInt(px), y0 = Mathf.FloorToInt(py);
        float fx = px - x0, fy = py - y0; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        int p = (int)f;
        float H(int i, int j) { i = ((i % p) + p) % p; j = ((j % p) + p) % p; uint h = (uint)(i * 374761393 + j * 668265263 + o * 2147483647); h = (h ^ (h >> 13)) * 1274126177; return (h & 0xffff) / 65535f; }
        return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
    }

    static Texture2D Tex(string name, int size, System.Func<float, float, Color> f, bool repeat = false)
    {
        string path = Dir + "/" + name + ".png";
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) t.SetPixel(x, y, f(x / (float)size, y / (float)size));
        File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.alphaIsTransparency = true; ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.sRGBTexture = true;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Get(string name, string shader)
    {
        string path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        else m.shader = Shader.Find(shader);
        return m;
    }

    static void Transparent(Material m)
    {
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_ZWrite", 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
    }

    static Material Particle(string name, Texture2D tex, Color c)
    {
        var m = Get(name, "Universal Render Pipeline/Particles/Unlit");
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); Transparent(m);
        EditorUtility.SetDirty(m); return m;
    }

    static Material Unlit(string name, Texture2D tex, Color c, Vector2 tiling, object _ = null)
    {
        var m = Get(name, "Universal Render Pipeline/Unlit");
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); m.mainTextureScale = tiling; m.SetFloat("_Cull", 0); Transparent(m);
        m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
    }

    static Material Lit(string name, Color c, float smooth)
    {
        var m = Get(name, "Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); Transparent(m);
        m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
    }
}
