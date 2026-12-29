// Task 12: new gameplay, all additive. FarmRules is not changed; this file only uses its public API
// (Farm.Money, Stored, Fertilise, Plot.AddWater ...) and saves its own data in PlayerPrefs ("extras_json").
//  - Livestock: a pen in every region (buffalo / goat / yak) that gives milk to sell; small feed cost per day.
//  - Tools: watering can (Q also waters the plots around you), tiller (F also fertilises the plots around you).
//  - Quests: a 14-step tutorial with small rewards, shown at the top right.
//  - Villager: an NPC by each bus stop with tips, the tool shop and inter-region trade orders.
//  - Flood balance: Terai flood risk rises at 65% of the old speed ("Gentle", default; "Normal" in Settings).
using System;
using System.Collections.Generic;
using UnityEngine;

public partial class AgriFarmGame
{
    enum Dialog { None, Pen, Villager }

    [Serializable] class ExtrasSave
    {
        public int version = 1, quest, tools;
        public int[] animals = new int[3];
        public float[] milk = new float[3];
        public bool gentleFloods = true, talked, watered, soldMilk, traded;
        public int orderCrop = -1, orderLeft, orderRegion = -1; public int orderSeason = -1;
    }

    ExtrasSave ex = new ExtrasSave();
    Dialog dialog;
    ExtrasAssets exAssets;
    readonly Transform[] pens = new Transform[3], villagers = new Transform[3];
    readonly List<GameObject>[] penAnimals = { new List<GameObject>(), new List<GameObject>(), new List<GameObject>() };
    float feedTimer;
    bool extrasBuilt, nearPen, nearVillager;
    string villagerLine = "";

    static readonly string[] AnimalName = { "Buffalo", "Goat", "Yak" };
    static readonly int[] AnimalPrice = { 150, 110, 200 };
    static readonly int[] MilkPrice = { 6, 7, 10 };
    const int MaxAnimals = 3, FeedCost = 2, WateringCanCost = 80, TillerCost = 250;
    const float MilkSeconds = 60f, MilkCap = 10f, GentleFloodRate = 0.65f;

    static readonly string[] QuestText =
    {
        "Buy seeds at the seed shop", "Plant a seed (E on a plot)", "Water a plot (Q)", "Harvest a ripe crop (E)",
        "Sell something at the mart", "Talk to the villager by the bus stop", "Buy a farm animal at the pen",
        "Collect and sell milk", "Earn Rs 200 in total", "Travel to the Pahad", "Grow your farm to 16 plots",
        "Buy a watering can", "Complete a trader's order", "Travel to the Himal",
    };
    static readonly int[] QuestReward = { 5, 5, 5, 10, 10, 5, 15, 10, 25, 20, 20, 15, 30, 40 };

    // ---------- save ----------
    void SaveExtras() { PlayerPrefs.SetString("extras_json", JsonUtility.ToJson(ex)); }
    void LoadExtras()
    {
        string j = PlayerPrefs.GetString("extras_json", "");
        ex = new ExtrasSave();
        if (!string.IsNullOrEmpty(j)) try { JsonUtility.FromJsonOverwrite(j, ex); } catch (Exception) { ex = new ExtrasSave(); }
        if (ex.animals == null || ex.animals.Length != 3) ex.animals = new int[3];
        if (ex.milk == null || ex.milk.Length != 3) ex.milk = new float[3];
        RefreshAnimals();
    }
    void ResetExtras() { ex = new ExtrasSave(); RefreshAnimals(); }

    // ---------- world objects ----------
    Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out RaycastHit hit, 200f, 1 << 0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
        return p;
    }

    void BuildExtras()
    {
        if (extrasBuilt) return;
        extrasBuilt = true;
        exAssets = Resources.Load<ExtrasAssets>("ExtrasAssets");
        for (int r = 0; r < 3 && r < Regions.Length; r++)
        {
            Vector3 o = Regions[r].transform.position;
            // pen west of the farm
            var pen = new GameObject("Animal pen").transform;
            pen.SetParent(Regions[r].transform, false);
            pen.position = Ground(o + new Vector3(-16f, 0, 4f));
            pens[r] = pen;
            for (int k = 0; k < 16; k++)
            {
                int side = k / 4, i = k % 4; float t = (i + 0.5f) / 4f * 8f - 4f;
                Vector3 at = side == 0 ? new Vector3(t, 0, -3.5f) : side == 1 ? new Vector3(t, 0, 3.5f) : side == 2 ? new Vector3(-4f, 0, t * 0.875f) : new Vector3(4f, 0, t * 0.875f);
                if (side == 3 && i == 1) continue;   // a gate gap facing the farm
                Quaternion rot = Quaternion.Euler(0, side < 2 ? 0 : 90, 0);
                Transform post;
                if (exAssets != null && exAssets.fence != null)
                {
                    post = Instantiate(exAssets.fence, pen).transform;
                    post.localPosition = at; post.localRotation = rot; post.localScale = Vector3.one * 2f;
                }
                else post = Shape(PrimitiveType.Cube, "Fence", pen.position + at + Vector3.up * 0.5f, new Vector3(2f, 0.12f, 0.08f), WorldBuilder.Wood);
                post.position = Ground(post.position) + Vector3.up * (exAssets != null && exAssets.fence != null ? 0f : 0.5f);
            }
            Transform trough = Shape(PrimitiveType.Cube, "Trough", Ground(pen.position + new Vector3(2.8f, 0, 2.6f)) + Vector3.up * 0.25f, new Vector3(1.6f, 0.4f, 0.6f), WorldBuilder.Wood);
            trough.SetParent(pen, true);

            // villager by the bus stop
            Vector3 at2 = Ground(o + new Vector3(-7f, 0, -13f));
            Transform npc;
            if (r == 0 && exAssets != null && exAssets.villagerTerai != null)   // realistic Terai villager, no re-skin
                npc = Instantiate(exAssets.villagerTerai, at2, Quaternion.identity).transform;
            else if (exAssets != null && exAssets.villager != null)
            {
                npc = Instantiate(exAssets.villager, at2, Quaternion.identity).transform;
                var skin = exAssets.villagerSkins != null && exAssets.villagerSkins.Length > r ? exAssets.villagerSkins[r] : null;
                if (skin != null)
                    foreach (var rr in npc.GetComponentsInChildren<Renderer>())
                    {
                        var b = new MaterialPropertyBlock(); rr.GetPropertyBlock(b); b.SetTexture("_BaseMap", skin); rr.SetPropertyBlock(b);
                    }
            }
            else npc = Shape(PrimitiveType.Capsule, "Villager", at2 + Vector3.up * 0.9f, new Vector3(0.6f, 0.9f, 0.6f), new Color(0.7f, 0.3f, 0.25f));
            npc.name = "Villager";
            npc.SetParent(Regions[r].transform, true);
            Vector3 look = Regions[r].Spawn.position - npc.position; look.y = 0;
            if (look.sqrMagnitude > 0.01f) npc.rotation = Quaternion.LookRotation(look);
            villagers[r] = npc;
        }
        RefreshAnimals();
    }

    void RefreshAnimals()
    {
        if (!extrasBuilt) return;
        for (int r = 0; r < 3; r++)
        {
            if (pens[r] == null) continue;
            while (penAnimals[r].Count > ex.animals[r]) { Destroy(penAnimals[r][penAnimals[r].Count - 1]); penAnimals[r].RemoveAt(penAnimals[r].Count - 1); }
            while (penAnimals[r].Count < ex.animals[r])
            {
                int k = penAnimals[r].Count;
                Vector3 at = Ground(pens[r].position + new Vector3(-2f + k * 1.9f, 0, -0.8f + (k % 2) * 1.4f));
                GameObject a;
                if (exAssets != null && exAssets.animals[r] != null)
                {
                    a = Instantiate(exAssets.animals[r], at, Quaternion.Euler(0, 40f + k * 70f, 0), pens[r]);
                    var rs = a.GetComponentsInChildren<Renderer>();
                    Bounds b = rs[0].bounds; foreach (var x in rs) b.Encapsulate(x.bounds);
                    a.transform.localScale *= exAssets.animalHeights[r] / Mathf.Max(0.01f, b.size.y);
                    if (exAssets.animalMats[r] != null) foreach (var x in rs) x.sharedMaterial = exAssets.animalMats[r];
                }
                else a = Shape(PrimitiveType.Cube, AnimalName[r], at + Vector3.up * 0.6f, new Vector3(0.8f, 1.1f, 1.6f), new Color(0.25f, 0.22f, 0.2f)).gameObject;
                a.name = AnimalName[r];
                penAnimals[r].Add(a);
            }
        }
    }

    // ---------- every frame (called from Update while playing) ----------
    void TickExtras(float dt)
    {
        BuildExtras();
        int r = (int)here.Type;
        // milk builds up on the farm you are on (like the crops); feed is paid once a day
        for (int i = 0; i < 3; i++) if (i == r && ex.animals[i] > 0) ex.milk[i] = Mathf.Min(MilkCap, ex.milk[i] + ex.animals[i] * dt / MilkSeconds);
        feedTimer += dt;
        float day = dayNight != null ? dayNight.dayLength : 480f;
        if (feedTimer >= day)
        {
            feedTimer = 0f;
            int total = 0; foreach (int n in ex.animals) total += n;
            int cost = Mathf.Min(farm.Money, total * FeedCost);
            if (cost > 0) { farm.Money -= cost; message = "Animal feed: -Rs " + cost + "."; }
        }
        nearPen = pens[r] != null && FlatDist(Player.position - pens[r].position) < 5.2f;
        nearVillager = villagers[r] != null && FlatDist(Player.position - villagers[r].position) < 2.8f;
        UpdateQuests();
        CheckOrder();
    }

    static float FlatDist(Vector3 v) { v.y = 0; return v.magnitude; }

    // E near the pen or villager opens their window. Returns true if it used the key.
    bool ExtrasInteract()
    {
        if (dialog != Dialog.None) { dialog = Dialog.None; return true; }
        if (nearVillager) { dialog = Dialog.Villager; ex.talked = true; villagerLine = Tip(); if (audioFx != null) audioFx.Open(); return true; }
        if (nearPen) { dialog = Dialog.Pen; if (audioFx != null) audioFx.Open(); return true; }
        return false;
    }

    // Tools: called right after the normal water/fertilise action
    List<int> Neighbours()
    {
        var list = new List<int>();
        if (nearPlot < 0) return list;
        Vector3 c = soils[nearPlot].position;
        for (int i = 0; i < here.Plots.Count; i++)
            if (i != nearPlot && FlatDist(soils[i].position - c) < 3.4f) list.Add(i);
        return list;
    }
    void AfterWater()
    {
        if (nearPlot < 0) return;
        ex.watered = true;
        if (ex.tools < 1) return;
        foreach (int i in Neighbours()) if (here.Plots[i].BlockedSeconds <= 0f) here.Plots[i].AddWater();
        message = "Watered this plot and the ones around it.";
    }
    void AfterFertilise()
    {
        if (nearPlot < 0 || ex.tools < 2) return;
        int done = 0;
        foreach (int i in Neighbours()) if (here.Plots[i].Soil < 99f && farm.Fertilise(here.Plots[i])) done++;
        if (done > 0) message = "Tiller: fertilised " + (done + 1) + " plots.";
    }

    // Terai flood balance: called with the risk before Tick, when no disaster happened
    void FloodBalance(float before)
    {
        if (!ex.gentleFloods || here.Type != RegionType.Terai) return;
        float after = here.Risk;
        if (after > before) Set(here, "Risk", before + (after - before) * GentleFloodRate);
    }

    // ---------- quests ----------
    int lastStored = -1;
    float earnedAtStart = -1f;
    void UpdateQuests()
    {
        if (ex.quest >= QuestText.Length) return;
        int seeds = 0; foreach (var kv in farm.Seeds) seeds += kv.Value;
        bool planted = false;
        foreach (Plot p in here.Plots) if (p.State != CropState.Empty) planted = true;
        int stored = farm.StoredTotal;
        bool harvested = lastStored >= 0 && stored > lastStored;
        lastStored = stored;
        if (earnedAtStart < 0) earnedAtStart = farm.TotalEarned;
        int animals = ex.animals[0] + ex.animals[1] + ex.animals[2];
        bool done;
        switch (ex.quest)
        {
            case 0: done = seeds > 0 || planted; break;
            case 1: done = planted; break;
            case 2: done = ex.watered; break;
            case 3: done = harvested || stored > 0; break;
            case 4: done = farm.TotalEarned > earnedAtStart; break;
            case 5: done = ex.talked; break;
            case 6: done = animals > 0; break;
            case 7: done = ex.soldMilk; break;
            case 8: done = farm.TotalEarned >= Farm.PahadGoal; break;
            case 9: done = here.Type == RegionType.Pahad; break;
            case 10: done = here.Plots.Count >= 16; break;
            case 11: done = ex.tools >= 1; break;
            case 12: done = ex.traded; break;
            case 13: done = here.Type == RegionType.Himal; break;
            default: done = false; break;
        }
        if (!done) return;
        int reward = QuestReward[ex.quest];
        farm.Money += reward;
        message = Loc.T("Quest") + ": " + Loc.T(QuestText[ex.quest]) + "  +Rs " + reward;
        Float(Player.position + Vector3.up * 2.4f, "+Rs " + reward, new Color(1f, 0.9f, 0.4f));
        if (audioFx != null) audioFx.Confirm(); else if (speaker != null) speaker.PlayOneShot(coinSound);
        ex.quest++;
        earnedAtStart = farm.TotalEarned;
    }

    // ---------- trade orders: a trader wants a crop that grows in ANOTHER region ----------
    void CheckOrder()
    {
        int r = (int)here.Type;
        if (ex.orderRegion == r && ex.orderSeason == (int)climate.Season && ex.orderCrop >= 0) return;
        // new order for this region this season
        var options = new List<int>();
        for (int i = 0; i < Crop.All.Length; i++) if (!Crop.All[i].GrowsIn(here.Type)) options.Add(i);
        if (options.Count == 0) return;
        ex.orderRegion = r; ex.orderSeason = (int)climate.Season;
        ex.orderCrop = options[(r * 7 + (int)climate.Season * 3 + ex.quest) % options.Count];
        ex.orderLeft = 5;
    }
    int OrderPrice { get { return ex.orderCrop < 0 ? 0 : Mathf.RoundToInt(Crop.All[ex.orderCrop].BasePrice * 1.8f); } }

    string Tip()
    {
        string[] terai = { "In the monsoon the river rises. Dig drains (G) before the rains.", "Rice loves water. Keep the paddy wet.", "Buffalo milk sells well in the market." };
        string[] pahad = { "Heavy rain loosens the hills. Build walls (G) to stop landslides.", "Ginger and potato do well on the terraces.", "Goats are cheap to keep." };
        string[] himal = { "Cold nights can kill crops. Cover them (G) when it freezes.", "Barley and buckwheat grow where nothing else will.", "A yak gives rich milk even in winter." };
        string[] set = here.Type == RegionType.Terai ? terai : here.Type == RegionType.Pahad ? pahad : himal;
        string tip = set[(int)(Time.time / 7f) % set.Length];
        if (advice != null && advice.Count > 0) tip += "\n" + advice[0].Text;
        return tip;
    }

    // ---------- windows ----------
    void ExtrasGUI(float width, float height)
    {
        // quest card under the top bar, right side
        if (ex.quest < QuestText.Length)
        {
            Panel(width - 330, 120, 310, 64, cream);
            GUI.Label(R(width - 318, 122, 290, 24), Loc.T("Quest") + " " + (ex.quest + 1) + "/" + QuestText.Length + "   " + Loc.T("Reward") + ": Rs " + QuestReward[ex.quest], label);
            GUI.Label(R(width - 318, 146, 290, 34), Loc.T(QuestText[ex.quest]), label);
        }
        if (dialog == Dialog.None)
        {
            if (nearVillager) Panel(width / 2 - 130, height - 250, 260, 36, dark, Loc.T("Press E to talk"));
            else if (nearPen) Panel(width / 2 - 130, height - 250, 260, 36, dark, Loc.T("Press E: animal pen"));
            return;
        }
        float x = width / 2 - 260, y = 110;
        Panel(x, y, 520, 420, cream);
        int r = (int)here.Type;
        if (dialog == Dialog.Pen)
        {
            Panel(x + 130, y - 24, 260, 56, wood);
            Shadowed(R(x + 130, y - 24, 260, 56), Loc.T("Animal pen"), title);
            GUI.Label(R(x + 30, y + 50, 460, 28), Loc.T("Animals") + ": " + ex.animals[r] + "/" + MaxAnimals + "  (" + Loc.T(AnimalName[r]) + ")", label);
            GUI.Label(R(x + 30, y + 80, 460, 28), Loc.T("Milk ready") + ": " + Mathf.FloorToInt(ex.milk[r]) + "  (Rs " + MilkPrice[r] + " " + Loc.T("each") + ")", label);
            GUI.Label(R(x + 30, y + 110, 460, 28), Loc.T("Feed per day") + ": Rs " + FeedCost + " / " + Loc.T(AnimalName[r]), label);
            if (ex.animals[r] < MaxAnimals && Press(x + 30, y + 160, 220, 54, gold, Loc.T("Buy") + " " + Loc.T(AnimalName[r]) + "\nRs " + AnimalPrice[r]))
            {
                if (farm.Money >= AnimalPrice[r]) { farm.Money -= AnimalPrice[r]; ex.animals[r]++; RefreshAnimals(); message = "New " + AnimalName[r] + "!"; if (speaker != null) speaker.PlayOneShot(buySound); }
                else { message = Loc.T("Not enough money."); if (audioFx != null) audioFx.Error(); }
            }
            int milk = Mathf.FloorToInt(ex.milk[r]);
            if (milk > 0 && Press(x + 270, y + 160, 220, 54, green, Loc.T("Sell milk") + "\n+Rs " + milk * MilkPrice[r]))
            {
                int pay = milk * MilkPrice[r];
                farm.Money += pay; farm.TotalEarned += pay; ex.milk[r] -= milk; ex.soldMilk = true;
                message = "Sold " + milk + " milk for Rs " + pay + ".";
                if (speaker != null) speaker.PlayOneShot(coinSound);
            }
        }
        else
        {
            string[] names = { "Sita didi", "Hari dai", "Pemba" };
            Panel(x + 130, y - 24, 260, 56, wood);
            Shadowed(R(x + 130, y - 24, 260, 56), names[r], title);
            GUI.Label(R(x + 30, y + 46, 460, 70), villagerLine, label);

            GUI.Label(R(x + 30, y + 126, 460, 26), Loc.T("Tools"), label);
            if (Press(x + 30, y + 154, 220, 58, ex.tools >= 1 ? green : gold, Loc.T("Watering can") + "\n" + (ex.tools >= 1 ? Loc.T("Owned") : "Rs " + WateringCanCost)) && ex.tools < 1)
                BuyTool(1, WateringCanCost, "Watering can: Q " + Loc.T("waters the plots around you too") + ".");
            if (Press(x + 270, y + 154, 220, 58, ex.tools >= 2 ? green : ex.tools >= 1 ? gold : grey, Loc.T("Tiller") + "\n" + (ex.tools >= 2 ? Loc.T("Owned") : "Rs " + TillerCost)) && ex.tools == 1)
                BuyTool(2, TillerCost, "Tiller: F " + Loc.T("fertilises the plots around you too") + ".");

            if (ex.orderCrop >= 0)
            {
                Crop c = Crop.All[ex.orderCrop];
                int have = farm.Stored[c.Name];
                GUI.Label(R(x + 30, y + 226, 460, 26), Loc.T("Trade order") + ": " + c.Name + " x" + ex.orderLeft + ", " + Loc.T("pays") + " Rs " + OrderPrice + " " + Loc.T("each"), label);
                GUI.Label(R(x + 30, y + 252, 460, 26), Loc.T("You have") + ": " + have + "   (" + c.Name + " grows in another region)", label);
                Picture(x + 30, y + 282, 44, c.Name);
                if (ex.orderLeft > 0 && have > 0 && Press(x + 90, y + 282, 220, 48, green, Loc.T("Deliver") + " " + Mathf.Min(have, ex.orderLeft)))
                {
                    int n = Mathf.Min(have, ex.orderLeft);
                    farm.Stored[c.Name] -= n; ex.orderLeft -= n;
                    int pay = n * OrderPrice; farm.Money += pay; farm.TotalEarned += pay; ex.traded = true;
                    message = "Delivered " + n + " " + c.Name + " for Rs " + pay + ".";
                    if (speaker != null) speaker.PlayOneShot(coinSound);
                }
            }
        }
        if (Press(x + 160, y + 350, 200, 48, red, Loc.T("Close"))) dialog = Dialog.None;
    }

    void BuyTool(int level, int cost, string done)
    {
        if (farm.Money < cost) { message = Loc.T("Not enough money."); if (audioFx != null) audioFx.Error(); return; }
        farm.Money -= cost; ex.tools = level; message = done;
        if (speaker != null) speaker.PlayOneShot(buySound);
    }
}
