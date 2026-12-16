using System.Text;

namespace ScrcpyDeck.Models;

public enum ScrcpyShortcutCategory
{
    DisplayAndWindow = 0,
    DeviceNavigation = 1,
    PanelsAndClipboard = 2,
    Camera = 3
}

/// <summary>
/// All built-in keyboard shortcut actions supported by official scrcpy v5.1 (input_manager.c).
/// </summary>
public enum ScrcpyShortcutAction
{
    // Display & Window
    Quit,
    Fullscreen,
    RotateDisplayLeft,
    RotateDisplayRight,
    FlipDisplayHorizontal,
    FlipDisplayVertical,
    PauseDisplay,
    UnpauseDisplay,
    ResetVideo,
    ResizeOneToOne,
    ResizeFit,
    ToggleFpsCounter,

    // Device Navigation & Controls
    Home,
    Back,
    AppSwitch,
    Menu,
    VolumeUp,
    VolumeDown,
    Power,
    TurnScreenOff,
    TurnScreenOn,
    RotateDevice,

    // Panels & Clipboard
    ExpandNotificationPanel,
    ExpandSettingsPanel,
    CollapsePanels,
    CopyClipboard,
    CutClipboard,
    PasteClipboard,
    InjectClipboardText,
    OpenKeyboardSettings,

    // Camera Mode
    CameraTorchOn,
    CameraTorchOff,
    CameraZoomIn,
    CameraZoomOut
}

public sealed class CustomShortcutBinding
{
    public bool Enabled { get; set; } = true;
    public bool UseCustom { get; set; } = false;
    public uint Modifiers { get; set; } = 0;
    public uint VirtualKey { get; set; } = 0;

    public CustomShortcutBinding Clone() => new()
    {
        Enabled = Enabled,
        UseCustom = UseCustom,
        Modifiers = Modifiers,
        VirtualKey = VirtualKey
    };
}

public sealed record ScrcpyShortcutDefinition(
    ScrcpyShortcutAction Action,
    ScrcpyShortcutCategory Category,
    string DisplayNameEn,
    string DisplayNameId,
    string DescriptionEn,
    string DescriptionId,
    string DefaultDisplayLabel,
    uint DefaultVk,
    bool DefaultNeedsShift,
    bool DefaultRequiresMod,
    bool DefaultDoubleTap = false,
    uint AlternateDefaultVk = 0,
    bool AlternateRequiresMod = true,
    bool IsRepeatable = false,
    bool CameraOnly = false,
    bool DisplayOnly = false,
    bool HandledNativelyByApp = false)
{
    public string DisplayName => UI.LocalizationManager.Tr(DisplayNameEn, DisplayNameId);
    public string Description => UI.LocalizationManager.Tr(DescriptionEn, DescriptionId);
}

public static class ScrcpyShortcutCatalog
{
    public const string DefaultShortcutMod = "lalt,rctrl";

    // Win32 Virtual-Key codes used by scrcpy built-in shortcuts
    private const uint VK_BACK = 0x08;
    private const uint VK_LEFT = 0x25;
    private const uint VK_UP = 0x26;
    private const uint VK_RIGHT = 0x27;
    private const uint VK_DOWN = 0x28;
    private const uint VK_F11 = 0x7A;

    private const uint VK_B = 0x42;
    private const uint VK_C = 0x43;
    private const uint VK_F = 0x46;
    private const uint VK_G = 0x47;
    private const uint VK_H = 0x48;
    private const uint VK_I = 0x49;
    private const uint VK_K = 0x4B;
    private const uint VK_M = 0x4D;
    private const uint VK_N = 0x4E;
    private const uint VK_O = 0x4F;
    private const uint VK_P = 0x50;
    private const uint VK_Q = 0x51;
    private const uint VK_R = 0x52;
    private const uint VK_S = 0x53;
    private const uint VK_T = 0x54;
    private const uint VK_V = 0x56;
    private const uint VK_W = 0x57;
    private const uint VK_X = 0x58;
    private const uint VK_Z = 0x5A;

    public static IReadOnlyList<ScrcpyShortcutDefinition> All { get; } =
    [
        // Display & Window
        new(ScrcpyShortcutAction.Fullscreen, ScrcpyShortcutCategory.DisplayAndWindow,
            "Toggle Fullscreen", "Toggle Layar Penuh",
            "Enter or exit Android fullscreen view", "Masuk atau keluar mode layar penuh tampilan Android",
            "MOD + F / F11", VK_F, DefaultNeedsShift: false, DefaultRequiresMod: true,
            AlternateDefaultVk: VK_F11, AlternateRequiresMod: false, HandledNativelyByApp: true),

        new(ScrcpyShortcutAction.Quit, ScrcpyShortcutCategory.DisplayAndWindow,
            "End Session", "Hentikan Sesi",
            "Safely stop the running scrcpy session", "Menghentikan sesi scrcpy yang sedang berjalan secara aman",
            "MOD + Q", VK_Q, DefaultNeedsShift: false, DefaultRequiresMod: true,
            HandledNativelyByApp: true),

        new(ScrcpyShortcutAction.RotateDisplayLeft, ScrcpyShortcutCategory.DisplayAndWindow,
            "Rotate Screen Left", "Putar Tampilan ke Kiri",
            "Rotate video display 90° counterclockwise", "Rotasi tampilan video 90° berlawanan jarum jam",
            "MOD + Left", VK_LEFT, DefaultNeedsShift: false, DefaultRequiresMod: true),

        new(ScrcpyShortcutAction.RotateDisplayRight, ScrcpyShortcutCategory.DisplayAndWindow,
            "Rotate Screen Right", "Putar Tampilan ke Kanan",
            "Rotate video display 90° clockwise", "Rotasi tampilan video 90° searah jarum jam",
            "MOD + Right", VK_RIGHT, DefaultNeedsShift: false, DefaultRequiresMod: true),

        new(ScrcpyShortcutAction.FlipDisplayHorizontal, ScrcpyShortcutCategory.DisplayAndWindow,
            "Flip Screen Horizontally", "Balik Tampilan Horizontal",
            "Mirror or flip the video display horizontally", "Mirror atau balik tampilan video secara horizontal",
            "MOD + Shift + Left", VK_LEFT, DefaultNeedsShift: true, DefaultRequiresMod: true,
            AlternateDefaultVk: VK_RIGHT, AlternateRequiresMod: true),

        new(ScrcpyShortcutAction.FlipDisplayVertical, ScrcpyShortcutCategory.DisplayAndWindow,
            "Flip Screen Vertically", "Balik Tampilan Vertikal",
            "Mirror or flip the video display vertically", "Mirror atau balik tampilan video secara vertikal",
            "MOD + Shift + Up", VK_UP, DefaultNeedsShift: true, DefaultRequiresMod: true,
            AlternateDefaultVk: VK_DOWN, AlternateRequiresMod: true),

        new(ScrcpyShortcutAction.PauseDisplay, ScrcpyShortcutCategory.DisplayAndWindow,
            "Pause Display", "Jeda Tampilan",
            "Freeze the video display on your PC screen", "Membekukan tampilan video di layar PC",
            "MOD + Z", VK_Z, DefaultNeedsShift: false, DefaultRequiresMod: true),

        new(ScrcpyShortcutAction.UnpauseDisplay, ScrcpyShortcutCategory.DisplayAndWindow,
            "Resume Display", "Lanjutkan Tampilan",
            "Resume the paused video display", "Melanjutkan kembali tampilan video yang dijeda",
            "MOD + Shift + Z", VK_Z, DefaultNeedsShift: true, DefaultRequiresMod: true),

        new(ScrcpyShortcutAction.ResetVideo, ScrcpyShortcutCategory.DisplayAndWindow,
            "Reset Video Stream", "Reset Capture Video",
            "Restart the video encoder if frames freeze", "Memulai ulang encoder video jika frame macet",
            "MOD + Shift + R", VK_R, DefaultNeedsShift: true, DefaultRequiresMod: true),

        new(ScrcpyShortcutAction.ResizeOneToOne, ScrcpyShortcutCategory.DisplayAndWindow,
            "Resize 1:1", "Ukuran 1:1",
            "Resize the video window to native device pixels", "Ubah ukuran jendela video sesuai piksel asli perangkat",
            "MOD + G", VK_G, DefaultNeedsShift: false, DefaultRequiresMod: true),

        new(ScrcpyShortcutAction.ResizeFit, ScrcpyShortcutCategory.DisplayAndWindow,
            "Remove Black Borders", "Hapus Border Hitam",
            "Fit window bounds to eliminate black bars", "Sesuaikan jendela untuk menghilangkan ruang hitam",
            "MOD + W", VK_W, DefaultNeedsShift: false, DefaultRequiresMod: true),

        new(ScrcpyShortcutAction.ToggleFpsCounter, ScrcpyShortcutCategory.DisplayAndWindow,
            "Toggle FPS Counter", "Toggle Penghitung FPS",
            "Start or stop FPS logging in the console", "Menampilkan atau menghentikan log FPS di konsol",
            "MOD + I", VK_I, DefaultNeedsShift: false, DefaultRequiresMod: true),

        // Device Navigation & Controls
        new(ScrcpyShortcutAction.Home, ScrcpyShortcutCategory.DeviceNavigation,
            "HOME Button", "Tombol HOME",
            "Press the Android HOME key", "Menekan tombol HOME di perangkat Android",
            "MOD + H", VK_H, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.Back, ScrcpyShortcutCategory.DeviceNavigation,
            "BACK Button", "Tombol BACK",
            "Press the Android BACK key", "Menekan tombol BACK di perangkat Android",
            "MOD + B / Backspace", VK_B, DefaultNeedsShift: false, DefaultRequiresMod: true,
            AlternateDefaultVk: VK_BACK, AlternateRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.AppSwitch, ScrcpyShortcutCategory.DeviceNavigation,
            "Recent Apps", "Tombol Recent Apps",
            "Open the Android recent apps switcher", "Membuka daftar aplikasi terbaru",
            "MOD + S", VK_S, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.Menu, ScrcpyShortcutCategory.DeviceNavigation,
            "MENU Button", "Tombol MENU",
            "Send the Android MENU key to unlock or open options", "Menekan tombol MENU untuk layar kunci atau menu dev",
            "MOD + M", VK_M, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.VolumeUp, ScrcpyShortcutCategory.DeviceNavigation,
            "Volume Up", "Volume Naik",
            "Increase Android device volume", "Menaikkan volume perangkat Android",
            "MOD + Up", VK_UP, DefaultNeedsShift: false, DefaultRequiresMod: true,
            IsRepeatable: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.VolumeDown, ScrcpyShortcutCategory.DeviceNavigation,
            "Volume Down", "Volume Turun",
            "Decrease Android device volume", "Menurunkan volume perangkat Android",
            "MOD + Down", VK_DOWN, DefaultNeedsShift: false, DefaultRequiresMod: true,
            IsRepeatable: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.Power, ScrcpyShortcutCategory.DeviceNavigation,
            "POWER Button", "Tombol POWER",
            "Press the physical power button on Android", "Menekan tombol daya fisik perangkat Android",
            "MOD + P", VK_P, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.TurnScreenOff, ScrcpyShortcutCategory.DeviceNavigation,
            "Turn Off Phone Screen", "Matikan Layar Fisik Ponsel",
            "Turn off the physical phone display while mirroring", "Mematikan layar fisik ponsel sambil tetap mirroring",
            "MOD + O", VK_O, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.TurnScreenOn, ScrcpyShortcutCategory.DeviceNavigation,
            "Turn On Phone Screen", "Nyalakan Layar Fisik Ponsel",
            "Turn the physical phone display back on", "Menyalakan kembali layar fisik ponsel",
            "MOD + Shift + O", VK_O, DefaultNeedsShift: true, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.RotateDevice, ScrcpyShortcutCategory.DeviceNavigation,
            "Rotate Device Orientation", "Putar Orientasi Perangkat",
            "Switch the Android device between portrait and landscape", "Memutar layar perangkat Android portrait atau landscape",
            "MOD + R", VK_R, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        // Panels & Clipboard
        new(ScrcpyShortcutAction.ExpandNotificationPanel, ScrcpyShortcutCategory.PanelsAndClipboard,
            "Open Notifications", "Buka Panel Notifikasi",
            "Pull down the Android notification shade", "Menarik turun panel notifikasi Android",
            "MOD + N", VK_N, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.ExpandSettingsPanel, ScrcpyShortcutCategory.PanelsAndClipboard,
            "Open Quick Settings", "Buka Panel Quick Settings",
            "Expand the Android Quick Settings panel", "Membuka panel pengaturan cepat Android",
            "MOD + N + N", VK_N, DefaultNeedsShift: false, DefaultRequiresMod: true,
            DefaultDoubleTap: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.CollapsePanels, ScrcpyShortcutCategory.PanelsAndClipboard,
            "Close Notification Shade", "Tutup Panel Notifikasi",
            "Collapse notifications and Quick Settings", "Menutup panel notifikasi dan Quick Settings",
            "MOD + Shift + N", VK_N, DefaultNeedsShift: true, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.CopyClipboard, ScrcpyShortcutCategory.PanelsAndClipboard,
            "Copy to Clipboard", "Salin ke Clipboard",
            "Copy selected Android text to the PC clipboard", "Menyalin teks terpilih Android ke clipboard PC",
            "MOD + C", VK_C, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.CutClipboard, ScrcpyShortcutCategory.PanelsAndClipboard,
            "Cut to Clipboard", "Potong ke Clipboard",
            "Cut selected Android text to the PC clipboard", "Memotong teks terpilih Android ke clipboard PC",
            "MOD + X", VK_X, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.PasteClipboard, ScrcpyShortcutCategory.PanelsAndClipboard,
            "Sync & Paste Clipboard", "Sinkron & Tempel Clipboard",
            "Sync the PC clipboard and paste into Android", "Menyinkronkan clipboard PC lalu tempel ke Android",
            "MOD + V", VK_V, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.InjectClipboardText, ScrcpyShortcutCategory.PanelsAndClipboard,
            "Type Clipboard Text", "Ketikkan Teks Clipboard PC",
            "Type PC clipboard text as keystrokes", "Menyuntikkan teks clipboard PC sebagai urutan ketikan",
            "MOD + Shift + V", VK_V, DefaultNeedsShift: true, DefaultRequiresMod: true, DisplayOnly: true),

        new(ScrcpyShortcutAction.OpenKeyboardSettings, ScrcpyShortcutCategory.PanelsAndClipboard,
            "Keyboard Layout Settings", "Pengaturan Keyboard Fisik",
            "Open HID physical keyboard settings on Android", "Membuka pengaturan tata letak keyboard HID di Android",
            "MOD + K", VK_K, DefaultNeedsShift: false, DefaultRequiresMod: true, DisplayOnly: true),

        // Camera Mode
        new(ScrcpyShortcutAction.CameraTorchOn, ScrcpyShortcutCategory.Camera,
            "Turn Camera Torch On", "Nyalakan Senter Kamera",
            "Enable the camera flash while Camera mode is active", "Menyalakan lampu flash kamera saat mode Kamera aktif",
            "MOD + T", VK_T, DefaultNeedsShift: false, DefaultRequiresMod: true, CameraOnly: true),

        new(ScrcpyShortcutAction.CameraTorchOff, ScrcpyShortcutCategory.Camera,
            "Turn Camera Torch Off", "Matikan Senter Kamera",
            "Disable the camera flash while Camera mode is active", "Mematikan lampu flash kamera saat mode Kamera aktif",
            "MOD + Shift + T", VK_T, DefaultNeedsShift: true, DefaultRequiresMod: true, CameraOnly: true),

        new(ScrcpyShortcutAction.CameraZoomIn, ScrcpyShortcutCategory.Camera,
            "Camera Zoom In", "Perbesar Zoom Kamera",
            "Zoom in while Camera mode is active", "Memperbesar zoom kamera saat mode Kamera aktif",
            "MOD + Up", VK_UP, DefaultNeedsShift: false, DefaultRequiresMod: true,
            IsRepeatable: true, CameraOnly: true),

        new(ScrcpyShortcutAction.CameraZoomOut, ScrcpyShortcutCategory.Camera,
            "Camera Zoom Out", "Perkecil Zoom Kamera",
            "Zoom out while Camera mode is active", "Memperkecil zoom kamera saat mode Kamera aktif",
            "MOD + Down", VK_DOWN, DefaultNeedsShift: false, DefaultRequiresMod: true,
            IsRepeatable: true, CameraOnly: true)
    ];

    public static IReadOnlyDictionary<ScrcpyShortcutAction, ScrcpyShortcutDefinition> ByAction { get; } =
        All.ToDictionary(d => d.Action);

    public static string GetCategoryLabel(ScrcpyShortcutCategory category) => category switch
    {
        ScrcpyShortcutCategory.DisplayAndWindow => UI.LocalizationManager.Tr("Display & Window", "Tampilan & Jendela"),
        ScrcpyShortcutCategory.DeviceNavigation => UI.LocalizationManager.Tr("Navigation & Device", "Navigasi & Perangkat"),
        ScrcpyShortcutCategory.PanelsAndClipboard => UI.LocalizationManager.Tr("Panels & Clipboard", "Panel & Clipboard"),
        ScrcpyShortcutCategory.Camera => UI.LocalizationManager.Tr("Camera Mode", "Mode Kamera"),
        _ => UI.LocalizationManager.Tr("Other", "Lainnya")
    };

    public static string FormatShortcutModReadable(string? shortcutModSpec)
    {
        var spec = string.IsNullOrWhiteSpace(shortcutModSpec) ? DefaultShortcutMod : shortcutModSpec.Trim().ToLowerInvariant();
        var groups = spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var formatted = new List<string>(groups.Length);
        foreach (var g in groups)
        {
            var keys = g.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(k => k switch
                {
                    "lalt" => "Left Alt",
                    "ralt" => "Right Alt",
                    "lctrl" => "Left Ctrl",
                    "rctrl" => "Right Ctrl",
                    "lsuper" => "Left Win",
                    "rsuper" => "Right Win",
                    _ => k
                });
            formatted.Add(string.Join("+", keys));
        }

        return formatted.Count > 0 ? string.Join(" / ", formatted) : "Left Alt / Right Ctrl";
    }

    public static string NormalizeShortcutModSpec(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return DefaultShortcutMod;
        }

        string[] validTokens = ["lctrl", "rctrl", "lalt", "ralt", "lsuper", "rsuper"];
        var validSet = new HashSet<string>(validTokens, StringComparer.OrdinalIgnoreCase);

        var cleanedGroups = new List<string>();
        foreach (var group in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = group.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(p => validSet.Contains(p))
                .Select(p => p.ToLowerInvariant())
                .Distinct()
                .ToList();
            if (parts.Count > 0)
            {
                cleanedGroups.Add(string.Join('+', parts));
            }
        }

        return cleanedGroups.Count > 0 ? string.Join(',', cleanedGroups) : DefaultShortcutMod;
    }

    public static string FormatDefaultWithMod(ScrcpyShortcutDefinition def, string? shortcutModSpec)
    {
        var primary = GetPrimaryModDisplayName(shortcutModSpec);
        return def.DefaultDisplayLabel.Replace("MOD", primary, StringComparison.Ordinal);
    }

    public static string GetPrimaryModDisplayName(string? shortcutModSpec)
    {
        var normalized = NormalizeShortcutModSpec(shortcutModSpec);
        var firstGroup = normalized.Split(',')[0];
        var sb = new StringBuilder();
        foreach (var part in firstGroup.Split('+'))
        {
            if (sb.Length > 0) sb.Append('+');
            sb.Append(part switch
            {
                "lalt" => "LAlt",
                "ralt" => "RAlt",
                "lctrl" => "LCtrl",
                "rctrl" => "RCtrl",
                "lsuper" => "LWin",
                "rsuper" => "RWin",
                _ => "MOD"
            });
        }

        return sb.Length > 0 ? sb.ToString() : "LAlt";
    }
}
