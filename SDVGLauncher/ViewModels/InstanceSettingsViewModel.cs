using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SDVGLauncher.Models;

namespace SDVGLauncher.ViewModels;

public partial class InstanceSettingsViewModel : ViewModelBase
{
    public InstanceModel Instance { get; }

    public ObservableCollection<string> Pages { get; } = new()
    {
        "Основное", "Версия и загрузчик", "Java", "Память", "Папка игры", "Моды", "Миры", "Косметика"
    };

    public ObservableCollection<string> LoaderOptions { get; } = new()
    {
        "Vanilla", "Fabric", "NeoForge"
    };

    public ObservableCollection<string> Mods { get; } = new();
    public ObservableCollection<string> Worlds { get; } = new();

    [ObservableProperty] private string _selectedPage = "Основное";
    [ObservableProperty] private string? _selectedMod;
    [ObservableProperty] private string? _selectedWorld;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _version = "";
    [ObservableProperty] private string _loader = "Vanilla";
    [ObservableProperty] private string _nick = "";
    [ObservableProperty] private string _emoji = "";
    [ObservableProperty] private int _ramMb = 4096;
    [ObservableProperty] private string _jvmArgs = "";
    [ObservableProperty] private string _gameDir = "";
    [ObservableProperty] private string _javaPath = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _cloakEnabled;
    [ObservableProperty] private bool _wingsEnabled;
    [ObservableProperty] private bool _hatEnabled;
    [ObservableProperty] private string _cosmeticColor = "#7FD68F";
    [ObservableProperty] private string _wingsVariant = "Feather";
    [ObservableProperty] private string _hatVariant = "Cap";

    public bool IsCosmeticsPage => SelectedPage == "Косметика";
    public bool IsGeneralPage => SelectedPage == "Основное";
    public bool IsVersionPage => SelectedPage == "Версия и загрузчик";
    public bool IsJavaPage => SelectedPage == "Java";
    public bool IsMemoryPage => SelectedPage == "Память";
    public bool IsGameDirPage => SelectedPage == "Папка игры";
    public bool IsModsPage => SelectedPage == "Моды";
    public bool IsWorldsPage => SelectedPage == "Миры";

    public string RamText => $"{RamMb} МБ";
    public string ModsCountText => $"{Mods.Count} файл(ов)";
    public string WorldsCountText => $"{Worlds.Count} мир(ов)";

    public string LoaderHint => Loader switch
    {
        "Fabric" => "Лёгкий загрузчик модов.",
        "Quilt" => "Современный загрузчик, форк Fabric.",
        "NeoForge" => "Загрузчик для крупных сборок.",
        _ => "Чистая игра без модов."
    };

    partial void OnSelectedPageChanged(string value)
    {
        OnPropertyChanged(nameof(IsGeneralPage));
        OnPropertyChanged(nameof(IsVersionPage));
        OnPropertyChanged(nameof(IsJavaPage));
        OnPropertyChanged(nameof(IsMemoryPage));
        OnPropertyChanged(nameof(IsGameDirPage));
        OnPropertyChanged(nameof(IsModsPage));
        OnPropertyChanged(nameof(IsWorldsPage));
        OnPropertyChanged(nameof(IsCosmeticsPage));
    }

    partial void OnRamMbChanged(int value) => OnPropertyChanged(nameof(RamText));
    partial void OnLoaderChanged(string value) => OnPropertyChanged(nameof(LoaderHint));

    public InstanceSettingsViewModel(InstanceModel instance)
    {
        Instance = instance;
        Name = instance.Name;
        Version = instance.Version;
        Loader = instance.Loader;
        Nick = instance.Nick;
        Emoji = instance.Emoji;
        RamMb = instance.RamMb;
        JvmArgs = instance.JvmArgs;
        GameDir = instance.GameDir;
        LanguageIndex = Math.Max(0, Array.IndexOf(LanguageCodes, instance.GameLanguage));
        JavaPath = instance.JavaPath;
        var cosmeticPath = Path.Combine(GetInstanceDir(), "cosmetics.json");
        if (File.Exists(cosmeticPath))
        {
            try
            {
                var cosmetics = System.Text.Json.JsonSerializer.Deserialize<CosmeticSettings>(File.ReadAllText(cosmeticPath));
                if (cosmetics is not null)
                {
                    CloakEnabled = cosmetics.CloakEnabled;
                    WingsEnabled = cosmetics.WingsEnabled;
                    HatEnabled = cosmetics.HatEnabled;
                    CosmeticColor = cosmetics.Color;
                    WingsVariant = cosmetics.WingsVariant;
                    HatVariant = cosmetics.HatVariant;
                }
            }
            catch { }
        }

        RefreshMods();
        RefreshWorlds();
    }

    private sealed class CosmeticSettings
    {
        public bool CloakEnabled { get; set; }
        public bool WingsEnabled { get; set; }
        public bool HatEnabled { get; set; }
        public string Color { get; set; } = "#7FD68F";
        public string WingsVariant { get; set; } = "Feather";
        public string HatVariant { get; set; } = "Cap";
    }

    [RelayCommand]
    private void SaveCosmetics()
    {
        var settings = new CosmeticSettings
        {
            CloakEnabled = CloakEnabled,
            WingsEnabled = WingsEnabled,
            HatEnabled = HatEnabled,
            Color = CosmeticColor,
            WingsVariant = WingsVariant,
            HatVariant = HatVariant
        };
        File.WriteAllText(Path.Combine(GetInstanceDir(), "cosmetics.json"), System.Text.Json.JsonSerializer.Serialize(settings, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Status = "Локальные настройки косметики сохранены";
    }

    public string GetInstanceDir()
    {
        if (!string.IsNullOrWhiteSpace(GameDir)) return GameDir;
        return MainViewModel.GetInstanceDir(Instance.Name);
    }

    private string GetStatsDir() => GetInstanceDir();

    [RelayCommand]
    private void RefreshMods()
    {
        Mods.Clear();
        var modsDir = Path.Combine(GetStatsDir(), "mods");
        if (Directory.Exists(modsDir))
        {
            foreach (var f in Directory.GetFiles(modsDir)
                         .Where(path => path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) ||
                                        path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(x => x))
                Mods.Add(Path.GetFileName(f));
        }
        SelectedMod = Mods.FirstOrDefault();
        OnPropertyChanged(nameof(ModsCountText));
        Status = $"Модов в папке: {Mods.Count}";
    }

    [RelayCommand]
    private void RefreshWorlds()
    {
        Worlds.Clear();
        var savesDir = Path.Combine(GetStatsDir(), "saves");
        if (Directory.Exists(savesDir))
        {
            foreach (var d in Directory.GetDirectories(savesDir).OrderBy(x => x))
                Worlds.Add(Path.GetFileName(d));
        }
        SelectedWorld = Worlds.FirstOrDefault();
        OnPropertyChanged(nameof(WorldsCountText));
        Status = $"Миров в папке: {Worlds.Count}";
    }

    [RelayCommand]
    private void OpenSelectedWorldFolder()
    {
        if (string.IsNullOrWhiteSpace(SelectedWorld))
        {
            Status = "Выберите мир в списке";
            return;
        }
        MainViewModel.OpenFolder(Path.Combine(GetStatsDir(), "saves", SelectedWorld));
    }

    [RelayCommand]
    private void EnableAllMods() => SetAllMods(disable: false);

    [RelayCommand]
    private void DisableAllMods() => SetAllMods(disable: true);

    private void SetAllMods(bool disable)
    {
        var modsDir = Path.Combine(GetStatsDir(), "mods");
        if (!Directory.Exists(modsDir))
        {
            Status = "Папка mods пуста";
            return;
        }

        var changed = 0;
        foreach (var f in Directory.GetFiles(modsDir)
                     .Where(path => path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase) ||
                                    path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                if (disable && f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
                {
                    File.Move(f, f + ".disabled");
                    changed++;
                }
                else if (!disable && f.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
                {
                    File.Move(f, f[..^".disabled".Length]);
                    changed++;
                }
            }
            catch { }
        }
        RefreshMods();
        Status = disable ? $"Отключено модов: {changed}" : $"Включено модов: {changed}";
    }

    [RelayCommand]
    private void ToggleMod()
    {
        if (string.IsNullOrWhiteSpace(SelectedMod)) return;

        var modsDir = Path.Combine(GetStatsDir(), "mods");
        var path = Path.Combine(modsDir, SelectedMod);
        if (!File.Exists(path) ||
            !(path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) ||
              path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))) return;

        try
        {
            string newName;
            if (SelectedMod.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
            {
                var enabled = path[..^".disabled".Length];
                File.Move(path, enabled);
                newName = Path.GetFileName(enabled);
                Status = $"Мод включён: {newName}";
            }
            else
            {
                var disabled = path + ".disabled";
                File.Move(path, disabled);
                newName = Path.GetFileName(disabled);
                Status = $"Мод выключен: {SelectedMod}";
            }

            RefreshMods();
            SelectedMod = Mods.FirstOrDefault(m => string.Equals(m, newName, StringComparison.OrdinalIgnoreCase)) ?? Mods.FirstOrDefault();
        }
        catch (Exception ex)
        {
            Status = "Не удалось переключить мод: " + ex.Message;
        }
    }

    [RelayCommand]
    private void OpenModsFolder()
    {
        var dir = Path.Combine(GetStatsDir(), "mods");
        Directory.CreateDirectory(dir);
        MainViewModel.OpenFolder(dir);
    }

    [RelayCommand]
    private void OpenWorldsFolder()
    {
        var dir = Path.Combine(GetStatsDir(), "saves");
        Directory.CreateDirectory(dir);
        MainViewModel.OpenFolder(dir);
    }

    [RelayCommand]
    private void SetRam(string? value)
    {
        if (int.TryParse(value, out var ram)) RamMb = Math.Clamp(ram, 512, 16384);
    }

    [RelayCommand]
    private void ClearGameDir()
    {
        GameDir = "";
        Status = "Папка игры сброшена на стандартную";
    }

    [RelayCommand]
    private void PickEmoji(string? value) => Emoji = value ?? "";

    [RelayCommand]
    private void OpenInstanceFolder()
    {
        MainViewModel.OpenFolder(GetInstanceDir());
    }

    private static readonly string[] LanguageCodes = ["", "ru_ru", "en_us", "uk_ua", "de_de", "fr_fr", "es_es"];
    public string[] LanguageNames { get; } = ["Как в игре", "Русский", "English (US)", "Українська", "Deutsch", "Français", "Español"];
    [ObservableProperty] private int _languageIndex;

    public void Apply()
    {
        Instance.Name = string.IsNullOrWhiteSpace(Name) ? Instance.Name : Name.Trim();
        Instance.Version = string.IsNullOrWhiteSpace(Version) ? Instance.Version : Version.Trim();
        Instance.Loader = string.IsNullOrWhiteSpace(Loader) ? "Vanilla" : Loader;
        Instance.Nick = string.IsNullOrWhiteSpace(Nick) ? Instance.Nick : Nick.Trim();
        Instance.Emoji = (Emoji ?? "").Trim();
        Instance.RamMb = Math.Clamp(RamMb, 512, 16384);
        Instance.JvmArgs = JvmArgs ?? "";
        Instance.GameLanguage = LanguageCodes[Math.Clamp(LanguageIndex, 0, LanguageCodes.Length - 1)];
        Instance.GameDir = (GameDir ?? "").Trim();
        Instance.JavaPath = (JavaPath ?? "").Trim();
    }
}
