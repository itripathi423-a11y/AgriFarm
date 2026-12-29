// The Seed Shop, the Mart with its customers, the bus stop and the small on-screen display.
// This is the second half of AgriFarmGame (that is what "partial" means).
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public partial class AgriFarmGame
{
    enum Station { None, SeedShop, Mart, BusStop }

    // Where things are, found from the objects saved in the scene.
    Vector3 SeedShopAt { get { return view.SeedShop.position; } }
    Vector3 MartAt { get { return view.Mart.position; } }
    Vector3 BusStopAt { get { return view.BusStop.position; } }
    Vector3 CounterSpot { get { return view.Mart.position + new Vector3(-2f, 0, 0); } }   // where customers stand
    Vector3 StreetSpot                                                                      // where they come from
    {
        get
        {
            float z = -36f, x = WorldBuilder.RoadX(here.Type, z);
            return view.transform.position + new Vector3(x, WorldBuilder.FarmY, z);
        }
    }

    class Customer
    {
        public Transform Body;
        public Transform Bag;
        public float Wait = 2.5f;   // seconds spent choosing and paying
        public bool Leaving;
    }

    readonly List<Customer> customers = new List<Customer>();
    readonly System.Random shoppers = new System.Random();
    float nextCustomer = 3f;
    Station nearStation, open;
    bool showAdvice = true;
    string lastSale = "";

    // ---------- Customers ----------
    void ClearCustomers()
    {
        foreach (Customer c in customers) Destroy(c.Body.gameObject);
        customers.Clear();
    }

    Customer NewCustomer()
    {
        Transform root = new GameObject("Customer").transform;
        Color shirt = new Color(Random.Range(0.2f, 0.9f), Random.Range(0.2f, 0.9f), Random.Range(0.2f, 0.9f));
        Shape(PrimitiveType.Capsule, "Legs", new Vector3(0, 0.45f, 0), new Vector3(0.45f, 0.45f, 0.35f), new Color(0.25f, 0.22f, 0.2f)).SetParent(root);
        Shape(PrimitiveType.Capsule, "Body", new Vector3(0, 1.1f, 0), new Vector3(0.6f, 0.45f, 0.45f), shirt).SetParent(root);
        Shape(PrimitiveType.Sphere, "Head", new Vector3(0, 1.7f, 0), new Vector3(0.5f, 0.5f, 0.5f), new Color(0.8f, 0.58f, 0.42f)).SetParent(root);
        Transform bag = Box("Bag", new Vector3(0.45f, 0.85f, 0), new Vector3(0.35f, 0.4f, 0.35f), new Color(0.75f, 0.62f, 0.4f));
        bag.SetParent(root);
        bag.gameObject.SetActive(false);
        root.position = StreetSpot;
        return new Customer { Body = root, Bag = bag };
    }

    void RunCustomers(float seconds)
    {
        // A new customer arrives every few seconds while there is something to buy.
        nextCustomer -= seconds;
        if (nextCustomer <= 0f && farm.ShelfTotal > 0 && customers.Count < 3)
        {
            customers.Add(NewCustomer());
            nextCustomer = Random.Range(5f, 10f);
        }


        int place = 0;
        for (int i = 0; i < customers.Count; i++)
        {
            Customer c = customers[i];
            // People queue behind each other.
            Vector3 target = c.Leaving ? StreetSpot + new Vector3(-1.5f, 0, 0) : CounterSpot + new Vector3(0, 0, -1.2f * place);
            bool first = !c.Leaving && place == 0;
            if (!c.Leaving) place++;

            Vector3 gap = target - c.Body.position;
            if (gap.magnitude > 0.1f)
            {
                c.Body.position += gap.normalized * Mathf.Min(gap.magnitude, 2.5f * seconds);
                continue;
            }

            if (c.Leaving)
            {
                Destroy(c.Body.gameObject);
                customers.RemoveAt(i);
                i--;
                continue;
            }

            if (!first) continue;
            c.Wait -= seconds;
            if (c.Wait > 0f) continue;
            Buy(c);
            c.Leaving = true;
        }
    }

    void Buy(Customer customer)
    {
        Crop crop = farm.CustomerChoice(market, shoppers);
        if (crop == null) return;   // the shelf was emptied while they were walking

        int before = farm.Money;
        int wanted = shoppers.Next(1, 4), got = 0;
        while (got < wanted && farm.Sell(crop, market, here.Type, climate.Season)) got++;
        customer.Bag.gameObject.SetActive(true);
        lastSale = "A customer bought " + got + " " + crop.Name + " for Rs " + (farm.Money - before) + ".";
        message = lastSale;

        if (got == 0) return;
        CoinBurst(MartAt + Vector3.up * 1.8f, 8);
        Float(MartAt + Vector3.up * 3f, "+Rs " + (farm.Money - before), new Color(1f, 0.85f, 0.2f));
        coinBump = Time.unscaledTime + 1f;
        speaker.PlayOneShot(coinSound);
    }

    void DrawShelf()
    {
        int n = 0;
        foreach (Crop c in Crop.All)
            for (int i = 0; i < farm.Shelf[c.Name] && n < shelfItems.Length; i++, n++)
            {
                shelfItems[n].gameObject.SetActive(true);
                Paint(shelfItems[n], CropColor(c.Name));
            }
        for (; n < shelfItems.Length; n++) shelfItems[n].gameObject.SetActive(false);
    }

    static Color CropColor(string crop)
    {
        switch (crop)
        {
            case "Mustard": return Color.yellow;
            case "Buckwheat": return new Color(0.9f, 0.8f, 0.82f);
            case "Millet": return new Color(0.6f, 0.3f, 0.15f);
            case "Maize": return new Color(1f, 0.75f, 0.15f);
            case "Potato": return new Color(0.7f, 0.5f, 0.3f);
            case "Barley": return new Color(0.85f, 0.75f, 0.45f);
            case "Wheat": return new Color(0.95f, 0.7f, 0.25f);
            case "Lentil": return new Color(0.75f, 0.4f, 0.2f);
            case "Sugarcane": return new Color(0.6f, 0.75f, 0.3f);
            case "Tomato": return new Color(0.9f, 0.15f, 0.1f);
            case "Soybean": return new Color(0.75f, 0.8f, 0.35f);
            case "Ginger": return new Color(0.85f, 0.65f, 0.35f);
            case "Cauliflower": return new Color(0.97f, 0.95f, 0.85f);
            case "Apple": return new Color(0.85f, 0.1f, 0.15f);
            default: return new Color(0.95f, 0.93f, 0.8f);   // rice
        }
    }

    // ---------- Walking up to things ----------
    void FindStation()
    {
        nearStation = Station.None;
        if (Flat(player.position - SeedShopAt) < 3f) nearStation = Station.SeedShop;
        if (Flat(player.position - MartAt) < 3f) nearStation = Station.Mart;
        if (Flat(player.position - BusStopAt) < 2.5f) nearStation = Station.BusStop;
        if (open != nearStation) open = Station.None;   // walking away closes the shop
    }

    static float Flat(Vector3 gap) { gap.y = 0; return gap.magnitude; }

    // Number keys pick which seed to plant.
    void ChooseSeed()
    {
        int wanted = 0;
#if ENABLE_INPUT_SYSTEM
        wanted = GameInput.SeedKey();   // Task 10: number keys
        int step = GameInput.SeedStep(); // Task 10: gamepad d-pad left/right cycles the seeds grown here
        if (step != 0)
        {
            for (int tries = 0; tries < Crop.All.Length; tries++)
            {
                selected = (selected + step + Crop.All.Length) % Crop.All.Length;
                if (Crop.All[selected].GrowsIn(here.Type)) break;
            }
            return;
        }
#else
        for (int i = 0; i < 7; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) wanted = i + 1;
#endif
        if (wanted == 0) return;
        int n = 0;
        for (int i = 0; i < Crop.All.Length; i++)
            if (Crop.All[i].GrowsIn(here.Type) && ++n == wanted) selected = i;
    }

    // ---------- Buying seeds ----------
    void BuySeeds(int index, int count)
    {
        Crop c = Crop.All[index];
        int got = 0;
        while (got < count && farm.BuySeed(c)) got++;
        selected = index;
        message = got > 0 ? "Bought " + got + " " + c.Name + " seeds." : "Not enough money.";
        if (got == 0) return;
        Float(SeedShopAt + Vector3.up * 2f, "-Rs " + got * c.SeedCost, new Color(1f, 0.55f, 0.4f), c.Name);
        speaker.PlayOneShot(buySound);
    }
}
