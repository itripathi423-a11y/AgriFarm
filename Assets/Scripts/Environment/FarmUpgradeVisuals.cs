using System.Collections.Generic;
using UnityEngine;

// Task 7: shows what the player has bought on each farm. Purely visual.
// Irrigated (Auto watering) -> pipe along every plot row, a water tank, sprinkler mist on owned plots.
// Protected (season protection) -> Terai: drain channels with water; Pahad: stone retaining wall; Himal: cloth covers over plots.
// Built lazily per RegionView; AgriFarmGame calls Drive() every frame.
public class FarmUpgradeVisuals : MonoBehaviour
{
    class Set
    {
        public GameObject irrigation, protection;
        public readonly List<ParticleSystem> sprinklers = new List<ParticleSystem>();
        public readonly List<GameObject> covers = new List<GameObject>();
    }

    readonly Dictionary<RegionView, Set> sets = new Dictionary<RegionView, Set>();
    Material pipe, metal, cloth, stone, dirt, channelWater, mist;

    public static FarmUpgradeVisuals Create(GameObject host)
    {
        var v = host.AddComponent<FarmUpgradeVisuals>();
        return v;
    }

    void Mats()
    {
        if (pipe != null) return;
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        pipe = new Material(lit) { color = new Color(0.16f, 0.22f, 0.18f) }; pipe.SetFloat("_Smoothness", 0.45f);
        metal = new Material(lit) { color = new Color(0.25f, 0.42f, 0.55f) }; metal.SetFloat("_Smoothness", 0.5f); metal.SetFloat("_Metallic", 0.4f);
        cloth = new Material(lit) { color = new Color(0.93f, 0.95f, 0.96f) }; cloth.SetFloat("_Smoothness", 0.2f);
        stone = new Material(lit) { color = new Color(0.52f, 0.5f, 0.47f) }; stone.SetFloat("_Smoothness", 0.1f);
        dirt = new Material(lit) { color = new Color(0.36f, 0.27f, 0.17f) }; dirt.SetFloat("_Smoothness", 0.15f);
        var particle = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var assets = Resources.Load<WeatherFXAssets>("WeatherFXAssets");
        channelWater = assets != null && assets.water != null ? assets.water : new Material(lit) { color = new Color(0.2f, 0.4f, 0.45f) };
        mist = assets != null && assets.dot != null ? assets.dot : new Material(particle);
    }

    public void Drive(RegionView view, RegionFarm here)
    {
        if (view == null || here == null) return;
        if (!sets.TryGetValue(view, out Set s)) { Mats(); s = Build(view); sets[view] = s; }

        if (s.irrigation.activeSelf != here.Irrigated) s.irrigation.SetActive(here.Irrigated);
        if (here.Irrigated)
            for (int i = 0; i < s.sprinklers.Count; i++)
            {
                bool owned = i < here.Plots.Count;
                var em = s.sprinklers[i].emission; em.enabled = owned;
            }
        if (s.protection.activeSelf != here.Protected) s.protection.SetActive(here.Protected);
        if (here.Protected)
            for (int i = 0; i < s.covers.Count; i++)
            {
                bool owned = i < here.Plots.Count;
                if (s.covers[i].activeSelf != owned) s.covers[i].SetActive(owned);
            }
    }

    // ---------------- building ----------------

    Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, Quaternion? rot = null)
    {
        var g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.name = name; g.transform.SetParent(parent, false);
        g.transform.position = pos; g.transform.rotation = rot ?? Quaternion.identity; g.transform.localScale = scale;
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        return g.transform;
    }

    Set Build(RegionView view)
    {
        var s = new Set();
        var root = new GameObject("Farm upgrades").transform;
        root.SetParent(view.transform, false);

        Vector3 min = view.Soils[0].position, max = min;
        foreach (var soil in view.Soils) { if (soil == null) continue; min = Vector3.Min(min, soil.position); max = Vector3.Max(max, soil.position); }
        float top = view.Soils[0].position.y + view.Soils[0].lossyScale.y * 0.5f;
        min -= new Vector3(1.25f, 0, 1.25f); max += new Vector3(1.25f, 0, 1.25f);
        Vector3 centre = (min + max) * 0.5f;

        // ---- irrigation ----
        s.irrigation = new GameObject("Irrigation"); s.irrigation.transform.SetParent(root, false);
        var it = s.irrigation.transform;
        // header pipe along the west edge, laterals along each row of plots
        Prim(PrimitiveType.Cylinder, "Main pipe", it, new Vector3(min.x - 0.35f, top + 0.06f, centre.z), new Vector3(0.12f, (max.z - min.z) * 0.5f, 0.12f), pipe, Quaternion.Euler(90, 0, 0));
        var rows = new SortedSet<float>();
        foreach (var soil in view.Soils) if (soil != null) rows.Add(Mathf.Round(soil.position.z * 10f) / 10f);
        foreach (float z in rows)
            Prim(PrimitiveType.Cylinder, "Drip line", it, new Vector3(centre.x, top + 0.05f, z - 1.32f), new Vector3(0.06f, (max.x - min.x) * 0.5f, 0.06f), pipe, Quaternion.Euler(0, 0, 90));
        // tank on legs at the north-west corner
        Vector3 tank = new Vector3(min.x - 2.2f, top, max.z + 1.2f);
        if (Physics.Raycast(tank + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, 1 << 0, QueryTriggerInteraction.Ignore)) tank.y = hit.point.y;
        for (int k = 0; k < 4; k++)
            Prim(PrimitiveType.Cube, "Tank leg", it, tank + new Vector3((k % 2 - 0.5f) * 1.1f, 0.9f, (k / 2 - 0.5f) * 1.1f), new Vector3(0.1f, 1.8f, 0.1f), pipe);
        Prim(PrimitiveType.Cylinder, "Water tank", it, tank + new Vector3(0, 2.5f, 0), new Vector3(1.5f, 0.75f, 1.5f), metal);
        Prim(PrimitiveType.Cylinder, "Down pipe", it, new Vector3(min.x - 1.0f, top + 0.9f, max.z + 0.6f), new Vector3(0.1f, 1.0f, 0.1f), pipe);
        // a sprinkler mist above each plot
        for (int i = 0; i < view.Soils.Length; i++)
        {
            if (view.Soils[i] == null) continue;
            var ps = new GameObject("Sprinkler").AddComponent<ParticleSystem>();
            ps.transform.SetParent(it, false);
            ps.transform.position = view.Soils[i].position + new Vector3(0, 0.35f, 0);
            ps.transform.rotation = Quaternion.Euler(-90, 0, 0);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.startLifetime = 0.9f; main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f); main.startColor = new Color(0.8f, 0.9f, 1f, 0.45f);
            main.gravityModifier = 0.9f; main.maxParticles = 120; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 45f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 50f; sh.radius = 0.05f;
            var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mist; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            s.sprinklers.Add(ps);
        }
        s.irrigation.SetActive(false);

        // ---- protection ----
        s.protection = new GameObject("Protection"); s.protection.transform.SetParent(root, false);
        var pt = s.protection.transform;
        float w = max.x - min.x, d = max.z - min.z;
        if (view.Type == RegionType.Terai)
        {
            // drains: a dug channel with water around three sides, leading away
            Vector3[] pos = { new Vector3(centre.x, top - 0.12f, min.z - 0.9f), new Vector3(min.x - 0.9f, top - 0.12f, centre.z), new Vector3(max.x + 0.9f, top - 0.12f, centre.z), new Vector3(centre.x, top - 0.12f, max.z + 0.9f) };
            Vector3[] size = { new Vector3(w + 2.4f, 0.2f, 0.7f), new Vector3(0.7f, 0.2f, d + 2.4f), new Vector3(0.7f, 0.2f, d + 2.4f), new Vector3(w + 2.4f, 0.2f, 0.7f) };
            for (int k = 0; k < 4; k++)
            {
                Prim(PrimitiveType.Cube, "Drain bank", pt, pos[k] + Vector3.down * 0.02f, size[k] + new Vector3(0.3f, 0, 0.3f), dirt);
                Prim(PrimitiveType.Cube, "Drain water", pt, pos[k] + Vector3.up * 0.06f, new Vector3(size[k].x, 0.04f, size[k].z) * 0.92f, channelWater);
            }
        }
        else if (view.Type == RegionType.Pahad)
        {
            // stone retaining wall on all four sides with a gap on the south side for the path
            void Wall(Vector3 a, Vector3 b)
            {
                Vector3 dir = b - a; float len = dir.magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.2f));
                for (int k = 0; k < n; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (k + 0.5f) / n);
                    if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out RaycastHit h2, 40f, 1 << 0, QueryTriggerInteraction.Ignore)) p.y = Mathf.Max(h2.point.y, top - 0.6f);
                    float jitter = 0.85f + Mathf.PerlinNoise(p.x, p.z) * 0.3f;
                    var t = Prim(PrimitiveType.Cube, "Wall stone", pt, p + Vector3.up * 0.45f * jitter, new Vector3(len / n + 0.05f, 0.9f * jitter, 0.55f), stone, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up)));
                    Prim(PrimitiveType.Cube, "Wall cap", pt, t.position + Vector3.up * (0.45f * jitter + 0.06f), new Vector3(len / n + 0.1f, 0.12f, 0.65f), stone, t.rotation);
                }
            }
            float o = 1.2f, gap = 1.6f;
            Wall(new Vector3(min.x - o, top, max.z + o), new Vector3(max.x + o, top, max.z + o));
            Wall(new Vector3(min.x - o, top, min.z - o), new Vector3(min.x - o, top, max.z + o));
            Wall(new Vector3(max.x + o, top, min.z - o), new Vector3(max.x + o, top, max.z + o));
            Wall(new Vector3(min.x - o, top, min.z - o), new Vector3(centre.x - gap, top, min.z - o));
            Wall(new Vector3(centre.x + gap, top, min.z - o), new Vector3(max.x + o, top, min.z - o));
        }
        else
        {
            // cloth covers: a low tunnel over every plot
            for (int i = 0; i < view.Soils.Length; i++)
            {
                if (view.Soils[i] == null) continue;
                var cover = new GameObject("Crop cover"); cover.transform.SetParent(pt, false);
                Vector3 c = view.Soils[i].position + Vector3.up * 0.05f;
                Prim(PrimitiveType.Cylinder, "Cloth", cover.transform, c + new Vector3(0, 0.02f, 0), new Vector3(2.5f, 1.15f, 1.2f), cloth, Quaternion.Euler(90, 0, 0));
                cover.SetActive(false);
                s.covers.Add(cover);
            }
        }
        s.protection.SetActive(false);
        return s;
    }
}
