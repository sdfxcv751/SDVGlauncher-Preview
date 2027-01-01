using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using Avalonia.Media;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SDVGLauncher.Models;
using SDVGLauncher.Services;

namespace SDVGLauncher.ViewModels;

public partial class OverlayViewModel : ViewModelBase
{
    private readonly SettingsStore _store = new();
    private readonly GameHudTelemetryService _telemetry = new();
    private bool _ready;

    public ObservableCollection<string> Styles { get; } = new() { "Крест", "Точка", "Круг", "Крест с точкой" };

    public string[] Sections { get; } = ["Прицел", "Игровой HUD", "Управление"];
    public string[] MenuKeys { get; } = ["Right Shift", "Insert", "Home", "F8", "F9", "F10"];
    public int MenuVirtualKey => MenuKeyIndex switch
    {
        1 => 0x2D, 2 => 0x24, 3 => 0x77, 4 => 0x78, 5 => 0x79, _ => 0xA1
    };
    [ObservableProperty] private int _menuKeyIndex;
    [ObservableProperty] private int _menuSection;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private double _menuOffsetX;
    [ObservableProperty] private double _menuOffsetY;
    [ObservableProperty] private Vector _menuScroll;

    public bool ShowAim => Matches(0, "прицел форма цвет размер зазор обводка толщина длина crosshair hex");
    public bool ShowHud => Matches(1, "игровой hud клавиши движение клики cps редактор координаты");
    public bool ShowProfile => Matches(2, "профиль управление клавиша меню бинд hotkey right shift сброс");
    public bool NoResults => !ShowAim && !ShowHud && !ShowProfile;
    private bool Matches(int section, string words) => string.IsNullOrWhiteSpace(Search)
        ? MenuSection == section : words.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase);

    private void RefreshMenu()
    {
        OnPropertyChanged(nameof(ShowAim));
        OnPropertyChanged(nameof(ShowHud));
        OnPropertyChanged(nameof(ShowProfile));
        OnPropertyChanged(nameof(NoResults));
        MenuScroll = default;
    }

    partial void OnMenuSectionChanged(int value)
    {
        Search = "";
        RefreshMenu();
    }
    partial void OnSearchChanged(string value) => RefreshMenu();
    partial void OnIsMenuOpenChanged(bool value)
    {
        if (value) return;
        if (!string.IsNullOrWhiteSpace(Search)) Search = "";
        IsHudEditor = false;
        Persist();
    }

    [ObservableProperty] private bool _isMenuOpen;
    [ObservableProperty] private bool _crosshairVisible;
    [ObservableProperty] private bool _crosshairEnabled = true;
    [ObservableProperty] private bool _cpsHudEnabled = true;
    [ObservableProperty] private bool _keysHudEnabled = true;
    [ObservableProperty] private bool _isGameActive;
    [ObservableProperty] private int _leftCps;
    [ObservableProperty] private int _rightCps;
    [ObservableProperty] private bool _wDown;
    [ObservableProperty] private bool _aDown;
    [ObservableProperty] private bool _sDown;
    [ObservableProperty] private bool _dDown;
    [ObservableProperty] private bool _spaceDown;
    [ObservableProperty] private string _selectedStyle = "Крест";
    [ObservableProperty] private string _crosshairColor = "#FFFFFF";
    [ObservableProperty] private double _size = 10;
    [ObservableProperty] private double _gap = 4;
    [ObservableProperty] private double _thickness = 2;
    [ObservableProperty] private bool _outline = true;
    [ObservableProperty] private string _hexInput = "#FFFFFF";
    [ObservableProperty] private string _hexStatus = "";
    [ObservableProperty] private string _profileName = "По умолчанию";
    [ObservableProperty] private string _profileStatus = "";
    [ObservableProperty] private bool _isHudEditor;
    [ObservableProperty] private double _cpsHudX = 18;
    [ObservableProperty] private double _cpsHudY = 18;
    [ObservableProperty] private double _keysHudX = -18;
    [ObservableProperty] private double _keysHudY = -18;
    [ObservableProperty] private bool _nativeHudConnected;
    [ObservableProperty] private string _nativeHudPlayer = "";
    [ObservableProperty] private string _nativeHudDimension = "";
    [ObservableProperty] private string _nativeHudCoordinates = "";
    [ObservableProperty] private string _nativeHudHealth = "";
    [ObservableProperty] private string _nativeHudStatus = "Внутриигровой мод ещё не подключён";

    public string Summary => $"{SelectedStyle} · {CrosshairColor} · {Size:0} px";
    public string WLabel => WDown ? "W ·" : "W";
    public string ALabel => ADown ? "A ·" : "A";
    public string SLabel => SDown ? "S ·" : "S";
    public string DLabel => DDown ? "D ·" : "D";
    public string SpaceLabel => SpaceDown ? "SPACE ·" : "SPACE";
    public bool HasHexStatus => !string.IsNullOrWhiteSpace(HexStatus);
    public bool CpsHudVisible => CpsHudEnabled && IsGameActive;
    public bool KeysHudVisible => KeysHudEnabled && IsGameActive;
    public string ProfileStatusText => string.IsNullOrWhiteSpace(ProfileStatus) ? "Профиль сохраняется автоматически" : ProfileStatus;
    public bool HudEditorVisible => IsHudEditor && IsGameActive;
    public Thickness CpsHudMargin => new(Math.Max(0, CpsHudX), Math.Max(0, CpsHudY), 0, 0);
    public Thickness KeysHudMargin => new(0, 0, Math.Max(0, -KeysHudX), Math.Max(0, -KeysHudY));

    public void PollGameTelemetry()
    {
        UpdateGameTelemetry(_telemetry.ReadLatest());
    }

    public void SetGameInstancePath(string instancePath)
    {
        _telemetry.SetInstancePath(instancePath);
        UpdateGameTelemetry(null);
    }

    public void UpdateGameTelemetry(GameHudStatus? status)
    {
        NativeHudConnected = status is not null;
        if (status is null)
        {
            NativeHudStatus = "Нет свежих данных от игрового мода";
            NativeHudPlayer = "";
            NativeHudDimension = "";
            NativeHudCoordinates = "";
            NativeHudHealth = "";
            return;
        }

        NativeHudStatus = $"Игровой мод подключён · {status.MinecraftVersion}";
        NativeHudPlayer = status.Player;
        NativeHudDimension = status.Dimension;
        NativeHudCoordinates = $"{status.Coordinates.X:0.##}, {status.Coordinates.Y:0.##}, {status.Coordinates.Z:0.##}";
        NativeHudHealth = $"{status.Health:0.#} / {status.MaxHealth:0.#}";
        UpdateInputHud(status.LeftCps, status.RightCps, status.Forward, status.Left, status.Back, status.Right, status.Jump);
    }

    public void UpdateInputHud(int leftCps, int rightCps, bool w, bool a, bool s, bool d, bool space)
    {
        LeftCps = leftCps;
        RightCps = rightCps;
        WDown = w;
        ADown = a;
        SDown = s;
        DDown = d;
        SpaceDown = space;
    }

    public OverlayViewModel()
    {
    }

    public OverlayViewModel(AppSettings s)
    {
        MenuKeyIndex = Math.Clamp(s.MenuKeyIndex, 0, MenuKeys.Length - 1);
        MenuSection = Math.Clamp(s.MenuSection, 0, Sections.Length - 1);
        MenuOffsetX = s.MenuOffsetX;
        MenuOffsetY = s.MenuOffsetY;
        MenuScroll = new Vector(0, Math.Max(0, s.MenuScroll));
        CrosshairEnabled = s.CrosshairEnabled;
        CpsHudEnabled = s.CpsHudEnabled;
        KeysHudEnabled = s.KeysHudEnabled;
        SelectedStyle = Styles.Contains(s.CrosshairStyle) ? s.CrosshairStyle : "Крест";
        CrosshairColor = NormalizeColor(s.CrosshairColor) ?? "#FFFFFF";
        Size = Math.Clamp(s.CrosshairSize, 0, 40);
        Gap = Math.Clamp(s.CrosshairGap, 0, 30);
        Thickness = Math.Clamp(s.CrosshairThickness, 1, 8);
        Outline = s.CrosshairOutline;
        ProfileName = string.IsNullOrWhiteSpace(s.OverlayProfileName) ? "По умолчанию" : s.OverlayProfileName;
        CpsHudX = s.CpsHudX;
        CpsHudY = s.CpsHudY;
        KeysHudX = s.KeysHudX;
        KeysHudY = s.KeysHudY;
        _telemetry.SetInstancePath(s.NativeHudInstancePath);
        HexInput = CrosshairColor;
        _ready = true;
    }

    partial void OnIsGameActiveChanged(bool value)
    {
        OnPropertyChanged(nameof(CpsHudVisible));
        OnPropertyChanged(nameof(KeysHudVisible));
    }

    partial void OnCpsHudEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(CpsHudVisible));
        MarkProfileDirty();
    }

    partial void OnKeysHudEnabledChanged(bool value)
    {
        OnPropertyChanged(nameof(KeysHudVisible));
        MarkProfileDirty();
    }

    partial void OnWDownChanged(bool value) => OnPropertyChanged(nameof(WLabel));
    partial void OnADownChanged(bool value) => OnPropertyChanged(nameof(ALabel));
    partial void OnSDownChanged(bool value) => OnPropertyChanged(nameof(SLabel));
    partial void OnDDownChanged(bool value) => OnPropertyChanged(nameof(DLabel));
    partial void OnSpaceDownChanged(bool value) => OnPropertyChanged(nameof(SpaceLabel));
    partial void OnCrosshairEnabledChanged(bool value) => MarkProfileDirty();
    partial void OnSelectedStyleChanged(string value) => MarkProfileDirty();

    partial void OnCrosshairColorChanged(string value)
    {
        if (_ready && !string.Equals(HexInput, value, StringComparison.OrdinalIgnoreCase))
            HexInput = value;
        MarkProfileDirty();
    }

    partial void OnSizeChanged(double value) => MarkProfileDirty();
    partial void OnGapChanged(double value) => MarkProfileDirty();
    partial void OnThicknessChanged(double value) => MarkProfileDirty();
    partial void OnOutlineChanged(bool value) => MarkProfileDirty();

    partial void OnHexStatusChanged(string value) => OnPropertyChanged(nameof(HasHexStatus));
    partial void OnProfileStatusChanged(string value) => OnPropertyChanged(nameof(ProfileStatusText));
    partial void OnIsHudEditorChanged(bool value)
    {
        OnPropertyChanged(nameof(HudEditorVisible));
        if (!value) Persist();
    }
    partial void OnCpsHudXChanged(double value) { OnPropertyChanged(nameof(CpsHudMargin)); if (!IsHudEditor) Persist(); }
    partial void OnCpsHudYChanged(double value) { OnPropertyChanged(nameof(CpsHudMargin)); if (!IsHudEditor) Persist(); }
    partial void OnKeysHudXChanged(double value) { OnPropertyChanged(nameof(KeysHudMargin)); if (!IsHudEditor) Persist(); }
    partial void OnKeysHudYChanged(double value) { OnPropertyChanged(nameof(KeysHudMargin)); if (!IsHudEditor) Persist(); }
    partial void OnProfileNameChanged(string value) { if (_ready) ProfileStatus = "Есть несохранённые изменения"; }

    public void SetColor(string? hex)
    {
        var normalized = NormalizeColor(hex);
        if (normalized is null)
        {
            HexStatus = "Неверный цвет. Пример: #55E6FF";
            return;
        }
        HexStatus = "";
        CrosshairColor = normalized;
    }

    [RelayCommand]
    private void ApplyHex()
    {
        var input = (HexInput ?? "").Trim();
        if (input.Length > 0 && !input.StartsWith('#') && input.Length <= 8) input = "#" + input;
        var normalized = NormalizeColor(input);
        if (normalized is null)
        {
            HexStatus = "Неверный цвет. Пример: #55E6FF";
            return;
        }
        HexStatus = "";
        HexInput = normalized;
        CrosshairColor = normalized;
    }

    private void MarkProfileDirty()
    {
        if (_ready) ProfileStatus = "Есть несохранённые изменения";
        OnPropertyChanged(nameof(Summary));
    }

    [RelayCommand]
    private void SaveProfile()
    {
        ProfileName = string.IsNullOrWhiteSpace(ProfileName) ? "По умолчанию" : ProfileName.Trim();
        if (Persist()) ProfileStatus = $"Профиль «{ProfileName}» сохранён";
    }

    [RelayCommand]
    private void ToggleHudEditor() => IsHudEditor = !IsHudEditor;

    [RelayCommand]
    private void ResetDefaults()
    {
        _ready = false;
        CrosshairEnabled = true;
        SelectedStyle = "Крест";
        CrosshairColor = "#FFFFFF";
        Size = 10;
        Gap = 4;
        Thickness = 2;
        Outline = true;
        CpsHudX = 18;
        CpsHudY = 18;
        KeysHudX = -18;
        KeysHudY = -18;
        CpsHudEnabled = true;
        KeysHudEnabled = true;
        HexInput = "#FFFFFF";
        HexStatus = "";
        _ready = true;
        Persist();
        ProfileStatus = "Настройки HUD сброшены";
    }

    private bool Persist()
    {
        if (!_ready) return false;
        try
        {
            var s = _store.Load();
            s.MenuKeyIndex = MenuKeyIndex;
            s.MenuSection = MenuSection;
            s.MenuOffsetX = MenuOffsetX;
            s.MenuOffsetY = MenuOffsetY;
            s.MenuScroll = MenuScroll.Y;
            s.CrosshairEnabled = CrosshairEnabled;
            s.CpsHudEnabled = CpsHudEnabled;
            s.KeysHudEnabled = KeysHudEnabled;
            s.CrosshairStyle = SelectedStyle;
            s.CrosshairColor = CrosshairColor;
            s.CrosshairSize = (int)Math.Round(Size);
            s.CrosshairGap = (int)Math.Round(Gap);
            s.CrosshairThickness = (int)Math.Round(Thickness);
            s.CrosshairOutline = Outline;
            s.OverlayProfileName = ProfileName;
            s.CpsHudX = CpsHudX;
            s.CpsHudY = CpsHudY;
            s.KeysHudX = KeysHudX;
            s.KeysHudY = KeysHudY;
            _store.Save(s);
        }
        catch
        {
            ProfileStatus = "Не удалось записать настройки HUD";
            return false;
        }
        OnPropertyChanged(nameof(Summary));
        return true;
    }

    private static string? NormalizeColor(string? hex)
    {
        var v = (hex ?? "").Trim();
        if (v.Length == 0) return null;
        if (!v.StartsWith('#')) v = "#" + v;
        if (!Color.TryParse(v, out var c)) return null;
        return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }
}
