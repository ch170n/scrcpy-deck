using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;
using ScrcpyDeck.Services;
using ScrcpyDeck.UI.Controls;
using ScrcpyDeck.Validation;

namespace ScrcpyDeck.UI.Dialogs;

public partial class ShortcutCustomizerWindow : Window
{
    private readonly ConfigService _configService;
    private readonly List<ShortcutRowViewModel> _allRows = [];
    private readonly ObservableCollection<ShortcutRowViewModel> _visibleRows = [];

    private uint _draftGlobalMods;
    private uint _draftGlobalVk;
    private string _draftShortcutMod = ScrcpyShortcutCatalog.DefaultShortcutMod;
    private string _draftMouseBind = string.Empty;

    private bool _recordingGlobal;
    private ShortcutRowViewModel? _recordingRow;
    private bool _suppressUiEvents;

    public bool IsSaved { get; private set; }

    public sealed class ShortcutRowViewModel : INotifyPropertyChanged
    {
        private bool _enabled = true;
        private bool _useCustom;
        private uint _customMods;
        private uint _customVk;
        private bool _isRecording;
        private string _shortcutModSpec = ScrcpyShortcutCatalog.DefaultShortcutMod;

        public ScrcpyShortcutDefinition Definition { get; }
        public ScrcpyShortcutAction Action => Definition.Action;
        public ScrcpyShortcutCategory Category => Definition.Category;
        public string DisplayName => Definition.DisplayName;
        public string Description => Definition.Description;

        public bool Enabled
        {
            get => _enabled;
            set
            {
                if (_enabled != value)
                {
                    _enabled = value;
                    RaiseAllVisuals();
                }
            }
        }

        public bool UseCustom
        {
            get => _useCustom;
            set
            {
                if (_useCustom != value)
                {
                    _useCustom = value;
                    RaiseAllVisuals();
                }
            }
        }

        public uint CustomMods
        {
            get => _customMods;
            set
            {
                if (_customMods != value)
                {
                    _customMods = value;
                    RaiseAllVisuals();
                }
            }
        }

        public uint CustomVk
        {
            get => _customVk;
            set
            {
                if (_customVk != value)
                {
                    _customVk = value;
                    RaiseAllVisuals();
                }
            }
        }

        public bool IsRecording
        {
            get => _isRecording;
            set
            {
                if (_isRecording != value)
                {
                    _isRecording = value;
                    RaiseAllVisuals();
                }
            }
        }

        public string DefaultText => ScrcpyShortcutCatalog.FormatDefaultWithMod(Definition, _shortcutModSpec);

        public string ActiveShortcutText
        {
            get
            {
                if (_isRecording) return LocalizationManager.Tr("Press a key…", "Tekan tombol…");
                if (!_enabled) return LocalizationManager.Tr("Disabled", "Nonaktif");
                if (_useCustom && _customVk != 0)
                {
                    return Win32WindowHelper.FormatHotkeyText(_customMods, _customVk);
                }
                return DefaultText;
            }
        }

        public Brush ActiveShortcutForeground
        {
            get
            {
                var res = Application.Current;
                if (_isRecording) return (Brush)(res?.TryFindResource("WarningBrush") ?? Brushes.Gold);
                if (!_enabled) return (Brush)(res?.TryFindResource("TextMutedBrush") ?? Brushes.Gray);
                if (_useCustom) return (Brush)(res?.TryFindResource("AccentBrush") ?? Brushes.DeepSkyBlue);
                return (Brush)(res?.TryFindResource("TextPrimaryBrush") ?? Brushes.White);
            }
        }

        public string RecordButtonLabel => _isRecording
            ? LocalizationManager.Tr("Cancel", "Batal")
            : LocalizationManager.Tr("Change…", "Ubah…");
        public bool CanReset => _useCustom || !_enabled;

        public ShortcutRowViewModel(ScrcpyShortcutDefinition def, CustomShortcutBinding binding, string shortcutModSpec)
        {
            Definition = def;
            _enabled = binding.Enabled;
            _useCustom = binding.UseCustom;
            _customMods = binding.Modifiers;
            _customVk = binding.VirtualKey;
            _shortcutModSpec = shortcutModSpec;
        }

        public void UpdateShortcutModSpec(string spec)
        {
            _shortcutModSpec = spec;
            RaiseAllVisuals();
        }

        public CustomShortcutBinding ToBinding() => new()
        {
            Enabled = _enabled,
            UseCustom = _useCustom && _customVk != 0,
            Modifiers = _customMods,
            VirtualKey = _customVk
        };

        private void RaiseAllVisuals()
        {
            OnPropertyChanged(nameof(Enabled));
            OnPropertyChanged(nameof(UseCustom));
            OnPropertyChanged(nameof(DefaultText));
            OnPropertyChanged(nameof(ActiveShortcutText));
            OnPropertyChanged(nameof(ActiveShortcutForeground));
            OnPropertyChanged(nameof(RecordButtonLabel));
            OnPropertyChanged(nameof(CanReset));
            OnPropertyChanged(nameof(IsRecording));
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged([CallerMemberName] string? prop = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));
    }

    public ShortcutCustomizerWindow(ConfigService configService)
    {
        InitializeComponent();
        _configService = configService;

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32WindowHelper.ApplyImmersiveDarkTitleBar(hwnd, _configService.Current.Theme == AppThemeMode.Dark);
        };

        ShortcutsItemsControl.ItemsSource = _visibleRows;
        LoadFromConfig(_configService.Current);
    }

    private void LoadFromConfig(AppConfig cfg)
    {
        cfg.NormalizeAndSync();
        _suppressUiEvents = true;
        try
        {
            _draftGlobalMods = cfg.HotkeyModifiers;
            _draftGlobalVk = cfg.HotkeyVirtualKey;
            GlobalHotkeyBox.Text = Win32WindowHelper.FormatHotkeyText(_draftGlobalMods, _draftGlobalVk);

            _draftShortcutMod = ScrcpyShortcutCatalog.NormalizeShortcutModSpec(cfg.ScrcpyShortcutMod);
            ApplyShortcutModToCheckboxes(_draftShortcutMod);

            _draftMouseBind = cfg.MouseBind ?? string.Empty;
            ApplyMouseBindToControls(_draftMouseBind);

            _allRows.Clear();
            foreach (var def in ScrcpyShortcutCatalog.All)
            {
                var binding = cfg.GetShortcutBinding(def.Action);
                _allRows.Add(new ShortcutRowViewModel(def, binding, _draftShortcutMod));
            }

            RebuildVisibleRows();
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private void ApplyShortcutModToCheckboxes(string spec)
    {
        var tokens = spec
            .Split([',', '+'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        ModLAltCheck.IsChecked = tokens.Contains("lalt");
        ModRAltCheck.IsChecked = tokens.Contains("ralt");
        ModLCtrlCheck.IsChecked = tokens.Contains("lctrl");
        ModRCtrlCheck.IsChecked = tokens.Contains("rctrl");
        ModLSuperCheck.IsChecked = tokens.Contains("lsuper");
        ModRSuperCheck.IsChecked = tokens.Contains("rsuper");
    }

    private void ApplyMouseBindToControls(string mouseBind)
    {
        var clean = mouseBind.Trim();
        MouseBindCustomBox.Text = clean;

        int matchedIdx = -1;
        for (int i = 0; i < MouseBindPresetCombo.Items.Count; i++)
        {
            if (MouseBindPresetCombo.Items[i] is ComboBoxItem item &&
                item.Tag is string tag &&
                tag != "CUSTOM" &&
                string.Equals(tag, clean, StringComparison.OrdinalIgnoreCase))
            {
                matchedIdx = i;
                break;
            }
        }

        if (matchedIdx >= 0)
        {
            MouseBindPresetCombo.SelectedIndex = matchedIdx;
            MouseBindCustomBox.IsEnabled = false;
        }
        else
        {
            MouseBindPresetCombo.SelectedIndex = MouseBindPresetCombo.Items.Count - 1;
            MouseBindCustomBox.IsEnabled = true;
        }
    }

    private void RebuildVisibleRows()
    {
        var search = SearchShortcutBox?.Text?.Trim() ?? string.Empty;
        int catIdx = CategoryFilterCombo?.SelectedIndex ?? 0;

        _visibleRows.Clear();
        foreach (var row in _allRows)
        {
            if (catIdx > 0 && (int)row.Category != (catIdx - 1))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(search))
            {
                bool hit = row.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                           row.Description.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                           row.DefaultText.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                           row.ActiveShortcutText.Contains(search, StringComparison.OrdinalIgnoreCase);
                if (!hit)
                {
                    continue;
                }
            }

            _visibleRows.Add(row);
        }
    }

    private void CancelAllRecording()
    {
        _recordingGlobal = false;
        RecordGlobalHotkeyBtn.SetResourceReference(ContentControl.ContentProperty, "Str_Pref_RecordBtn");
        GlobalHotkeyBox.Text = Win32WindowHelper.FormatHotkeyText(_draftGlobalMods, _draftGlobalVk);

        if (_recordingRow is not null)
        {
            _recordingRow.IsRecording = false;
            _recordingRow = null;
        }
    }

    private void SetStatusHint(string text, string brushKey = "TextSecondaryBrush")
    {
        RecorderStatusText.Text = text;
        RecorderStatusText.Foreground = (Brush)FindResource(brushKey);
    }

    private void OnRecordGlobalHotkeyClicked(object sender, RoutedEventArgs e)
    {
        if (_recordingGlobal)
        {
            CancelAllRecording();
            SetStatusHint(LocalizationManager.Tr(
                "Global Toggle recording canceled.",
                "Perekaman Global Toggle Hotkey dibatalkan."));
            return;
        }

        CancelAllRecording();
        _recordingGlobal = true;
        RecordGlobalHotkeyBtn.Content = LocalizationManager.Tr("Press…", "Tekan…");
        GlobalHotkeyBox.Text = LocalizationManager.Tr("Press a key combination…", "Tekan kombinasi tombol…");
        SetStatusHint(LocalizationManager.Tr(
            "Press a new key combination for Global Toggle, or press Esc to cancel.",
            "Tekan kombinasi tombol baru untuk Global Toggle, atau tekan Esc untuk batal."), "WarningBrush");
    }

    private void OnResetGlobalHotkeyClicked(object sender, RoutedEventArgs e)
    {
        CancelAllRecording();
        _draftGlobalMods = NativeConstants.MOD_CONTROL | NativeConstants.MOD_ALT;
        _draftGlobalVk = 0x41; // A
        GlobalHotkeyBox.Text = Win32WindowHelper.FormatHotkeyText(_draftGlobalMods, _draftGlobalVk);
        SetStatusHint(LocalizationManager.Tr(
            "Global Toggle reset to Ctrl + Alt + A.",
            "Global Toggle dikembalikan ke Ctrl + Alt + A."), "SuccessBrush");
    }

    private void OnShortcutModCheckChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        var selected = new List<string>();
        if (ModLAltCheck.IsChecked == true) selected.Add("lalt");
        if (ModRAltCheck.IsChecked == true) selected.Add("ralt");
        if (ModLCtrlCheck.IsChecked == true) selected.Add("lctrl");
        if (ModRCtrlCheck.IsChecked == true) selected.Add("rctrl");
        if (ModLSuperCheck.IsChecked == true) selected.Add("lsuper");
        if (ModRSuperCheck.IsChecked == true) selected.Add("rsuper");

        if (selected.Count == 0)
        {
            // Keep at least one MOD key valid for scrcpy
            _suppressUiEvents = true;
            ModLAltCheck.IsChecked = true;
            _suppressUiEvents = false;
            selected.Add("lalt");
            SetStatusHint(LocalizationManager.Tr(
                "At least one primary shortcut key must stay selected.",
                "Minimal satu tombol kombinasi utama harus dipilih."), "WarningBrush");
        }

        _draftShortcutMod = string.Join(',', selected);
        foreach (var row in _allRows)
        {
            row.UpdateShortcutModSpec(_draftShortcutMod);
        }
    }

    private void OnMouseBindPresetChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents || MouseBindPresetCombo.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        var tag = item.Tag as string ?? string.Empty;
        if (tag == "CUSTOM")
        {
            MouseBindCustomBox.IsEnabled = true;
            if (string.IsNullOrWhiteSpace(MouseBindCustomBox.Text))
            {
                MouseBindCustomBox.Text = "bhsn:++++";
            }
            _draftMouseBind = MouseBindCustomBox.Text.Trim();
        }
        else
        {
            MouseBindCustomBox.IsEnabled = false;
            _suppressUiEvents = true;
            MouseBindCustomBox.Text = tag;
            _suppressUiEvents = false;
            _draftMouseBind = tag;
        }
    }

    private void OnMouseBindCustomTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _draftMouseBind = MouseBindCustomBox.Text.Trim();
    }

    private void OnSearchOrFilterChanged(object sender, EventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        RebuildVisibleRows();
    }

    private void OnRecordRowShortcutClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ShortcutRowViewModel row })
        {
            return;
        }

        if (ReferenceEquals(_recordingRow, row))
        {
            CancelAllRecording();
            SetStatusHint(LocalizationManager.Tr(
                $"Shortcut recording for '{row.DisplayName}' canceled.",
                $"Perekaman pintasan '{row.DisplayName}' dibatalkan."));
            return;
        }

        CancelAllRecording();
        _recordingRow = row;
        row.IsRecording = true;
        SetStatusHint(LocalizationManager.Tr(
            $"Press a new combination for '{row.DisplayName}' using Ctrl, Alt, Shift, Win, or F1–F12. Press Esc to cancel.",
            $"Tekan kombinasi tombol baru untuk '{row.DisplayName}' dengan Ctrl, Alt, Shift, Win, atau F1–F12. Tekan Esc untuk batal."), "WarningBrush");
    }

    private void OnResetRowShortcutClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ShortcutRowViewModel row })
        {
            return;
        }

        CancelAllRecording();
        row.Enabled = true;
        row.UseCustom = false;
        row.CustomMods = 0;
        row.CustomVk = 0;
        SetStatusHint(LocalizationManager.Tr(
            $"'{row.DisplayName}' reset to default: {row.DefaultText}.",
            $"Pintasan '{row.DisplayName}' dikembalikan ke bawaan: {row.DefaultText}."), "SuccessBrush");
    }

    private void OnRowEnabledToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        SetStatusHint(LocalizationManager.Tr(
            "Shortcut status updated. Click Save to apply.",
            "Status aktif pintasan diperbarui. Klik Simpan untuk menerapkan."), "TextSecondaryBrush");
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_recordingGlobal && _recordingRow is null)
        {
            return;
        }

        if (!UiControlHelpers.TryCaptureHotkey(e, out bool canceled, out bool missingModifier, out uint mods, out uint vk))
        {
            if (canceled)
            {
                CancelAllRecording();
                SetStatusHint(LocalizationManager.Tr(
                    "Key recording canceled.",
                    "Perekaman tombol dibatalkan."));
            }
            else if (missingModifier)
            {
                SetStatusHint(LocalizationManager.Tr(
                    "Use at least one modifier key — Ctrl, Alt, Shift, Win — or F1–F12 so normal typing isn't interrupted.",
                    "Gunakan minimal satu tombol Ctrl, Alt, Shift, Win, atau tombol fungsi F1–F12 agar tidak mengganggu pengetikan biasa."), "WarningBrush");
            }
            return;
        }

        string formatted = Win32WindowHelper.FormatHotkeyText(mods, vk);

        if (_recordingGlobal)
        {
            _draftGlobalMods = mods;
            _draftGlobalVk = vk;
            CancelAllRecording();
            SetStatusHint(LocalizationManager.Tr(
                $"Global Toggle set to {formatted}. Click Save to apply.",
                $"Global Toggle diatur ke {formatted}. Klik Simpan untuk menerapkan."), "SuccessBrush");
            return;
        }

        if (_recordingRow is not null)
        {
            var row = _recordingRow;
            var conflict = FindConflictDescription(row, mods, vk);

            row.Enabled = true;
            row.UseCustom = true;
            row.CustomMods = mods;
            row.CustomVk = vk;
            CancelAllRecording();

            if (!string.IsNullOrEmpty(conflict))
            {
                SetStatusHint(LocalizationManager.Tr(
                    $"⚠ '{row.DisplayName}' set to {formatted}, which conflicts with {conflict}.",
                    $"⚠ '{row.DisplayName}' diatur ke {formatted}, tetapi bentrok dengan {conflict}."), "WarningBrush");
            }
            else
            {
                SetStatusHint(LocalizationManager.Tr(
                    $"✓ '{row.DisplayName}' updated to {formatted}. Click Save to apply.",
                    $"✓ '{row.DisplayName}' diubah menjadi {formatted}. Klik Simpan untuk menerapkan."), "SuccessBrush");
            }
        }
    }

    private string? FindConflictDescription(ShortcutRowViewModel targetRow, uint mods, uint vk)
    {
        if (mods == _draftGlobalMods && vk == _draftGlobalVk)
        {
            return "Global Toggle";
        }

        foreach (var other in _allRows)
        {
            if (ReferenceEquals(other, targetRow) || !other.Enabled || !other.UseCustom)
            {
                continue;
            }

            // Camera-only vs Display-only actions never conflict with each other
            if ((targetRow.Definition.CameraOnly && other.Definition.DisplayOnly) ||
                (targetRow.Definition.DisplayOnly && other.Definition.CameraOnly))
            {
                continue;
            }

            if (other.CustomMods == mods && other.CustomVk == vk)
            {
                return $"'{other.DisplayName}'";
            }
        }

        return null;
    }

    private void OnResetAllClicked(object sender, RoutedEventArgs e)
    {
        CancelAllRecording();
        _suppressUiEvents = true;
        try
        {
            _draftGlobalMods = NativeConstants.MOD_CONTROL | NativeConstants.MOD_ALT;
            _draftGlobalVk = 0x41; // A
            GlobalHotkeyBox.Text = Win32WindowHelper.FormatHotkeyText(_draftGlobalMods, _draftGlobalVk);

            _draftShortcutMod = ScrcpyShortcutCatalog.DefaultShortcutMod;
            ApplyShortcutModToCheckboxes(_draftShortcutMod);

            _draftMouseBind = string.Empty;
            ApplyMouseBindToControls(string.Empty);

            foreach (var row in _allRows)
            {
                row.Enabled = true;
                row.UseCustom = false;
                row.CustomMods = 0;
                row.CustomVk = 0;
                row.UpdateShortcutModSpec(_draftShortcutMod);
            }
        }
        finally
        {
            _suppressUiEvents = false;
        }

        SetStatusHint(LocalizationManager.Tr(
            "All shortcuts and mouse button settings have been reset to defaults.",
            "Seluruh hotkey dan pengaturan tombol mouse dikembalikan ke pengaturan standar."), "SuccessBrush");
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e)
    {
        CancelAllRecording();

        if (!string.IsNullOrWhiteSpace(_draftMouseBind) && !EndpointValidator.IsValidMouseBind(_draftMouseBind))
        {
            SetStatusHint(LocalizationManager.Tr(
                "Invalid mouse bind pattern. Use 4 characters or xxxx:xxxx from +, -, b, h, s, n such as bhsn:++++.",
                "Format pola tombol mouse tidak valid. Gunakan 4 karakter atau pola xxxx:xxxx dari simbol +, -, b, h, s, n seperti bhsn:++++."), "DangerBrush");
            return;
        }

        var cfg = _configService.Current;
        cfg.HotkeyModifiers = _draftGlobalMods;
        cfg.HotkeyVirtualKey = _draftGlobalVk;
        cfg.ScrcpyShortcutMod = ScrcpyShortcutCatalog.NormalizeShortcutModSpec(_draftShortcutMod);
        cfg.MouseBind = _draftMouseBind.Trim();

        var dict = new Dictionary<string, CustomShortcutBinding>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _allRows)
        {
            var binding = row.ToBinding();
            // Store only modified/disabled bindings to keep config.json concise & readable
            if (!binding.Enabled || binding.UseCustom)
            {
                dict[row.Action.ToString()] = binding;
            }
        }

        cfg.ScrcpyCustomShortcuts = dict;
        _configService.Save();

        IsSaved = true;
        Close();
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        CancelAllRecording();
        Close();
    }
}
