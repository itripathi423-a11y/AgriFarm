using UnityEngine;
using UnityEngine.Audio;

// Task 9: which sound files the game uses (Kenney CC0 packs in Assets/ThirdParty/Kenney/Audio).
// Built by Editor/AgriFarmAudio.cs at Assets/Resources/AgriAudioLibrary.asset.
public class AgriAudioLibrary : ScriptableObject
{
    public AudioMixer mixer;
    public AudioMixerGroup uiGroup, sfxGroup, ambienceGroup;
    public AudioClip[] stepGrass, stepSnow, stepStone;
    public AudioClip[] coins, buy, plant, dig, landslide;
    public AudioClip[] click, confirm, error;
    public AudioClip open, close;
}
