using UnityEngine;

// Task 5: which model each crop shows at each growth stage. Pure visuals: FarmRules is untouched.
// Lives at Assets/Resources/CropArtLibrary.asset (built by Editor/AgriFarmCropArt.cs).
// If the asset is missing, AgriFarmGame.PlantModel falls back to its original primitive plants.
[System.Serializable]
public class CropArtEntry
{
    public string crop;
    [Tooltip("Seed, Growing, Mature, Ready")] public GameObject[] stages = new GameObject[4];
    [Tooltip("Uniform scale per stage, so the model reaches its target height")] public float[] scales = new float[4];
    public int plants = 9;                       // 9 = 3x3, 4 = 2x2, 1 = one in the middle
    public GameObject produce;                   // optional fruit/head shown when Ready (and smaller when Mature)
    public float produceScale = 1f;
    public int produceCount = 0;
    public float produceHeight = 0.5f;           // metres above the plant's foot
    public Color ripeTint = Color.white;         // leaves turn this colour as the crop ripens (grain goes gold)
    [Range(0, 1)] public float ripeAmount = 0f;
    public bool paddy;                           // shows standing water on the plot
}

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]   // Task 11: these statics are caches/constants, safe to keep
public class CropArtLibrary : ScriptableObject
{
    public CropArtEntry[] crops = new CropArtEntry[0];
    public Material paddyWater;
    public Material furrow;

    static CropArtLibrary cached;
    static bool looked;

    public static CropArtLibrary Get()
    {
        if (!looked) { cached = Resources.Load<CropArtLibrary>("CropArtLibrary"); looked = true; }
        return cached;
    }

    public CropArtEntry Find(string crop)
    {
        foreach (var c in crops) if (c != null && c.crop == crop && c.stages != null && c.stages.Length == 4 && c.stages[0] != null) return c;
        return null;
    }
}
