using System.Collections.Generic;

// Task 12: English / Nepali text for the new screens (quests, villager, animals, tools, settings).
// The older screens are still English. Toggle in Settings; saved in PlayerPrefs ("lang").
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class Loc
{
    public static bool Nepali;

    static readonly Dictionary<string, string> ne = new Dictionary<string, string>
    {
        {"Quest", "काम"}, {"Reward", "इनाम"}, {"All quests done!", "सबै काम सकियो!"},
        {"Buy seeds at the seed shop", "बीउ पसलबाट बीउ किन्नुहोस्"},
        {"Plant a seed (E on a plot)", "बीउ रोप्नुहोस् (खेतमा E)"},
        {"Water a plot (Q)", "खेतमा पानी हाल्नुहोस् (Q)"},
        {"Harvest a ripe crop (E)", "पाकेको बाली काट्नुहोस् (E)"},
        {"Sell something at the mart", "मार्टमा केही बेच्नुहोस्"},
        {"Talk to the villager by the bus stop", "बस बिसौनीको गाउँलेसँग कुरा गर्नुहोस्"},
        {"Buy a farm animal at the pen", "गोठमा पशु किन्नुहोस्"},
        {"Collect and sell milk", "दूध जम्मा गरेर बेच्नुहोस्"},
        {"Earn Rs 200 in total", "जम्मा रु २०० कमाउनुहोस्"},
        {"Travel to the Pahad", "पहाड जानुहोस्"},
        {"Grow your farm to 16 plots", "खेत १६ कित्ता बनाउनुहोस्"},
        {"Buy a watering can", "पानी हाल्ने भाँडो किन्नुहोस्"},
        {"Complete a trader's order", "व्यापारीको अर्डर पूरा गर्नुहोस्"},
        {"Travel to the Himal", "हिमाल जानुहोस्"},
        {"Animal pen", "गोठ"}, {"Villager", "गाउँले"},
        {"Buy", "किन्नुहोस्"}, {"Close", "बन्द"}, {"Sell milk", "दूध बेच्नुहोस्"},
        {"Milk ready", "दूध तयार"}, {"Animals", "पशु"}, {"Feed per day", "दिनको दाना"},
        {"Tools", "औजार"}, {"Watering can", "पानी हाल्ने भाँडो"}, {"Tiller", "टिलर"},
        {"Owned", "छ"}, {"Trade order", "व्यापार अर्डर"}, {"Deliver", "बुझाउनुहोस्"},
        {"Not enough money.", "पैसा पुगेन।"}, {"Press E to talk", "कुरा गर्न E थिच्नुहोस्"},
        {"Press E: animal pen", "गोठ: E थिच्नुहोस्"},
        {"Language", "भाषा"}, {"Floods", "बाढी"}, {"Gentle", "हल्का"}, {"Normal", "सामान्य"},
        {"Buffalo", "भैंसी"}, {"Goat", "बाख्रा"}, {"Yak", "चौंरी"},
        {"waters the plots around you too", "वरिपरिका खेतमा पनि पानी"},
        {"fertilises the plots around you too", "वरिपरिका खेतमा पनि मल"},
        {"wants", "चाहन्छ"}, {"pays", "तिर्छ"}, {"each", "प्रति"}, {"You have", "तपाईंसँग"},
    };

    public static string T(string english) { return Nepali && ne.TryGetValue(english, out string s) ? s : english; }

    public static void Load() { Nepali = UnityEngine.PlayerPrefs.GetInt("lang", 0) == 1; }
    public static void Save() { UnityEngine.PlayerPrefs.SetInt("lang", Nepali ? 1 : 0); }
}
