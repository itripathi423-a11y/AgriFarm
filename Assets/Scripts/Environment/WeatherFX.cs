using System.Collections.Generic;
using UnityEngine;

// Task 6: visible weather. Purely visual: it reads the game state that AgriFarmGame passes in and never changes it.
// Created at runtime by AgriFarmGame (WeatherFX.Create); if Resources/WeatherFXAssets is missing the old cube rain is used.
public class WeatherFX : MonoBehaviour
{
    WeatherFXAssets a;
    ParticleSystem rain, splash, snow, dust;
    WindZone wind;
    Transform clouds;
    Light flash;
    AudioSource thunder;
    readonly List<AudioClip> thunderClips = new List<AudioClip>();
    Transform flood, frost;
    readonly List<Transform> puddles = new List<Transform>();
    readonly List<float> puddleSizes = new List<float>();
    readonly Dictionary<int, GameObject> debris = new Dictionary<int, GameObject>();
    RegionView placedFor;
    MaterialPropertyBlock block;

    float wet, frostAmount, surge, cover = 0.3f, nextFlash = 8f, flashLeft, thunderAt = -1f;
    float cloudOffsetX, cloudOffsetZ;
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    public static WeatherFX Create(GameObject host)
    {
        var assets = Resources.Load<WeatherFXAssets>("WeatherFXAssets");
        if (assets == null || assets.rain == null) return null;
        var fx = host.AddComponent<WeatherFX>();
        fx.Init(assets);
        return fx;
    }

    void Init(WeatherFXAssets assets)
    {
        a = assets;
        block = new MaterialPropertyBlock();
        var root = new GameObject("Weather FX").transform;

        wind = new GameObject("Wind").AddComponent<WindZone>();
        wind.transform.SetParent(root, false);
        wind.mode = WindZoneMode.Directional;
        wind.transform.rotation = Quaternion.Euler(0, 60, 0);

        rain = MakeRain(root);
        snow = MakeSnow(root);
        dust = MakeDust(root);

        var c = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(c.GetComponent<Collider>());
        c.name = "Clouds";
        clouds = c.transform; clouds.SetParent(root, false);
        clouds.rotation = Quaternion.Euler(-90, 0, 0);
        clouds.localScale = new Vector3(1400, 1400, 1);
        var cr = c.GetComponent<MeshRenderer>(); cr.sharedMaterial = a.clouds;
        cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; cr.receiveShadows = false;

        flash = new GameObject("Lightning").AddComponent<Light>();
        flash.transform.SetParent(root, false);
        flash.type = LightType.Directional; flash.shadows = LightShadows.None; flash.color = new Color(0.85f, 0.9f, 1f);
        flash.transform.rotation = Quaternion.Euler(70, 20, 0); flash.intensity = 0f; flash.enabled = false;

        thunder = root.gameObject.AddComponent<AudioSource>();
        thunder.playOnAwake = false; thunder.spatialBlend = 0f; thunder.volume = 0.8f;
        for (int i = 0; i < 3; i++) thunderClips.Add(MakeThunder(1000 + i * 77, 2.2f + i * 0.6f));
    }

    // ---------------- per frame ----------------

    public void Drive(bool raining, bool snowing, Vector3 player, RegionFarm here, RegionView view, Climate climate, bool inMenu)
    {
        float dt = Time.deltaTime;
        bool rainNow = raining && !snowing, snowNow = raining && snowing;
        bool windy = here != null && here.Type == RegionType.Himal;

        // Particles follow the player; they simulate in world space, so moving does not drag the drops.
        rain.transform.position = player + new Vector3(0, 18, 0);
        snow.transform.position = player + new Vector3(0, 14, 0);
        SetRate(rain, rainNow ? 2600f : 0f);
        SetRate(snow, snowNow ? 700f : 0f);
        wind.windMain = windy ? 2.2f : rainNow ? 1.2f : 0.4f;
        wind.windTurbulence = windy ? 1.2f : 0.4f;

        // Cloud layer: thin when sunny, thick and dark in rain.
        float target = climate == null ? 0.3f : climate.Weather == Weather.Rain ? 0.92f : climate.Weather == Weather.Cloudy ? 0.68f : 0.28f;
        cover = Mathf.MoveTowards(cover, target, dt * 0.15f);
        clouds.position = new Vector3(Mathf.Round(player.x / 50f) * 50f, player.y + 165f, Mathf.Round(player.z / 50f) * 50f);
        cloudOffsetX += dt * 0.0016f; cloudOffsetZ += dt * 0.0009f;
        a.clouds.mainTextureOffset = new Vector2(cloudOffsetX + clouds.position.x / 1400f, cloudOffsetZ + clouds.position.z / 1400f);
        float shade = Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(0.6f, 0.95f, cover));
        block.Clear(); block.SetColor(BaseColorId, new Color(shade, shade, shade * 1.04f, cover));
        clouds.GetComponent<Renderer>().SetPropertyBlock(block);

        // Wet ground: puddles grow while it rains and dry slowly after.
        wet = Mathf.Clamp01(wet + (rainNow ? 0.05f : -0.012f) * dt);
        if (view != null && view != placedFor) PlaceForRegion(view);
        for (int i = 0; i < puddles.Count; i++)
        {
            float s = puddleSizes[i] * Mathf.Lerp(0.3f, 1f, wet);
            puddles[i].localScale = new Vector3(s, 0.01f, s);
            if (puddles[i].gameObject.activeSelf != wet > 0.05f) puddles[i].gameObject.SetActive(wet > 0.05f);
        }

        Lightning(rainNow && !inMenu, dt);
        Flood(here, view, dt);
        Debris(here, view);
        Frost(here, view, climate, dt);
    }

    public void Disaster(RegionType type)
    {
        if (type == RegionType.Terai) surge = 1f;
        if (type == RegionType.Pahad) { dust.transform.position = placedFor != null ? placedFor.Spawn.position + new Vector3(2, 1, 9) : transform.position; dust.Emit(160); }
        if (type == RegionType.Himal) { frostAmount = 1f; SetRate(snow, 900f); }
    }

    // ---------------- pieces ----------------

    static void SetRate(ParticleSystem ps, float rate)
    {
        var e = ps.emission; e.rateOverTime = rate;
        if (rate > 0f && !ps.isPlaying) ps.Play();
    }

    ParticleSystem MakeRain(Transform root)
    {
        var ps = new GameObject("Rain").AddComponent<ParticleSystem>();
        ps.transform.SetParent(root, false);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = true; main.startLifetime = 1.4f; main.startSpeed = 24f; main.startSize = 0.045f;
        main.startColor = new Color(0.8f, 0.85f, 0.95f, 0.55f); main.maxParticles = 5000; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.4f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(44, 44, 0.1f);
        ps.transform.rotation = Quaternion.Euler(90, 0, 0);   // box emits along +Z: point it down
        var em = ps.emission; em.rateOverTime = 0f;
        var fo = ps.externalForces; fo.enabled = true; fo.multiplier = 0.6f;
        var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision3D;
        col.quality = ParticleSystemCollisionQuality.Low; col.lifetimeLoss = 1f; col.bounce = 0f; col.collidesWith = 1 << 0; col.maxCollisionShapes = 64;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = a.rain; r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.035f; r.lengthScale = 1.2f; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        splash = new GameObject("Splash").AddComponent<ParticleSystem>();
        splash.transform.SetParent(ps.transform, false);
        splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var sm = splash.main; sm.startLifetime = 0.28f; sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f); sm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        sm.startColor = new Color(0.85f, 0.9f, 1f, 0.6f); sm.gravityModifier = 1.2f; sm.maxParticles = 3000; sm.simulationSpace = ParticleSystemSimulationSpace.World;
        var se = splash.emission; se.rateOverTime = 0; var ss = splash.shape; ss.shapeType = ParticleSystemShapeType.Hemisphere; ss.radius = 0.05f;
        var sr = splash.GetComponent<ParticleSystemRenderer>(); sr.sharedMaterial = a.dot; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var sub = ps.subEmitters; sub.enabled = true; sub.AddSubEmitter(splash, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing, 0.35f);
        ps.Play();
        return ps;
    }

    ParticleSystem MakeSnow(Transform root)
    {
        var ps = new GameObject("Snow").AddComponent<ParticleSystem>();
        ps.transform.SetParent(root, false);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = true; main.startLifetime = 9f; main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f); main.startColor = new Color(1, 1, 1, 0.9f); main.maxParticles = 8000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(54, 54, 0.1f);
        ps.transform.rotation = Quaternion.Euler(90, 0, 0);
        var em = ps.emission; em.rateOverTime = 0f;
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.7f; noise.frequency = 0.25f; noise.scrollSpeed = 0.3f;
        var fo = ps.externalForces; fo.enabled = true; fo.multiplier = 0.8f;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = a.dot; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }

    ParticleSystem MakeDust(Transform root)
    {
        var ps = new GameObject("Landslide dust").AddComponent<ParticleSystem>();
        ps.transform.SetParent(root, false);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = false; main.playOnAwake = false; main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 4f); main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 4f);
        main.startColor = new Color(0.55f, 0.45f, 0.33f, 0.45f); main.maxParticles = 400; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.05f;
        var em = ps.emission; em.rateOverTime = 0f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(16, 1, 16);
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(0f, 1) });
        col.color = g;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = a.dot; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    void PlaceForRegion(RegionView view)
    {
        placedFor = view;
        foreach (var p in puddles) Destroy(p.gameObject);
        puddles.Clear(); puddleSizes.Clear();
        foreach (var d in debris.Values) if (d != null) Destroy(d);
        debris.Clear();

        Vector3 farm = view.Soils[12] != null ? view.Soils[12].position : view.Spawn.position;
        var rnd = new System.Random((int)view.Type * 7919 + 3);
        for (int i = 0; i < 16; i++)
        {
            float ang = (float)rnd.NextDouble() * Mathf.PI * 2f, r = 9f + (float)rnd.NextDouble() * 14f;
            Vector3 p = farm + new Vector3(Mathf.Cos(ang) * r, 40f, Mathf.Sin(ang) * r);
            if (!Physics.Raycast(p, Vector3.down, out RaycastHit hit, 80f, 1 << 0, QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider.GetComponent<Terrain>() == null && !(hit.collider is TerrainCollider)) continue;   // only on bare ground
            if (Vector3.Angle(hit.normal, Vector3.up) > 8f) continue;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(g.GetComponent<Collider>());
            g.name = "Puddle"; g.transform.SetParent(transform, false);
            g.transform.position = hit.point + Vector3.up * 0.02f;
            var mr = g.GetComponent<MeshRenderer>(); mr.sharedMaterial = a.puddle; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            puddleSizes.Add(0.8f + (float)rnd.NextDouble() * 1.8f);
            g.SetActive(false);
            puddles.Add(g.transform);
        }

        if (flood == null)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
            q.name = "Flood water"; flood = q.transform; flood.SetParent(transform, false);
            flood.rotation = Quaternion.Euler(90, 0, 0); flood.localScale = new Vector3(64, 64, 1);
            var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = a.floodWater; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (frost == null)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
            q.name = "Frost"; frost = q.transform; frost.SetParent(transform, false);
            frost.rotation = Quaternion.Euler(90, 0, 0); frost.localScale = new Vector3(15.6f, 15.6f, 1);
            var mr = q.GetComponent<MeshRenderer>(); mr.sharedMaterial = a.frost; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    Vector3 PlotCentre(RegionView view)
    {
        Vector3 min = view.Soils[0].position, max = min;
        foreach (var s in view.Soils) { if (s == null) continue; min = Vector3.Min(min, s.position); max = Vector3.Max(max, s.position); }
        return (min + max) * 0.5f;
    }

    void Flood(RegionFarm here, RegionView view, float dt)
    {
        if (flood == null || view == null) return;
        bool terai = here != null && here.Type == RegionType.Terai;
        surge = Mathf.MoveTowards(surge, 0f, dt / 9f);
        float level = terai ? Mathf.Max(here.Risk / 100f * 0.3f, surge * 0.55f) : 0f;
        bool show = level > 0.03f;
        if (flood.gameObject.activeSelf != show) flood.gameObject.SetActive(show);
        if (!show) return;
        Vector3 c = PlotCentre(view);
        flood.position = new Vector3(c.x, c.y - 0.32f + level, c.z);
    }

    void Debris(RegionFarm here, RegionView view)
    {
        if (view == null || here == null || a.debris == null || a.debris.Length == 0) return;
        for (int i = 0; i < view.Soils.Length; i++)
        {
            bool blocked = i < here.Plots.Count && here.Plots[i].BlockedSeconds > 0f;
            debris.TryGetValue(i, out GameObject pile);
            if (blocked && pile == null)
            {
                pile = new GameObject("Landslide debris");
                pile.transform.SetParent(transform, false);
                pile.transform.position = view.Soils[i].position;
                var rnd = new System.Random(i * 31 + 7);
                for (int k = 0; k < 5; k++)
                {
                    var src = a.debris[rnd.Next(a.debris.Length)]; if (src == null) continue;
                    var r = Instantiate(src, pile.transform);
                    r.transform.localPosition = new Vector3((float)rnd.NextDouble() * 1.8f - 0.9f, 0.05f, (float)rnd.NextDouble() * 1.8f - 0.9f);
                    r.transform.localRotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
                    r.transform.localScale = Vector3.one * (0.9f + (float)rnd.NextDouble() * 1.1f);
                }
                debris[i] = pile;
            }
            if (pile != null && pile.activeSelf != blocked) pile.SetActive(blocked);
        }
    }

    void Frost(RegionFarm here, RegionView view, Climate climate, float dt)
    {
        if (frost == null || view == null) return;
        bool cold = here != null && here.Type == RegionType.Himal && climate != null && climate.Temperature <= 5;
        frostAmount = Mathf.MoveTowards(frostAmount, cold ? 0.8f : 0f, dt * (cold ? 0.05f : 0.08f));
        bool show = frostAmount > 0.02f;
        if (frost.gameObject.activeSelf != show) frost.gameObject.SetActive(show);
        if (!show) return;
        Vector3 c = PlotCentre(view);
        frost.position = c + Vector3.up * 0.075f;
        block.Clear(); block.SetColor(BaseColorId, new Color(0.92f, 0.96f, 1f, 0.55f * frostAmount));
        frost.GetComponent<Renderer>().SetPropertyBlock(block);
    }

    void Lightning(bool storm, float dt)
    {
        if (thunderAt > 0f) { thunderAt -= dt; if (thunderAt <= 0f && thunderClips.Count > 0) { thunder.pitch = Random.Range(0.85f, 1.1f); thunder.PlayOneShot(thunderClips[Random.Range(0, thunderClips.Count)]); } }
        if (flashLeft > 0f)
        {
            flashLeft -= dt;
            flash.enabled = true;
            flash.intensity = flashLeft > 0.12f ? 2.6f : flashLeft > 0.08f ? 0.3f : flashLeft > 0f ? 1.8f : 0f;
            if (flashLeft <= 0f) flash.enabled = false;
            return;
        }
        if (!storm) { nextFlash = Mathf.Max(nextFlash, 4f); return; }
        nextFlash -= dt;
        if (nextFlash > 0f) return;
        nextFlash = Random.Range(7f, 20f);
        flashLeft = 0.2f;
        thunderAt = Random.Range(0.4f, 2.2f);
    }

    // A rumble made from filtered noise, so no audio file is needed.
    static AudioClip MakeThunder(int seed, float seconds)
    {
        int rate = 22050, n = (int)(rate * seconds);
        var data = new float[n]; var rnd = new System.Random(seed);
        float low = 0f, low2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float white = (float)rnd.NextDouble() * 2f - 1f;
            low += (white - low) * 0.035f; low2 += (low - low2) * 0.08f;
            float crack = t < 0.06f ? white * (1f - t / 0.06f) * 0.35f : 0f;
            float env = Mathf.Pow(1f - t, 1.6f) * (0.6f + 0.4f * Mathf.PerlinNoise(t * 9f, seed));
            data[i] = Mathf.Clamp((low2 * 9f + crack) * env, -1f, 1f);
        }
        var clip = AudioClip.Create("Thunder", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

