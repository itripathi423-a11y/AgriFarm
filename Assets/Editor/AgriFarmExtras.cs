using UnityEditor;
using UnityEngine;

// Task 12: builds Assets/Resources/ExtrasAssets.asset (animal, villager and fence models for the new gameplay).
public static class AgriFarmExtras
{
    [MenuItem("AgriFarm/Gameplay/Rebuild extras assets")]
    static void Menu() { Debug.Log(Build()); }

    static T L<T>(string p) where T : Object { return AssetDatabase.LoadAssetAtPath<T>(p); }

    public static string Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        const string path = "Assets/Resources/ExtrasAssets.asset";
        var a = L<ExtrasAssets>(path);
        if (a == null) { a = ScriptableObject.CreateInstance<ExtrasAssets>(); AssetDatabase.CreateAsset(a, path); }
        const string pets = "Assets/ThirdParty/Kenney/CubePets/";
        a.animals = new[] { L<GameObject>(pets + "animal-cow.fbx"), L<GameObject>(pets + "animal-deer.fbx"), L<GameObject>(pets + "animal-cow.fbx") };
        a.animalMats = new[] { L<Material>("Assets/Art/Regional/Animal_Buffalo.mat"), null, L<Material>("Assets/Art/Regional/Animal_Yak.mat") };
        a.animalHeights = new[] { 1.5f, 0.9f, 1.55f };
        a.villager = L<GameObject>("Assets/Prefabs/Characters/FarmerModel.prefab");
        const string skins = "Assets/ThirdParty/Kenney/AnimatedCharacters/Skins/";
        a.villagerSkins = new[] { L<Texture2D>(skins + "skater-feminine.png"), L<Texture2D>(skins + "skater-masculine.png"), L<Texture2D>(skins + "criminal-masculine.png") };
        a.fence = L<GameObject>("Assets/ThirdParty/Kenney/NatureKit/fence_simple.fbx");
        EditorUtility.SetDirty(a); AssetDatabase.SaveAssets();
        return "Extras assets: animals " + (a.animals[0] != null) + "/" + (a.animals[1] != null) + ", villager " + (a.villager != null) + ", fence " + (a.fence != null);
    }
}
