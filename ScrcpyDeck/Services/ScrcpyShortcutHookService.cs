using System.Diagnostics;
using System.Runtime.InteropServices;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;

namespace ScrcpyDeck.Services;

/// <summary>
/// Intercepts keyboard input targeted at the active scrcpy session via WH_KEYBOARD_LL so users can
/// remap or disable built-in scrcpy shortcuts and route Fullscreen/Quit cleanly through ScrcpyDeck.
/// Installed strictly on-demand while a scrcpy session is active and unpaused.
/// </summary>
public sealed class ScrcpyShortcutHookService : IDisposable
{
    private static readonly uint[] AllTrackedModVks =
    [
        NativeConstants.VK_LCONTROL, NativeConstants.VK_RCONTROL,
        NativeConstants.VK_LMENU, NativeConstants.VK_RMENU,
        NativeConstants.VK_LSHIFT, NativeConstants.VK_RSHIFT,
        NativeConstants.VK_LWIN, NativeConstants.VK_RWIN
    ];

    private readonly NativeMethods.LowLevelKeyboardProc _hookProc;
    private IntPtr _hookHandle;
    private readonly SemaphoreSlim _dispatchLock = new(1, 1);

    private readonly HashSet<uint> _swallowedDownVks = [];
    private readonly HashSet<uint> _activeNonRepeatableCustomVks = [];

    private bool _trackedLCtrl;
    private bool _trackedRCtrl;
    private bool _trackedLAlt;
    private bool _trackedRAlt;
    private bool _trackedLShift;
    private bool _trackedRShift;
    private bool _trackedLWin;
    private bool _trackedRWin;

    private volatile bool _isSessionRunning;
    private volatile bool _isPaused;
    private volatile bool _isCameraMode;
    private volatile bool _isOtgMode;
    private volatile bool _globalToggleHotkeyActive;
    private uint _globalToggleMods;
    private uint _globalToggleVk;

    private IntPtr _mainWindowHwnd;
    private IntPtr _detachedWindowHwnd;
    private IntPtr _scrcpyHwnd;

    private string _shortcutModSpec = ScrcpyShortcutCatalog.DefaultShortcutMod;
    private List<uint[]> _shortcutModGroups = [[NativeConstants.VK_LMENU], [NativeConstants.VK_RCONTROL]];
    private uint[] _primaryModVks = [NativeConstants.VK_LMENU];
    private Dictionary<ScrcpyShortcutAction, CustomShortcutBinding> _bindings = new();

    public event Action<ScrcpyShortcutAction>? NativeActionTriggered;
    public event Action<string>? DiagnosticLog;

    public Func<bool>? IsWpfTextInputFocused { get; set; }

    public ScrcpyShortcutHookService()
    {
        _hookProc = HookCallback;
    }

    public void Install()
    {
        if (_hookHandle != IntPtr.Zero || !_isSessionRunning || _isPaused)
        {
            return;
        }

        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        IntPtr moduleHandle = curModule is not null
            ? NativeMethods.GetModuleHandleW(curModule.ModuleName)
            : IntPtr.Zero;
        _hookHandle = NativeMethods.SetWindowsHookExW(NativeConstants.WH_KEYBOARD_LL, _hookProc, moduleHandle, 0);
        if (_hookHandle != IntPtr.Zero)
        {
            SyncTrackedModifiersFromOs();
        }
    }

    public void Uninstall()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = IntPtr.Zero;
        }
        ResetTransientTracking();
    }

    public void SetPaused(bool paused)
    {
        _isPaused = paused;
        if (paused)
        {
            Uninstall();
        }
        else if (_isSessionRunning)
        {
            Install();
        }
    }

    private void ResetTransientTracking()
    {
        _swallowedDownVks.Clear();
        _activeNonRepeatableCustomVks.Clear();
        _trackedLCtrl = _trackedRCtrl = _trackedLAlt = _trackedRAlt = false;
        _trackedLShift = _trackedRShift = _trackedLWin = _trackedRWin = false;
    }

    private void SyncTrackedModifiersFromOs()
    {
        _trackedLCtrl = IsVkDown(NativeConstants.VK_LCONTROL);
        _trackedRCtrl = IsVkDown(NativeConstants.VK_RCONTROL);
        _trackedLAlt = IsVkDown(NativeConstants.VK_LMENU);
        _trackedRAlt = IsVkDown(NativeConstants.VK_RMENU);
        _trackedLShift = IsVkDown(NativeConstants.VK_LSHIFT);
        _trackedRShift = IsVkDown(NativeConstants.VK_RSHIFT);
        _trackedLWin = IsVkDown(NativeConstants.VK_LWIN);
        _trackedRWin = IsVkDown(NativeConstants.VK_RWIN);
    }

    public void UpdateWindowHandles(IntPtr mainWindowHwnd, IntPtr detachedWindowHwnd, IntPtr scrcpyHwnd)
    {
        _mainWindowHwnd = mainWindowHwnd;
        _detachedWindowHwnd = detachedWindowHwnd;
        _scrcpyHwnd = scrcpyHwnd;
    }

    public void UpdateSessionState(bool isRunning, bool isCameraMode, bool isOtgMode)
    {
        _isSessionRunning = isRunning;
        _isCameraMode = isCameraMode;
        _isOtgMode = isOtgMode;

        if (!isRunning)
        {
            _scrcpyHwnd = IntPtr.Zero;
            Uninstall();
        }
        else if (!_isPaused)
        {
            Install();
        }
    }

    public void UpdateConfiguration(AppConfig config, bool globalToggleHotkeyActive)
    {
        config.NormalizeAndSync();

        _globalToggleHotkeyActive = globalToggleHotkeyActive;
        _globalToggleMods = config.HotkeyModifiers;
        _globalToggleVk = config.HotkeyVirtualKey;

        _shortcutModSpec = ScrcpyShortcutCatalog.NormalizeShortcutModSpec(config.ScrcpyShortcutMod);
        _shortcutModGroups = ParseShortcutModGroups(_shortcutModSpec);
        _primaryModVks = _shortcutModGroups.Count > 0 && _shortcutModGroups[0].Length > 0
            ? _shortcutModGroups[0]
            : [NativeConstants.VK_LMENU];

        var next = new Dictionary<ScrcpyShortcutAction, CustomShortcutBinding>(ScrcpyShortcutCatalog.All.Count);
        foreach (var def in ScrcpyShortcutCatalog.All)
        {
            next[def.Action] = config.GetShortcutBinding(def.Action).Clone();
        }
        _bindings = next;
    }

    public async Task TriggerScrcpyActionAsync(ScrcpyShortcutAction action)
    {
        if (!ScrcpyShortcutCatalog.ByAction.TryGetValue(action, out var def))
        {
            return;
        }

        if (def.HandledNativelyByApp)
        {
            NativeActionTriggered?.Invoke(action);
            return;
        }

        if (!_isSessionRunning || _scrcpyHwnd == IntPtr.Zero || !NativeMethods.IsWindow(_scrcpyHwnd))
        {
            return;
        }

        await DispatchScrcpyDefaultShortcutAsync(def);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        int msg = wParam.ToInt32();
        bool isDown = msg is (int)NativeConstants.WM_KEYDOWN or (int)NativeConstants.WM_SYSKEYDOWN;
        bool isUp = msg is (int)NativeConstants.WM_KEYUP or (int)NativeConstants.WM_SYSKEYUP;
        if (!isDown && !isUp)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        var kbd = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
        uint vk = kbd.vkCode;

        if (UpdateTrackedModifier(vk, isDown))
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        if (!_isSessionRunning || _isPaused)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        if (isUp)
        {
            _activeNonRepeatableCustomVks.Remove(vk);
            if (_swallowedDownVks.Remove(vk))
            {
                return (IntPtr)1;
            }
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        IntPtr fg = NativeMethods.GetForegroundWindow();
        bool scrcpyValid = _scrcpyHwnd != IntPtr.Zero && NativeMethods.IsWindow(_scrcpyHwnd);
        bool isScrcpyForeground = scrcpyValid && fg == _scrcpyHwnd;
        bool isAppForeground = (fg != IntPtr.Zero) && (fg == _mainWindowHwnd || (_detachedWindowHwnd != IntPtr.Zero && fg == _detachedWindowHwnd));

        if (!isScrcpyForeground && !isAppForeground)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        if (isAppForeground && !NativeMethods.IsWindowEnabled(fg))
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        bool isScrcpyFocused = isScrcpyForeground;
        if (!isScrcpyFocused && scrcpyValid)
        {
            var gui = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
            if (NativeMethods.GetGUIThreadInfo(0, ref gui) && gui.hwndFocus == _scrcpyHwnd)
            {
                isScrcpyFocused = true;
            }
        }

        var modState = ReadCurrentModifierState();

        if (_globalToggleHotkeyActive &&
            _globalToggleVk != 0 &&
            vk == _globalToggleVk &&
            modState.GenericMods == _globalToggleMods)
        {
            return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
        }

        bool onlyAppNativeAllowed = !isScrcpyFocused && (IsWpfTextInputFocused?.Invoke() == true);

        foreach (var def in ScrcpyShortcutCatalog.All)
        {
            if (!IsActionApplicableInCurrentMode(def) ||
                (onlyAppNativeAllowed && !def.HandledNativelyByApp))
            {
                continue;
            }

            if (!_bindings.TryGetValue(def.Action, out var binding) ||
                !binding.Enabled ||
                !binding.UseCustom ||
                binding.VirtualKey == 0)
            {
                continue;
            }

            if (vk == binding.VirtualKey && modState.GenericMods == binding.Modifiers)
            {
                _swallowedDownVks.Add(vk);

                if (def.IsRepeatable || _activeNonRepeatableCustomVks.Add(vk))
                {
                    if (def.HandledNativelyByApp)
                    {
                        var actionToInvoke = def.Action;
                        ThreadPool.QueueUserWorkItem(_ => NativeActionTriggered?.Invoke(actionToInvoke));
                    }
                    else if (scrcpyValid)
                    {
                        var defCopy = def;
                        _ = Task.Run(() => DispatchScrcpyDefaultShortcutAsync(defCopy));
                    }
                }

                return (IntPtr)1;
            }
        }

        if (isScrcpyFocused || isAppForeground)
        {
            bool scrcpyModPressed = IsAnyShortcutModGroupPressed(modState);

            foreach (var def in ScrcpyShortcutCatalog.All)
            {
                if (!IsActionApplicableInCurrentMode(def) ||
                    !MatchesDefaultScrcpyShortcut(def, vk, modState, scrcpyModPressed))
                {
                    continue;
                }

                _bindings.TryGetValue(def.Action, out var binding);
                bool enabled = binding?.Enabled ?? true;
                bool useCustom = binding?.UseCustom ?? false;

                if (def.HandledNativelyByApp)
                {
                    if (!enabled || useCustom)
                    {
                        if (isScrcpyFocused || def.Action == ScrcpyShortcutAction.Fullscreen)
                        {
                            _swallowedDownVks.Add(vk);
                            return (IntPtr)1;
                        }
                        continue;
                    }

                    if (onlyAppNativeAllowed && def.Action == ScrcpyShortcutAction.Quit)
                    {
                        continue;
                    }

                    _swallowedDownVks.Add(vk);
                    if (_activeNonRepeatableCustomVks.Add(vk))
                    {
                        var nativeAction = def.Action;
                        ThreadPool.QueueUserWorkItem(_ => NativeActionTriggered?.Invoke(nativeAction));
                    }
                    return (IntPtr)1;
                }

                if (!isScrcpyFocused)
                {
                    continue;
                }

                if (!enabled || useCustom)
                {
                    if (def.Action == ScrcpyShortcutAction.ExpandSettingsPanel)
                    {
                        _bindings.TryGetValue(ScrcpyShortcutAction.ExpandNotificationPanel, out var notifBinding);
                        bool notifStillDefault = notifBinding is null || (notifBinding.Enabled && !notifBinding.UseCustom);
                        if (notifStillDefault)
                        {
                            continue;
                        }
                    }

                    _swallowedDownVks.Add(vk);
                    return (IntPtr)1;
                }
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private bool UpdateTrackedModifier(uint vk, bool isDown)
    {
        switch (vk)
        {
            case NativeConstants.VK_LCONTROL:
            case NativeConstants.VK_CONTROL: _trackedLCtrl = isDown; return true;
            case NativeConstants.VK_RCONTROL: _trackedRCtrl = isDown; return true;
            case NativeConstants.VK_LMENU:
            case NativeConstants.VK_MENU: _trackedLAlt = isDown; return true;
            case NativeConstants.VK_RMENU: _trackedRAlt = isDown; return true;
            case NativeConstants.VK_LSHIFT:
            case NativeConstants.VK_SHIFT: _trackedLShift = isDown; return true;
            case NativeConstants.VK_RSHIFT: _trackedRShift = isDown; return true;
            case NativeConstants.VK_LWIN: _trackedLWin = isDown; return true;
            case NativeConstants.VK_RWIN: _trackedRWin = isDown; return true;
            default: return false;
        }
    }

    private bool IsActionApplicableInCurrentMode(ScrcpyShortcutDefinition def)
    {
        if (_isOtgMode)
        {
            return def.Action == ScrcpyShortcutAction.Quit;
        }

        if (_isCameraMode && def.DisplayOnly)
        {
            return false;
        }

        if (!_isCameraMode && def.CameraOnly)
        {
            return false;
        }

        return true;
    }

    private static bool MatchesDefaultScrcpyShortcut(
        ScrcpyShortcutDefinition def,
        uint vk,
        ModifierState modState,
        bool scrcpyModPressed)
    {
        if (vk == def.DefaultVk)
        {
            if (def.DefaultRequiresMod && !scrcpyModPressed)
            {
                return false;
            }
            if (!def.DefaultRequiresMod && modState.GenericMods != 0)
            {
                return false;
            }
            return modState.AnyShift == def.DefaultNeedsShift;
        }

        if (def.AlternateDefaultVk != 0 && vk == def.AlternateDefaultVk)
        {
            if (def.AlternateRequiresMod)
            {
                return scrcpyModPressed && modState.AnyShift == def.DefaultNeedsShift;
            }

            return modState.GenericMods == 0;
        }

        return false;
    }

    private async Task DispatchScrcpyDefaultShortcutAsync(ScrcpyShortcutDefinition def)
    {
        await _dispatchLock.WaitAsync();
        try
        {
            IntPtr targetHwnd = _scrcpyHwnd;
            if (targetHwnd == IntPtr.Zero || !NativeMethods.IsWindow(targetHwnd))
            {
                return;
            }

            uint[] primaryMods = _primaryModVks.Length > 0 ? _primaryModVks : [NativeConstants.VK_LMENU];
            var desiredSet = new HashSet<uint>(primaryMods);
            if (def.DefaultNeedsShift)
            {
                desiredSet.Add(NativeConstants.VK_LSHIFT);
            }

            foreach (uint mvk in AllTrackedModVks)
            {
                if (!desiredSet.Contains(mvk))
                {
                    PostKeyMessage(targetHwnd, mvk, keyUp: true);
                }
            }

            foreach (uint mvk in primaryMods)
            {
                PostKeyMessage(targetHwnd, mvk, keyUp: false);
            }
            if (def.DefaultNeedsShift)
            {
                PostKeyMessage(targetHwnd, NativeConstants.VK_LSHIFT, keyUp: false);
            }
            await Task.Delay(12);

            int taps = def.DefaultDoubleTap ? 2 : 1;
            for (int tap = 0; tap < taps; tap++)
            {
                PostKeyMessage(targetHwnd, def.DefaultVk, keyUp: false);
                await Task.Delay(14);
                PostKeyMessage(targetHwnd, def.DefaultVk, keyUp: true);
                if (tap + 1 < taps)
                {
                    await Task.Delay(22);
                }
            }

            await Task.Delay(10);

            if (def.DefaultNeedsShift)
            {
                PostKeyMessage(targetHwnd, NativeConstants.VK_LSHIFT, keyUp: true);
            }
            for (int i = primaryMods.Length - 1; i >= 0; i--)
            {
                PostKeyMessage(targetHwnd, primaryMods[i], keyUp: true);
            }

            DiagnosticLog?.Invoke($"Custom shortcut -> {def.DisplayName} ({def.DefaultDisplayLabel})");
        }
        catch (Exception ex)
        {
            DiagnosticLog?.Invoke($"Gagal mengirim shortcut {def.Action}: {ex.Message}");
        }
        finally
        {
            _dispatchLock.Release();
        }
    }

    private static void PostKeyMessage(IntPtr hwnd, uint specificVk, bool keyUp)
    {
        uint wParamVk;
        uint scanCode;
        bool extended;

        switch (specificVk)
        {
            case NativeConstants.VK_LMENU:
                wParamVk = NativeConstants.VK_MENU; scanCode = 0x38; extended = false; break;
            case NativeConstants.VK_RMENU:
                wParamVk = NativeConstants.VK_MENU; scanCode = 0x38; extended = true; break;
            case NativeConstants.VK_LCONTROL:
                wParamVk = NativeConstants.VK_CONTROL; scanCode = 0x1D; extended = false; break;
            case NativeConstants.VK_RCONTROL:
                wParamVk = NativeConstants.VK_CONTROL; scanCode = 0x1D; extended = true; break;
            case NativeConstants.VK_LSHIFT:
                wParamVk = NativeConstants.VK_SHIFT; scanCode = 0x2A; extended = false; break;
            case NativeConstants.VK_RSHIFT:
                wParamVk = NativeConstants.VK_SHIFT; scanCode = 0x36; extended = false; break;
            case NativeConstants.VK_LWIN:
                wParamVk = NativeConstants.VK_LWIN; scanCode = 0x5B; extended = true; break;
            case NativeConstants.VK_RWIN:
                wParamVk = NativeConstants.VK_RWIN; scanCode = 0x5C; extended = true; break;
            default:
                wParamVk = specificVk;
                scanCode = NativeMethods.MapVirtualKeyW(specificVk, NativeConstants.MAPVK_VK_TO_VSC) & 0xFF;
                extended = IsExtendedVk(specificVk);
                break;
        }

        uint lParam = 1u | ((scanCode & 0xFFu) << 16);
        if (extended)
        {
            lParam |= 1u << 24;
        }
        if (keyUp)
        {
            lParam |= (1u << 30) | (1u << 31);
        }

        uint msg = keyUp ? NativeConstants.WM_KEYUP : NativeConstants.WM_KEYDOWN;
        NativeMethods.PostMessageW(hwnd, msg, new IntPtr(wParamVk), new IntPtr(unchecked((int)lParam)));
    }

    private static List<uint[]> ParseShortcutModGroups(string normalizedSpec)
    {
        var result = new List<uint[]>();
        foreach (string group in normalizedSpec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var vks = new List<uint>();
            foreach (string part in group.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                uint vk = part.ToLowerInvariant() switch
                {
                    "lctrl" => NativeConstants.VK_LCONTROL,
                    "rctrl" => NativeConstants.VK_RCONTROL,
                    "lalt" => NativeConstants.VK_LMENU,
                    "ralt" => NativeConstants.VK_RMENU,
                    "lsuper" => NativeConstants.VK_LWIN,
                    "rsuper" => NativeConstants.VK_RWIN,
                    _ => 0
                };
                if (vk != 0 && !vks.Contains(vk))
                {
                    vks.Add(vk);
                }
            }

            if (vks.Count > 0)
            {
                result.Add([.. vks]);
            }
        }

        if (result.Count == 0)
        {
            result.Add([NativeConstants.VK_LMENU]);
        }

        return result;
    }

    private bool IsAnyShortcutModGroupPressed(ModifierState state)
    {
        foreach (uint[] group in _shortcutModGroups)
        {
            bool allPressed = group.Length > 0;
            foreach (uint vk in group)
            {
                if (!state.IsSpecificDown(vk))
                {
                    allPressed = false;
                    break;
                }
            }

            if (allPressed)
            {
                return true;
            }
        }

        return false;
    }

    private ModifierState ReadCurrentModifierState()
    {
        bool lCtrl = _trackedLCtrl || IsVkDown(NativeConstants.VK_LCONTROL);
        bool rCtrl = _trackedRCtrl || IsVkDown(NativeConstants.VK_RCONTROL);
        bool lAlt = _trackedLAlt || IsVkDown(NativeConstants.VK_LMENU);
        bool rAlt = _trackedRAlt || IsVkDown(NativeConstants.VK_RMENU);
        bool lShift = _trackedLShift || IsVkDown(NativeConstants.VK_LSHIFT);
        bool rShift = _trackedRShift || IsVkDown(NativeConstants.VK_RSHIFT);
        bool lWin = _trackedLWin || IsVkDown(NativeConstants.VK_LWIN);
        bool rWin = _trackedRWin || IsVkDown(NativeConstants.VK_RWIN);

        uint mods = 0;
        if (lCtrl || rCtrl) mods |= NativeConstants.MOD_CONTROL;
        if (lAlt || rAlt) mods |= NativeConstants.MOD_ALT;
        if (lShift || rShift) mods |= NativeConstants.MOD_SHIFT;
        if (lWin || rWin) mods |= NativeConstants.MOD_WIN;

        return new ModifierState(lCtrl, rCtrl, lAlt, rAlt, lShift, rShift, lWin, rWin, mods);
    }

    private readonly record struct ModifierState(
        bool LCtrl,
        bool RCtrl,
        bool LAlt,
        bool RAlt,
        bool LShift,
        bool RShift,
        bool LWin,
        bool RWin,
        uint GenericMods)
    {
        public bool AnyShift => LShift || RShift;

        public bool IsSpecificDown(uint vk) => vk switch
        {
            NativeConstants.VK_LCONTROL => LCtrl,
            NativeConstants.VK_RCONTROL => RCtrl,
            NativeConstants.VK_LMENU => LAlt,
            NativeConstants.VK_RMENU => RAlt,
            NativeConstants.VK_LSHIFT => LShift,
            NativeConstants.VK_RSHIFT => RShift,
            NativeConstants.VK_LWIN => LWin,
            NativeConstants.VK_RWIN => RWin,
            _ => false
        };
    }

    private static bool IsExtendedVk(uint vk) =>
        vk is NativeConstants.VK_RCONTROL or NativeConstants.VK_RMENU or
              NativeConstants.VK_LWIN or NativeConstants.VK_RWIN or
              NativeConstants.VK_LEFT or NativeConstants.VK_UP or NativeConstants.VK_RIGHT or NativeConstants.VK_DOWN or
              NativeConstants.VK_INSERT or NativeConstants.VK_DELETE or NativeConstants.VK_HOME or
              NativeConstants.VK_END or NativeConstants.VK_PRIOR or NativeConstants.VK_NEXT;

    private static bool IsVkDown(uint vk) => (NativeMethods.GetAsyncKeyState((int)vk) & 0x8000) != 0;

    public void Dispose()
    {
        Uninstall();
        _dispatchLock.Dispose();
    }
}
