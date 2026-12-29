using UnityEngine;

// Task 12: models used by the new gameplay (animals, villager, pen fence). Resources/ExtrasAssets.asset,
// built by Editor/AgriFarmExtras.cs. If missing, the new systems still work, drawn with simple shapes.
public class ExtrasAssets : ScriptableObject
{
    public GameObject[] animals = new GameObject[3];   // Terai, Pahad, Himal
    public Material[] animalMats = new Material[3];    // optional tint (buffalo, -, yak)
    public float[] animalHeights = { 1.5f, 0.9f, 1.55f };
    public GameObject villager;                        // the animated farmer model, re-skinned
    public GameObject villagerTerai;                   // optional realistic villager for Terai only (Realistic Terai tool)
    public Texture2D[] villagerSkins = new Texture2D[3];
    public GameObject fence;
}
