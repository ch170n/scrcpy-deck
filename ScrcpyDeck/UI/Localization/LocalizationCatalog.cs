using ScrcpyDeck.Models;

namespace ScrcpyDeck.UI.Localization;

/// <summary>
/// Centralized bilingual (English / Bahasa Indonesia) resource catalog for WPF DynamicResource bindings
/// and fallback code-behind string lookups.
/// </summary>
internal static class LocalizationCatalog
{
    public readonly record struct Entry(string Key, string English, string Indonesian);

    public static readonly Entry[] Entries =
    [
        // Common
        new("Str_Common_Ok", "OK", "OK"),
        new("Str_Common_Save", "Save", "Simpan"),
        new("Str_Common_Cancel", "Cancel", "Batal"),
        new("Str_Common_Close", "Close", "Tutup"),
        new("Str_Common_Reset", "Reset", "Reset"),
        new("Str_Common_Default", "Default", "Default"),
        new("Str_Common_Browse", "Browse…", "Pilih…"),
        new("Str_Common_Start", "Start", "Mulai"),
        new("Str_Common_Stop", "Stop", "Berhenti"),
        new("Str_Common_Show", "Show", "Tampilkan"),
        new("Str_Common_Dock", "Dock back", "Kembalikan"),
        new("Str_Common_Fullscreen", "Fullscreen", "Layar Penuh"),

        // Main Menu
        new("Str_Menu_File", "_File", "_File"),
        new("Str_Menu_Start", "_Start", "_Mulai"),
        new("Str_Menu_Stop", "_Stop", "_Berhenti"),
        new("Str_Menu_HideTray", "_Hide to Tray", "_Sembunyikan ke Tray"),
        new("Str_Menu_Exit", "E_xit", "_Keluar"),

        new("Str_Menu_Edit", "_Edit", "_Edit"),
        new("Str_Menu_WirelessSetup", "_Wireless Setup…", "_Wireless Setup…"),
        new("Str_Menu_CustomizeShortcuts", "_Customize scrcpy Shortcuts…", "Kustomisasi _Hotkey scrcpy…"),
        new("Str_Menu_Preferences", "_Preferences…", "_Pengaturan…"),

        new("Str_Menu_View", "_View", "_View"),
        new("Str_Menu_ShowLog", "_Show Log", "_Tampilkan Log"),
        new("Str_Menu_DetachLog", "Pop Out _Log Window", "Pisahkan _Log ke Jendela Terpisah"),
        new("Str_Menu_DockLog", "Dock _Log to Main Window", "Kembalikan _Log ke Jendela Utama"),
        new("Str_Menu_DetachVideo", "Pop Out _Android Screen", "Pisahkan Layar _Android ke Jendela Terpisah"),
        new("Str_Menu_DockVideo", "Dock _Android Screen to Main Window", "Kembalikan Layar _Android ke Jendela Utama"),
        new("Str_Menu_FullscreenVideo", "Android _Fullscreen (F11)", "Mode Layar _Penuh Android (F11)"),
        new("Str_Menu_ExitFullscreenVideo", "Exit _Fullscreen (F11)", "Keluar Layar _Penuh (F11)"),
        new("Str_Menu_DarkMode", "_Dark Mode", "_Dark Mode"),
        new("Str_Menu_LightMode", "_Light Mode", "_Light Mode"),
        new("Str_Menu_ClearLog", "_Clear Log", "_Bersihkan Log"),

        new("Str_Menu_Help", "_Help", "_Help"),
        new("Str_Menu_HelpShortcuts", "_Keyboard & Mouse Shortcuts…", "_Pintasan Keyboard & Mouse…"),
        new("Str_Menu_CopyParams", "_Copy Active Mode Parameters", "_Salin Parameter Mode Aktif"),
        new("Str_Menu_About", "_About ScrcpyDeck…", "_Tentang ScrcpyDeck…"),

        // Main Window Header & Mode Card
        new("Str_Main_OpenPrefsTip", "Open Preferences (all scrcpy modes & options)…", "Buka Pengaturan (semua mode & opsi scrcpy)…"),
        new("Str_Main_ModeSectionHeader", "scrcpy Modes & Feature Combinations (pick and combine freely)", "Mode scrcpy & Kombinasi Fitur (bisa dipilih dan digabung bebas)"),
        new("Str_Main_OperationModeLabel", "Primary mode", "Mode utama"),
        new("Str_Main_OpModeDisplay", "Device Screen (Display Mirroring)", "Layar Perangkat (Mirroring)"),
        new("Str_Main_OpModeVirtualDisplay", "Virtual Display (--new-display)", "Virtual Display (--new-display)"),
        new("Str_Main_OpModeCamera", "Android Camera (--video-source=camera)", "Kamera Android (--video-source=camera)"),
        new("Str_Main_OpModeNoVideo", "No Video (Background Control)", "Tanpa Video (Kontrol Latar Belakang)"),
        new("Str_Main_OpModeOtg", "USB OTG Mode (No ADB / AOAv2)", "Mode OTG USB (Tanpa ADB / AOAv2)"),

        new("Str_Main_Record", "Record", "Rekam"),
        new("Str_Main_RecordTip", "Record video or audio to a file (--record)", "Rekam layar atau audio ke file (--record)"),
        new("Str_Main_ReadOnly", "Read-Only", "Read-Only"),
        new("Str_Main_ReadOnlyTip", "View or record only without sending input (--no-control)", "Hanya lihat atau rekam tanpa kontrol input (--no-control)"),

        new("Str_Main_VdResLabel", "Resolution/DPI", "Resolusi/DPI"),
        new("Str_Main_VdResTip", "Optional, e.g. 1920x1080/320 or leave empty for main display", "Opsional, mis. 1920x1080/320 atau kosongkan untuk ukuran standar"),
        new("Str_Main_VdStartAppLabel", "Start App", "Start App"),
        new("Str_Main_VdStartAppTip", "Optional, e.g. ?firefox or Android package name", "Opsional, mis. ?firefox atau nama paket aplikasi Android"),
        new("Str_Main_VdFlex", "Flex (-x)", "Flex (-x)"),
        new("Str_Main_VdFlexTip", "Resize the virtual display automatically to match the viewer (--flex-display)", "Resolusi virtual display otomatis mengikuti ukuran panel atau jendela (--flex-display)"),

        new("Str_Main_CamFacingLabel", "Camera", "Kamera"),
        new("Str_Main_CamBack", "Back (rear)", "Belakang (back)"),
        new("Str_Main_CamFront", "Front", "Depan (front)"),
        new("Str_Main_CamExternal", "External", "Eksternal"),
        new("Str_Main_CamAny", "ID / Custom", "ID / Bebas"),
        new("Str_Main_CamSizeLabel", "Size (WxH)", "Ukuran (WxH)"),
        new("Str_Main_CamSizeTip", "Optional, e.g. 1920x1080 or 1280x720", "Opsional, mis. 1920x1080 atau 1280x720"),
        new("Str_Main_CamTorch", "Torch", "Torch"),
        new("Str_Main_CamTorchTip", "Turn on the camera flash while streaming (--camera-torch)", "Nyalakan lampu flash kamera saat sesi dimulai (--camera-torch)"),

        new("Str_Main_RecOutputLabel", "Output", "Output"),
        new("Str_Main_RecOutputTip", "Leave empty to auto-save in Videos\\ScrcpyDeck with a timestamp", "Kosongkan untuk simpan otomatis di Videos\\ScrcpyDeck"),
        new("Str_Main_RecNoPlayback", "No Playback", "Tanpa Playback"),
        new("Str_Main_RecNoPlaybackTip", "Record in the background without opening display or audio playback (--no-playback)", "Rekam di latar belakang tanpa membuka tampilan video atau suara (--no-playback)"),

        new("Str_Main_NoAudioTitle", "No Audio (Keep Sound on Phone)", "Matikan Audio (Suara Tetap di Ponsel)"),
        new("Str_Main_NoAudioSubtitle", "Uncheck to stream device audio to this PC", "Matikan centang untuk mengalirkan audio perangkat ke PC"),
        new("Str_Main_GamepadTitle", "PC Gamepad (UHID)", "Gamepad PC (UHID)"),
        new("Str_Main_GamepadSubtitle", "Forward a PC controller directly to Android", "Teruskan controller atau stik PC langsung ke Android"),
        new("Str_Main_KeyboardTitle", "PC Keyboard (UHID)", "Keyboard PC (UHID)"),
        new("Str_Main_KeyboardSubtitle", "Simulate a physical hardware keyboard on Android", "Simulasi keyboard fisik langsung ke Android"),
        new("Str_Main_MouseTitle", "PC Mouse (UHID)", "Mouse PC (UHID)"),
        new("Str_Main_MouseSubtitle", "Lock & steer the PC cursor across the Android screen", "Kunci dan arahkan kursor PC ke layar Android"),
        new("Str_Main_TurnScreenOff", "Turn off device screen (--turn-screen-off)", "Matikan layar fisik ponsel (--turn-screen-off)"),
        new("Str_Main_StayAwake", "Keep device awake (--stay-awake)", "Cegah layar ponsel tidur (--stay-awake)"),

        new("Str_Main_TargetDeviceLabel", "Target device", "Target perangkat"),
        new("Str_Main_HotkeyBtn", "Shortcuts…", "Hotkey…"),
        new("Str_Main_HotkeyBtnTip", "Customize scrcpy shortcuts, modifier keys, and mouse button behavior", "Atur pintasan bawaan scrcpy, tombol kombinasi utama, dan tombol mouse"),
        new("Str_Main_WirelessSetupBtn", "Wireless Setup…", "Wireless Setup…"),
        new("Str_Main_ToggleControlBtn", "Toggle Control", "Alihkan Kontrol"),
        new("Str_Main_RefreshRestartTip", "Refresh ADB devices or apply mode changes", "Muat ulang daftar perangkat ADB atau terapkan perubahan mode"),

        // Stage & Log
        new("Str_Stage_DetachedNotice", "Android screen is open in a separate window", "Layar Android sedang ditampilkan di jendela terpisah"),
        new("Str_Stage_IdleStatus", "Embedded Android Screen (Click Start to launch)", "Layar Android Terintegrasi (Klik Mulai untuk menampilkan)"),
        new("Str_Stage_Placeholder", "The Android screen will appear inside this panel once a session starts.", "Layar Android akan muncul langsung di panel ini saat sesi berjalan."),
        new("Str_Stage_DetachTip", "Pop out Android screen into a separate window", "Buka layar Android di jendela terpisah"),
        new("Str_Stage_FullscreenTip", "Fullscreen Mode (F11)", "Mode Layar Penuh (F11)"),
        new("Str_Stage_ResizeTip", "Drag to resize the Android screen height (double-click to reset)", "Seret untuk mengubah tinggi layar Android (klik ganda untuk reset)"),

        new("Str_Log_DetachedNotice", "Console Log is open in a separate window", "Log Konsol sedang ditampilkan di jendela terpisah"),
        new("Str_Log_Header", "Log", "Log"),
        new("Str_Log_FilterTip", "Filter log lines…", "Filter baris log…"),
        new("Str_Log_SearchTip", "Search in log", "Cari di log"),
        new("Str_Log_CopyTip", "Copy full log to Clipboard", "Salin seluruh log ke Clipboard"),
        new("Str_Log_DetachTip", "Pop out log into a separate window", "Buka log di jendela terpisah"),
        new("Str_Log_ClearTip", "Clear log", "Bersihkan log"),
        new("Str_Log_ResizeTip", "Drag to resize the log panel height (double-click to reset)", "Seret untuk mengubah tinggi panel log (klik ganda untuk reset)"),
        new("Str_Footer_NotRunning", "ScrcpyDeck is idle", "ScrcpyDeck belum berjalan"),

        // Navigation Bar Buttons (shared)
        new("Str_Nav_Back", "◁ Back", "◁ Back"),
        new("Str_Nav_Home", "○ Home", "○ Home"),
        new("Str_Nav_Apps", "□ Apps", "□ Apps"),
        new("Str_Cam_TorchOn", "Torch ON", "Torch ON"),
        new("Str_Cam_TorchOff", "Torch OFF", "Torch OFF"),
        new("Str_Cam_ZoomOut", "Zoom -", "Zoom -"),
        new("Str_Cam_ZoomIn", "Zoom +", "Zoom +"),

        // Detached Windows & HUD
        new("Str_DetachedDisplay_WindowTitle", "ScrcpyDeck — Android Screen", "ScrcpyDeck — Layar Android"),
        new("Str_DetachedDisplay_DefaultStatus", "Android Screen (Separate Window)", "Layar Android (Jendela Terpisah)"),
        new("Str_DetachedDisplay_PinTip", "Always on Top", "Selalu di atas layar lain"),
        new("Str_DetachedDisplay_DockTip", "Return screen to Main Window", "Kembalikan ke Jendela Utama"),
        new("Str_DetachedDisplay_Placeholder", "The Android screen will appear here while a session is active.", "Layar Android akan tampil di sini saat sesi berjalan."),

        new("Str_Hud_DefaultLabel", "Android Fullscreen", "Layar Penuh Android"),
        new("Str_Hud_DockBtn", "Dock back", "Kembalikan"),
        new("Str_Hud_DockTip", "Exit fullscreen and return to the main window", "Keluar dari layar penuh dan kembali ke jendela utama"),
        new("Str_Hud_ExitFullscreenBtn", "Exit Fullscreen (F11)", "Keluar Layar Penuh (F11)"),

        new("Str_DetachedLog_WindowTitle", "ScrcpyDeck — Console Log", "ScrcpyDeck — Log Konsol"),
        new("Str_DetachedLog_Header", "Console Log", "Log Konsol"),
        new("Str_DetachedLog_DockTip", "Return log to Main Window", "Kembalikan log ke Jendela Utama"),

        // Wireless Setup Window
        new("Str_Ws_WindowTitle", "Wireless Setup", "Wireless Setup"),
        new("Str_Ws_TabAndroid11", "_Android 11+ (Cordless)", "_Android 11+ (Tanpa Kabel)"),
        new("Str_Ws_TabAndroid11Title", "Direct Wireless Pairing & Connection (Android 11+)", "Pairing & Koneksi Nirkabel Langsung (Android 11+)"),
        new(
            "Str_Ws_TabAndroid11Desc",
            "1. Open Developer Options on your Android device and enable Wireless Debugging.\n2. If this PC is not paired yet, tap \"Pair device with pairing code\", enter the IP:Port and 6-digit code below, then click Pair.\n3. Next, enter the IP:Port from the Wireless Debugging screen (or select a device from Scan Devices below) and click Connect or Start.",
            "1. Buka Opsi Pengembang di ponsel Android Anda lalu aktifkan Wireless Debugging.\n2. Jika PC belum pernah dipasangkan, ketuk \"Pasangkan perangkat dengan kode\" di ponsel, isi IP:Port serta kode 6 digit di bawah, lalu klik Pair.\n3. Setelah terpasang, masukkan IP:Port dari halaman utama Wireless Debugging atau pilih perangkat hasil Scan di bawah, lalu klik Connect atau Mulai."),
        new("Str_Ws_PairEndpointLabel", "Pairing IP:Port", "Pairing IP:Port"),
        new("Str_Ws_PairIpTip", "Example: 192.168.1.20:37123 (digits, dots, and one colon only)", "Contoh: 192.168.1.20:37123 (hanya angka, titik, dan titik dua)"),
        new("Str_Ws_PairCodeTip", "6-digit pairing code (numbers only)", "Kode pairing 6 digit (hanya angka)"),
        new("Str_Ws_PairBtn", "Pair", "Pair"),
        new("Str_Ws_ConnEndpointLabel", "Connect IP:Port", "Connect IP:Port"),
        new("Str_Ws_ConnIpTip", "Example: 192.168.1.20:41567 (digits, dots, and one colon only)", "Contoh: 192.168.1.20:41567 (hanya angka, titik, dan titik dua)"),
        new("Str_Ws_ConnectBtn", "Connect", "Connect"),
        new("Str_Ws_ConnectAndStartBtn", "Start", "Mulai"),
        new("Str_Ws_ScanMdnsBtn", "Scan Devices (mDNS)", "Scan Perangkat (mDNS)"),
        new("Str_Ws_AutoScanCheck", "Auto-scan every 4s", "Scan otomatis tiap 4 dtk"),
        new("Str_Ws_MdnsEmptyHint", "Open Wireless Debugging on Android and click Scan Devices.", "Buka menu Wireless Debugging di Android lalu klik Scan Perangkat."),
        new("Str_Ws_TabUsb", "_USB Cable (Port 5555)", "_Via Kabel USB (Port 5555)"),
        new("Str_Ws_TabUsbTitle", "One-Click Wireless Setup via USB (All Android Versions)", "Aktivasi Wireless via Kabel USB (Semua Versi Android)"),
        new(
            "Str_Ws_TabUsbDesc",
            "1. Connect your Android device to this PC via USB and ensure USB Debugging is enabled.\n2. Make sure your phone and PC are on the same Wi-Fi network.\n3. Click the button below to enable TCP/IP port 5555, detect your phone's Wi-Fi IP automatically, and switch to a wireless connection.",
            "1. Hubungkan perangkat Android ke PC menggunakan kabel USB dan pastikan USB Debugging aktif.\n2. Pastikan perangkat dan PC berada di jaringan Wi-Fi yang sama.\n3. Klik tombol di bawah untuk mengaktifkan port TCP/IP 5555, membaca IP Wi-Fi perangkat secara otomatis, lalu menyambungkan scrcpy tanpa kabel."),
        new("Str_Ws_AutoStartUsbCheck", "Start scrcpy automatically once wireless connection succeeds", "Langsung mulai sesi scrcpy setelah koneksi nirkabel berhasil"),
        new("Str_Ws_UsbBootstrapBtn", "Detect USB & Enable Wireless", "Deteksi USB & Aktifkan Wireless"),
        new("Str_Ws_DisconnectAllBtn", "Disconnect All Wireless ADB", "Putuskan Semua ADB Wireless"),
        new("Str_Ws_StatusReady", "Ready to set up wireless connection.", "Siap mengatur koneksi nirkabel."),

        // Preferences Window
        new("Str_Pref_WindowTitle", "Preferences — Modes & Options", "Pengaturan — Mode & Opsi scrcpy"),
        new("Str_Pref_TabGeneral", "_General", "_General"),
        new("Str_Pref_TabVideo", "_Video", "_Video"),
        new("Str_Pref_TabVirtualCamera", "Virtual & _Camera", "Virtual & _Kamera"),
        new("Str_Pref_TabAudioRecord", "_Audio & Record", "_Audio & Rekam"),
        new("Str_Pref_TabInputDevice", "_Input & Device", "_Input & Perangkat"),
        new("Str_Pref_TabWindowNet", "_Window & Net", "_Jendela & Jaringan"),
        new("Str_Pref_TabAdvanced", "Ad_vanced", "Ad_vanced"),

        new("Str_Pref_LanguageLabel", "Language", "Bahasa"),
        new("Str_Pref_LanguageEnglish", "English", "English"),
        new("Str_Pref_LanguageIndonesian", "Bahasa Indonesia", "Bahasa Indonesia"),
        new("Str_Pref_LanguageHint", "Choose the display language for menus, labels, and status messages.", "Pilih bahasa tampilan untuk menu, label, dan pesan status."),

        new("Str_Pref_ThemeLabel", "Theme", "Tema tampilan"),
        new("Str_Pref_ThemeDark", "Dark", "Dark"),
        new("Str_Pref_ThemeLight", "Light", "Light"),
        new("Str_Pref_HotkeyLabel", "Global Toggle Hotkey", "Global Toggle Hotkey"),
        new("Str_Pref_RecordBtn", "Record…", "Rekam…"),
        new("Str_Pref_HotkeyHint", "Switch mouse and keyboard control between PC and Android globally across Windows.", "Tekan hotkey untuk memindahkan kontrol kursor & keyboard antara PC dan Android."),
        new("Str_Pref_OpenShortcutCustomizerBtn", "Customize scrcpy Shortcuts…", "Buka Kustomisasi Hotkey scrcpy…"),
        new("Str_Pref_VerbosityLabel", "Log Level (--verbosity)", "Level Log (--verbosity)"),
        new("Str_Pref_VerbosityDefault", "info (Default)", "info (Default)"),
        new("Str_Pref_StartFullscreen", "Launch Android screen directly in Fullscreen mode", "Buka layar Android langsung dalam Mode Layar Penuh"),
        new("Str_Pref_HideShield", "Hide invisible input shield when returning control to PC", "Sembunyikan perisai input tak terlihat saat kembali ke PC"),
        new("Str_Pref_StayAwake", "Keep Android screen awake while connected (--stay-awake)", "Cegah layar Android tidur saat terhubung (--stay-awake)"),

        new("Str_Pref_OpModeLabel", "Primary Operation Mode", "Mode Operasi Utama"),
        new("Str_Pref_OpModeNoVideo", "No Video / Background Control (--no-video)", "Tanpa Video / Latar Belakang (--no-video)"),
        new("Str_Pref_OpModeOtg", "USB OTG Mode Without ADB (--otg)", "Mode OTG USB Tanpa ADB (--otg)"),
        new("Str_Pref_DisplayIdTip", "Leave empty or 0 for the main display", "Kosongkan atau isi 0 untuk layar utama"),
        new("Str_Pref_ScanBtn", "Scan…", "Scan…"),
        new("Str_Pref_MaxSizeTip", "--max-size (0 = original resolution without limit)", "--max-size (0 = resolusi asli tanpa batas)"),
        new("Str_Pref_VideoBitrateTip", "Default 8M (e.g. 4M, 8M, 16M, 24M)", "Standar 8M (mis. 4M, 8M, 16M, 24M)"),
        new("Str_Pref_MaxFpsTip", "Empty = unlimited (e.g. 30, 60, 90, 120)", "Kosong = tanpa batas (mis. 30, 60, 90, 120)"),
        new("Str_Pref_VideoEncoderTip", "Optional: MediaCodec encoder name (--video-encoder)", "Opsional: nama encoder MediaCodec (--video-encoder)"),
        new("Str_Pref_CropTip", "Example: 1224:1440:0:0", "Contoh: 1224:1440:0:0"),
        new("Str_Pref_AngleTip", "Custom rotation angle in degrees (--angle)", "Sudut rotasi bebas dalam derajat (--angle)"),
        new("Str_Pref_OrientationLock", "Lock orientation (@)", "Kunci orientasi (@)"),
        new("Str_Pref_VideoBufferLabel", "Video Buffer (ms)", "Video Buffer (ms)"),
        new("Str_Pref_VideoBufferTip", "0 = no buffer (digits only)", "0 = tanpa buffer (hanya angka)"),
        new("Str_Pref_CodecOptsTip", "Example: profile=1,level=2", "Contoh: profile=1,level=2"),
        new("Str_Pref_PrintFps", "Print FPS in Log (--print-fps)", "Cetak FPS di Log (--print-fps)"),
        new("Str_Pref_NoVideoPlayback", "Disable Video Playback (--no-video-playback)", "Matikan Playback Video (--no-video-playback)"),
        new("Str_Pref_NoMipmaps", "Disable Mipmaps (--no-mipmaps)", "Nonaktifkan Mipmaps (--no-mipmaps)"),
        new("Str_Pref_NoDownsize", "No Downsize on Error (--no-downsize-on-error)", "Tanpa Downsize saat Error (--no-downsize-on-error)"),
        new("Str_Pref_IgnoreEncoder", "Ignore Encoder Constraints (--ignore-video-encoder-constraints)", "Abaikan Batas Encoder (--ignore-video-encoder-constraints)"),

        new("Str_Pref_VdSectionTitle", "Virtual Display (--new-display & --flex-display)", "Virtual Display (--new-display & --flex-display)"),
        new("Str_Pref_VdResLabel", "Resolution / DPI", "Resolusi / DPI"),
        new("Str_Pref_VdResTip", "Example: 1920x1080/320 or 1280x720 or /240 (empty = match main screen)", "Contoh: 1920x1080/320 atau 1280x720 atau /240 (kosong = sama dengan layar utama)"),
        new("Str_Pref_FlexCheckTip", "Automatically adjust virtual display size to fit the panel or window", "Otomatis ubah resolusi virtual display mengikuti ukuran panel atau jendela"),
        new("Str_Pref_StartAppTip", "Package name (e.g. org.mozilla.firefox) or app name with Fuzzy search", "Nama paket (mis. org.mozilla.firefox) atau nama aplikasi jika pencarian nama aktif"),
        new("Str_Pref_ScanAppsBtn", "Scan Apps…", "Scan Apps…"),
        new("Str_Pref_ForceStop", "Force-stop first (+)", "Force-stop lebih dulu (+)"),
        new("Str_Pref_FuzzyApp", "Search by app name (?)", "Cari nama aplikasi (?)"),
        new("Str_Pref_VdNameTip", "Virtual display name (default: scrcpy)", "Nama virtual display (default: scrcpy)"),
        new("Str_Pref_NoVdDecorations", "No system decorations (--no-vd-system-decorations)", "Tanpa dekorasi sistem (--no-vd-system-decorations)"),
        new("Str_Pref_NoVdDestroy", "Keep app open on close (--no-vd-destroy-content)", "Biarkan app tetap jalan saat ditutup (--no-vd-destroy-content)"),

        new("Str_Pref_CamSectionTitle", "Android Camera Mode (--video-source=camera, Android 12+)", "Mode Kamera Android (--video-source=camera, Android 12+)"),
        new("Str_Pref_CamIdTip", "Leave empty to select by Camera Facing direction", "Kosongkan untuk memilih berdasarkan arah kamera"),
        new("Str_Pref_CamFacingLabel", "Facing", "Arah"),
        new("Str_Pref_CamFacingBack", "back (Rear)", "back (Belakang)"),
        new("Str_Pref_CamFacingFront", "front (Front)", "front (Depan)"),
        new("Str_Pref_CamFacingExt", "external (External)", "external (Eksternal)"),
        new("Str_Pref_CamFacingAny", "any (Any)", "any (Bebas)"),
        new("Str_Pref_SizesBtn", "Sizes…", "Sizes…"),
        new("Str_Pref_CamSizeTip", "Example: 1920x1080", "Contoh: 1920x1080"),
        new("Str_Pref_CamArTip", "sensor, 16:9, 4:3, or 1.6", "sensor, 16:9, 4:3, atau 1.6"),
        new("Str_Pref_CamFpsTip", "Default 30 (e.g. 30, 60, 120)", "Standar 30 (mis. 30, 60, 120)"),
        new("Str_Pref_CamZoomTip", "Initial zoom level (e.g. 1.5, 2.0)", "Nilai zoom awal (mis. 1.5, 2.0)"),
        new("Str_Pref_CamTorch", "Enable Torch / Flash on start (--camera-torch)", "Nyalakan senter / Torch saat mulai (--camera-torch)"),

        new("Str_Pref_NoAudio", "Disable Audio (--no-audio)", "Matikan Audio (--no-audio)"),
        new("Str_Pref_AudioDup", "Play audio on both phone & PC (--audio-dup)", "Putar audio di ponsel & PC bersamaan (--audio-dup)"),
        new("Str_Pref_RequireAudio", "Require Audio (--require-audio)", "Wajibkan Audio (--require-audio)"),
        new("Str_Pref_NoAudioPlayback", "Disable Audio Playback (--no-audio-playback)", "Tanpa Playback Audio (--no-audio-playback)"),
        new("Str_Pref_AudAuto", "auto (Default: output / mic for camera)", "auto (Standar: output / mic untuk kamera)"),
        new("Str_Pref_AudOutput", "output (All phone system audio)", "output (Seluruh audio sistem ponsel)"),
        new("Str_Pref_AudPlayback", "playback (Capture playback / for --audio-dup)", "playback (Rekam playback / untuk --audio-dup)"),
        new("Str_Pref_AudMic", "mic (Device microphone)", "mic (Mikrofon perangkat)"),
        new("Str_Pref_AudMicUnproc", "mic-unprocessed (Raw microphone)", "mic-unprocessed (Mikrofon mentah)"),
        new("Str_Pref_AudMicCamcorder", "mic-camcorder (Camcorder mic)", "mic-camcorder (Mikrofon camcorder)"),
        new("Str_Pref_AudMicVoiceRec", "mic-voice-recognition (Voice recognition)", "mic-voice-recognition (Voice recognition)"),
        new("Str_Pref_AudMicVoiceComm", "mic-voice-communication (Echo cancel)", "mic-voice-communication (Echo cancel)"),
        new("Str_Pref_AudVoiceCall", "voice-call (Voice call)", "voice-call (Panggilan suara)"),
        new("Str_Pref_AudUplink", "voice-call-uplink (Call uplink)", "voice-call-uplink (Uplink panggilan)"),
        new("Str_Pref_AudDownlink", "voice-call-downlink (Call downlink)", "voice-call-downlink (Downlink panggilan)"),
        new("Str_Pref_AudPerformance", "voice-performance (Karaoke / live)", "voice-performance (Karaoke / live)"),
        new("Str_Pref_AudioBitrateLabel", "Bitrate (def 128K)", "Bitrate (def 128K)"),
        new("Str_Pref_AudioBitrateTip", "Example: 128K, 256K", "Contoh: 128K, 256K"),
        new("Str_Pref_AudioBufTip", "Default 50ms (digits only)", "Standar 50ms (hanya angka)"),
        new("Str_Pref_AudioOutBufTip", "Default 10ms (digits only)", "Standar 10ms (hanya angka)"),
        new("Str_Pref_RecSectionTitle", "Screen & Audio Recording (--record)", "Perekaman Layar & Audio (--record)"),
        new("Str_Pref_EnableRec", "Record session to file while running (--record)", "Aktifkan perekaman ke file saat sesi berjalan (--record)"),
        new("Str_Pref_RecFileLabel", "Output File / Folder", "File / Folder Output"),
        new("Str_Pref_RecFileTip", "Leave empty to auto-save in Videos\\ScrcpyDeck", "Kosongkan untuk simpan otomatis di folder Videos\\ScrcpyDeck"),
        new("Str_Pref_RecFormatLabel", "Recording Format", "Format Rekaman"),
        new("Str_Pref_RecOrientLabel", "Orientation", "Orientasi"),
        new("Str_Pref_RecLimitLabel", "Limit (sec)", "Batas (detik)"),
        new("Str_Pref_RecLimitTip", "--time-limit (0 = unlimited, digits only)", "--time-limit (0 = tanpa batas, hanya angka)"),

        new("Str_Pref_InputSectionTitle", "Input Modes (Keyboard, Mouse, Gamepad & Clipboard)", "Mode Input (Keyboard, Mouse, Gamepad & Clipboard)"),
        new("Str_Pref_ReadOnly", "Read-Only / No Control (--no-control)", "Read-Only / Tanpa Kontrol (--no-control)"),
        new("Str_Pref_Gamepad", "Enable PC Gamepad (--gamepad=uhid / aoa)", "Aktifkan Gamepad PC (--gamepad=uhid / aoa)"),
        new("Str_Pref_KbdModeLabel", "Keyboard Mode", "Mode Keyboard"),
        new("Str_Pref_KbdUhid", "UHID / AOA (Physical Keyboard)", "UHID / AOA (Keyboard Fisik)"),
        new("Str_Pref_KbdSdk", "SDK (Android API)", "SDK (Android API)"),
        new("Str_Pref_Disabled", "Disabled", "Disabled (Nonaktif)"),
        new("Str_Pref_MouseModeLabel", "Mouse Mode", "Mode Mouse"),
        new("Str_Pref_MouseUhid", "UHID / AOA (Relative Cursor)", "UHID / AOA (Kursor Relatif)"),
        new("Str_Pref_MouseSdk", "SDK (Touch Mode)", "SDK (Mode Sentuh)"),
        new("Str_Pref_SdkInjectLabel", "SDK Key Injection", "Injeksi Keyboard SDK"),
        new("Str_Pref_SdkAuto", "Automatic (scrcpy Default)", "Otomatis (Default scrcpy)"),
        new("Str_Pref_MouseBindTip", "Empty = default (e.g. bhsn:++++ or ++++:bhsn)", "Kosong = bawaan (mis. bhsn:++++ atau ++++:bhsn)"),
        new("Str_Pref_NoKeyRepeat", "Disable Key Repeat (SDK)", "Tanpa Key Repeat (SDK)"),
        new("Str_Pref_NoMouseHover", "Disable Mouse Hover (SDK)", "Tanpa Mouse Hover (SDK)"),
        new("Str_Pref_NoClipSync", "Disable Clipboard Auto-Sync", "Matikan Auto-Sync Clipboard"),
        new("Str_Pref_ShowTouches", "Show Touches (--show-touches)", "Tampilkan Sentuhan (--show-touches)"),

        new("Str_Pref_DeviceSectionTitle", "Device, Screen & Power", "Perangkat, Layar & Daya"),
        new("Str_Pref_TurnScreenOff", "Turn off device screen (--turn-screen-off)", "Matikan layar fisik ponsel (--turn-screen-off)"),
        new("Str_Pref_KeepActive", "Keep device active periodically (--keep-active)", "Jaga perangkat tetap aktif berkala (--keep-active)"),
        new("Str_Pref_PowerOffClose", "Turn off screen on close (--power-off-on-close)", "Matikan layar saat sesi selesai (--power-off-on-close)"),
        new("Str_Pref_NoPowerOn", "Do not wake screen on start (--no-power-on)", "Jangan nyalakan layar saat mulai (--no-power-on)"),
        new("Str_Pref_DisableScreensaver", "Disable PC Screensaver (--disable-screensaver)", "Matikan Screensaver PC (--disable-screensaver)"),
        new("Str_Pref_NoCleanup", "Skip Cleanup on exit (--no-cleanup)", "Tanpa Cleanup saat keluar (--no-cleanup)"),
        new("Str_Pref_KillAdb", "Stop ADB server on close (--kill-adb-on-close)", "Hentikan server ADB saat ditutup (--kill-adb-on-close)"),
        new("Str_Pref_ScreenTimeoutLabel", "Screen Timeout (sec)", "Screen Timeout (dtk)"),
        new("Str_Pref_ScreenTimeoutTip", "--screen-off-timeout (0 = device default, digits only)", "--screen-off-timeout (0 = standar perangkat, hanya angka)"),

        new("Str_Pref_WindowSectionTitle", "Window & System Tray Behavior", "Perilaku Jendela & System Tray"),
        new("Str_Pref_MainWinModeLabel", "Main window visibility", "Tampilan jendela utama"),
        new("Str_Pref_TaskbarRadio", "Show in Taskbar (ShowInTaskbar = true)", "Tampilkan di Taskbar (ShowInTaskbar = true)"),
        new("Str_Pref_TrayOnlyRadio", "System Tray only (ShowInTaskbar = false)", "Hanya di System Tray (ShowInTaskbar = false)"),
        new("Str_Pref_StartMinCheck", "Start minimized in system tray on launch", "Mulai langsung di system tray saat dibuka"),
        new("Str_Pref_MinToTrayCheck", "Minimize to system tray when closing or minimizing", "Perkecil ke system tray saat tombol minimize / tutup (X) ditekan"),
        new("Str_Pref_AlwaysOnTopCheck", "Keep mirroring window always on top (--always-on-top)", "Jendela mirroring selalu berada di paling atas (--always-on-top)"),

        new("Str_Pref_ConnSectionTitle", "Connection, Selector & ADB Tunnel", "Koneksi, Selector & Tunnel ADB"),
        new("Str_Pref_ConnMethodLabel", "Connection method", "Metode koneksi"),
        new("Str_Pref_ConnAuto", "Automatic / Pick ADB Device", "Otomatis / Pilih Perangkat ADB"),
        new("Str_Pref_ConnTcpIp", "Direct Wireless TCP/IP (--tcpip)", "Wireless TCP/IP Langsung (--tcpip)"),
        new("Str_Pref_SelectorLabel", "ADB Device Selector", "Filter Perangkat ADB"),
        new("Str_Pref_SelAuto", "Automatic (USB or TCP/IP)", "Otomatis (USB atau TCP/IP)"),
        new("Str_Pref_SelUsb", "USB Only (-d / --select-usb)", "Hanya USB (-d / --select-usb)"),
        new("Str_Pref_SelTcpIp", "TCP/IP Only (-e / --select-tcpip)", "Hanya TCP/IP (-e / --select-tcpip)"),
        new("Str_Pref_TcpIpTip", "Example: 192.168.1.15:5555 (digits, dots, and one colon only)", "Contoh: 192.168.1.15:5555 (hanya angka, titik, dan titik dua)"),
        new("Str_Pref_WirelessWizardBtn", "Wireless Wizard…", "Wireless Wizard…"),
        new("Str_Pref_PortRangeTip", "Example: 27183:27199", "Contoh: 27183:27199"),
        new("Str_Pref_ForceAdbForward", "Force adb forward (--force-adb-forward)", "Paksa gunakan adb forward (--force-adb-forward)"),

        new("Str_Pref_UseBundledEngine", "Use bundled scrcpy v5.1 & adb engine", "Gunakan engine scrcpy v5.1 & adb bawaan"),
        new("Str_Pref_OpenConfigFolderBtn", "Open config.json Folder", "Buka Folder config.json"),
        new("Str_Pref_RestoreDefaultsBtn", "Restore Defaults", "Pulihkan Standar"),

        // Shortcut Customizer Window — STRICTLY NO PARENTHESES '(' or ')' anywhere below!
        new("Str_Sc_WindowTitle", "Customize scrcpy Shortcuts", "Kustomisasi Hotkey scrcpy"),
        new("Str_Sc_GlobalToggleTitle", "Global Toggle", "Global Toggle"),
        new("Str_Sc_GlobalToggleHint", "Switch and lock mouse & keyboard control between PC and Android anywhere in Windows.", "Mengalihkan dan mengunci kontrol mouse serta keyboard antara PC dan Android secara global di seluruh Windows."),
        new("Str_Sc_MainComboTitle", "Primary Shortcut Keys", "Tombol Kombinasi Utama"),
        new("Str_Sc_MainComboHint", "Held together with a letter or arrow key to run the built-in shortcuts below and release the mouse cursor from Android.", "Tombol utama yang ditekan bersamaan dengan huruf atau panah untuk menjalankan pintasan bawaan di bawah serta melepas kursor mouse dari Android."),
        new("Str_Sc_MouseButtonsTitle", "Mouse Buttons", "Tombol Mouse"),
        new("Str_Sc_MouseButtonsHint", "Configures right click, middle click, 4th button, and 5th button behavior on the Android screen.", "Mengatur fungsi klik kanan, klik tengah, tombol ke-4, dan tombol ke-5 pada mouse di layar Android."),
        new("Str_Sc_MousePresetAuto", "scrcpy automatic default", "Otomatis bawaan scrcpy"),
        new("Str_Sc_MousePresetShortcut", "Direct shortcuts — Right: Back, Middle: Home, 4th: Apps, 5th: Notifications", "Shortcut langsung — Kanan: Back, Tengah: Home, 4th: Apps, 5th: Notif"),
        new("Str_Sc_MousePresetShift", "Forward all clicks to Android — hold Shift for shortcuts", "Teruskan semua klik ke Android — tahan Shift untuk shortcut"),
        new("Str_Sc_MousePresetPassAll", "Forward all mouse clicks purely with no shortcuts", "Teruskan semua klik mouse murni tanpa shortcut"),
        new("Str_Sc_MousePresetDisableAll", "Disable all secondary mouse buttons", "Nonaktifkan semua tombol mouse sekunder"),
        new("Str_Sc_MousePresetCustom", "Custom 4-character pattern", "Pola kustom 4 karakter"),
        new("Str_Sc_MouseBindCustomTip", "Format: 4 characters or xxxx:xxxx — + forward, - ignore, b Back, h Home, s Apps, n Notifications", "Format 4 karakter atau xxxx:xxxx — + teruskan, - abaikan, b Back, h Home, s Apps, n Notif"),
        new("Str_Sc_SearchTip", "Search action name or shortcut such as Volume, Screen, Rotate, or Clipboard", "Cari nama aksi atau pintasan seperti Volume, Screen, Rotate, atau Clipboard"),
        new("Str_Sc_CatAll", "All Categories", "Semua Kategori"),
        new("Str_Sc_CatDisplay", "Display & Window", "Tampilan & Jendela"),
        new("Str_Sc_CatDevice", "Navigation & Device", "Navigasi & Perangkat"),
        new("Str_Sc_CatPanel", "Panels & Clipboard", "Panel & Clipboard"),
        new("Str_Sc_CatCamera", "Camera Mode", "Mode Kamera"),
        new("Str_Sc_ColEnabled", "Active", "Aktif"),
        new("Str_Sc_ColAction", "scrcpy Action", "Aksi scrcpy"),
        new("Str_Sc_ColDefault", "Default", "Bawaan"),
        new("Str_Sc_ColActiveShortcut", "Active Shortcut", "Pintasan Aktif"),
        new("Str_Sc_ColEdit", "Change", "Ubah"),
        new("Str_Sc_FooterHint", "Click Change on any action and press a new key combination, or press Esc to cancel. Uncheck to disable a built-in shortcut.", "Klik Ubah pada aksi mana pun lalu tekan kombinasi tombol baru, atau tekan Esc untuk batal. Hilangkan centang untuk menonaktifkan pintasan bawaan."),
        new("Str_Sc_ResetAllBtn", "Reset All to Default", "Reset Semua ke Standar"),

        // About Dialog
        new("Str_About_Title", "About ScrcpyDeck", "Tentang ScrcpyDeck"),
        new("Str_About_Heading", $"ScrcpyDeck v{AppConfig.AppVersion}", $"ScrcpyDeck v{AppConfig.AppVersion}"),
        new("Str_About_ViewLicensesBtn", "Licenses & Notices…", "Lisensi & Atribusi…"),
        new("Str_Licenses_Title", "Open-Source Licenses & Notices", "Lisensi & Atribusi Open-Source"),
        new("Str_Licenses_Heading", "Third-Party Notices & Full License Texts", "Pemberitahuan Pihak Ketiga & Teks Lisensi Lengkap"),
        new(
            "Str_About_Body",
            "A clean Windows desktop app for Android display mirroring, virtual displays, camera streaming, audio forwarding, recording, UHID keyboard/mouse/gamepad control, USB OTG mode, and customizable built-in scrcpy shortcuts.\r\n\r\n" +
            "License: Apache License 2.0\r\n" +
            "Copyright © 2026 ScrcpyDeck Contributors\r\n\r\n" +
            "Powered by scrcpy v5.1 (Copyright © 2018 Genymobile; Copyright © 2018-2026 Romain Vimont — Apache License 2.0).\r\n" +
            "ScrcpyDeck is an independent project and is not affiliated with Genymobile.\r\n\r\n" +
            "Bundled runtime components:\r\n" +
            "• scrcpy 5.1 & Android SDK Platform-Tools (ADB) 37.0.4 — Apache License 2.0\r\n" +
            "• SDL3 3.4.22 & zlib — zlib License\r\n" +
            "• FFmpeg 9.1 (shared DLLs) & libusb 1.0.30 — GNU LGPL v2.1+\r\n" +
            "• dav1d 1.5.5 (inside FFmpeg) — BSD 2-Clause License\r\n\r\n" +
            "Click \"Licenses & Notices…\" below to read the full license texts (Apache-2.0, LGPL-2.1, zlib, BSD-2-Clause), source links, and LGPL DLL replacement details.",
            "Aplikasi desktop Windows untuk menampilkan layar Android, virtual display, kamera, audio, perekaman, kontrol keyboard/mouse/gamepad UHID, mode OTG USB, serta kustomisasi pintasan scrcpy dalam satu aplikasi yang praktis dan mudah digunakan.\r\n\r\n" +
            "Lisensi: Apache License 2.0\r\n" +
            "Hak Cipta © 2026 Kontributor ScrcpyDeck\r\n\r\n" +
            "Didukung oleh scrcpy v5.1 (Hak Cipta © 2018 Genymobile; Hak Cipta © 2018-2026 Romain Vimont — Apache License 2.0).\r\n" +
            "ScrcpyDeck adalah proyek independen dan tidak berafiliasi dengan Genymobile.\r\n\r\n" +
            "Komponen runtime bawaan:\r\n" +
            "• scrcpy 5.1 & Android SDK Platform-Tools (ADB) 37.0.4 — Apache License 2.0\r\n" +
            "• SDL3 3.4.22 & zlib — Lisensi zlib\r\n" +
            "• FFmpeg 9.1 (DLL dinamis) & libusb 1.0.30 — GNU LGPL v2.1+\r\n" +
            "• dav1d 1.5.5 (di dalam FFmpeg) — Lisensi BSD 2-Clause\r\n\r\n" +
            "Klik \"Lisensi & Atribusi…\" di bawah untuk membaca teks lisensi lengkap (Apache-2.0, LGPL-2.1, zlib, BSD-2-Clause), tautan kode sumber, dan panduan penggantian DLL LGPL.")
    ];

    private static readonly Dictionary<string, int> KeyIndex = BuildKeyIndex();

    private static Dictionary<string, int> BuildKeyIndex()
    {
        var map = new Dictionary<string, int>(Entries.Length, StringComparer.Ordinal);
        for (int i = 0; i < Entries.Length; i++)
        {
            map[Entries[i].Key] = i;
        }
        return map;
    }

    public static string Lookup(string key, AppLanguage language)
    {
        if (!KeyIndex.TryGetValue(key, out int idx))
        {
            return key;
        }

        Entry entry = Entries[idx];
        return language == AppLanguage.Indonesian ? entry.Indonesian : entry.English;
    }
}
