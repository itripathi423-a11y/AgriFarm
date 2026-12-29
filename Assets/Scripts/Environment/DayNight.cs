using System.Collections.Generic;
using UnityEngine;

// Task 8: a day/night cycle laid over the existing weather lighting. Purely visual: crops, market and
// risk do not depend on the hour. AgriFarmGame.DrawWorld sets sun, fog and ambient from season and
// weather first; Apply() then turns that into the right light for the time of day.
public class DayNight : MonoBehaviour
{
    [Tooltip("Real seconds for one full day")] public float dayLength = 480f;
    [Range(0, 24)] public float hour = 8f;
    public bool showClock = true;

    readonly List<Light> lamps = new List<Light>();
    readonly List<Renderer> windows = new List<Renderer>();
    Material windowMat;
    float lampLevel = -1f;
    GUIStyle clockStyle;

    static readonly Color Night = new Color(0.42f, 0.52f, 0.85f);
    static readonly Color Dusk = new Color(1f, 0.55f, 0.32f);

    public static DayNight Create(GameObject host)
    {
        var d = host.AddComponent<DayNight>();
        d.BuildLamps();
        return d;
    }

    // 0 at night, 1 in full day; smooth around 6:00 and 18:30
    public float Daylight { get { return Mathf.Clamp01(Mathf.InverseLerp(5.2f, 7f, hour)) * Mathf.Clamp01(Mathf.InverseLerp(19.4f, 17.6f, hour)); } }
    public bool IsNight { get { return Daylight < 0.25f; } }

    public void Tick(float seconds) { hour = (hour + seconds / dayLength * 24f) % 24f; }

    public void Apply(Light sun, float noonHeight, Material sky, Color fogDay)
    {
        float day = Daylight;
        // Sun path: rises in the east (~6:00), highest at 12:00 (noonHeight degrees), sets in the west (~18:30).
        float t = Mathf.InverseLerp(5.8f, 18.8f, hour);
        float elevation = Mathf.Sin(t * Mathf.PI) * noonHeight;
        float azimuth = Mathf.Lerp(-110f, 70f, t);
        bool moon = day < 0.12f;
        if (moon)
        {
            // the same light becomes a dim blue moon high in the south
            sun.transform.rotation = Quaternion.Euler(40f, 150f, 0);
            sun.color = new Color(0.55f, 0.65f, 0.95f);
            sun.intensity = Mathf.Max(0.32f, sun.intensity * 0.32f);
            sun.shadowStrength = 0.5f;
        }
        else
        {
            sun.transform.rotation = Quaternion.Euler(Mathf.Max(elevation, 4f), azimuth, 0);
            float low = 1f - Mathf.Clamp01(elevation / 25f);   // warm near the horizon
            sun.color = Color.Lerp(new Color(1f, 0.96f, 0.88f), Dusk, low * 0.85f);
            sun.intensity *= Mathf.Lerp(0.25f, 1f, day);
            sun.shadowStrength = Mathf.Lerp(0.4f, 1f, day);
        }

        float dim = Mathf.Lerp(0.5f, 1f, day);
        Color tint = Color.Lerp(Night, Color.white, day);
        RenderSettings.ambientSkyColor = Mul(RenderSettings.ambientSkyColor, tint) * dim;
        RenderSettings.ambientEquatorColor = Mul(RenderSettings.ambientEquatorColor, tint) * dim;
        RenderSettings.ambientGroundColor = RenderSettings.ambientGroundColor * dim;
        float duskGlow = Mathf.Clamp01(1f - Mathf.Abs(day - 0.45f) * 2.6f);
        RenderSettings.fogColor = Color.Lerp(Mul(fogDay, tint) * Mathf.Lerp(0.25f, 1f, day), Dusk * 0.8f, duskGlow * 0.35f);
        if (sky != null && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", sky.GetFloat("_Exposure") * Mathf.Lerp(0.12f, 1f, day));

        SetLamps(1f - Mathf.Clamp01(day * 1.6f));
    }

    static Color Mul(Color a, Color b) { return new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a); }

    void SetLamps(float level)
    {
        level = Mathf.Round(level * 20f) / 20f;
        if (Mathf.Approximately(level, lampLevel)) return;
        lampLevel = level;
        foreach (var l in lamps) { l.enabled = level > 0.01f; l.intensity = 3.2f * level; }
        if (windowMat != null) windowMat.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.35f) * (0.05f + 2.4f * level));
    }

    void BuildLamps()
    {
        var root = new GameObject("Night lights").transform;
        windowMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.35f, 0.28f, 0.18f) };
        windowMat.EnableKeyword("_EMISSION");
        windowMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;

        var buildings = GameObject.Find("/Buildings");
        if (buildings != null)
            foreach (Transform region in buildings.transform)
                foreach (Transform house in region)
                {
                    if (house.name != "House") continue;
                    var rs = house.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0) continue;
                    Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    Vector3 fwd = house.forward; fwd.y = 0; fwd.Normalize();
                    // a warm light outside the front and a glowing window panel on the front wall
                    float half = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(fwd.x), 0, Mathf.Abs(fwd.z))));
                    Vector3 front = new Vector3(b.center.x, b.min.y, b.center.z) + fwd * (half + 1.2f);
                    Lamp(root, front + Vector3.up * 2.4f, 13f, new Color(1f, 0.7f, 0.4f));
                    var w = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(w.GetComponent<Collider>());
                    w.name = "Window glow"; w.transform.SetParent(root, false);
                    w.transform.position = new Vector3(b.center.x, b.min.y + 1.6f, b.center.z) + fwd * (half + 0.03f) + Vector3.Cross(Vector3.up, fwd) * 1.4f;
                    w.transform.rotation = Quaternion.LookRotation(-fwd);
                    w.transform.localScale = new Vector3(0.9f, 0.7f, 1f);
                    var wr = w.GetComponent<MeshRenderer>(); wr.sharedMaterial = windowMat; wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    windows.Add(wr);
                }

        foreach (var view in FindObjectsByType<RegionView>(FindObjectsInactive.Include))
        {
            if (view.SeedShop != null) Lamp(root, view.SeedShop.position + Vector3.up * 3f, 9f, new Color(1f, 0.78f, 0.5f));
            if (view.Mart != null) Lamp(root, view.Mart.position + Vector3.up * 3f, 9f, new Color(1f, 0.78f, 0.5f));
            if (view.BusStop != null) Lamp(root, view.BusStop.position + Vector3.up * 3f, 8f, new Color(0.85f, 0.9f, 1f));
        }
        SetLamps(0f);
    }

    void Lamp(Transform root, Vector3 at, float range, Color c)
    {
        var l = new GameObject("Lamp").AddComponent<Light>();
        l.transform.SetParent(root, false); l.transform.position = at;
        l.type = LightType.Point; l.range = range; l.color = c; l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.ForcePixel;
        lamps.Add(l);
        // a small glowing bulb so the light has a source
        var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(bulb.GetComponent<Collider>());
        bulb.name = "Bulb"; bulb.transform.SetParent(l.transform, false); bulb.transform.localScale = Vector3.one * 0.18f;
        var br = bulb.GetComponent<MeshRenderer>(); br.sharedMaterial = windowMat; br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    public string Clock { get { int h = (int)hour, m = (int)((hour - h) * 60f); return $"{h:00}:{m:00}"; } }

    public void DrawClock(Rect r)
    {
        if (!showClock) return;
        if (clockStyle == null) clockStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
        var old = GUI.color; GUI.color = new Color(0, 0, 0, 0.45f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
        GUI.Label(r, (IsNight ? "Night " : "Day ") + Clock, clockStyle);
        clockStyle.fontSize = Mathf.RoundToInt(r.height * 0.42f);
    }
}
