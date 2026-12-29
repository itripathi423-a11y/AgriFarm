// The game manager. It lives in the saved scene (object "Managers > AgriFarmGame").
// The land, houses, trees and shops are already in the scene; this script only runs the game:
// the player, the camera, farming, weather, the market and the menus.
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]   // Task 11: these statics are caches/constants, safe to keep
public partial class AgriFarmGame : MonoBehaviour
{
    // These are filled in by the menu AgriFarm > Build Scene.
    public RegionView[] Regions;
    public Transform Player;
    public Camera Cam;
    public Light Sun;

    const float WalkSpeed = 4.5f, RunSpeed = 8f, JumpSpeed = 6.5f, Gravity = 20f, Reach = 2.2f, Border = 140f;

    Farm farm;
    Climate climate;
    Market market;
    RegionFarm[] regions;
    RegionFarm here;
    RegionView view;
    List<Advice> advice = new List<Advice>();

    const int Max = RegionFarm.MaxPlots;
    PlantModel[][] plants;               // crops are the only things spawned while playing
    readonly Transform[] drops = new Transform[160];
    CharacterController body;
    readonly List<Transform> limbs = new List<Transform>();   // legs and arms that swing
    Material sky;
    float walkTime, yaw, pitch = 18f, distance = 6f, fall;
    Vector3 camSpeed;

    bool ready, inMenu = true, paused, showRegion;
    float scale = 1f;       // menu size
    int selected;          // index into Crop.All of the seed we will plant
    int nearPlot = -1;
    string message = "";

    Transform[] soils { get { return view.Soils; } }
    Transform[] shelfItems { get { return view.Shelf; } }
    Transform player { get { return Player; } }
    Camera cam { get { return Cam; } }

    void Start()
    {
        if (Regions == null || Regions.Length < 3 || Player == null || Regions[0] == null)
        {
            Regions = FindObjectsByType<RegionView>();
            System.Array.Sort(Regions, (a, b) => ((int)a.Type).CompareTo((int)b.Type));
        }
        if (Cam == null) Cam = Camera.main;
        if (Sun == null) Sun = FindAnyObjectByType<Light>();
        if (Player == null)
        {
            GameObject found = GameObject.Find("Farmer");
            if (found != null) Player = found.transform;
        }
        if (Regions.Length < 3 || Player == null || Cam == null) return;   // OnGUI explains what to do

        body = Player.GetComponent<CharacterController>();
        foreach (Transform child in Player)
            if (child.name.EndsWith(" joint")) limbs.Add(child);

        WorldBuilder.Template = Regions[0].Template;
        if (RenderSettings.skybox != null)
        {
            sky = new Material(RenderSettings.skybox);   // our own copy, so weather never changes the saved file
            RenderSettings.skybox = sky;
        }

        NewGame();
        BuildSounds();
        BuildRain();
        weatherFx = WeatherFX.Create(gameObject);   // Task 6: particle weather (null = keep the cube rain)
        upgrades = FarmUpgradeVisuals.Create(gameObject);   // Task 7: irrigation and protection you can see
        dayNight = DayNight.Create(gameObject);             // Task 8: day/night cycle (visual only)
        plants = new PlantModel[3][];
        for (int r = 0; r < 3; r++)
        {
            plants[r] = new PlantModel[Max];
            Transform holder = new GameObject("Crops").transform;
            holder.SetParent(Regions[r].transform, false);
            for (int i = 0; i < Max; i++) plants[r][i] = new PlantModel(Regions[r].Soils[i].position, holder);
        }
        ready = true;
        Travel(RegionType.Terai);
        SetCursor(false);
    }

    void NewGame()
    {
        int seed = System.Environment.TickCount;
        farm = new Farm();
        climate = new Climate(seed);
        market = new Market(seed + 1);
        regions = new[] { new RegionFarm(RegionType.Terai), new RegionFarm(RegionType.Pahad), new RegionFarm(RegionType.Himal) };
        here = regions[0];
    }

    // Shown if the scene has not been built yet.
    void SetupError()
    {
        GUI.Label(new Rect(20, 20, 900, 120),
            "AgriFarm: this scene is not built yet.\nIn the top menu choose  AgriFarm > Build Scene,  press Ctrl+S, then press Play.");
    }

    // ---------- Saving ----------
    // Money, seeds, storage and upgrades are saved. Since Task 11 growing crops are saved too (FarmSave.cs).
    void Save()
    {
        PlayerPrefs.SetInt("money", farm.Money);
        PlayerPrefs.SetInt("earned", farm.TotalEarned);
        foreach (Crop c in Crop.All)
        {
            PlayerPrefs.SetInt("shelf" + c.Name, farm.Shelf[c.Name]);
            PlayerPrefs.SetInt("seed" + c.Name, farm.Seeds[c.Name]);
            PlayerPrefs.SetInt("store" + c.Name, farm.Stored[c.Name]);
        }
        foreach (RegionFarm r in regions)
        {
            PlayerPrefs.SetInt("water" + r.Type, r.Irrigated ? 1 : 0);
            PlayerPrefs.SetInt("size" + r.Type, r.Plots.Count);
        }
        SaveGrowing();   // Task 11
        SaveExtras();    // Task 12
        PlayerPrefs.Save();
    }

    void Load()
    {
        farm.Money = PlayerPrefs.GetInt("money", 100);
        farm.TotalEarned = PlayerPrefs.GetInt("earned", 0);
        foreach (Crop c in Crop.All)
        {
            farm.Shelf[c.Name] = PlayerPrefs.GetInt("shelf" + c.Name, 0);
            farm.Seeds[c.Name] = PlayerPrefs.GetInt("seed" + c.Name, 0);
            farm.Stored[c.Name] = PlayerPrefs.GetInt("store" + c.Name, 0);
        }
        foreach (RegionFarm r in regions)
        {
            r.Irrigated = PlayerPrefs.GetInt("water" + r.Type, 0) == 1;
            r.Grow(PlayerPrefs.GetInt("size" + r.Type, 9));
        }
        LoadGrowing();   // Task 11
        LoadExtras();    // Task 12
    }

    // ---------- Small helpers the shops and menus use ----------
    static Transform Shape(PrimitiveType type, string name, Vector3 position, Vector3 size, Color color)
    {
        return WorldBuilder.Shape(type, name, position, size, color, null, false);
    }

    static Transform Box(string name, Vector3 position, Vector3 size, Color color)
    {
        return WorldBuilder.Box(name, position, size, color, null, false);
    }

    // Task 11: a property block instead of .material, so painting never makes a new material copy.
    static MaterialPropertyBlock paintBlock;
    static readonly int PaintBase = Shader.PropertyToID("_BaseColor"), PaintColor = Shader.PropertyToID("_Color");
    static void Paint(Transform t, Color color)
    {
        if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
        var r = t.GetComponent<Renderer>();
        r.GetPropertyBlock(paintBlock);
        paintBlock.SetColor(PaintBase, color); paintBlock.SetColor(PaintColor, color);
        r.SetPropertyBlock(paintBlock);
    }

    // Rain and snow: a few cubes that follow the player.
    void BuildRain()
    {
        Transform weather = new GameObject("Weather").transform;
        for (int i = 0; i < drops.Length; i++)
        {
            drops[i] = Shape(PrimitiveType.Cube, "Drop", Vector3.zero, Vector3.one, Color.white);
            drops[i].SetParent(weather, true);
            drops[i].localPosition = new Vector3(Random.Range(-16f, 16f), Random.Range(-2f, 12f), Random.Range(-16f, 16f));
            drops[i].gameObject.SetActive(false);
        }
    }

    // The little plants standing on one plot. Each crop has its own shape.
    class PlantModel
    {
        readonly Transform root;
        readonly List<Transform> stems = new List<Transform>();
        readonly List<Transform> tops = new List<Transform>();
        string built = "";

        public PlantModel(Vector3 at, Transform parent)
        {
            root = new GameObject("Plants").transform;
            root.SetParent(parent, true);
            root.position = at;
            root.gameObject.SetActive(false);
        }

        public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); }

        void Build(string crop)
        {
            built = crop;
            foreach (GameObject g in artPlants) Destroy(g);
            artPlants.Clear(); leafRenderers.Clear(); leafColors.Clear(); produceRenderers.Clear(); art = null; artStage = -1;
            foreach (Transform t in stems) Destroy(t.gameObject);
            foreach (Transform t in tops) Destroy(t.gameObject);
            stems.Clear();
            tops.Clear();

            bool low = crop == "Potato" || crop == "Lentil" || crop == "Soybean" || crop == "Cauliflower" || crop == "Tomato";
            float height = crop == "Sugarcane" ? 2.1f : crop == "Maize" ? 1.7f : crop == "Apple" ? 1.5f
                         : low ? 0.45f : crop == "Mustard" || crop == "Buckwheat" || crop == "Ginger" ? 0.9f : 1.2f;
            float thick = crop == "Sugarcane" || crop == "Apple" ? 0.18f : crop == "Maize" ? 0.16f : 0.08f;
            Vector3 head = crop == "Apple" ? new Vector3(0.6f, 0.55f, 0.6f)
                         : crop == "Cauliflower" ? new Vector3(0.55f, 0.4f, 0.55f)
                         : low ? new Vector3(0.55f, 0.35f, 0.55f)
                         : crop == "Mustard" || crop == "Buckwheat" || crop == "Ginger" ? new Vector3(0.35f, 0.2f, 0.35f)
                         : new Vector3(0.18f, 0.42f, 0.18f);

            root.localScale = Vector3.one;
            for (int i = 0; i < 9; i++)
            {
                Vector3 foot = root.position + new Vector3((i % 3 - 1) * 0.75f, 0, (i / 3 - 1) * 0.75f);
                Transform stem = Shape(PrimitiveType.Cylinder, "Stem", foot + Vector3.up * height / 2f, new Vector3(thick, height / 2f, thick), Color.green);
                Transform top = Shape(PrimitiveType.Sphere, "Top", foot + Vector3.up * height, head, Color.green);
                stem.SetParent(root, true);
                top.SetParent(root, true);
                stems.Add(stem);
                tops.Add(top);
            }
        }

        // ---- Task 5: real crop models from Resources/CropArtLibrary (falls back to the primitives above) ----
        CropArtEntry art;
        int artStage = -1;
        readonly List<GameObject> artPlants = new List<GameObject>();
        readonly List<Renderer> leafRenderers = new List<Renderer>();
        readonly List<Color[]> leafColors = new List<Color[]>();
        readonly List<Renderer> produceRenderers = new List<Renderer>();
        Transform furrows, paddy;
        MaterialPropertyBlock block;
        int lastTint = int.MinValue;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        // Soil ridges and paddy water live beside the plants, so they show on empty owned plots too.
        public void Soil(bool owned, Color soil, bool rice, float water)
        {
            var lib = CropArtLibrary.Get();
            if (lib == null) return;
            if (furrows == null)
            {
                furrows = new GameObject("Furrows").transform;
                furrows.SetParent(root.parent, false);
                furrows.position = root.position;
                for (int i = -1; i <= 1; i++)
                {
                    Transform ridge = Box("Ridge", root.position + new Vector3(i * 0.75f, 0.1f, 0), new Vector3(0.38f, 0.1f, 2.3f), soil);
                    ridge.SetParent(furrows, true);
                }
                paddy = Box("Paddy water", root.position + new Vector3(0, 0.12f, 0), new Vector3(2.45f, 0.02f, 2.45f), Color.white);
                paddy.SetParent(furrows, true);
                if (lib.paddyWater != null) paddy.GetComponent<Renderer>().sharedMaterial = lib.paddyWater;
            }
            if (furrows.gameObject.activeSelf != owned) furrows.gameObject.SetActive(owned);
            if (!owned) return;
            Color ridgeColor = soil * 0.82f; ridgeColor.a = 1f;
            for (int i = 0; i < 3; i++) Paint(furrows.GetChild(i), ridgeColor);
            bool flooded = rice && water > 30f;
            if (paddy.gameObject.activeSelf != flooded) paddy.gameObject.SetActive(flooded);
        }

        bool ShowArt(Plot plot)
        {
            var lib = CropArtLibrary.Get();
            if (lib == null) return false;
            if (art == null || art.crop != plot.Crop.Name) { art = lib.Find(plot.Crop.Name); artStage = -1; }
            if (art == null) return false;

            // old primitive plants (if any were built earlier) are not used with art
            if (stems.Count > 0) { foreach (Transform t in stems) Destroy(t.gameObject); foreach (Transform t in tops) Destroy(t.gameObject); stems.Clear(); tops.Clear(); built = ""; }

            int stage = plot.State == CropState.Seed ? 0 : plot.State == CropState.Growing ? 1 : plot.State == CropState.Mature ? 2 : 3;
            if (stage != artStage) BuildArt(stage);

            // Tint only when something changed (health, sickness, death, stage).
            int key = stage * 100 + (plot.IsDead ? 50 : (int)plot.Condition * 10) + (plot.IsSick ? 1 : 0);
            if (key != lastTint) { Tint(plot, stage); lastTint = key; }
            return true;
        }

        void BuildArt(int stage)
        {
            foreach (GameObject g in artPlants) Destroy(g);
            artPlants.Clear(); leafRenderers.Clear(); leafColors.Clear(); produceRenderers.Clear();
            artStage = stage; lastTint = int.MinValue;
            root.localScale = Vector3.one;

            int n = art.plants;
            int side = n >= 9 ? 3 : n >= 4 ? 2 : 1;
            float gap = side == 3 ? 0.75f : 1.0f;
            var rnd = new System.Random(Mathf.RoundToInt(root.position.x * 31f + root.position.z * 17f) + stage);
            for (int i = 0; i < side * side; i++)
            {
                float ox = side == 1 ? 0 : (i % side - (side - 1) * 0.5f) * gap;
                float oz = side == 1 ? 0 : (i / side - (side - 1) * 0.5f) * gap;
                Vector3 foot = root.position + new Vector3(ox, 0.1f, oz);
                float jitter = 0.88f + (float)rnd.NextDouble() * 0.24f;
                GameObject g = Instantiate(art.stages[stage], foot, Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0), root);
                g.transform.localScale = Vector3.one * art.scales[stage] * jitter;
                artPlants.Add(g);
                foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    var mats = r.sharedMaterials; var cols = new Color[mats.Length];
                    for (int m = 0; m < mats.Length; m++) cols[m] = mats[m] != null && mats[m].HasProperty(BaseColorId) ? mats[m].GetColor(BaseColorId) : Color.white;
                    leafRenderers.Add(r); leafColors.Add(cols);
                }
                // fruit or heads: full size when ready, small when mature
                if (art.produce != null && art.produceCount > 0 && stage >= 2)
                {
                    float s = art.produceScale * (stage == 3 ? 1f : 0.6f) * jitter;
                    for (int k = 0; k < art.produceCount; k++)
                    {
                        float a = (k / (float)art.produceCount) * Mathf.PI * 2f + (float)rnd.NextDouble();
                        float r = art.produceCount == 1 ? 0f : (art.plants == 1 || side == 2 ? 0.35f : 0.12f);
                        Vector3 at = foot + new Vector3(Mathf.Cos(a) * r, art.produceHeight * jitter * (stage == 3 ? 1f : 0.85f) + (float)rnd.NextDouble() * 0.1f, Mathf.Sin(a) * r);
                        GameObject p = Instantiate(art.produce, at, Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0), root);
                        p.transform.localScale = Vector3.one * s;
                        artPlants.Add(p);
                        foreach (Renderer pr in p.GetComponentsInChildren<Renderer>()) produceRenderers.Add(pr);
                    }
                }
            }
        }

        void Tint(Plot plot, int stage)
        {
            if (block == null) block = new MaterialPropertyBlock();
            Color health = plot.IsDead ? new Color(0.27f, 0.19f, 0.11f)
                         : plot.Condition == HealthState.Healthy ? Color.clear
                         : plot.Condition == HealthState.Stressed ? new Color(0.74f, 0.68f, 0.25f)
                         : new Color(0.58f, 0.36f, 0.13f);
            float healthAmount = plot.IsDead ? 0.9f : plot.Condition == HealthState.Healthy ? 0f : plot.Condition == HealthState.Stressed ? 0.5f : 0.7f;
            float ripe = stage == 3 ? art.ripeAmount : stage == 2 ? art.ripeAmount * 0.35f : 0f;
            for (int i = 0; i < leafRenderers.Count; i++)
            {
                Renderer r = leafRenderers[i]; if (r == null) continue;
                Color[] cols = leafColors[i];
                for (int m = 0; m < cols.Length; m++)
                {
                    Color c = Color.Lerp(cols[m], art.ripeTint, ripe);
                    if (healthAmount > 0f) c = Color.Lerp(c, health, healthAmount);
                    if (plot.IsSick && !plot.IsDead) c = Color.Lerp(c, new Color(0.6f, 0.25f, 0.65f), 0.4f);
                    block.Clear(); block.SetColor(BaseColorId, c); r.SetPropertyBlock(block, m);
                }
            }
            foreach (Renderer r in produceRenderers)
            {
                if (r == null) continue;
                block.Clear(); block.SetColor(BaseColorId, plot.IsDead ? new Color(0.35f, 0.28f, 0.2f) : Color.white);
                r.SetPropertyBlock(block);
            }
        }

        public void Show(Plot plot)
        {
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            if (ShowArt(plot)) return;
            if (built != plot.Crop.Name) Build(plot.Crop.Name);

            float grown = plot.State == CropState.Seed ? 0.15f : plot.State == CropState.Growing ? 0.55f
                        : plot.State == CropState.Mature ? 0.85f : 1f;
            root.localScale = new Vector3(1, grown, 1);

            Color leaves = plot.IsDead ? new Color(0.2f, 0.15f, 0.1f)
                         : plot.Condition == HealthState.Healthy ? new Color(0.2f, 0.7f, 0.2f)
                         : plot.Condition == HealthState.Stressed ? new Color(0.7f, 0.7f, 0.2f)
                         : new Color(0.6f, 0.35f, 0.1f);
            if (plot.IsSick) leaves = Color.Lerp(leaves, new Color(0.6f, 0.2f, 0.7f), 0.6f);

            bool flowering = !plot.IsDead && (plot.State == CropState.Mature || plot.State == CropState.Ready);
            Color head = plot.Crop.Name == "Potato" || plot.Crop.Name == "Ginger" ? leaves : CropColor(plot.Crop.Name);

            foreach (Transform t in stems) Paint(t, leaves);
            foreach (Transform t in tops) Paint(t, flowering ? head : leaves);
        }
    }

    // ---------- Travelling ----------
    void Travel(RegionType type)
    {
        view = Regions[(int)type];
        here = regions[(int)type];
        climate.Region = type;
        MovePlayerTo(view.Spawn.position);
        yaw = 0f;
        pitch = 18f;
        // Pick a seed that grows here.
        for (int i = Crop.All.Length - 1; i >= 0; i--) if (Crop.All[i].GrowsIn(type)) selected = i;
        message = "Welcome to the " + type + ".";
        open = Station.None;
        ClearCustomers();
        for (int i = 0; i < Max; i++) view.Soils[i].gameObject.SetActive(i < here.Plots.Count);
    }

    void MovePlayerTo(Vector3 at)
    {
        if (body != null) body.enabled = false;   // a character controller must be off to be moved by hand
        Player.position = at;
        if (body != null) body.enabled = true;
        fall = 0f;
        Cam.transform.position = at + new Vector3(0, 4, -8);
    }

    // ---------- Every frame ----------
    void Update()
    {
        if (!ready) return;
        DrawWorld();
        // The money counter rolls up to the real amount.
        shownMoney = Mathf.MoveTowards(shownMoney, farm.Money, Mathf.Max(30f, Mathf.Abs(farm.Money - shownMoney) * 4f) * Time.unscaledDeltaTime);
        FallingDrops();
        SetCursor(!inMenu && !paused && open == Station.None && dialog == Dialog.None);
        if (inMenu) { Time.timeScale = 1f; MenuCamera(); return; }

        if (Pressed('P'))
        {
            if (open != Station.None) open = Station.None;   // Esc first closes a shop
            else if (dialog != Dialog.None) dialog = Dialog.None;   // Task 12: or the pen / villager window
            else { paused = !paused; showRegion = false; Time.timeScale = paused ? 0f : 1f; }
        }
        if (paused) return;

        MovePlayer();
        FindNearPlot();
        FindStation();
        ChooseSeed();
        if (Pressed('E') && !ExtrasInteract())   // Task 12: villager and animal pen first
        {
            if (nearStation != Station.None) open = open == Station.None ? nearStation : Station.None;
            else UsePlot();
        }
        if (Pressed('H')) showAdvice = !showAdvice;
        if (Pressed('M')) { Save(); open = Station.None; inMenu = true; }
        RunCustomers(Time.deltaTime);
        if (Pressed('Q')) { WaterPlot(); AfterWater(); }          // Task 12: watering can
        if (Pressed('F')) { FertilisePlot(); AfterFertilise(); }  // Task 12: tiller
        if (Pressed('T')) TreatPlot();
        if (Pressed('G')) Protect();
#if UNITY_EDITOR
        // Test shortcut, only inside the Unity editor: U gives money and opens every region.
        if (Pressed('N')) { climate.SkipSeason(); message = "Test mode: now " + climate.Season + "."; }
        if (Pressed('U')) { farm.Money += 500; farm.TotalEarned += 500; message = "Test mode: +Rs 500."; }
#endif

        climate.Tick(Time.deltaTime);
        market.Tick(Time.deltaTime, here.Type, climate.Season);
        // Only the farm you are on moves forward; the others wait for you.
        float riskBefore = here.Risk;
        if (!here.Tick(Time.deltaTime, climate)) FloodBalance(riskBefore);   // Task 12: gentler Terai floods
        else
        {
            message = here.RiskName.ToUpper() + "! Your farm was damaged.";
            if (weatherFx != null) weatherFx.Disaster(here.Type);
            if (audioFx != null) audioFx.Rumble();
        }
        TickExtras(Time.deltaTime);   // Task 12
        if (farm.Rescue(here)) message = "You ran out. Here is Rs 35 to start again.";
        advice = FarmAI.Recommend(farm, here, market, climate);
    }

    // The mouse is hidden and locked while you play, and free in menus and shops.
    void SetCursor(bool playing)
    {
        Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !playing;
    }

    // The main menu: the camera slowly circles the farm.
    void MenuCamera()
    {
        if (view == null) return;
        float a = Time.unscaledTime * 0.08f;
        Vector3 centre = view.transform.position + new Vector3(0, WorldBuilder.FarmY + 1.5f, 0);
        Cam.transform.position = centre + new Vector3(Mathf.Sin(a) * 26f, 9f, Mathf.Cos(a) * 26f);
        Cam.transform.LookAt(centre);
    }

    void LateUpdate()
    {
        if (!ready || inMenu) return;
        if (!paused && open == Station.None) ReadMouse();

        // The camera floats behind the player and slides in front of anything that blocks the view.
        Vector3 pivot = Player.position + Vector3.up * 1.6f;
        Quaternion turn = Quaternion.Euler(pitch, yaw, 0);
        Vector3 wanted = pivot - turn * Vector3.forward * distance;
        RaycastHit hit;
        if (Physics.Linecast(pivot, wanted, out hit)) wanted = hit.point + hit.normal * 0.25f;
        float follow = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        Cam.transform.position = Vector3.Lerp(Cam.transform.position, wanted, follow);
        Cam.transform.LookAt(pivot);
    }

    void ReadMouse()
    {
        Vector2 look = Vector2.zero;
        float zoom = 0f;
#if ENABLE_INPUT_SYSTEM
        // Task 10: mouse and gamepad right stick / triggers (GameInput); same units as before.
        look = GameInput.Look;
        zoom = GameInput.Zoom;
#else
        look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2.5f;
        zoom = Input.GetAxis("Mouse ScrollWheel") * 10f;
#endif
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, -10f, 70f);
        distance = Mathf.Clamp(distance - zoom, 2.5f, 12f);
    }

    void MovePlayer()
    {
        float x = 0, z = 0;
        bool run = false, jump = false;
#if ENABLE_INPUT_SYSTEM
        // Task 10: keyboard (WASD/arrows) or gamepad left stick, through GameInput.
        Vector2 stick = GameInput.Move;
        x = stick.x; z = stick.y;
        run = GameInput.Run;
        jump = GameInput.Jump;
#else
        x = Input.GetAxisRaw("Horizontal");
        z = Input.GetAxisRaw("Vertical");
        run = Input.GetKey(KeyCode.LeftShift);
        jump = Input.GetKeyDown(KeyCode.Space);
#endif
        if (open != Station.None || dialog != Dialog.None) { x = 0; z = 0; jump = false; }   // standing still while shopping or talking

        // Move relative to where the camera looks.
        Quaternion facing = Quaternion.Euler(0, yaw, 0);
        Vector3 direction = facing * new Vector3(x, 0, z);
        if (direction.magnitude > 1f) direction = direction.normalized;
        bool walking = x != 0 || z != 0;
        float speed = run ? RunSpeed : WalkSpeed;

        if (walking)
        {
            // Turn smoothly to face the way we are walking.
            Player.rotation = Quaternion.Slerp(Player.rotation, Quaternion.LookRotation(direction), 12f * Time.deltaTime);
            walkTime += Time.deltaTime * (run ? 14f : 10f);
        }
        for (int i = 0; i < limbs.Count; i++)
        {
            // Opposite arm and leg move together.
            float side = (i == 0 || i == 2) ? 1f : -1f;
            limbs[i].localRotation = Quaternion.Euler(walking ? Mathf.Sin(walkTime) * (run ? 50f : 35f) * side : 0f, 0, 0);
        }

        Vector3 move = direction * speed;
        // Stay inside the region.
        Vector3 local = Player.position - view.transform.position;
        if ((local.x > Border && move.x > 0) || (local.x < -Border && move.x < 0)) move.x = 0;
        if ((local.z > Border && move.z > 0) || (local.z < -Border && move.z < 0)) move.z = 0;

        // Gravity and jumping.
        if (body != null && body.isGrounded)
        {
            fall = -2f;
            if (jump) fall = JumpSpeed;
        }
        else fall -= Gravity * Time.deltaTime;
        move.y = fall;

        if (body != null) body.Move(move * Time.deltaTime);
        else Player.position += move * Time.deltaTime;
    }

    bool Pressed(char key)
    {
#if ENABLE_INPUT_SYSTEM
        return GameInput.Pressed(key);   // Task 10: same keys, plus gamepad buttons
#else
        if (key == 'P') return Input.GetKeyDown(KeyCode.Escape);
        return Input.GetKeyDown((KeyCode)System.Enum.Parse(typeof(KeyCode), key.ToString()));
#endif
    }

    void FindNearPlot()
    {
        nearPlot = -1;
        float best = Reach;
        for (int i = 0; i < here.Plots.Count; i++)
        {
            Vector3 gap = soils[i].position - Player.position;
            gap.y = 0;
            if (gap.magnitude < best) { best = gap.magnitude; nearPlot = i; }
        }
    }

    // ---------- Actions ----------
    Plot Near()
    {
        if (nearPlot >= 0) return here.Plots[nearPlot];
        message = "Walk closer to a plot.";
        return null;
    }

    void UsePlot()
    {
        Plot plot = Near();
        if (plot == null) return;

        if (plot.BlockedSeconds > 0f) message = "Buried by the landslide. Wait a bit.";
        else if (plot.IsDead) { plot.Clear(); message = "Cleared the dead crop."; }
        else if (plot.State == CropState.Ready)
        {
            string crop = plot.Crop.Name;
            int amount = plot.Yield();
            if (farm.Harvest(plot))
            {
                message = "Harvested " + amount + " " + crop + ".";
                Float(soils[nearPlot].position + Vector3.up * 2f, "+" + amount, Color.white, crop);
                speaker.PlayOneShot(popSound);
            }
            else message = "Storage is full. Sell something.";
        }
        else if (plot.State == CropState.Empty)
        {
            Crop crop = Crop.All[selected];
            bool right = crop.SowsIn(here.Type, climate.Season);
            if (farm.Plant(plot, crop, right))
            {
                speaker.PlayOneShot(popSound);
                if (right) message = "Planted " + crop.Name + ".";
                else
                {
                    message = "Wrong season! " + crop.Name + " is sown in " + crop.SeasonNames(here.Type) + ".";
                    Float(soils[nearPlot].position + Vector3.up * 2.5f, "Wrong season!", new Color(1f, 0.4f, 0.3f), crop.Name);
                }
            }
            else message = "No " + crop.Name + " seeds. Visit the Seed Shop.";
        }
        else message = "Still growing.";
    }

    void WaterPlot()
    {
        Plot plot = Near();
        if (plot == null) return;
        plot.AddWater();
        message = "Watered.";
    }

    void FertilisePlot()
    {
        Plot plot = Near();
        if (plot == null) return;
        message = farm.Fertilise(plot) ? "Soil restored." : "Soil is full, or you need Rs " + Farm.FertiliserCost + ".";
    }

    void TreatPlot()
    {
        Plot plot = Near();
        if (plot == null) return;
        message = farm.Treat(plot) ? "Treated." : "Nothing to treat, or you need Rs " + Farm.TreatCost + ".";
    }

    void Protect()
    {
        message = farm.Protect(here, climate.Season) ? "Done. Protected until the season ends."
                : "Already protected, or you need Rs " + RegionFarm.ProtectCost + ".";
    }

    // ---------- Sky, light and weather ----------
    void DrawWorld()
    {
        bool rain = climate.Weather == Weather.Rain, cloud = climate.Weather == Weather.Cloudy;
        Color haze = rain ? new Color(0.45f, 0.5f, 0.57f) : cloud ? new Color(0.68f, 0.73f, 0.78f) : new Color(0.62f, 0.76f, 0.9f);
        if (here.Type == RegionType.Himal && !rain) haze = Color.Lerp(haze, new Color(0.8f, 0.87f, 0.95f), 0.5f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = haze;
        RenderSettings.fogDensity = rain ? 0.012f : cloud ? 0.006f : 0.0028f;

        if (sky != null)
        {
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", rain ? 0.55f : cloud ? 0.9f : 1.25f);
            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", rain ? 1.8f : cloud ? 1.4f : 1f);
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", rain ? new Color(0.45f, 0.48f, 0.52f) : cloud ? new Color(0.6f, 0.62f, 0.66f) : new Color(0.5f, 0.5f, 0.5f));
        }
        // Ambient light is set by hand (not from the sky picture), so it can change every frame for free.
        float dim = rain ? 0.55f : cloud ? 0.8f : 1f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.68f, 0.85f) * dim;
        RenderSettings.ambientEquatorColor = new Color(0.5f, 0.55f, 0.55f) * dim;
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.22f) * dim;
        // The sun is a little lower in autumn and winter.
        float height = climate.Season == Season.Winter ? 32f : climate.Season == Season.Autumn ? 40f : 52f;
        Sun.transform.rotation = Quaternion.Euler(height, -35, 0);
        Sun.intensity = rain ? 0.5f : cloud ? 0.9f : 1.35f;
        if (dayNight != null)
        {
            if (ready && !inMenu && !paused) dayNight.Tick(Time.deltaTime);
            dayNight.Apply(Sun, height, sky, haze);
        }

        for (int i = 0; i < Max; i++) DrawPlot(i);
        if (upgrades != null && ready) upgrades.Drive(view, here);
    }

    WeatherFX weatherFx;
    FarmUpgradeVisuals upgrades;
    DayNight dayNight;

    void FallingDrops()
    {
        bool raining = ready && !inMenu && climate.Weather == Weather.Rain;
        bool snow = raining && climate.Temperature <= 5;
        if (audioFx != null && ready) audioFx.Drive(Player.position, here.Type, raining, snow, dayNight != null && dayNight.IsNight, !inMenu && !paused);
        if (weatherFx != null)
        {
            // Same on/off rule as before; the particles replace the cubes.
            foreach (Transform d in drops) if (d.gameObject.activeSelf) d.gameObject.SetActive(false);
            weatherFx.Drive(raining, snow, Player.position, ready ? here : null, view, climate, inMenu);
            return;
        }
        Vector3 centre = Player.position;
        foreach (Transform d in drops)
        {
            if (d.gameObject.activeSelf != raining) d.gameObject.SetActive(raining);
            if (!raining) continue;
            d.localScale = snow ? new Vector3(0.1f, 0.1f, 0.1f) : new Vector3(0.025f, 0.45f, 0.025f);
            Vector3 p = d.position + Vector3.down * (snow ? 2f : 16f) * Time.deltaTime;
            // The drops live in a box around the player: when one leaves it, it comes back on the other side.
            if (p.y < centre.y - 1f) p.y += 13f;
            if (p.x < centre.x - 16f) p.x += 32f; else if (p.x > centre.x + 16f) p.x -= 32f;
            if (p.z < centre.z - 16f) p.z += 32f; else if (p.z > centre.z + 16f) p.z -= 32f;
            d.position = p;
        }
    }

    void DrawPlot(int i)
    {
        bool owned = i < here.Plots.Count;
        if (soils[i].gameObject.activeSelf != owned) soils[i].gameObject.SetActive(owned);
        PlantModel plant = plants[(int)here.Type][i];
        if (!owned) { plant.Hide(); plant.Soil(false, Color.black, false, 0f); return; }

        Plot plot = here.Plots[i];
        Color soil = Color.Lerp(new Color(0.65f, 0.48f, 0.28f), new Color(0.28f, 0.17f, 0.08f), plot.Water / 100f);
        if (plot.BlockedSeconds > 0f) soil = new Color(0.4f, 0.4f, 0.4f);
        Paint(soils[i], i == nearPlot ? Color.Lerp(soil, Color.white, 0.35f) : soil);
        plant.Soil(true, soil, plot.State != CropState.Empty && plot.Crop.Name == "Rice", plot.Water);

        if (plot.State == CropState.Empty) plant.Hide();
        else plant.Show(plot);
    }
}
