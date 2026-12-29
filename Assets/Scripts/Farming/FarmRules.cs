// The rules of the game: seasons, weather, crops, plots, regional risks, market and money.
// No graphics in this file.
using System;
using System.Collections.Generic;

public enum RegionType { Terai, Pahad, Himal }
public enum Season { Spring, Monsoon, Autumn, Winter }
public enum Weather { Sunny, Cloudy, Rain }

// Finite State Machine 1: the life of a crop.
public enum CropState { Empty, Seed, Growing, Mature, Ready }
// Finite State Machine 2: the health of a crop.
public enum HealthState { Healthy, Stressed, Damaged, Dead }

public class Climate
{
    public const float SeasonSeconds = 120f;
    public const float WeatherSeconds = 30f;

    public RegionType Region = RegionType.Terai;
    public Season Season { get; private set; }
    public Weather Weather { get; private set; }
    public float RiskScale = 1f;   // 0 turns off pests and disease (for testing)

    readonly Random random;
    float seasonTime, weatherTime;

    public Climate(int seed)
    {
        random = new Random(seed);
        Weather = Weather.Cloudy;
    }

    public void Set(Season season, Weather weather) { Season = season; Weather = weather; }

    public float SecondsToNextSeason { get { return SeasonSeconds - seasonTime; } }
    public void SkipSeason() { seasonTime = SeasonSeconds; Tick(0f); }

    public bool Chance(float perSecond, float seconds) { return random.NextDouble() < perSecond * seconds * RiskScale; }
    public int Pick(int count) { return random.Next(count); }

    public int Temperature
    {
        get
        {
            int[] bySeason = { 24, 30, 22, 12 };
            int[] byWeather = { 3, 0, -4 };
            int[] byRegion = { 0, -6, -14 };
            return bySeason[(int)Season] + byWeather[(int)Weather] + byRegion[(int)Region];
        }
    }

    public int Humidity
    {
        get
        {
            int[] bySeason = { 50, 75, 55, 45 };
            int[] byWeather = { -10, 5, 20 };
            return bySeason[(int)Season] + byWeather[(int)Weather];
        }
    }

    public void Tick(float seconds)
    {
        seasonTime += seconds;
        if (seasonTime >= SeasonSeconds)
        {
            seasonTime -= SeasonSeconds;
            Season = (Season)(((int)Season + 1) % 4);
        }

        weatherTime += seconds;
        if (weatherTime >= WeatherSeconds)
        {
            weatherTime -= WeatherSeconds;
            int rainChance = Season == Season.Monsoon ? 60 : Season == Season.Winter ? 10 : 25;
            int roll = random.Next(100);
            Weather = roll < rainChance ? Weather.Rain
                    : roll < rainChance + (100 - rainChance) / 2 ? Weather.Cloudy : Weather.Sunny;
        }
    }
}

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]   // Task 11: these statics are caches/constants, safe to keep
public class Crop
{
    public string Name;
    public int SeedCost, BasePrice;
    public float GrowSeconds;
    public int MinTemp, MaxTemp, MinWater;
    public Season Plenty, Scarce;      // cheap season and expensive season
    readonly Season[][] sowing;        // sowing seasons for Terai, Pahad, Himal

    Crop(string name, int seedCost, int basePrice, float growSeconds, int minWater,
         Season plenty, Season scarce, Season[] terai, Season[] pahad, Season[] himal)
    {
        Name = name; SeedCost = seedCost; BasePrice = basePrice; GrowSeconds = growSeconds;
        MinWater = minWater; Plenty = plenty; Scarce = scarce;
        sowing = new[] { terai, pahad, himal };

        // The comfortable temperature range follows from where and when it is sown.
        MinTemp = 99; MaxTemp = -99;
        Climate sky = new Climate(0);
        foreach (RegionType r in new[] { RegionType.Terai, RegionType.Pahad, RegionType.Himal })
            foreach (Season sown in sowing[(int)r])
                // A crop is still in the field when the next season starts.
                for (int later = 0; later <= 1; later++)
                {
                    sky.Region = r;
                    sky.Set((Season)(((int)sown + later) % 4), Weather.Cloudy);
                    MinTemp = Math.Min(MinTemp, sky.Temperature - 2);
                    MaxTemp = Math.Max(MaxTemp, sky.Temperature + 2);
                }
    }

    public bool GrowsIn(RegionType region) { return sowing[(int)region].Length > 0; }
    public bool SowsIn(RegionType region, Season season) { return Array.IndexOf(sowing[(int)region], season) >= 0; }

    public string SeasonNames(RegionType region)
    {
        return string.Join(" or ", Array.ConvertAll(sowing[(int)region], s => s.ToString()));
    }

    static Season[] In(params Season[] seasons) { return seasons; }
    static readonly Season[] No = new Season[0];
    const Season Sp = Season.Spring, Mo = Season.Monsoon, Au = Season.Autumn, Wi = Season.Winter;

    // Sowing seasons are simplified from Nepal's real calendar. Prices and times are game values.
    //        name          seed price grow water cheap dear   Terai        Pahad        Himal
    public static readonly Crop[] All =
    {
        new Crop("Rice",        20, 15, 30f, 40, Au, Sp,  In(Sp, Mo),  No,          No),
        new Crop("Maize",       15, 10, 20f, 30, Mo, Wi,  In(Sp, Mo),  In(Sp),      No),
        new Crop("Wheat",       16, 12, 24f, 25, Sp, Au,  In(Au, Wi),  In(Au, Wi),  No),
        new Crop("Mustard",     10,  8, 12f, 20, Wi, Mo,  In(Au),      No,          No),
        new Crop("Lentil",      14, 11, 18f, 15, Sp, Au,  In(Au, Wi),  No,          No),
        new Crop("Sugarcane",   30, 24, 45f, 45, Wi, Mo,  In(Sp, Au),  No,          No),
        new Crop("Tomato",      18, 13, 22f, 35, Sp, Mo,  In(Au, Wi),  No,          No),
        new Crop("Millet",      18, 14, 25f, 20, Au, Sp,  No,          In(Mo),      No),
        new Crop("Soybean",     17, 13, 22f, 30, Au, Sp,  No,          In(Sp, Mo),  No),
        new Crop("Ginger",      28, 21, 35f, 35, Wi, Mo,  No,          In(Sp),      No),
        new Crop("Cauliflower", 16, 12, 20f, 35, Wi, Mo,  No,          In(Au),      No),
        new Crop("Potato",      22, 16, 28f, 35, Sp, Au,  No,          In(Sp, Wi),  In(Sp)),
        new Crop("Barley",      20, 18, 30f, 20, Sp, Wi,  No,          No,          In(Sp, Au)),
        new Crop("Buckwheat",   15, 13, 20f, 20, Au, Mo,  No,          No,          In(Mo, Au)),
        new Crop("Apple",       35, 30, 50f, 25, Au, Sp,  No,          No,          In(Wi)),
    };
}

public class Plot
{
    public Crop Crop { get; private set; }
    public CropState State { get; private set; }
    public float SecondsLeft { get; private set; }
    public float Water { get; private set; }
    public float Soil { get; private set; }
    public float Health { get; private set; }
    public bool Diseased { get; private set; }
    public bool HasPests { get; private set; }
    public float BlockedSeconds { get; private set; }   // buried by a landslide
    float humidSeconds;
    public bool WrongSeason { get; private set; }

    public Plot() { Water = 60f; Soil = 100f; Health = 100f; }

    public HealthState Condition
    {
        get
        {
            return Health >= 70f ? HealthState.Healthy
                 : Health >= 35f ? HealthState.Stressed
                 : Health > 0f ? HealthState.Damaged : HealthState.Dead;
        }
    }
    public bool IsDead { get { return State != CropState.Empty && Health <= 0f; } }
    public bool IsSick { get { return !IsDead && (Diseased || HasPests); } }

    public void Plant(Crop crop, bool wrongSeason = false)
    {
        WrongSeason = wrongSeason;
        Crop = crop;
        SecondsLeft = crop.GrowSeconds;
        State = CropState.Seed;
        Health = 100f;
        Treat();
    }

    public void AddWater() { Water = Math.Min(100f, Water + 50f); }
    public void Irrigate() { Water = Math.Max(Water, 60f); }
    public void Fertilise() { Soil = 100f; }
    public void Treat() { Diseased = false; HasPests = false; humidSeconds = 0f; }
    public void Block(float seconds) { BlockedSeconds = seconds; }

    public void Damage(float amount)
    {
        if (State != CropState.Empty) Health = Math.Max(0f, Health - amount);
    }

    public void Flood(float amount) { Water = 100f; Damage(amount); }

    public void Tick(float seconds, Climate climate)
    {
        BlockedSeconds = Math.Max(0f, BlockedSeconds - seconds);
        float change = climate.Weather == Weather.Rain ? 5f : climate.Weather == Weather.Sunny ? -1.5f : -0.7f;
        Water = Math.Max(0f, Math.Min(100f, Water + change * seconds));

        if (State == CropState.Empty || State == CropState.Ready || IsDead) return;

        // Seeds sown in the wrong season wither away in a few seconds.
        if (WrongSeason) { Health = Math.Max(0f, Health - 25f * seconds); return; }

        bool dry = Water < Crop.MinWater;
        bool badTemp = climate.Temperature < Crop.MinTemp || climate.Temperature > Crop.MaxTemp;

        humidSeconds = climate.Humidity >= 70 ? humidSeconds + seconds : 0f;
        if (!Diseased && humidSeconds > 10f && climate.Chance(0.02f, seconds)) Diseased = true;
        if (!HasPests && climate.Chance(Condition == HealthState.Healthy ? 0.004f : 0.02f, seconds)) HasPests = true;

        float hurt = (dry ? 4f : 0f) + (badTemp ? 2f : 0f) + (Diseased ? 2f : 0f) + (HasPests ? 1.5f : 0f);
        Health = Math.Max(0f, Math.Min(100f, Health + (hurt > 0f ? -hurt : 1f) * seconds));
        if (IsDead) return;

        float speed = (dry || badTemp ? 0.5f : 1f) * (Soil < 40f ? 0.75f : 1f);
        SecondsLeft -= seconds * speed;
        float progress = 1f - SecondsLeft / Crop.GrowSeconds;

        if (SecondsLeft <= 0f) { SecondsLeft = 0f; State = CropState.Ready; }
        else if (progress >= 0.7f) State = CropState.Mature;
        else if (progress >= 0.2f) State = CropState.Growing;
    }

    public int Yield()
    {
        if (Condition == HealthState.Healthy && Soil >= 50f) return 3;
        return Health >= 35f ? 2 : 1;
    }

    public void Clear()
    {
        if (State == CropState.Ready) Soil = Math.Max(0f, Soil - 25f);
        Crop = null;
        WrongSeason = false;
        SecondsLeft = 0f;
        State = CropState.Empty;
        Health = 100f;
        Treat();
    }
}

// One farm in one region, with that region's special danger.
public class RegionFarm
{
    public const int ProtectCost = 15;
    public const int IrrigationCost = 100;

    public readonly RegionType Type;
    public const int MaxPlots = 25;
    public readonly List<Plot> Plots = new List<Plot>();
    public float Risk { get; private set; }     // 0 to 100
    public bool Protected { get; private set; }
    public bool Irrigated;
    Season protectedIn;

    public RegionFarm(RegionType type)
    {
        Type = type;
        Grow(9);
    }

    public void Grow(int size)
    {
        while (Plots.Count < Math.Min(size, MaxPlots)) Plots.Add(new Plot());
    }

    // The farm grows 9 -> 16 -> 25 plots.
    public int NextSize { get { return Plots.Count < 16 ? 16 : 25; } }
    public int ExpandCost { get { return Plots.Count < 16 ? 120 : 250; } }

    public string RiskName { get { return Type == RegionType.Terai ? "Flood" : Type == RegionType.Pahad ? "Landslide" : "Extreme cold"; } }
    public string ProtectName { get { return Type == RegionType.Terai ? "Dig drains" : Type == RegionType.Pahad ? "Build walls" : "Cover crops"; } }

    public void Protect(Season season) { Protected = true; protectedIn = season; }

    // Returns true at the moment the disaster happens.
    public bool Tick(float seconds, Climate climate)
    {
        if (Protected && climate.Season != protectedIn) Protected = false;

        float water = 0f;
        foreach (Plot p in Plots)
        {
            if (Irrigated) p.Irrigate();
            p.Tick(seconds, climate);
            water += p.Water;
        }
        water /= Plots.Count;

        float rise;
        if (Type == RegionType.Terai) rise = climate.Weather == Weather.Rain ? (water > 70f ? 6f : 3f) : -4f;
        else if (Type == RegionType.Pahad) rise = climate.Weather == Weather.Rain ? 4f : -4f;
        else rise = climate.Temperature <= 5 ? 5f : -4f;
        Risk = Math.Max(0f, Risk + rise * seconds);
        if (Risk < 100f) return false;

        Risk = 0f;
        if (Type == RegionType.Terai)
        {
            foreach (Plot p in Plots) p.Flood(Protected ? 10f : 40f);
        }
        else if (Type == RegionType.Pahad)
        {
            int first = climate.Pick(Plots.Count);
            int hit = Protected ? 1 : 3;
            for (int i = 0; i < hit; i++)
            {
                Plot p = Plots[(first + i) % Plots.Count];
                p.Damage(Protected ? 15f : 50f);
                p.Block(Protected ? 10f : 30f);
            }
        }
        else
        {
            foreach (Plot p in Plots) p.Damage(Protected ? 10f : 45f);
        }
        return true;
    }
}

// Dynamic market: prices move with season, region, supply and demand.
public class Market
{
    public const float UpdateSeconds = 10f;
    const int HistoryLength = 12;

    readonly Random random;
    readonly Dictionary<string, float> demand = new Dictionary<string, float>();
    readonly Dictionary<string, float> supply = new Dictionary<string, float>();
    readonly Dictionary<string, List<int>> history = new Dictionary<string, List<int>>();
    float time;

    public Market(int seed)
    {
        random = new Random(seed);
        foreach (Crop c in Crop.All) { demand[c.Name] = 1f; supply[c.Name] = 0f; history[c.Name] = new List<int>(); }
    }

    public float Demand(Crop c) { return demand[c.Name]; }
    public float Supply(Crop c) { return supply[c.Name]; }

    public int Price(Crop c, RegionType region, Season season)
    {
        float price = c.BasePrice * demand[c.Name] / (1f + supply[c.Name] * 0.03f);
        if (season == c.Plenty) price *= 0.8f;
        if (season == c.Scarce) price *= 1.3f;
        if (!c.GrowsIn(region)) price *= 1.4f;   // rare here, so worth more
        return Math.Max(1, (int)Math.Round(price));
    }

    // Usual price lately. Falls back to the base price at the start.
    public float Average(Crop c)
    {
        List<int> past = history[c.Name];
        if (past.Count == 0) return c.BasePrice;
        float total = 0f;
        foreach (int p in past) total += p;
        return total / past.Count;
    }

    public void Sold(Crop c) { supply[c.Name] += 1f; }

    public void Tick(float seconds, RegionType region, Season season)
    {
        time += seconds;
        if (time < UpdateSeconds) return;
        time -= UpdateSeconds;
        foreach (Crop c in Crop.All)
        {
            history[c.Name].Add(Price(c, region, season));
            if (history[c.Name].Count > HistoryLength) history[c.Name].RemoveAt(0);
            float next = demand[c.Name] + (float)(random.NextDouble() - 0.5) * 0.3f;
            demand[c.Name] = Math.Max(0.7f, Math.Min(1.4f, next));
            supply[c.Name] *= 0.8f;
        }
    }
}

// The player's money, seeds, storage and unlocked regions.
public class Farm
{
    public const int FertiliserCost = 5;
    public const int TreatCost = 5;
    public const int StorageSize = 60;
    public const int ShelfSize = 30;
    public const int PahadGoal = 200;
    public const int HimalGoal = 500;

    public int Money = 100;
    public int TotalEarned;
    public readonly Dictionary<string, int> Seeds = new Dictionary<string, int>();
    public readonly Dictionary<string, int> Stored = new Dictionary<string, int>();

    public readonly Dictionary<string, int> Shelf = new Dictionary<string, int>();   // on sale at the mart

    public Farm()
    {
        foreach (Crop c in Crop.All) { Seeds[c.Name] = 0; Stored[c.Name] = 0; Shelf[c.Name] = 0; }
    }

    public int StoredTotal
    {
        get { int n = 0; foreach (int v in Stored.Values) n += v; return n; }
    }

    public int ShelfTotal
    {
        get { int n = 0; foreach (int v in Shelf.Values) n += v; return n; }
    }

    // Move crops from storage to the mart shelf. Returns how many moved.
    public int Stock(Crop crop)
    {
        int move = Math.Min(Stored[crop.Name], ShelfSize - ShelfTotal);
        Stored[crop.Name] -= move;
        Shelf[crop.Name] += move;
        return move;
    }

    public int Unstock(Crop crop)
    {
        int move = Math.Min(Shelf[crop.Name], StorageSize - StoredTotal);
        Shelf[crop.Name] -= move;
        Stored[crop.Name] += move;
        return move;
    }

    // A customer picks something from the shelf. Crops in demand are picked more.
    public Crop CustomerChoice(Market market, Random random)
    {
        float total = 0f;
        foreach (Crop c in Crop.All) if (Shelf[c.Name] > 0) total += market.Demand(c);
        if (total <= 0f) return null;

        float roll = (float)random.NextDouble() * total;
        Crop last = null;
        foreach (Crop c in Crop.All)
        {
            if (Shelf[c.Name] <= 0) continue;
            last = c;
            roll -= market.Demand(c);
            if (roll <= 0f) break;
        }
        return last;
    }

    public bool Unlocked(RegionType r)
    {
        return r == RegionType.Terai || TotalEarned >= (r == RegionType.Pahad ? PahadGoal : HimalGoal);
    }

    bool Pay(int cost)
    {
        if (Money < cost) return false;
        Money -= cost;
        return true;
    }

    public bool BuySeed(Crop crop)
    {
        if (!Pay(crop.SeedCost)) return false;
        Seeds[crop.Name]++;
        return true;
    }

    public bool Plant(Plot plot, Crop crop, bool rightSeason = true)
    {
        if (plot.State != CropState.Empty || plot.BlockedSeconds > 0f || Seeds[crop.Name] <= 0) return false;
        Seeds[crop.Name]--;
        plot.Plant(crop, !rightSeason);
        return true;
    }

    public bool Harvest(Plot plot)
    {
        if (plot.State != CropState.Ready || plot.IsDead) return false;
        if (StoredTotal + plot.Yield() > StorageSize) return false;
        Stored[plot.Crop.Name] += plot.Yield();
        plot.Clear();
        return true;
    }

    public bool Sell(Crop crop, Market market, RegionType region, Season season)
    {
        // Only what is on the mart shelf can be bought.
        if (Shelf[crop.Name] <= 0) return false;
        int price = market.Price(crop, region, season);
        Shelf[crop.Name]--;
        Money += price;
        TotalEarned += price;
        market.Sold(crop);
        return true;
    }

    public bool Fertilise(Plot plot)
    {
        if (plot.Soil >= 100f || !Pay(FertiliserCost)) return false;
        plot.Fertilise();
        return true;
    }

    public bool Treat(Plot plot)
    {
        if (!plot.IsSick || !Pay(TreatCost)) return false;
        plot.Treat();
        return true;
    }

    public bool Protect(RegionFarm farm, Season season)
    {
        if (farm.Protected || !Pay(RegionFarm.ProtectCost)) return false;
        farm.Protect(season);
        return true;
    }

    public bool Irrigate(RegionFarm farm)
    {
        if (farm.Irrigated || !Pay(RegionFarm.IrrigationCost)) return false;
        farm.Irrigated = true;
        return true;
    }

    public bool Expand(RegionFarm farm)
    {
        if (farm.Plots.Count >= RegionFarm.MaxPlots || !Pay(farm.ExpandCost)) return false;
        farm.Grow(farm.NextSize);
        return true;
    }

    // If there is no way left to earn money, give enough to start again.
    public bool Rescue(RegionFarm farm)
    {
        if (Money >= 35 || StoredTotal > 0 || ShelfTotal > 0) return false;
        foreach (Crop c in Crop.All) if (c.GrowsIn(farm.Type) && Seeds[c.Name] > 0) return false;
        foreach (Plot p in farm.Plots) if (p.State != CropState.Empty && !p.IsDead) return false;
        Money = 35;
        return true;
    }
}
