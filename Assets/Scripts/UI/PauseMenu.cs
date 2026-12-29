// The pause menu (Esc), the region information page and the AI helper list.
using UnityEngine;

public partial class AgriFarmGame
{
    static string About(RegionType type)
    {
        switch (type)
        {
            case RegionType.Terai: return "Flat, warm and wet. Rice, wheat, maize, mustard, lentil, sugarcane and tomato grow here. Watch out for floods in the monsoon.";
            case RegionType.Pahad: return "Green hills with terraced fields. Millet, soybean, ginger, cauliflower and potato grow here. Heavy rain can cause landslides.";
            default: return "High, cold and rocky. Barley, buckwheat and apple grow here. Frost and extreme cold can damage crops.";
        }
    }

    void PauseMenu(float width, float height)
    {
        float x = width / 2 - 250;
        Panel(x, 60, 500, 600, cream);
        Panel(x + 100, 36, 300, 64, wood);
        Shadowed(R(x + 100, 36, 300, 64), "PAUSED", title);

        if (showRegion) { RegionPage(x, 120); return; }
        if (showSettings) { SettingsPage(x, 110); return; }

        if (Press(x + 100, 130, 300, 54, green, "Resume")) { paused = false; Time.timeScale = 1f; }
        if (Press(x + 100, 196, 300, 48, gold, "Region information")) showRegion = true;
        if (Press(x + 100, 256, 300, 48, gold, "Save game")) { Save(); message = "Game saved."; }
        if (Press(x + 100, 316, 146, 48, gold, showAdvice ? "Hide tips" : "Show tips")) showAdvice = !showAdvice;
        if (Press(x + 254, 316, 146, 48, gold, "Settings")) showSettings = true;   // Task 10

        GUI.Label(R(x + 30, 380, 440, 30), "Farm helper says:", label);
        int shown = 0;
        foreach (Advice a in advice)
        {
            if (shown == 3) break;
            Picture(x + 30, 410 + shown * 44, 34, "bulb");
            GUI.Label(R(x + 72, 408 + shown * 44, 400, 40), a.Text, label);
            shown++;
        }
        if (shown == 0) GUI.Label(R(x + 30, 410, 440, 30), "Nothing to suggest right now.", label);

        if (Press(x + 100, 538, 300, 48, gold, "Save and go to menu")) { Save(); open = Station.None; paused = false; Time.timeScale = 1f; inMenu = true; }
        if (Press(x + 100, 594, 300, 48, red, "Quit game"))
        {
            Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    void RegionPage(float x, float y)
    {
        GUI.Label(R(x + 30, y + 10, 440, 30), here.Type + "   |   " + climate.Season + "   |   " + climate.Temperature + " C", label);
        GUI.Label(R(x + 30, y + 44, 440, 90), About(here.Type), label);
        GUI.Label(R(x + 30, y + 140, 440, 24), "Risk now: " + here.RiskName + " (" + Mathf.RoundToInt(here.Risk) + "%)", label);
        GUI.Label(R(x + 30, y + 172, 440, 24), "Seed shop crops and when to sow them:", label);
        float row = y + 200;
        foreach (Crop c in Crop.All)
        {
            if (!c.GrowsIn(here.Type)) continue;
            Picture(x + 30, row, 34, c.Name);
            GUI.Label(R(x + 74, row, 400, 34), c.Name + ": " + c.SeasonNames(here.Type), label);
            row += 40;
        }
        if (Press(x + 100, 590, 300, 44, gold, "Back")) showRegion = false;
    }
}
