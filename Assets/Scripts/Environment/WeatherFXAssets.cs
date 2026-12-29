using UnityEngine;

// Task 6: the materials and models the weather effects use. Lives at Assets/Resources/WeatherFXAssets.asset
// (built by Editor/AgriFarmWeatherFX.cs) so they are included in builds.
public class WeatherFXAssets : ScriptableObject
{
    public Material rain;        // stretched streak, particles
    public Material dot;         // soft dot: splashes, snow, dust
    public Material clouds;      // unlit transparent, tiling cloud texture
    public Material puddle;      // dark, very smooth, transparent
    public Material floodWater;  // muddy transparent water
    public Material frost;       // white transparent
    public GameObject[] debris;  // rocks for landslide piles
    public Material water;       // Task 7: stylized water (AgriFarm/Stylized Water) for rivers, canals, drains
}
