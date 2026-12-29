// The game AI. No machine learning: only clear rules and scores.
using System.Collections.Generic;

public enum MarketAdvice { Sell, Hold, Buy, Wait }

public class Advice
{
    public string Text;
    public int Score;
    public int Plot;   // which plot it is about, or -1

    public Advice(string text, int score, int plot = -1) { Text = text; Score = score; Plot = plot; }
}

public static class FarmAI
{
    // RULE-BASED AI: is this crop a good idea here and now?
    public static bool Suitable(Crop crop, Climate climate, out string reason)
    {
        if (!crop.GrowsIn(climate.Region)) { reason = "does not grow in " + climate.Region; return false; }
        if (!crop.SowsIn(climate.Region, climate.Season)) { reason = "wrong season, sow in " + crop.SeasonNames(climate.Region); return false; }
        if (climate.Temperature < crop.MinTemp) { reason = "too cold now"; return false; }
        if (climate.Temperature > crop.MaxTemp) { reason = "too hot now"; return false; }
        reason = "good to plant";
        return true;
    }

    // MARKET AI: compare today's price with the usual price.
    public static MarketAdvice Trade(Crop crop, Farm farm, Market market, Climate climate)
    {
        float ratio = market.Price(crop, climate.Region, climate.Season) / market.Average(crop);
        if (farm.Stored[crop.Name] + farm.Shelf[crop.Name] > 0)
            return ratio >= 1.05f || farm.StoredTotal >= Farm.StorageSize - 6 ? MarketAdvice.Sell : MarketAdvice.Hold;

        string reason;
        return ratio >= 1f && Suitable(crop, climate, out reason) ? MarketAdvice.Buy : MarketAdvice.Wait;
    }

    // UTILITY AI: give every possible action a score, highest first.
    public static List<Advice> Recommend(Farm farm, RegionFarm here, Market market, Climate climate)
    {
        List<Advice> list = new List<Advice>();

        if (here.Risk >= 40f && !here.Protected && farm.Money >= RegionFarm.ProtectCost)
            list.Add(new Advice(here.ProtectName + " (G): " + here.RiskName + " risk is rising", (int)here.Risk));

        bool hasEmpty = false;
        for (int i = 0; i < here.Plots.Count; i++)
        {
            Plot p = here.Plots[i];
            string where = " plot " + (i + 1);
            if (p.State == CropState.Empty) { if (p.BlockedSeconds <= 0f) hasEmpty = true; continue; }
            if (p.IsDead) { list.Add(new Advice("Clear dead crop on" + where + " (E)", 45, i)); continue; }
            if (p.State == CropState.Ready) { list.Add(new Advice("Harvest" + where + " (E)", 75, i)); continue; }
            if (p.IsSick && farm.Money >= Farm.TreatCost) list.Add(new Advice("Treat" + where + " (T)", 80, i));
            if (p.Water < p.Crop.MinWater + 10)
                list.Add(new Advice("Water" + where + " (Q)", p.Water < p.Crop.MinWater ? 90 : 60, i));
            if (p.Soil < 40f && farm.Money >= Farm.FertiliserCost) list.Add(new Advice("Fertilise" + where + " (F)", 40, i));
        }

        foreach (Crop c in Crop.All)
        {
            string reason;
            if (hasEmpty && Suitable(c, climate, out reason))
            {
                if (farm.Seeds[c.Name] > 0) list.Add(new Advice("Plant " + c.Name, 50));
                else if (farm.Money >= c.SeedCost) list.Add(new Advice("Buy " + c.Name + " seeds", 35));
            }
            if (farm.Stored[c.Name] > 0 && Trade(c, farm, market, climate) == MarketAdvice.Sell)
                list.Add(new Advice("Put " + c.Name + " on sale at the Mart: good price", 55));
        }

        if (list.Count == 0) list.Add(new Advice("Wait and watch your crops", 1));
        list.Sort((a, b) => b.Score.CompareTo(a.Score));
        return list;
    }
}
