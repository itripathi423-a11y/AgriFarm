// Task 11: growing crops, season protection, region risk and the time of day are now saved too.
// Stored as one JSON string in PlayerPrefs ("farm_json"), next to the older keys that Save()/Load() still write.
// FarmRules is not changed: its private setters are restored by reflection, here only.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public partial class AgriFarmGame
{
    [Serializable] class PlotSave { public string crop; public int state; public float left, water, soil, health, blocked; public bool diseased, pests, wrong; }
    [Serializable] class RegionSave { public int type; public float risk; public bool protectedNow; public int protectedIn; public List<PlotSave> plots = new List<PlotSave>(); }
    [Serializable] class FarmSaveData { public int version = 1; public float hour = 8f; public int season, weather; public List<RegionSave> regions = new List<RegionSave>(); }

    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Set(object o, string name, object value)
    {
        var p = o.GetType().GetProperty(name, Any);
        if (p != null) { var m = p.GetSetMethod(true); if (m != null) { m.Invoke(o, new[] { value }); return; } }
        var f = o.GetType().GetField(name, Any);
        if (f != null) f.SetValue(o, value);
    }
    static T Get<T>(object o, string name)
    {
        var f = o.GetType().GetField(name, Any);
        return f != null ? (T)f.GetValue(o) : default(T);
    }

    void SaveGrowing()
    {
        try
        {
            var data = new FarmSaveData { season = (int)climate.Season, weather = (int)climate.Weather };
            if (dayNight != null) data.hour = dayNight.hour;
            foreach (RegionFarm r in regions)
            {
                var rs = new RegionSave { type = (int)r.Type, risk = r.Risk, protectedNow = r.Protected, protectedIn = (int)Get<Season>(r, "protectedIn") };
                foreach (Plot p in r.Plots)
                    rs.plots.Add(new PlotSave
                    {
                        crop = p.State == CropState.Empty || p.Crop == null ? "" : p.Crop.Name, state = (int)p.State, left = p.SecondsLeft,
                        water = p.Water, soil = p.Soil, health = p.Health, blocked = p.BlockedSeconds,
                        diseased = p.Diseased, pests = p.HasPests, wrong = p.WrongSeason
                    });
                data.regions.Add(rs);
            }
            PlayerPrefs.SetString("farm_json", JsonUtility.ToJson(data));
        }
        catch (Exception e) { Debug.LogWarning("AgriFarm: could not save growing crops: " + e.Message); }
    }

    void LoadGrowing()
    {
        string json = PlayerPrefs.GetString("farm_json", "");
        if (string.IsNullOrEmpty(json)) return;
        try
        {
            var data = JsonUtility.FromJson<FarmSaveData>(json);
            if (data == null) return;
            climate.Set((Season)data.season, (Weather)data.weather);
            if (dayNight != null) dayNight.hour = data.hour;
            foreach (RegionSave rs in data.regions)
            {
                RegionFarm r = Array.Find(regions, x => (int)x.Type == rs.type);
                if (r == null) continue;
                Set(r, "Risk", rs.risk);
                Set(r, "Protected", rs.protectedNow);
                Set(r, "protectedIn", (Season)rs.protectedIn);
                r.Grow(rs.plots.Count);
                for (int i = 0; i < rs.plots.Count && i < r.Plots.Count; i++)
                {
                    PlotSave s = rs.plots[i]; Plot p = r.Plots[i];
                    Crop c = string.IsNullOrEmpty(s.crop) ? null : Array.Find(Crop.All, x => x.Name == s.crop);
                    if (c != null) Set(p, "Crop", c);
                    Set(p, "State", c == null ? CropState.Empty : (CropState)s.state);
                    Set(p, "SecondsLeft", s.left); Set(p, "Water", s.water); Set(p, "Soil", s.soil); Set(p, "Health", s.health);
                    Set(p, "BlockedSeconds", s.blocked); Set(p, "Diseased", s.diseased); Set(p, "HasPests", s.pests); Set(p, "WrongSeason", s.wrong);
                }
            }
        }
        catch (Exception e) { Debug.LogWarning("AgriFarm: could not load growing crops (older save?): " + e.Message); }
    }
}
