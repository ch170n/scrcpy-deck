# ScrcpyDeck

A Windows desktop application for [`scrcpy`](https://github.com/Genymobile/scrcpy) built with **C# (.NET 8 WPF + Win32 Interop)**. ScrcpyDeck embeds Android mirroring directly inside the app window, supports mirrorless PC keyboard and mouse sharing over USB or Wi-Fi, exposes `scrcpy` v5.1 modes and options, and bundles `scrcpy` and `adb` out of the box with zero external NuGet dependencies.

## Features

- **Flexible Display & Operation Modes:**
  - **Device Screen:** Native embedded Android screen inside the main window, resizable stage height, detachable window (`Pop Out Android Screen`) with Always-on-Top pin, and `F11` fullscreen mode with a floating control HUD.
  - **Virtual Display (`--new-display` / `--flex-display`):** Create a virtual Android display with optional resolution/DPI, auto-fit scaling, and startup app launch.
  - **Android Camera (`--video-source=camera`):** Stream front, rear, or external phone cameras on Android 12+ with Torch and Zoom controls.
  - **No Video:** Mirrorless background input bridge for controlling your phone using your PC keyboard, mouse, and gamepad without opening a video feed.
  - **USB OTG (`--otg`):** Direct AOAv2 keyboard, mouse, and gamepad forwarding without ADB.
- **Combinable Audio & Recording:**
  - Toggle audio forwarding (`--no-audio`), play audio on both phone and PC (`--audio-dup`), select audio sources/codecs, and record video or audio (`--record`) in `mp4`, `mkv`, `m4a`, `mka`, `opus`, `aac`, `flac`, or `wav`.
- **Keyboard, Mouse, Gamepad & Shortcut Customization:**
  - Choose UHID hardware emulation, Android SDK injection, or disabled input per device.
  - Switch mouse and keyboard control globally between PC and Android using a configurable **Global Toggle Hotkey** (default `Ctrl + Alt + A`).
  - Customize **Primary Shortcut Keys** (`--shortcut-mod`, default `Left Alt, Right Ctrl`), **Mouse Buttons** (`--mouse-bind`), and all 34 built-in `scrcpy` shortcuts.
- **Wireless Setup Wizard:**
  - **Android 11+ Cordless Pairing:** Guided pairing IP:Port + 6-digit code input and mDNS device discovery (`adb mdns services`).
  - **One-Click USB Bootstrap:** Detect a plugged-in phone, read its Wi-Fi IP via `adb shell ip route`, enable `adb tcpip 5555`, and switch straight to wireless control.
- **Desktop Integration:**
  - **Dark & Light Themes** with matching DWM title bars.
  - **English (default) & Bahasa Indonesia** interface with live switching in Preferences.
  - **Single-Instance System Tray** guard that focuses the open window instead of spawning duplicate tray icons, plus independent taskbar windows for Preferences, Wireless Setup, and Shortcut Customizer.
  - **Bundled Engine (`scrcpy v5.1` + `adb`):** Works out of the box without manual PATH setup, or switch to custom `scrcpy.exe` and `adb.exe` binaries in **Preferences → Advanced**.

## Requirements

- **PC:** Windows 10 or Windows 11 (x64). To build from source, install [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
- **Android:** USB Debugging (or Wireless Debugging on Android 11+) enabled in Developer Options.
  - Android 5.0+ for screen mirroring and input
  - Android 11+ for wireless pairing and audio forwarding (Android 12+ for camera streaming)

## Repository Structure

```text
ScrcpyDeck/
├── .github/
│   ├── ISSUE_TEMPLATE/
│   │   ├── bug_report.yml
│   │   └── feature_request.yml
│   └── workflows/
│       ├── ci.yml                     # CI build verification on Windows
│       └── release.yml                # Tag-triggered single-file release publisher
├── .editorconfig
├── .gitattributes
├── .gitignore
├── CHANGELOG.md
├── Directory.Build.props
├── LICENSE
├── LICENSES/
│   ├── Apache-2.0.txt
│   ├── BSD-2-Clause.txt
│   ├── LGPL-2.1.txt
│   └── zlib.txt
├── README.md
├── THIRD_PARTY_NOTICES.md
├── ScrcpyDeck.sln
├── build-release.ps1                  # One-command release publisher script
├── ScrcpyDeck/
│   ├── ScrcpyDeck.csproj
│   ├── App.xaml / App.xaml.cs
│   ├── Assets/
│   │   ├── app.ico                    # Application & system tray icon
│   │   ├── app.svg
│   │   └── scrcpy-runtime.pak         # Bundled scrcpy v5.1 + adb + runtime DLLs (Solid Brotli)
│   ├── Interop/
│   │   ├── NativeConstants.cs
│   │   ├── NativeMethods.cs
│   │   ├── NativeStructs.cs
│   │   └── Win32WindowHelper.cs
│   ├── Models/
│   │   ├── AdbDeviceInfo.cs
│   │   ├── AppConfig.cs
│   │   ├── AppConfigJsonContext.cs
│   │   ├── MdnsServiceInfo.cs
│   │   └── ScrcpyShortcutModels.cs
│   ├── Services/
│   │   ├── BundledEngineService.cs
│   │   ├── CliRunner.cs
│   │   ├── ConfigService.cs
│   │   ├── LogBufferService.cs
│   │   ├── ProcessJobTracker.cs
│   │   ├── ScrcpyCommandBuilder.cs
│   │   ├── ScrcpyConfigValidator.cs
│   │   ├── ScrcpyProcessService.cs
│   │   ├── ScrcpyShortcutHookService.cs
│   │   ├── SingleInstanceService.cs
│   │   ├── Win32InteropService.cs
│   │   └── WirelessSetupService.cs
│   ├── Validation/
│   │   └── EndpointValidator.cs
│   └── UI/
│       ├── Controls/
│       │   ├── ButtonVisualProps.cs
│       │   ├── InputFilterHelper.cs
│       │   ├── LicenseDocumentBuilder.cs
│       │   ├── NativeVideoHost.cs
│       │   └── UiControlHelpers.cs
│       ├── Dialogs/
│       │   ├── InfoDialogWindow.xaml / .cs
│       │   ├── PreferencesWindow.xaml / .cs
│       │   ├── ShortcutCustomizerWindow.xaml / .cs
│       │   └── WirelessSetupWindow.xaml / .cs
│       ├── Localization/
│       │   └── LocalizationCatalog.cs
│       ├── Themes/
│       │   └── FluentStyles.xaml
│       ├── Windows/
│       │   ├── AndroidDisplayWindow.xaml / .cs
│       │   ├── DetachedLogWindow.xaml / .cs
│       │   └── FullscreenHudWindow.xaml / .cs
│       ├── LocalizationManager.cs
│       ├── MainWindow.xaml / .cs
│       ├── ThemeManager.cs
│       ├── TrayManager.cs
│       └── WindowPlacementHelper.cs
└── ScrcpyDeck.Tests/
    ├── ScrcpyDeck.Tests.csproj        # Zero-dependency automated test suite
    └── ...
```

## Building & Publishing

### Standard Release Build

```powershell
dotnet build ScrcpyDeck.sln -c Release
```

### Publish Single-File Executable

Using the helper script:

```powershell
# Self-contained single-file (~50.9 MiB / ~53.3 MB, no .NET runtime required)
.\build-release.ps1

# Framework-dependent single-file (~9.5 MiB / ~10.0 MB, requires .NET 8 Desktop Runtime)
.\build-release.ps1 -FrameworkDependent -OutputDir publish\win-x64-light
```

Or using `dotnet publish` directly:

```powershell
# Self-contained (~50.9 MiB / ~53.3 MB, no .NET runtime required on target PC)
dotnet publish ScrcpyDeck\ScrcpyDeck.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -o publish\win-x64

# Framework-dependent (~9.5 MiB / ~10.0 MB, requires .NET 8 Desktop Runtime on target PC)
dotnet publish ScrcpyDeck\ScrcpyDeck.csproj -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true `
  -o publish\win-x64-light
```

## Configuration

Settings are saved as JSON in `config.json` right beside `ScrcpyDeck.exe` when that directory is writable, or automatically in `%APPDATA%\ScrcpyDeck\config.json` when running from a read-only folder such as `Program Files`. Both `config.json` and extracted runtime files are excluded from Git tracking.

## License & Credits

- **ScrcpyDeck** source code is licensed under the [Apache License 2.0](LICENSE).
- Powered by [`scrcpy`](https://github.com/Genymobile/scrcpy) (`Apache-2.0`, Copyright © 2018 Genymobile; Copyright © 2018-2026 Romain Vimont). ScrcpyDeck is an independent project and is not affiliated with Genymobile.
- Bundled third-party runtime libraries (`ADB`, `SDL3`, `FFmpeg`, `dav1d`, `zlib`, `libusb`) are redistributed under their respective open-source licenses (`Apache-2.0`, `LGPL-2.1-or-later`, `zlib`, `BSD-2-Clause`). See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and the full license texts in [`LICENSES/`](LICENSES/) for attribution, corresponding source archives, and LGPL library replacement instructions.
