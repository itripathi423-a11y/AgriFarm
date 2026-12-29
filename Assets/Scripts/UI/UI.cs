// Everything drawn on top of the game: panels, buttons, icons, coin animation and sounds.
using System.Collections.Generic;
using UnityEngine;

public partial class AgriFarmGame
{
    // A coin flying to your money, or a "+Rs 24" floating upwards.
    class Effect
    {
        public Vector3 World;
        public float Start;
        public string Text;      // null for a flying coin
        public string Icon;
        public Color Colour;
        public Vector2 Spread;
    }

    readonly List<Effect> effects = new List<Effect>();
    readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
    GUIStyle cream, wood, dark, green, gold, red, grey, label, title, white;
    AudioSource speaker;
    AudioClip coinSound, popSound, buySound;
    AgriAudio audioFx;   // Task 9: real sounds + ambience (null = keep the tones below)
    float shownMoney = 100f;
    float coinBump;

    static readonly Color Ink = new Color(0.24f, 0.14f, 0.07f);

    // ---------- Sounds, made from simple waves ----------
    void BuildSounds()
    {
        speaker = gameObject.AddComponent<AudioSource>();
        if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
        coinSound = Tune("kaching", 0.55f, 0.09f, 988f, 1568f);
        popSound = Tune("pop", 0.16f, 0.05f, 523f, 784f);
        buySound = Tune("buy", 0.2f, 0.06f, 660f, 440f);
        // Task 9: use the Kenney sounds when the audio library is present; the tones above stay as the fallback.
        audioFx = AgriAudio.Create(gameObject);
        if (audioFx != null)
        {
            AudioClip c = audioFx.Coin, p = audioFx.Pop, b = audioFx.Buy;
            if (c != null) coinSound = c;
            if (p != null) popSound = p;
            if (b != null) buySound = b;
        }
    }

    static AudioClip Tune(string name, float seconds, float second, float first, float then)
    {
        const int Rate = 44100;
        float[] wave = new float[(int)(Rate * seconds)];
        for (int i = 0; i < wave.Length; i++)
        {
            float t = i / (float)Rate;
            float note = t < second ? first : then;
            float since = t < second ? t : t - second;
            float fade = Mathf.Exp(-since * 7f) * Mathf.Clamp01(since * 300f) * (1f - i / (float)wave.Length);
            wave[i] = 0.35f * fade * (Mathf.Sin(6.2832f * note * t) + 0.4f * Mathf.Sin(6.2832f * note * 2.01f * t));
        }
        AudioClip clip = AudioClip.Create(name, wave.Length, 1, Rate, false);
        clip.SetData(wave, 0);
        return clip;
    }

    // ---------- Effects ----------
    void Float(Vector3 at, string text, Color colour, string icon = null)
    {
        effects.Add(new Effect { World = at, Start = Time.unscaledTime, Text = text, Colour = colour, Icon = icon });
    }

    void CoinBurst(Vector3 at, int count)
    {
        for (int i = 0; i < count; i++)
            effects.Add(new Effect { World = at, Start = Time.unscaledTime + i * 0.07f, Spread = new Vector2(Random.Range(-90f, 90f), Random.Range(-110f, -20f)) });
    }

    // ---------- Textures and styles ----------
    Texture2D Icon(string name)
    {
        Texture2D picture;
        if (icons.TryGetValue(name, out picture) && picture != null) return picture;

        Art art = Art.Draw(name);
        Color[] pixels = new Color[Art.Size * Art.Size];
        for (int y = 0; y < Art.Size; y++)
            for (int x = 0; x < Art.Size; x++)
            {
                int i = (y * Art.Size + x) * 4;
                // Unity counts rows from the bottom, so flip upside down.
                pixels[(Art.Size - 1 - y) * Art.Size + x] = new Color(art.Pixels[i], art.Pixels[i + 1], art.Pixels[i + 2], art.Pixels[i + 3]);
            }
        picture = new Texture2D(Art.Size, Art.Size);
        picture.wrapMode = TextureWrapMode.Clamp;
        picture.SetPixels(pixels);
        picture.Apply();
        icons[name] = picture;
        return picture;
    }

    // A rounded box with a border and a soft light-to-dark fill.
    static Texture2D Rounded(Color top, Color bottom, Color edge)
    {
        const int S = 48;
        const float R = 14f, Border = 3f;
        Color[] pixels = new Color[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = Mathf.Max(R - (x + 0.5f), (x + 0.5f) - (S - R));
                float dy = Mathf.Max(R - (y + 0.5f), (y + 0.5f) - (S - R));
                float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
                float d = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - R;
                Color c = d > -Border ? edge : Color.Lerp(bottom, top, y / (float)S);
                c.a *= Mathf.Clamp01(0.5f - d);
                pixels[y * S + x] = c;
            }
        Texture2D picture = new Texture2D(S, S);
        picture.wrapMode = TextureWrapMode.Clamp;
        picture.SetPixels(pixels);
        picture.Apply();
        return picture;
    }

    static GUIStyle Skin(Color top, Color bottom, Color edge, Color text)
    {
        GUIStyle s = new GUIStyle();
        s.normal.background = Rounded(top, bottom, edge);
        s.hover.background = Rounded(Color.Lerp(top, Color.white, 0.25f), Color.Lerp(bottom, Color.white, 0.15f), edge);
        s.active.background = Rounded(bottom, top, edge);
        s.normal.textColor = text;
        s.hover.textColor = text;
        s.active.textColor = text;
        s.border = new RectOffset(16, 16, 16, 16);
        s.alignment = TextAnchor.MiddleCenter;
        s.fontStyle = FontStyle.Bold;
        s.wordWrap = true;
        return s;
    }

    GUIStyle Words(Color colour, TextAnchor anchor)
    {
        GUIStyle s = new GUIStyle(GUI.skin.label);
        s.normal.textColor = colour;
        s.hover.textColor = colour;
        s.alignment = anchor;
        s.fontSize = Mathf.RoundToInt(15 * scale);
        s.fontStyle = FontStyle.Bold;
        s.wordWrap = true;
        return s;
    }

    void MakeStyles()
    {
        if (cream == null || cream.normal.background == null)
        {
            cream = Skin(new Color(1f, 0.96f, 0.83f), new Color(0.96f, 0.86f, 0.62f), new Color(0.45f, 0.27f, 0.11f), Ink);
            wood = Skin(new Color(0.72f, 0.47f, 0.22f), new Color(0.5f, 0.3f, 0.13f), new Color(0.27f, 0.15f, 0.06f), Color.white);
            dark = Skin(new Color(0.16f, 0.1f, 0.06f, 0.8f), new Color(0.1f, 0.06f, 0.03f, 0.8f), new Color(0.05f, 0.03f, 0.01f, 0.9f), Color.white);
            green = Skin(new Color(0.55f, 0.85f, 0.25f), new Color(0.27f, 0.6f, 0.12f), new Color(0.14f, 0.34f, 0.06f), Color.white);
            gold = Skin(new Color(1f, 0.88f, 0.35f), new Color(0.95f, 0.62f, 0.08f), new Color(0.5f, 0.28f, 0.02f), Ink);
            red = Skin(new Color(0.95f, 0.4f, 0.3f), new Color(0.72f, 0.15f, 0.1f), new Color(0.4f, 0.06f, 0.04f), Color.white);
            grey = Skin(new Color(0.75f, 0.72f, 0.66f), new Color(0.6f, 0.56f, 0.5f), new Color(0.38f, 0.34f, 0.3f), Color.white);
            label = Words(Ink, TextAnchor.MiddleLeft);
            white = Words(Color.white, TextAnchor.MiddleCenter);
            title = Words(Color.white, TextAnchor.MiddleCenter);
        }
        int size = Mathf.RoundToInt(15 * scale);
        cream.fontSize = wood.fontSize = dark.fontSize = green.fontSize = gold.fontSize = red.fontSize = grey.fontSize = size;
        label.fontSize = white.fontSize = size;
        title.fontSize = Mathf.RoundToInt(24 * scale);
    }

    // ---------- Small building blocks (positions are for a 720 pixel tall screen) ----------
    Rect R(float x, float y, float w, float h) { return new Rect(x * scale, y * scale, w * scale, h * scale); }

    void Panel(float x, float y, float w, float h, GUIStyle style, string text = "") { GUI.Label(R(x, y, w, h), text, style); }

    bool Press(float x, float y, float w, float h, GUIStyle style, string text) { return GUI.Button(R(x, y, w, h), text, style); }

    void Picture(float x, float y, float size, string name) { GUI.DrawTexture(R(x, y, size, size), Icon(name)); }

    // White words with a dark shadow, readable on anything.
    void Shadowed(Rect rect, string text, GUIStyle style)
    {
        Color keep = style.normal.textColor;
        style.normal.textColor = new Color(0.1f, 0.05f, 0.02f, 0.9f);
        GUI.Label(new Rect(rect.x + 2 * scale, rect.y + 2 * scale, rect.width, rect.height), text, style);
        style.normal.textColor = keep;
        GUI.Label(rect, text, style);
    }

    void Bar(float x, float y, float w, float fraction, Color colour)
    {
        GUI.color = new Color(0.2f, 0.12f, 0.06f, 0.9f);
        GUI.DrawTexture(R(x, y, w, 12), Texture2D.whiteTexture);
        GUI.color = colour;
        GUI.DrawTexture(R(x + 2, y + 2, (w - 4) * Mathf.Clamp01(fraction), 8), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    // ---------- The whole screen ----------
    void OnGUI()
    {
        if (!ready) { SetupError(); return; }
        scale = Mathf.Max(0.7f, Screen.height / 720f);
        float width = Screen.width / scale, height = Screen.height / scale;
        MakeStyles();
        LoadSettingsOnce();   // Task 10
        DrawShelf();

        if (inMenu) { MainMenu(width); return; }
        if (paused) { PauseMenu(width, height); return; }
        PlotBubbles();
        StationSigns();
        TopBar(width);
        BottomBar(width, height);
        ExtrasGUI(width, height);   // Task 12
        if (open != Station.None) ShopWindow(width);
        DrawEffects();
        GUI.DrawTexture(R(width / 2 - 2, height / 2 - 2, 4, 4), Texture2D.whiteTexture);   // tiny aim dot
    }

    void MainMenu(float width)
    {
        if (showSettings)   // Settings opened from the start menu
        {
            float px = width / 2 - 250;
            Panel(px, 60, 500, 600, cream);
            Panel(px + 100, 36, 300, 64, wood);
            Shadowed(R(px + 100, 36, 300, 64), "SETTINGS", title);
            SettingsPage(px, 110);
            return;
        }
        float x = width / 2 - 220;
        Panel(x, 90, 440, 500, cream);
        Panel(x + 30, 66, 380, 76, wood);
        Shadowed(R(x + 30, 66, 380, 76), "AGRIFARM", title);
        GUI.Label(R(x + 40, 150, 360, 30), "Farm the Terai, Pahad and Himal", Centered());

        string[] crops = { "Rice", "Maize", "Mustard", "Millet", "Potato", "Barley" };
        for (int i = 0; i < crops.Length; i++)
            Picture(x + 40 + i * 62, 188 + Mathf.Sin(Time.unscaledTime * 3 + i) * 4, 50, crops[i]);

        if (Press(x + 80, 260, 280, 62, green, "NEW GAME")) { NewGame(); shownMoney = farm.Money; Travel(RegionType.Terai); inMenu = false; }
        bool saved = PlayerPrefs.HasKey("money");
        if (Press(x + 80, 332, 280, 52, saved ? gold : grey, saved ? "CONTINUE" : "NO SAVED GAME") && saved)
        {
            NewGame(); Load(); shownMoney = farm.Money; Travel(RegionType.Terai); inMenu = false;
        }
        if (Press(x + 80, 394, 280, 44, gold, "SETTINGS")) showSettings = true;
        GUI.Label(R(x + 40, 444, 360, 140),
            "Move: WASD     Look: mouse     Run: Shift     Jump: Space\nE: plant, harvest, use a shop     Scroll: zoom\n1 to 7: pick a seed     Q: water     F: fertilise\nT: treat sickness     G: protect farm\nH: hide tips     Esc: pause", Centered());
    }

    GUIStyle Centered()
    {
        GUIStyle s = new GUIStyle(label);
        s.alignment = TextAnchor.MiddleCenter;
        return s;
    }

    void TopBar(float width)
    {
        // Money, with a little bounce when it changes.
        float bump = Mathf.Max(0f, coinBump - Time.unscaledTime) * 40f;
        Panel(24, 14, 170, 46, wood);
        Shadowed(R(50, 14, 140, 46), "Rs " + Mathf.RoundToInt(shownMoney), title);
        Picture(8 - bump / 2, 8 - bump / 2, 58 + bump, "coin");

        // Place, season and weather.
        Panel(204, 14, 270, 46, cream);
        Picture(212, 18, 38, climate.Weather.ToString());
        GUI.Label(R(256, 16, 214, 22), here.Type + " - " + climate.Season + " (" + Mathf.CeilToInt(climate.SecondsToNextSeason) + "s)", label);
        GUI.Label(R(256, 35, 214, 22), climate.Temperature + " C,  humidity " + climate.Humidity + "%", label);
        if (dayNight != null) dayNight.DrawClock(R(484, 14, 150, 46));   // Task 8

        if (here.Risk >= 20f)
        {
            Panel(24, 68, 450, 40, here.Risk >= 60f ? red : dark);
            GUI.Label(R(36, 68, 150, 40), here.RiskName + " risk", Words(Color.white, TextAnchor.MiddleLeft));
            Bar(180, 82, 140, here.Risk / 100f, new Color(1f, 0.7f, 0.1f));
            if (here.Protected) GUI.Label(R(330, 68, 130, 40), "Protected", white);
            else if (Press(330, 73, 136, 30, gold, "G: Rs " + RegionFarm.ProtectCost)) Protect();
        }

        if (showAdvice && advice.Count > 0)
        {
            Panel(width - 344, 14, 330, 58, cream);
            Picture(width - 336, 22, 42, "bulb");
            GUI.Label(R(width - 288, 16, 268, 54), advice[0].Text, label);
        }
    }

    void BottomBar(float width, float height)
    {
        int count = 0;
        foreach (Crop c in Crop.All) if (c.GrowsIn(here.Type)) count++;
        float total = count * 74 + 80;
        float x = width / 2 - total / 2, y = height - 98;
        Panel(x - 10, y - 8, total + 18, 102, wood);
        int n = 0;
        for (int i = 0; i < Crop.All.Length; i++)
        {
            Crop c = Crop.All[i];
            if (!c.GrowsIn(here.Type)) continue;
            float sx = x + n * 74;
            n++;
            if (Press(sx, y, 70, 86, i == selected ? gold : cream, "")) selected = i;
            Picture(sx + 11, y + 12, 48, c.Name);
            GUI.Label(R(sx + 7, y + 1, 20, 20), n.ToString(), label);
            GUI.Label(R(sx, y + 62, 70, 22), "x" + farm.Seeds[c.Name], Centered());
            // A green tick-mark badge on crops that can be sown right now.
            if (c.SowsIn(here.Type, climate.Season)) Panel(sx + 44, y - 4, 30, 22, green);
        }
        float store = x + count * 74 + 4;
        Panel(store, y, 74, 86, cream);
        Picture(store + 13, y + 10, 48, "crate");
        GUI.Label(R(store, y + 62, 74, 22), farm.StoredTotal + "/" + Farm.StorageSize, Centered());

        // What is going on.
        string line = message;
        if (nearStation != Station.None && open == Station.None)
            line = "Press E to use the " + (nearStation == Station.SeedShop ? "Seed Shop" : nearStation == Station.Mart ? "Mart" : "Bus Stop");
        if (line != "") Panel(width / 2 - 230, y - 50, 460, 36, dark, line);

        // Details of the plot you are standing by.
        if (nearPlot >= 0 && nearStation == Station.None && here.Plots[nearPlot].State != CropState.Empty)
        {
            Plot p = here.Plots[nearPlot];
            float px = 14, py = height - 150;
            Panel(px, py, 230, 136, cream);
            Picture(px + 10, py + 8, 40, p.Crop.Name);
            GUI.Label(R(px + 56, py + 10, 170, 22), p.Crop.Name, label);
            GUI.Label(R(px + 56, py + 30, 170, 22), p.WrongSeason ? "Wrong season!" : p.IsSick ? "Sick! Press T" : p.Condition.ToString(), label);
            string[] names = { "Water", "Soil", "Health" };
            float[] values = { p.Water, p.Soil, p.Health };
            Color[] colours = { new Color(0.25f, 0.65f, 1f), new Color(0.75f, 0.5f, 0.2f), new Color(0.4f, 0.85f, 0.2f) };
            for (int i = 0; i < 3; i++)
            {
                GUI.Label(R(px + 14, py + 58 + i * 22, 70, 22), names[i], label);
                Bar(px + 82, py + 64 + i * 22, 132, values[i] / 100f, colours[i]);
            }
        }
    }

    // Little markers floating over the plots instead of text.
    void PlotBubbles()
    {
        for (int i = 0; i < here.Plots.Count; i++)
        {
            Plot p = here.Plots[i];
            if (p.State == CropState.Empty && p.BlockedSeconds <= 0f) continue;
            Vector3 s = cam.WorldToScreenPoint(soils[i].position + Vector3.up * 2.2f);
            if (s.z < 0) continue;
            float x = s.x / scale, y = (Screen.height - s.y) / scale;
            float bounce = Mathf.Sin(Time.unscaledTime * 5f + i) * 4f;

            if (p.BlockedSeconds > 0f) Panel(x - 38, y - 12, 76, 26, dark, "Blocked");
            else if (p.WrongSeason) Panel(x - 62, y - 12, 124, 26, red, "Wrong season");
            else if (p.IsDead) Panel(x - 30, y - 12, 60, 26, red, "Dead");
            else if (p.State == CropState.Ready)
            {
                Panel(x - 27, y - 32 + bounce, 54, 54, gold);
                Picture(x - 22, y - 27 + bounce, 44, p.Crop.Name);
            }
            else
            {
                string need = p.IsSick ? "bug" : p.Water < p.Crop.MinWater ? "drop" : null;
                if (need != null) Picture(x - 20, y - 40 + bounce, 40, need);
                Bar(x - 30, y + 2, 60, 1f - p.SecondsLeft / p.Crop.GrowSeconds, new Color(0.5f, 0.9f, 0.2f));
            }
        }
    }

    void StationSigns()
    {
        Sign(SeedShopAt + Vector3.up * 3.6f, "SEED SHOP", green);
        Sign(MartAt + Vector3.up * 3.6f, "MART " + farm.ShelfTotal + "/" + Farm.ShelfSize, red);
        Sign(BusStopAt + Vector3.up * 3f, "BUS STOP", wood);
    }

    void Sign(Vector3 at, string text, GUIStyle style)
    {
        Vector3 s = cam.WorldToScreenPoint(at);
        if (s.z < 0) return;
        Panel(s.x / scale - 62, (Screen.height - s.y) / scale - 16, 124, 32, style, text);
    }

    void ShopWindow(float width)
    {
        float x = width / 2 - 270, y = 112;
        Panel(x, y, 540, 490, cream);
        Panel(x + 90, y - 26, 360, 54, wood);
        Shadowed(R(x + 90, y - 26, 360, 54), open == Station.SeedShop ? "SEED SHOP" : open == Station.Mart ? "MY MART" : "BUS STOP", title);
        if (Press(x + 504, y - 14, 46, 46, red, "X")) { open = Station.None; return; }

        if (open == Station.SeedShop) SeedShopPage(x + 16, y + 40);
        else if (open == Station.Mart) MartPage(x + 16, y + 36);
        else BusPage(x + 16, y + 40);
    }

    void SeedShopPage(float x, float y)
    {
        y -= 10;
        for (int i = 0; i < Crop.All.Length; i++)
        {
            Crop c = Crop.All[i];
            if (!c.GrowsIn(here.Type)) continue;
            bool now = c.SowsIn(here.Type, climate.Season);

            Panel(x, y, 508, 50, cream);
            Picture(x + 8, y + 5, 40, c.Name);
            GUI.Label(R(x + 54, y + 3, 150, 22), c.Name + " (" + farm.Seeds[c.Name] + ")", label);
            Picture(x + 54, y + 27, 18, "coin");
            GUI.Label(R(x + 76, y + 25, 60, 22), c.SeedCost.ToString(), label);
            Panel(x + 160, y + 7, 180, 36, now ? green : grey, now ? "Sow now" : c.SeasonNames(here.Type));
            if (Press(x + 348, y + 6, 70, 38, farm.Money >= c.SeedCost ? gold : grey, "Buy 1")) BuySeeds(i, 1);
            if (Press(x + 424, y + 6, 74, 38, farm.Money >= c.SeedCost * 5 ? gold : grey, "Buy 5")) BuySeeds(i, 5);
            y += 53;
        }

        y += 4;
        if (here.Plots.Count < Max && Press(x, y, 250, 52, gold, "Bigger farm: " + here.NextSize + " plots\nRs " + here.ExpandCost))
        {
            if (farm.Expand(here)) { message = "Your farm is bigger."; speaker.PlayOneShot(coinSound); }
            else message = "Not enough money.";
        }
        if (!here.Irrigated && Press(x + 258, y, 250, 52, gold, "Auto watering\nRs " + RegionFarm.IrrigationCost))
        {
            if (farm.Irrigate(here)) { message = "Irrigation installed."; speaker.PlayOneShot(coinSound); }
            else message = "Not enough money.";
        }
    }

    int martPage;

    void MartPage(float x, float y)
    {
        List<Crop> have = new List<Crop>();
        foreach (Crop c in Crop.All) if (farm.Stored[c.Name] + farm.Shelf[c.Name] > 0) have.Add(c);

        const int PerPage = 6;
        int pages = Mathf.Max(1, (have.Count + PerPage - 1) / PerPage);
        if (martPage >= pages) martPage = 0;

        for (int i = martPage * PerPage; i < have.Count && i < (martPage + 1) * PerPage; i++)
        {
            Crop c = have[i];
            MarketAdvice tip = FarmAI.Trade(c, farm, market, climate);

            Panel(x, y, 508, 58, cream);
            Picture(x + 8, y + 7, 44, c.Name);
            GUI.Label(R(x + 58, y + 5, 108, 24), c.Name, label);
            Picture(x + 58, y + 31, 20, "coin");
            GUI.Label(R(x + 82, y + 29, 80, 24), market.Price(c, here.Type, climate.Season) + " each", label);
            Panel(x + 166, y + 15, 66, 28, tip == MarketAdvice.Sell ? green : gold, tip.ToString().ToUpper());
            GUI.Label(R(x + 242, y + 5, 110, 24), "Stored " + farm.Stored[c.Name], label);
            GUI.Label(R(x + 242, y + 29, 110, 24), "On shelf " + farm.Shelf[c.Name], label);
            if (Press(x + 346, y + 9, 94, 40, farm.Stored[c.Name] > 0 ? green : grey, "Stock") && farm.Stock(c) > 0)
            {
                message = c.Name + " is on sale.";
                speaker.PlayOneShot(popSound);
            }
            if (Press(x + 446, y + 9, 54, 40, farm.Shelf[c.Name] > 0 ? red : grey, "Back")) farm.Unstock(c);
            y += 62;
        }
        if (have.Count == 0) GUI.Label(R(x, y + 60, 508, 80), "Nothing to sell yet.\nHarvest some crops first!", Centered());
        if (pages > 1 && Press(x + 190, y + 4, 128, 36, gold, "Page " + (martPage + 1) + "/" + pages)) martPage = (martPage + 1) % pages;
    }

    void BusPage(float x, float y)
    {
        foreach (RegionFarm r in regions)
        {
            bool unlocked = farm.Unlocked(r.Type);
            int goal = r.Type == RegionType.Pahad ? Farm.PahadGoal : Farm.HimalGoal;
            string text = unlocked ? "Go to " + r.Type : r.Type + " is locked: earn Rs " + goal;
            if (Press(x + 60, y, 388, 66, unlocked ? green : grey, text) && unlocked) { Travel(r.Type); return; }
            if (!unlocked) Bar(x + 130, y + 52, 250, farm.TotalEarned / (float)goal, new Color(1f, 0.8f, 0.15f));
            y += 80;
        }
        if (Press(x + 110, y + 30, 288, 56, gold, "Save and go to menu")) { Save(); open = Station.None; inMenu = true; }
    }

    void DrawEffects()
    {
        float now = Time.unscaledTime;
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            Effect e = effects[i];
            float age = now - e.Start;
            float life = e.Text == null ? 0.8f : 1.4f;
            if (age > life) { effects.RemoveAt(i); continue; }
            if (age < 0f) continue;

            Vector3 s = cam.WorldToScreenPoint(e.World);
            if (s.z < 0) continue;
            float x = s.x / scale, y = (Screen.height - s.y) / scale;

            if (e.Text == null)
            {
                // The coin jumps out, then rushes to the money counter.
                float t = age / life;
                float from = (1 - t) * (1 - t), mid = 2 * t * (1 - t), to = t * t;
                float cx = from * x + mid * (x + e.Spread.x) + to * 36;
                float cy = from * y + mid * (y + e.Spread.y) + to * 36;
                Picture(cx - 17, cy - 17, 34, "coin");
            }
            else
            {
                y -= age * 55f;
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01((life - age) * 3f));
                if (e.Icon != null) Picture(x - 74, y - 18, 40, e.Icon);
                GUIStyle style = Words(e.Colour, TextAnchor.MiddleCenter);
                style.fontSize = Mathf.RoundToInt(24 * scale);
                Shadowed(R(x - 100, y - 18, 220, 40), e.Text, style);
                GUI.color = Color.white;
            }
        }
    }
}
