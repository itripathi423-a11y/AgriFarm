using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Task 7: puts the stylized water material on the scene's river and canal boxes (/Environment/Water).
// The original material of every renderer is written to Assets/Art/Water/original_water_materials.txt,
// and "Restore original water" puts it back.
public static class AgriFarmWater
{
    const string MatPath = "Assets/Art/Water/StylizedWater.mat";
    const string LogPath = "Assets/Art/Water/original_water_materials.txt";

    public static Material Material()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (m == null) { m = new Material(Shader.Find("AgriFarm/Stylized Water")); AssetDatabase.CreateAsset(m, MatPath); }
        m.enableInstancing = true;
        var lib = AssetDatabase.LoadAssetAtPath<WeatherFXAssets>("Assets/Resources/WeatherFXAssets.asset");
        if (lib != null) { lib.water = m; EditorUtility.SetDirty(lib); }
        AssetDatabase.SaveAssets();
        return m;
    }

    [MenuItem("AgriFarm/Water/Apply stylized water")]
    static void Menu() { Debug.Log(Apply()); }

    public static string Apply()
    {
        var m = Material();
        var water = GameObject.Find("/Environment/Water");
        if (water == null) return "No /Environment/Water in the open scene.";
        var log = new List<string>(); int n = 0;
        if (File.Exists(LogPath)) log.AddRange(File.ReadAllLines(LogPath));
        foreach (var r in water.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.sharedMaterial == m) continue;
            string path = AnimationUtility.CalculateTransformPath(r.transform, null);
            log.Add(path + "\t" + (r.sharedMaterial != null ? AssetDatabase.GetAssetPath(r.sharedMaterial) + "|" + r.sharedMaterial.name : ""));
            Undo.RecordObject(r, "Stylized water");
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            n++;
        }
        File.WriteAllLines(LogPath, log);
        AssetDatabase.ImportAsset(LogPath);
        EditorSceneManager.MarkSceneDirty(water.scene);
        return $"Stylized water on {n} water renderers (originals logged in {LogPath}).";
    }

    [MenuItem("AgriFarm/Water/Restore original water")]
    static void Restore()
    {
        if (!File.Exists(LogPath)) { Debug.Log("Nothing to restore."); return; }
        int n = 0;
        foreach (var line in File.ReadAllLines(LogPath))
        {
            var parts = line.Split('\t'); if (parts.Length < 2 || parts[1] == "") continue;
            var go = GameObject.Find("/" + parts[0]); if (go == null) continue;
            var ap = parts[1].Split('|');
            Material orig = null;
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(ap[0])) if (o is Material mm && mm.name == ap[1]) orig = mm;
            if (orig == null) continue;
            var r = go.GetComponent<MeshRenderer>(); Undo.RecordObject(r, "Restore water"); r.sharedMaterial = orig; n++;
        }
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"Restored {n} water renderers.");
    }
}
