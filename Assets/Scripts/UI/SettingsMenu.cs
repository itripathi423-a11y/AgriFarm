// Task 10: settings page, opened from the pause menu. Saved in PlayerPrefs; nothing here changes gameplay.
using UnityEngine;

public partial class AgriFarmGame
{
    bool showSettings;
    bool settingsLoaded;

    // Called once, from the first OnGUI, so saved settings apply at start.
    void LoadSettingsOnce()
    {
        if (settingsLoaded) return;
        settingsLoaded = true;
        GameInput.LoadSettings();
        Loc.Load();
        AgriAudio.LoadVolumes();
        int q = PlayerPrefs.GetInt("quality", -1);
        if (q >= 0 && q < QualitySettings.names.Length) QualitySettings.SetQualityLevel(q, true);
        if (dayNight != null) dayNight.showClock = PlayerPrefs.GetInt("show_clock", 1) == 1;
    }

    float Slider(float x, float y, string name, float value, float min, float max, string shown)
    {
        GUI.Label(R(x, y, 170, 30), name, label);
        float v = GUI.HorizontalSlider(R(x + 175, y + 10, 190, 20), value, min, max);
        GUI.Label(R(x + 375, y, 70, 30), shown, label);
        return v;
    }

    void SettingsPage(float x, float y)
    {
        float row = y + 10;
        GUI.Label(R(x + 30, row, 440, 30), "Sound", label); row += 34;
        AgriAudio.Master = Slider(x + 30, row, "Master volume", AgriAudio.Master, 0f, 1f, Mathf.RoundToInt(AgriAudio.Master * 100) + "%"); row += 36;
        AgriAudio.Music = Slider(x + 30, row, "Nature sounds", AgriAudio.Music, 0f, 1f, Mathf.RoundToInt(AgriAudio.Music * 100) + "%"); row += 36;
        AgriAudio.Effects = Slider(x + 30, row, "Effects", AgriAudio.Effects, 0f, 1f, Mathf.RoundToInt(AgriAudio.Effects * 100) + "%"); row += 44;
        AudioListener.volume = AgriAudio.Master;

        GUI.Label(R(x + 30, row, 440, 30), "Controls", label); row += 34;
        GameInput.MouseSensitivity = Slider(x + 30, row, "Look speed", GameInput.MouseSensitivity, 0.3f, 2.5f, GameInput.MouseSensitivity.ToString("0.0") + "x"); row += 36;
        if (Press(x + 30, row, 210, 40, gold, GameInput.InvertY ? "Invert look: ON" : "Invert look: OFF")) GameInput.InvertY = !GameInput.InvertY;
        if (dayNight != null && Press(x + 260, row, 210, 40, gold, dayNight.showClock ? "Clock: ON" : "Clock: OFF")) dayNight.showClock = !dayNight.showClock;
        row += 52;

        GUI.Label(R(x + 30, row, 440, 30), "Graphics: " + QualitySettings.names[QualitySettings.GetQualityLevel()], label); row += 34;
        int levels = QualitySettings.names.Length;
        float w = Mathf.Min(140f, 440f / Mathf.Max(1, levels) - 6f);
        for (int i = 0; i < levels; i++)
            if (Press(x + 30 + i * (w + 6), row, w, 40, i == QualitySettings.GetQualityLevel() ? green : gold, QualitySettings.names[i]))
                QualitySettings.SetQualityLevel(i, true);
        row += 52;
        if (Press(x + 30, row, 210, 40, gold, Screen.fullScreen ? "Fullscreen: ON" : "Fullscreen: OFF")) Screen.fullScreen = !Screen.fullScreen;
        if (Press(x + 260, row, 210, 40, gold, Loc.T("Language") + ": " + (Loc.Nepali ? "\u0928\u0947\u092a\u093e\u0932\u0940" : "English"))) Loc.Nepali = !Loc.Nepali;   // Task 12
        row += 46;
        if (!inMenu && Press(x + 30, row, 440, 36, gold, Loc.T("Floods") + " (Terai): " + (ex.gentleFloods ? Loc.T("Gentle") : Loc.T("Normal")))) ex.gentleFloods = !ex.gentleFloods;   // Task 12
        row += 44;


        if (Press(x + 100, 590, 300, 44, gold, "Save and back"))
        {
            AgriAudio.SaveVolumes();
            GameInput.SaveSettings();
            Loc.Save();
            if (!inMenu) SaveExtras();   // from the start menu there is no game loaded to save
            PlayerPrefs.SetInt("quality", QualitySettings.GetQualityLevel());
            if (dayNight != null) PlayerPrefs.SetInt("show_clock", dayNight.showClock ? 1 : 0);
            PlayerPrefs.Save();
            showSettings = false;
        }
    }
}
