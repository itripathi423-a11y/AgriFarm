using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// Task 9: sound for the farm. Kenney CC0 one-shots (footsteps, coins, UI) + procedural ambience loops
// (birds, insects, breeze, mountain wind, rain) so no large audio files are needed.
// Lives at Resources/AgriAudioLibrary. If it is missing, the game keeps its original synthesized tones.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]   // Task 11: these statics are caches/constants, safe to keep
public class AgriAudio : MonoBehaviour
{
    public static AgriAudio Instance { get; private set; }

    AgriAudioLibrary lib;
    AudioSource ui, sfx, steps, ambience, rainLoop, windLoop;
    AudioClip teraiLoop, pahadLoop, himalLoop, rainClip, windClip;
    RegionType? ambienceFor;
    Vector3 lastPos; float stepDistance; bool hasLast;
    float birdTimer = 2f;
    readonly System.Random rnd = new System.Random(7);

    // volumes 0..1 (set by the settings menu, saved in PlayerPrefs)
    public static float Master = 1f, Music = 0.8f, Effects = 1f;

    public static AgriAudio Create(GameObject host)
    {
        var l = Resources.Load<AgriAudioLibrary>("AgriAudioLibrary");
        if (l == null) return null;
        var a = host.AddComponent<AgriAudio>();
        a.Init(l);
        return a;
    }

    public static void LoadVolumes()
    {
        Master = PlayerPrefs.GetFloat("vol_master", 1f);
        Music = PlayerPrefs.GetFloat("vol_ambience", 0.8f);
        Effects = PlayerPrefs.GetFloat("vol_effects", 1f);
        AudioListener.volume = Master;
    }
    public static void SaveVolumes()
    {
        PlayerPrefs.SetFloat("vol_master", Master); PlayerPrefs.SetFloat("vol_ambience", Music); PlayerPrefs.SetFloat("vol_effects", Effects);
        AudioListener.volume = Master;
    }

    AudioSource Source(string name, AudioMixerGroup group, bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f; s.outputAudioMixerGroup = group;
        return s;
    }

    void Init(AgriAudioLibrary l)
    {
        Instance = this; lib = l;
        LoadVolumes();
        ui = Source("UI", l.uiGroup, false);
        sfx = Source("SFX", l.sfxGroup, false);
        steps = Source("Steps", l.sfxGroup, false);
        ambience = Source("Ambience", l.ambienceGroup, true);
        rainLoop = Source("Rain", l.ambienceGroup, true);
        windLoop = Source("Wind", l.ambienceGroup, true);

        teraiLoop = Bed("Terai bed", 11, 0.012f, 0.22f, true);   // warm hum of insects
        pahadLoop = Bed("Pahad bed", 12, 0.02f, 0.12f, false);
        himalLoop = Bed("Himal bed", 13, 0.006f, 0.05f, false);
        rainClip = Noise("Rain loop", 21, 4f, 0.45f, 0.6f);
        windClip = Noise("Wind loop", 22, 6f, 0.02f, 0.9f);
        rainLoop.clip = rainClip; rainLoop.volume = 0f; rainLoop.Play();
        windLoop.clip = windClip; windLoop.volume = 0f; windLoop.Play();
    }

    // ---------- one-shots used by the game ----------
    public AudioClip Coin => Pick(lib.coins);
    public AudioClip Pop => Pick(lib.plant);
    public AudioClip Buy => Pick(lib.buy);
    public void Click() { Play(ui, Pick(lib.click), 0.6f); }
    public void Error() { Play(ui, Pick(lib.error), 0.7f); }
    public void Confirm() { Play(ui, Pick(lib.confirm), 0.7f); }
    public void Open() { Play(ui, lib.open, 0.6f); }
    public void Close() { Play(ui, lib.close, 0.6f); }
    public void Dig() { Play(sfx, Pick(lib.dig), 0.8f); }
    public void Rumble() { Play(sfx, Pick(lib.landslide), 1f); }
    public void PlaySfx(AudioClip c, float v = 1f) { Play(sfx, c, v); }

    void Play(AudioSource s, AudioClip c, float v)
    {
        if (c == null) return;
        s.pitch = 0.94f + (float)rnd.NextDouble() * 0.12f;
        s.PlayOneShot(c, v * Effects);
    }
    AudioClip Pick(AudioClip[] list) { return list == null || list.Length == 0 ? null : list[rnd.Next(list.Length)]; }

    // ---------- every frame ----------
    public void Drive(Vector3 player, RegionType region, bool raining, bool snowing, bool night, bool playing)
    {
        float dt = Time.deltaTime;
        // region bed
        if (ambienceFor != region)
        {
            ambienceFor = region;
            ambience.clip = region == RegionType.Terai ? teraiLoop : region == RegionType.Pahad ? pahadLoop : himalLoop;
            ambience.Play();
        }
        float bed = playing ? (region == RegionType.Himal ? 0.35f : 0.5f) : 0.2f;
        ambience.volume = Mathf.MoveTowards(ambience.volume, bed * Music * (raining ? 0.5f : 1f), dt * 0.5f);
        rainLoop.volume = Mathf.MoveTowards(rainLoop.volume, raining && !snowing ? 0.55f * Music : 0f, dt * 0.3f);
        float wind = region == RegionType.Himal ? 0.5f : snowing ? 0.4f : raining ? 0.25f : 0.08f;
        windLoop.volume = Mathf.MoveTowards(windLoop.volume, wind * Music, dt * 0.3f);
        windLoop.pitch = 0.9f + Mathf.PerlinNoise(Time.time * 0.1f, 3f) * 0.25f;

        // birds (day) or crickets (night), not in rain
        if (playing && !raining)
        {
            birdTimer -= dt;
            if (birdTimer <= 0f)
            {
                birdTimer = region == RegionType.Himal ? 9f + (float)rnd.NextDouble() * 10f : 2.5f + (float)rnd.NextDouble() * 5f;
                var c = night ? Cricket(rnd.Next()) : Bird(rnd.Next(), region);
                ambience.PlayOneShot(c, (night ? 0.18f : 0.28f) * Music);
            }
        }

        // footsteps from real movement
        if (!hasLast) { lastPos = player; hasLast = true; }
        Vector3 d = player - lastPos; d.y = 0; lastPos = player;
        float moved = d.magnitude;
        if (moved > 5f || !playing) { stepDistance = 0f; return; }   // teleport or menu
        float speed = moved / Mathf.Max(dt, 0.0001f);
        stepDistance += moved;
        float stride = speed > 6f ? 1.55f : 1.05f;
        if (speed > 0.6f && stepDistance >= stride)
        {
            stepDistance = 0f;
            var set = snowing || region == RegionType.Himal && night ? lib.stepSnow : lib.stepGrass;
            steps.pitch = 0.9f + (float)rnd.NextDouble() * 0.2f;
            var c = Pick(set); if (c != null) steps.PlayOneShot(c, (speed > 6f ? 0.55f : 0.4f) * Effects);
        }
    }

    // ---------- procedural ambience ----------
    const int Rate = 22050;

    static AudioClip Make(string name, float[] data)
    {
        var c = AudioClip.Create(name, data.Length, 1, Rate, false); c.SetData(data, 0); return c;
    }

    // looping filtered noise; 'low' = low-pass amount (0..1, small = darker), gusts = slow swell depth
    static AudioClip Noise(string name, int seed, float seconds, float low, float gusts)
    {
        int n = (int)(Rate * seconds); var d = new float[n]; var r = new System.Random(seed);
        float a = 0, b = 0;
        for (int i = 0; i < n; i++)
        {
            float w = (float)r.NextDouble() * 2 - 1;
            a += (w - a) * low; b += (a - b) * low;
            float t = i / (float)n;
            float swell = 1f - gusts * 0.5f * (1f + Mathf.Sin(t * Mathf.PI * 2f * 2f) * Mathf.Sin(t * Mathf.PI * 2f * 3f));
            d[i] = (low > 0.2f ? a * 0.6f + w * 0.08f : b * 6f) * swell;
        }
        Seam(d);
        return Make(name, d);
    }

    // quiet bed: soft noise, plus an insect hum in Terai
    static AudioClip Bed(string name, int seed, float low, float level, bool insects)
    {
        int n = Rate * 8; var d = new float[n]; var r = new System.Random(seed);
        float a = 0, b = 0;
        for (int i = 0; i < n; i++)
        {
            float w = (float)r.NextDouble() * 2 - 1;
            a += (w - a) * low; b += (a - b) * low;
            float t = i / (float)Rate;
            float v = b * 8f * level * 4f;
            if (insects)
            {
                float pulse = Mathf.Clamp01(Mathf.Sin(t * 2f * Mathf.PI * 22f) * 4f) * (0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * 0.5f));
                v += Mathf.Sin(t * 2f * Mathf.PI * 4200f) * 0.03f * pulse;
            }
            d[i] = v;
        }
        Seam(d);
        return Make(name, d);
    }

    static void Seam(float[] d)
    {
        int f = Rate / 4;   // crossfade the ends so the loop has no click
        for (int i = 0; i < f; i++) { float k = i / (float)f; float x = d[i] * k + d[d.Length - f + i] * (1 - k); d[i] = x; }
        System.Array.Resize(ref d, d.Length);
    }

    static AudioClip Bird(int seed, RegionType region)
    {
        var r = new System.Random(seed);
        int notes = 2 + r.Next(4); float baseF = region == RegionType.Terai ? 2600f : 3200f;
        float len = 0.09f + (float)r.NextDouble() * 0.06f, gap = 0.05f;
        int n = (int)(Rate * notes * (len + gap)); var d = new float[n];
        for (int k = 0; k < notes; k++)
        {
            float f0 = baseF + (float)r.NextDouble() * 1400f, f1 = f0 + ((float)r.NextDouble() * 2 - 1) * 900f;
            int start = (int)(k * (len + gap) * Rate), len2 = (int)(len * Rate); float ph = 0;
            for (int i = 0; i < len2 && start + i < n; i++)
            {
                float t = i / (float)len2; float f = Mathf.Lerp(f0, f1, t);
                ph += 2f * Mathf.PI * f / Rate;
                d[start + i] = Mathf.Sin(ph) * Mathf.Sin(t * Mathf.PI) * 0.5f;
            }
        }
        return Make("bird", d);
    }

    static AudioClip Cricket(int seed)
    {
        var r = new System.Random(seed); int chirps = 3 + r.Next(3);
        int n = (int)(Rate * chirps * 0.11f); var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate; float local = (t % 0.11f) / 0.06f;
            float env = local < 1f ? Mathf.Sin(local * Mathf.PI) : 0f;
            d[i] = Mathf.Sin(2f * Mathf.PI * 4800f * t) * env * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 60f * t)) * 0.4f;
        }
        return Make("cricket", d);
    }
}
