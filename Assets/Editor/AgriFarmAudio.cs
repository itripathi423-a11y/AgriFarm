using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

// Task 9: builds Assets/Resources/AgriAudioLibrary.asset. The mixer (Assets/Audio/AgriFarmMixer.mixer, groups
// UI / SFX / Ambience) is made once with Unity's own "Create > Audio Mixer" code path; if that is not available
// the library simply has no groups and sounds go straight to the listener.
public static class AgriFarmAudio
{
    const string A = "Assets/ThirdParty/Kenney/Audio/";

    [MenuItem("AgriFarm/Audio/Rebuild audio library")]
    static void Menu() { Debug.Log(Build()); }

    static AudioClip[] Clips(string folder, string prefix)
    {
        return AssetDatabase.FindAssets("t:AudioClip", new[] { A + folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileName(p).StartsWith(prefix))
            .OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
    }

    public static string Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        const string path = "Assets/Resources/AgriAudioLibrary.asset";
        var lib = AssetDatabase.LoadAssetAtPath<AgriAudioLibrary>(path);
        if (lib == null) { lib = ScriptableObject.CreateInstance<AgriAudioLibrary>(); AssetDatabase.CreateAsset(lib, path); }

        // small one-shots: decompress on load, mono is fine
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { A }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            var imp = (AudioImporter)AssetImporter.GetAtPath(p);
            var s = imp.defaultSampleSettings;
            if (!imp.forceToMono || s.loadType != AudioClipLoadType.DecompressOnLoad)
            {
                imp.forceToMono = true; s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.6f;
                imp.defaultSampleSettings = s; imp.SaveAndReimport();
            }
        }

        lib.stepGrass = Clips("ImpactSounds", "footstep_grass");
        lib.stepSnow = Clips("ImpactSounds", "footstep_snow");
        lib.stepStone = Clips("ImpactSounds", "footstep_concrete");
        lib.dig = Clips("ImpactSounds", "impactSoft_medium");
        lib.landslide = Clips("ImpactSounds", "impactMining");
        lib.coins = Clips("RPGAudio", "handleCoins");
        lib.buy = Clips("RPGAudio", "cloth");
        lib.plant = Clips("InterfaceSounds", "pluck");
        lib.click = Clips("InterfaceSounds", "click");
        lib.confirm = Clips("InterfaceSounds", "confirmation");
        lib.error = Clips("InterfaceSounds", "error");
        lib.open = Clips("InterfaceSounds", "open").FirstOrDefault();
        lib.close = Clips("InterfaceSounds", "close").FirstOrDefault();

        lib.mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Audio/AgriFarmMixer.mixer");
        if (lib.mixer != null)
        {
            var groups = lib.mixer.FindMatchingGroups("");
            lib.uiGroup = groups.FirstOrDefault(g => g.name == "UI");
            lib.sfxGroup = groups.FirstOrDefault(g => g.name == "SFX");
            lib.ambienceGroup = groups.FirstOrDefault(g => g.name == "Ambience");
        }
        EditorUtility.SetDirty(lib); AssetDatabase.SaveAssets();
        return $"Audio library: {lib.stepGrass.Length} grass steps, {lib.stepSnow.Length} snow steps, {lib.coins.Length} coin, {lib.click.Length} click, mixer={(lib.mixer != null ? lib.mixer.name : "none")}, groups={(lib.uiGroup != null)}/{(lib.sfxGroup != null)}/{(lib.ambienceGroup != null)}";
    }
}
