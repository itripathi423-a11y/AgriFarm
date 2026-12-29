using UnityEngine;
using UnityEngine.InputSystem;

// Task 10: one place for controls. Input System actions with keyboard+mouse AND gamepad bindings.
// The keys are the same as before (WASD, Shift, Space, E Q F T G H M Esc, 1-7, mouse look/scroll);
// a gamepad adds: left stick move, right stick look, A jump, X use (E), Y water (Q), RB fertilise (F),
// LB treat (T), D-pad up protect (G), D-pad left/right change seed, Back/View tips (H), Start pause (Esc),
// B close shop (Esc), triggers zoom, left-stick press run.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]   // Task 11: these statics are caches/constants, safe to keep
public static class GameInput
{
    static InputActionMap map;
    static InputAction move, look, zoom, run, jump, use, water, fertilise, treat, protect, help, menu, pause, seedNext, seedPrev, back;
    static readonly InputAction[] seeds = new InputAction[7];

    public static float MouseSensitivity = 1f;
    public static bool InvertY;

    public static void LoadSettings()
    {
        MouseSensitivity = PlayerPrefs.GetFloat("input_sens", 1f);
        InvertY = PlayerPrefs.GetInt("input_invert", 0) == 1;
    }
    public static void SaveSettings()
    {
        PlayerPrefs.SetFloat("input_sens", MouseSensitivity);
        PlayerPrefs.SetInt("input_invert", InvertY ? 1 : 0);
    }

    static InputAction Button(string name, params string[] paths)
    {
        var a = map.AddAction(name, InputActionType.Button);
        foreach (var p in paths) a.AddBinding(p);
        return a;
    }

    public static void Ensure()
    {
        // Domain reload is off in this project, so the map survives between Play sessions,
        // but the Input System switches every action off when Play stops. Turn it back on.
        if (map != null) { if (!map.enabled) map.Enable(); return; }
        LoadSettings();
        map = new InputActionMap("AgriFarm");
        move = map.AddAction("Move", InputActionType.Value);
        move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
        move.AddBinding("<Gamepad>/leftStick").WithProcessor("stickDeadzone");
        look = map.AddAction("Look", InputActionType.Value);
        look.AddBinding("<Gamepad>/rightStick").WithProcessor("stickDeadzone");
        zoom = map.AddAction("Zoom", InputActionType.Value);
        zoom.AddCompositeBinding("1DAxis").With("Positive", "<Gamepad>/rightTrigger").With("Negative", "<Gamepad>/leftTrigger");
        run = Button("Run", "<Keyboard>/leftShift", "<Keyboard>/rightShift", "<Gamepad>/leftStickPress");
        jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        use = Button("Use", "<Keyboard>/e", "<Gamepad>/buttonWest");
        water = Button("Water", "<Keyboard>/q", "<Gamepad>/buttonNorth");
        fertilise = Button("Fertilise", "<Keyboard>/f", "<Gamepad>/rightShoulder");
        treat = Button("Treat", "<Keyboard>/t", "<Gamepad>/leftShoulder");
        protect = Button("Protect", "<Keyboard>/g", "<Gamepad>/dpad/up");
        help = Button("Tips", "<Keyboard>/h", "<Gamepad>/select");
        menu = Button("Menu", "<Keyboard>/m");
        pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
        back = Button("Back", "<Gamepad>/buttonEast");
        seedNext = Button("SeedNext", "<Gamepad>/dpad/right");
        seedPrev = Button("SeedPrev", "<Gamepad>/dpad/left");
        for (int i = 0; i < 7; i++) seeds[i] = Button("Seed" + (i + 1), "<Keyboard>/" + (i + 1), "<Keyboard>/numpad" + (i + 1));
        map.Enable();
    }

    public static Vector2 Move { get { Ensure(); return Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f); } }
    public static bool Run { get { Ensure(); return run.IsPressed(); } }
    public static bool Jump { get { Ensure(); return jump.WasPressedThisFrame(); } }

    // camera look in the same units the old mouse code used
    public static Vector2 Look
    {
        get
        {
            Ensure();
            Vector2 v = Vector2.zero;
            if (Mouse.current != null) v += Mouse.current.delta.ReadValue() * 0.12f * MouseSensitivity;
            v += look.ReadValue<Vector2>() * 160f * Time.unscaledDeltaTime * MouseSensitivity;
            if (InvertY) v.y = -v.y;
            return v;
        }
    }
    public static float Zoom
    {
        get
        {
            Ensure();
            float z = Mouse.current != null ? Mouse.current.scroll.ReadValue().y * 0.01f : 0f;
            return z + zoom.ReadValue<float>() * 8f * Time.unscaledDeltaTime;
        }
    }

    // same letters the game used before: E Q F T G H M P(=Esc) N U
    public static bool Pressed(char key)
    {
        Ensure();
        switch (key)
        {
            case 'E': return use.WasPressedThisFrame();
            case 'Q': return water.WasPressedThisFrame();
            case 'F': return fertilise.WasPressedThisFrame();
            case 'T': return treat.WasPressedThisFrame();
            case 'G': return protect.WasPressedThisFrame();
            case 'H': return help.WasPressedThisFrame();
            case 'M': return menu.WasPressedThisFrame();
            case 'P': return pause.WasPressedThisFrame() || back.WasPressedThisFrame();
        }
        var k = Keyboard.current;
        if (k == null) return false;
        if (key == 'N') return k.nKey.wasPressedThisFrame;
        if (key == 'U') return k.uKey.wasPressedThisFrame;
        return false;
    }

    // 1..7 from the number keys; 0 if none
    public static int SeedKey()
    {
        Ensure();
        for (int i = 0; i < 7; i++) if (seeds[i].WasPressedThisFrame()) return i + 1;
        return 0;
    }
    // -1 / +1 from the d-pad
    public static int SeedStep()
    {
        Ensure();
        return seedNext.WasPressedThisFrame() ? 1 : seedPrev.WasPressedThisFrame() ? -1 : 0;
    }

    public static bool UsingGamepad { get { return Gamepad.current != null && Gamepad.current.wasUpdatedThisFrame; } }
}
