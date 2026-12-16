# Changelog

All notable changes to **ScrcpyDeck** are documented in this file.

## [1.0.0] - 2026-12-17

### Added
- Native embedded Android screen inside the main window with a resizable stage panel, detachable window (`Pop Out Android Screen`), Always-on-Top pin toggle, and F11 fullscreen mode with floating control HUD.
- Support for official `scrcpy` operation modes and combinable options: Display Mirroring, Virtual Display (`--new-display`, `--flex-display`, `--start-app`), Android Camera (`--video-source=camera`), No-Video background input controller, USB OTG (`--otg`), Audio forwarding / duplication (`--audio-dup`), and Screen/Audio Recording (`--record`).
- UHID / AOA / SDK Keyboard, Mouse, and Gamepad forwarding with configurable Global Toggle Hotkey (defaults to Ctrl + Alt + A; `--shortcut-mod` defaults to `lalt,rctrl`).
- Shortcut Customizer window supporting all 34 built-in `scrcpy` shortcuts, primary shortcut keys, and mouse button bindings (`--mouse-bind`), while keeping shortcut customizer text clear of extraneous parentheses.
- Wireless Setup window with guided Android 11+ cordless pairing + mDNS device discovery, one-click USB-to-TCP/IP port 5555 bootstrap, and strict live input filtering for IPv4:Port and 6-digit pairing codes.
- Multi-language support (`English` default and `Bahasa Indonesia`) with live preview in Preferences.
- Dark and Light themes with matching Win32 DWM title bar integration, compact top menu bar with bottom divider, and full-width flyout menu separators.
- Independent top-level taskbar entries (`ShowInTaskbar = true`) for Preferences, Wireless Setup, Shortcut Customizer, and Info dialogs so minimizing a dialog never minimizes the main window, paired with a close guard that requires open pop-up windows to be closed before exiting ScrcpyDeck.
- Rich WPF `FlowDocument` Open-Source Licenses & Notices viewer with structured tables, headings, and lists instead of raw Markdown text.
- Single-instance mutex guard that focuses the existing window instead of spawning duplicate system tray icons.
- Bundled self-extracting `scrcpy v5.1` + `adb` runtime (`ScrcpyDeck/Assets/scrcpy-runtime.pak`), plus optional custom binary paths in Preferences and automated `SHA256SUMS.txt` release generation.
- Full open-source license compliance (`LICENSE`, `THIRD_PARTY_NOTICES.md`, and verbatim `LICENSES/` texts for Apache-2.0, LGPL-2.1, zlib, and BSD-2-Clause), embedded inside the executable, extracted alongside the runtime, packaged in releases, and viewable from **Help → About ScrcpyDeck → Licenses & Notices…**.

### Refactored & Optimized
- Replaced `System.Windows.Forms` (`NotifyIcon`, `ContextMenuStrip`, `Screen`) and `System.Drawing` with pure Win32 `Shell_NotifyIconW`, `TrackPopupMenuEx`, and `MonitorFromWindow` (`ScrcpyDeck.Interop`), enabling safe partial IL trimming (`BuiltInComInteropSupport` preserved for WPF) and eliminating direct Windows Forms / System.Drawing dependencies and localized satellite assembly bloat.
- Centralized Win32 P/Invoke definitions (`NativeMethods`, `NativeConstants`, `NativeStructs`, `Win32WindowHelper`), restricted P/Invoke DLL loading strictly to `System32` via `DefaultDllImportSearchPaths`, and eliminated duplicate declarations across services and UI controls.
- Repacked the bundled runtime as a Solid Brotli Q11 archive (`scrcpy-runtime.pak`) with path-traversal protection, pooled stream unpacking, SHA-256 verification of core binaries (`scrcpy.exe`, `scrcpy-server`, `adb.exe`, `AdbWinApi.dll`, `AdbWinUsbApi.dll`), LGPL replacement preservation, and zero duplicate embedded license payloads.
- Modularized validation (`EndpointValidator`, `ScrcpyConfigValidator`), CLI orchestration (`ScrcpyCommandBuilder`, `CliRunner`), bounded circular logging (`LogBufferService`), source-generated config JSON (`AppConfigJsonContext`), XAML button templates (`ButtonVisualProps`), and UI localization (`LocalizationCatalog`).
- Hardened startup binary discovery against untrusted CWD traversal, masked ADB pairing codes in UI logs, aligned CLI quoting/tokenization with `sc_command_serialize_windows`/`CommandLineToArgvW` and `adb_parser` reverse parsing, enforced strict network/port/server-parameter validation, enabled on-demand `WH_KEYBOARD_LL` hooking, debounced inline text config saves, and added the zero-dependency `ScrcpyDeck.Tests` suite.
