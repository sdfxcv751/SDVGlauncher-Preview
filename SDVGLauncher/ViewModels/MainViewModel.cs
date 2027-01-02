using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;
using SDVGLauncher.Models;
using SDVGLauncher.Services;
using SDVGLauncher.Views;

namespace SDVGLauncher.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly InstanceStore _store = new();
    private readonly SettingsStore _settingsStore = new();
    private readonly AuthService _auth = new();
    private readonly ModLoaderService _modLoader = new();
    private readonly ModpackImporter _modpack = new();
    private readonly DiscordRpcService _discordRpc = new();
    private static readonly HttpClient AvatarHttp = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly object _logLock = new();
    private string? _logFilePath;
    private LogWindow? _logWindow;

    private Process? _gameProcess;
    private InstanceModel? _launchedInstance;
    private DateTime _launchStartedAt;
    private CancellationTokenSource? _operationCancellation;

    public AppSettings Settings { get; private set; }

    public static Window? OwnerWindow { get; set; }

    public ObservableCollection<InstanceModel> Instances { get; } = new();
    public ObservableCollection<InstanceModel> FilteredInstances { get; } = new();
    public ObservableCollection<string> SortModes { get; } = new() { "По названию", "Недавние", "По времени игры" };
    public ObservableCollection<string> Versions { get; } = new();
    private bool _filterReady;
    private CancellationTokenSource? _diskScan;
    private bool _stopRequested;
    public bool LibraryEmpty => Instances.Count == 0;
    public bool SearchEmpty => !LibraryEmpty && HasNoFilteredInstances;

    public ObservableCollection<string> Loaders { get; } = new()
    {
        "Vanilla", "Fabric", "NeoForge"
    };

    [ObservableProperty] private InstanceModel? _selectedInstance;
    [ObservableProperty] private string _selectedVersion = "";
    [ObservableProperty] private string _selectedLoader = "Vanilla";
    [ObservableProperty] private string _nick = "Player";
    [ObservableProperty] private int _ramMb = 4096;
    [ObservableProperty] private double _progressMax = 1;
    [ObservableProperty] private double _progressValue = 0;
    [ObservableProperty] private string _status = "Готов к работе";
    [ObservableProperty] private bool _isBusy = false;
    [ObservableProperty] private bool _isRunning = false;
    [ObservableProperty] private bool _isLoggedIn = false;
    [ObservableProperty] private string _loggedInName = "";
    [ObservableProperty] private string _accountStatus = "Требуется вход";
    [ObservableProperty] private string _catalogQuery = "";

    // Статистика выбранного экземпляра
    [ObservableProperty] private int _modsCount;
    [ObservableProperty] private int _savesCount;
    [ObservableProperty] private int _resourcePacksCount;
    [ObservableProperty] private string _modsCountText = "0";
    [ObservableProperty] private string _worldsCountText = "0";
    [ObservableProperty] private string _resourcePacksCountText = "0";
    [ObservableProperty] private string _shaderPacksCountText = "0";
    [ObservableProperty] private string _screenshotsCountText = "0";
    [ObservableProperty] private string _playtimeText = "0 мин";
    [ObservableProperty] private string _lastPlayedText = "Ещё не запускался";
    [ObservableProperty] private string _instanceTitle = "Нет экземпляра";
    [ObservableProperty] private string _instanceInitial = "?";
    [ObservableProperty] private string _instanceIcon = "?";
    [ObservableProperty] private string _instanceVersionText = "Версия —";
    [ObservableProperty] private string _instanceLoaderText = "Загрузчик —";
    [ObservableProperty] private string _instancesCountText = "0";
    [ObservableProperty] private string _ramInfoText = "ОЗУ: 4096 МБ";
    [ObservableProperty] private string _javaInfoText = "Java: авто";
    [ObservableProperty] private string _diskInfoText = "Диск: —";
    [ObservableProperty] private string _gameMenuInfo = "";
    [ObservableProperty] private Bitmap? _accountAvatar;
    [ObservableProperty] private string _instanceSearch = "";
    [ObservableProperty] private string _selectedSortMode = "По названию";
    [ObservableProperty] private string _summaryText = "";
    [ObservableProperty] private string _tipText = "";
    private int _tipIndex = -1;

    private static readonly string[] Tips =
    {
        "Бегите двойным нажатием W или зажмите Ctrl, чтобы перейти на спринт.",
        "Shift у края блока не даст случайно упасть в лаву или пропасть.",
        "Факелы и другие блоки можно ставить на боковые грани — это экономит место.",
        "Кирка из алмаза быстрее и прочнее железной, но обсидиан всё ещё добывается только алмазной или незеритовой.",
        "В деревне можно переночевать в кровати, но остерегайтесь: она задаёт точку возрождения.",
        "Котлы собирают дождевую воду, а вёдра с лавой можно использовать как топливо.",
        "Незеритовые слитки делаются из четырёх незеритовых ломов и четырёх золотых слитков.",
        "Нажмите F3, чтобы увидеть координаты, биом и нагрузку на игру.",
        "Перед походом в Незер запаситесь огнеупорным зельем и блоками для укрытия.",
        "Кнопка «Сохранить» в настройках экземпляра применяет изменения сразу для всех запусков.",
        "Резервная копия экземпляра создаётся кнопкой с часами рядом с кнопкой запуска.",
        "Автоматические резервные копии перед запуском включаются в настройках игры.",
        "Перед запуском с модами проверьте, что все моды включены на вкладке «Моды».",
        "Шейдеры и ресурспаки можно скачать прямо из карточек на главном экране.",
        "Выключенный мод получает расширение .disabled и не загружается игрой."
    };

    [RelayCommand]
    private void NextTip()
    {
        if (Tips.Length == 0) return;
        var next = Random.Shared.Next(Tips.Length);
        if (next == _tipIndex) next = (next + 1) % Tips.Length;
        _tipIndex = next;
        TipText = Tips[next];
    }
    public bool HasNoFilteredInstances => FilteredInstances.Count == 0;

    public ObservableCollection<string> LogLines { get; } = new();
    public bool HasNoLogs => LogLines.Count == 0;

    public bool HasSelection => SelectedInstance is not null;
    public bool NoSelection => SelectedInstance is null;
    public bool CanLaunch => SelectedInstance is not null && !IsBusy && !IsRunning;
    public string LaunchButtonText => IsRunning ? "ИГРА ЗАПУЩЕНА" : IsBusy ? "ПОДОЖДИТЕ..." : "ИГРАТЬ";
    public string AccountInitial
    {
        get
        {
            var n = (LoggedInName ?? "").Trim();
            return n.Length > 0 ? n[0].ToString().ToUpper() : "?";
        }
    }
    public string ProgressText => IsBusy && ProgressMax > 1 ? $"{ProgressValue:0} / {ProgressMax:0}" : "";

    public MainViewModel()
    {
        Settings = _settingsStore.Load();
        _discordRpc.Disconnected += OnDiscordDisconnected;
        _ = ConnectDiscordRpcAsync();
        LogLines.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasNoLogs));
        foreach (var i in _store.Load())
            Instances.Add(i);

        InstancesCountText = Instances.Count.ToString();
        _filterReady = true;
        ApplyInstanceFilter();
        UpdateSummary();
        RefreshAccount();
        NextTip();
        _ = LoadVersionsAsync();
    }

    private async Task ConnectDiscordRpcAsync()
    {
        try
        {
            if (await _discordRpc.ConnectAsync())
                await _discordRpc.SetActivityAsync("Готов к запуску", "SDVG Launcher", DateTime.Now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            AppendLog("Discord RPC недоступен: " + ex.Message);
        }
    }

    private void OnDiscordDisconnected()
    {
        _ = ReconnectDiscordRpcAsync();
    }

    private async Task ReconnectDiscordRpcAsync()
    {
        try
        {
            if (await _discordRpc.ConnectAsync())
            {
                if (IsRunning && _launchedInstance is not null)
                    await _discordRpc.SetActivityAsync($"Играет в Minecraft { _launchedInstance.Version }", _launchedInstance.Name, _launchStartedAt);
                else
                    await _discordRpc.SetActivityAsync("Готов к запуску", "SDVG Launcher", DateTime.Now);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            AppendLog("Не удалось восстановить Discord RPC: " + ex.Message);
        }
    }

    public async Task ShutdownAsync()
    {
        try
        {
            await _discordRpc.ClearActivityAsync();
        }
        catch (IOException)
        {
        }
        finally
        {
            _discordRpc.Dispose();
        }
    }

    partial void OnInstanceSearchChanged(string value)
    {
        if (_filterReady) ApplyInstanceFilter();
    }

    partial void OnSelectedSortModeChanged(string value)
    {
        if (_filterReady) ApplyInstanceFilter();
    }

    private bool MatchesSearch(InstanceModel item) =>
        (InstanceSearch ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).All(term =>
            item.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            item.Version.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            item.Loader.Contains(term, StringComparison.OrdinalIgnoreCase));

    private void ApplyInstanceFilter(InstanceModel? preferred = null)
    {
        var selected = preferred ?? SelectedInstance;
        var matches = Instances.Where(MatchesSearch);
        var items = SelectedSortMode switch
        {
            "Недавние" => matches.OrderByDescending(i => i.LastPlayedAt),
            "По времени игры" => matches.OrderByDescending(i => i.PlaytimeMinutes),
            _ => matches.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
        };

        FilteredInstances.Clear();
        foreach (var item in items) FilteredInstances.Add(item);
        SelectedInstance = selected != null && FilteredInstances.Contains(selected)
            ? selected : FilteredInstances.FirstOrDefault();
        OnPropertyChanged(nameof(HasNoFilteredInstances));
        OnPropertyChanged(nameof(LibraryEmpty));
        OnPropertyChanged(nameof(SearchEmpty));
    }

    [RelayCommand]
    private void ClearInstanceSearch() => InstanceSearch = "";

    private void UpdateSummary()
    {
        var totalMinutes = Instances.Sum(i => i.PlaytimeMinutes);
        SummaryText = Instances.Count == 0
            ? "Экземпляров пока нет"
            : $"{Instances.Count} экз. · {FormatPlaytime(totalMinutes)} в игре";
    }

    partial void OnSelectedInstanceChanged(InstanceModel? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(NoSelection));
        OnPropertyChanged(nameof(CanLaunch));
        RefreshStats();
        LaunchCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsBusyChanged(bool value)
    {
        ProgressValue = 0;
        ProgressMax = 1;
        OnPropertyChanged(nameof(CanLaunch));
        OnPropertyChanged(nameof(LaunchButtonText));
        LaunchCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsRunningChanged(bool value)
    {
        OnPropertyChanged(nameof(CanLaunch));
        OnPropertyChanged(nameof(LaunchButtonText));
        LaunchCommand.NotifyCanExecuteChanged();
    }

    public bool HasError => Status.StartsWith("Ошибка", StringComparison.Ordinal)
        || Status.StartsWith("Не удалось", StringComparison.Ordinal)
        || Status.Contains("с ошибкой", StringComparison.Ordinal);
    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasError));

    partial void OnLoggedInNameChanged(string value) => OnPropertyChanged(nameof(AccountInitial));

    partial void OnProgressValueChanged(double value) => OnPropertyChanged(nameof(ProgressText));
    partial void OnProgressMaxChanged(double value) => OnPropertyChanged(nameof(ProgressText));

    // ---------- Аккаунт ----------

    public void RefreshAccount()
    {
        AccountAvatar = null;
        var saved = _auth.LoadSession();
        if (saved is not null)
        {
            IsLoggedIn = true;
            LoggedInName = string.IsNullOrWhiteSpace(saved.Username) ? "Игрок" : saved.Username!;
            AccountStatus = "Microsoft · онлайн";
            if (!string.IsNullOrWhiteSpace(saved.UUID))
                _ = LoadAvatarAsync(saved.UUID!);
        }
        else
        {
            IsLoggedIn = false;
            LoggedInName = string.IsNullOrWhiteSpace(Settings.OfflineNick) ? "Player" : Settings.OfflineNick;
            AccountStatus = "Требуется вход";
        }
        OnPropertyChanged(nameof(AccountInitial));
    }

    private async Task LoadAvatarAsync(string uuid)
    {
        try
        {
            var bytes = await AvatarHttp.GetByteArrayAsync($"https://mc-heads.net/avatar/{Uri.EscapeDataString(uuid)}/72");
            if (bytes.Length == 0) return;
            using var ms = new MemoryStream(bytes);
            var bmp = new Bitmap(ms);
            await Dispatcher.UIThread.InvokeAsync(() => AccountAvatar = bmp);
        }
        catch { }
    }

    // ---------- Логи запуска ----------

    public static string GetLogsDir()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SDVGLauncher", "logs");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string GetBackupsDir()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SDVGLauncher", "backups");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private void AppendLog(string line)
    {
        var stamped = $"[{DateTime.Now:HH:mm:ss}] {line}";
        try
        {
            lock (_logLock)
            {
                if (_logFilePath is not null)
                    File.AppendAllText(_logFilePath, stamped + Environment.NewLine);
            }
        }
        catch { }

        Dispatcher.UIThread.Post(() =>
        {
            LogLines.Add(stamped);
            while (LogLines.Count > 500) LogLines.RemoveAt(0);
        });
    }

    // ---------- Версии ----------

    private async Task LoadVersionsAsync()
    {
        var bundle = Path.Combine(AppContext.BaseDirectory, "MinecraftHud");
        var fallback = new List<string> { "1.21.4", "1.21.1", "1.20.6", "1.20.1", "1.19.4", "1.18.2", "1.16.5", "1.12.2", "1.8.9" };
        if (Directory.Exists(bundle))
        {
            var bundledVersions = Directory.EnumerateFiles(bundle, "sdvg-hud-*-0.1.0.jar")
                .Select(path => Path.GetFileName(path)["sdvg-hud-".Length..^"-0.1.0.jar".Length])
                .Where(v => Version.TryParse(v, out _) && !fallback.Contains(v))
                .OrderByDescending(Version.Parse);
            fallback.AddRange(bundledVersions);
        }
        try
        {
            if (!IsBusy) Status = "Загрузка списка версий...";
            var launcher = new MinecraftLauncher(new MinecraftPath(GetRootDir()));
            var all = await launcher.GetAllVersionsAsync();
            var releases = all.Where(v => v.Type == "release")
                              .Select(v => v.Name)
                              .Distinct()
                              .ToList();

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                Versions.Clear();
                foreach (var v in releases.Count > 0 ? releases : fallback) Versions.Add(v);
                if (Versions.Count > 0 && string.IsNullOrWhiteSpace(SelectedVersion)) SelectedVersion = Versions[0];
            });
            if (Status == "Загрузка списка версий...") Status = "Готов к работе";
        }
        catch
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (Versions.Count == 0)
                    foreach (var v in fallback) Versions.Add(v);
                if (string.IsNullOrWhiteSpace(SelectedVersion)) SelectedVersion = Versions[0];
            });
            if (Status == "Загрузка списка версий...") Status = "Готов к работе";
        }
    }

    public static string GetRootDir()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SDVGLauncher", "shared");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string GetInstanceDir(string instanceName)
    {
        var dir = Path.Combine(GetRootDir(), "instances", instanceName);
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string GetInstanceDir(InstanceModel instance)
    {
        var dir = string.IsNullOrWhiteSpace(instance.GameDir)
            ? Path.Combine(GetRootDir(), "instances", instance.Name)
            : instance.GameDir;
        Directory.CreateDirectory(dir);
        return dir;
    }

    // ---------- Статистика ----------

    public void RefreshStats()
    {
        _diskScan?.Cancel();
        _diskScan?.Dispose();
        _diskScan = null;
        UpdateSummary();
        var inst = SelectedInstance;
        if (inst is null)
        {
            InstanceTitle = "Нет экземпляра";
            InstanceInitial = "?";
            InstanceIcon = "?";
            InstanceVersionText = "Версия —";
            InstanceLoaderText = "Загрузчик —";
            PlaytimeText = "0 мин";
            LastPlayedText = "Ещё не запускался";
            ModsCount = 0;
            SavesCount = 0;
            ResourcePacksCount = 0;
            ModsCountText = "0";
            WorldsCountText = "0";
            ResourcePacksCountText = "0";
            ShaderPacksCountText = "0";
            ScreenshotsCountText = "0";
            RamInfoText = $"ОЗУ: {Settings.DefaultRamMb} МБ";
            JavaInfoText = "Java: авто";
            DiskInfoText = "Диск: —";
            return;
        }

        var dir = string.IsNullOrWhiteSpace(inst.GameDir)
            ? Path.Combine(GetRootDir(), "instances", inst.Name)
            : inst.GameDir;

        InstanceTitle = inst.Name;
        InstanceInitial = inst.Initial;
        InstanceIcon = inst.DisplayIcon;
        InstanceVersionText = $"Minecraft {inst.Version}";
        InstanceLoaderText = inst.Loader;
        GameMenuInfo = GameMenuInstaller.Describe(Path.Combine(AppContext.BaseDirectory, "MinecraftHud"),
            inst.Version, inst.Loader, Settings.NativeGameHudEnabled);
        PlaytimeText = FormatPlaytime(inst.PlaytimeMinutes);
        LastPlayedText = FormatLastPlayed(inst.LastPlayedAt);
        ModsCount = SafeCountFiles(Path.Combine(dir, "mods"), includeDisabled: false);
        SavesCount = SafeCountDirs(Path.Combine(dir, "saves"));
        ResourcePacksCount = SafeCountFiles(Path.Combine(dir, "resourcepacks"));
        ModsCountText = ModsCount.ToString();
        WorldsCountText = SavesCount.ToString();
        ResourcePacksCountText = ResourcePacksCount.ToString();
        ShaderPacksCountText = SafeCountFiles(Path.Combine(dir, "shaderpacks")).ToString();
        ScreenshotsCountText = SafeCountFiles(Path.Combine(dir, "screenshots")).ToString();
        RamInfoText = $"ОЗУ: {(inst.RamMb > 0 ? inst.RamMb : Settings.DefaultRamMb)} МБ";
        var javaPath = !string.IsNullOrWhiteSpace(inst.JavaPath) ? inst.JavaPath : Settings.JavaPath;
        JavaInfoText = string.IsNullOrWhiteSpace(javaPath) ? "Java: авто" : "Java: " + Path.GetFileName(javaPath);
        DiskInfoText = "Диск: …";
        _diskScan = new CancellationTokenSource();
        _ = ComputeDiskSizeAsync(dir, _diskScan.Token);
    }

    private async Task ComputeDiskSizeAsync(string dir, CancellationToken token)
    {
        try
        {
            var size = await Task.Run(() =>
            {
                if (!Directory.Exists(dir)) return 0L;
                var options = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.ReparsePoint
                };
                long total = 0;
                foreach (var file in new DirectoryInfo(dir).EnumerateFiles("*", options))
                {
                    token.ThrowIfCancellationRequested();
                    total += file.Length;
                }
                return total;
            }, token);
            if (!token.IsCancellationRequested) DiskInfoText = "Диск: " + FormatSize(size);
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            if (!token.IsCancellationRequested) DiskInfoText = "Диск: —";
        }
    }

    private static string FormatSize(long bytes)
    {
        if (bytes <= 0) return "0 МБ";
        var mb = bytes / 1024.0 / 1024.0;
        if (mb >= 1024) return $"{mb / 1024.0:0.##} ГБ";
        return $"{mb:0.#} МБ";
    }

    private static int SafeCountFiles(string dir, bool includeDisabled = true)
    {
        try
        {
            if (!Directory.Exists(dir)) return 0;
            return Directory.EnumerateFiles(dir)
                .Count(path => includeDisabled || !path.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase));
        }
        catch { return 0; }
    }

    private static int SafeCountDirs(string dir)
    {
        try { return Directory.Exists(dir) ? Directory.GetDirectories(dir).Length : 0; }
        catch { return 0; }
    }

    private static string FormatPlaytime(long minutes)
    {
        if (minutes <= 0) return "0 мин";
        var h = minutes / 60;
        var m = minutes % 60;
        return h > 0 ? $"{h} ч {m} мин" : $"{m} мин";
    }

    private static string FormatLastPlayed(DateTime? last)
    {
        if (last is null) return "Ещё не запускался";
        var d = last.Value;
        if (d.Date == DateTime.Today) return $"Сегодня, {d:HH:mm}";
        if (d.Date == DateTime.Today.AddDays(-1)) return $"Вчера, {d:HH:mm}";
        return d.ToString("dd.MM.yyyy HH:mm");
    }

    private void ReloadInstances(string? selectName = null)
    {
        var name = selectName ?? SelectedInstance?.Name;
        var list = _store.Load();
        Instances.Clear();
        foreach (var i in list) Instances.Add(i);
        InstancesCountText = Instances.Count.ToString();
        var target = Instances.FirstOrDefault(i => i.Name == name);
        if (selectName != null && target != null && !MatchesSearch(target))
            InstanceSearch = "";
        ApplyInstanceFilter(target);
        UpdateSummary();
    }

    private void SaveInstancesQuiet()
    {
        try { _store.Save(Instances.ToList()); } catch { }
    }

    // ---------- Команды ----------

    [RelayCommand]
    private void RefreshInstances()
    {
        Settings = _settingsStore.Load();
        RefreshAccount();
        ReloadInstances();
        if (!IsBusy && !IsRunning) Status = "Список экземпляров обновлён";
    }

    private string MakeUniqueName()
    {
        var n = Instances.Count + 1;
        while (Instances.Any(i => string.Equals(i.Name, $"Экземпляр {n}", StringComparison.OrdinalIgnoreCase))) n++;
        return $"Экземпляр {n}";
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        if (OwnerWindow is null) return;

        var vm = new InstanceCreateViewModel(Versions)
        {
            Name = MakeUniqueName(),
            SelectedVersion = Versions.FirstOrDefault() ?? "",
            SelectedLoader = Loaders.Contains(SelectedLoader) ? SelectedLoader : "Vanilla",
            Nick = IsLoggedIn ? LoggedInName : Settings.OfflineNick,
            RamMb = Settings.DefaultRamMb,
            ExistingNames = new HashSet<string>(Instances.Select(i => i.Name), StringComparer.OrdinalIgnoreCase)
        };

        var win = new InstanceCreateWindow(vm);
        var result = await win.ShowDialog<InstanceCreateViewModel?>(OwnerWindow);
        if (result is null) return;
        StoreNewInstance(result);
    }

    private void StoreNewInstance(InstanceCreateViewModel result)
    {
        var inst = new InstanceModel
        {
            Name = result.Name.Trim(),
            Version = result.SelectedVersion,
            Loader = result.SelectedLoader,
            Nick = result.Nick.Trim(),
            RamMb = result.RamMb,
            CreatedAt = DateTime.Now
        };
        var list = _store.Load();
        list.Add(inst);
        _store.Save(list);
        ReloadInstances(inst.Name);
        Status = $"Экземпляр «{inst.Name}» создан";
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (SelectedInstance is null || OwnerWindow is null) return;
        var inst = SelectedInstance;

        var confirm = new ConfirmWindow(
            "Удалить экземпляр?",
            $"Экземпляр «{inst.Name}» будет удалён из списка. Файлы на диске останутся на месте.",
            "Удалить");
        var ok = await confirm.ShowDialog<bool>(OwnerWindow);
        if (!ok) return;

        var list = Instances.Where(i => !ReferenceEquals(i, inst)).ToList();
        _store.Save(list);
        ReloadInstances();
        Status = $"Экземпляр «{inst.Name}» удалён из списка";
    }

    [RelayCommand]
    private void Duplicate()
    {
        if (SelectedInstance is null) return;
        var src = SelectedInstance;
        var baseName = src.Name + " (копия)";
        var name = baseName;
        var n = 2;
        while (Instances.Any(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)))
            name = $"{baseName} {n++}";

        var copy = new InstanceModel
        {
            Name = name,
            Version = src.Version,
            Loader = src.Loader,
            Nick = src.Nick,
            RamMb = src.RamMb,
            JvmArgs = src.JvmArgs,
            GameLanguage = src.GameLanguage,
            JavaPath = src.JavaPath,
            CreatedAt = DateTime.Now,
            Status = "ready"
        };
        var list = Instances.ToList();
        list.Add(copy);
        _store.Save(list);
        ReloadInstances(copy.Name);
        Status = $"Создана копия экземпляра: {copy.Name}";
    }

    [RelayCommand]
    private async Task BackupAsync()
    {
        if (SelectedInstance is null) return;
        if (IsRunning || IsBusy)
        {
            Status = "Дождитесь завершения игры или другой операции";
            return;
        }

        var inst = SelectedInstance;
        var srcDir = GetInstanceDir(inst);
        if (!Directory.Exists(srcDir) || !Directory.EnumerateFileSystemEntries(srcDir).Any())
        {
            Status = "Папка экземпляра пуста — нечего копировать";
            return;
        }

        IsBusy = true;
        _operationCancellation = new CancellationTokenSource();
        Status = "Создание резервной копии...";
        try
        {
            var zipPath = await CreateZipBackupAsync(inst, _operationCancellation.Token);
            var size = new FileInfo(zipPath).Length;
            Status = $"Резервная копия: {Path.GetFileName(zipPath)} ({FormatSize(size)}) — папка backups";
        }
        catch (OperationCanceledException)
        {
            Status = "Копирование отменено";
        }
        catch (Exception ex)
        {
            Status = "Ошибка резервной копии: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
            _operationCancellation.Dispose();
            _operationCancellation = null;
        }
    }

    private async Task<string> CreateZipBackupAsync(InstanceModel inst, CancellationToken token)
    {
        var srcDir = GetInstanceDir(inst);
        var safe = string.Join("_", inst.Name.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim();
        if (string.IsNullOrWhiteSpace(safe)) safe = "instance";
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var zipPath = Path.Combine(GetBackupsDir(), $"{safe}_{timestamp}.zip");
        var tempPath = zipPath + ".tmp";
        try
        {
            await Task.Run(() => ZipFile.CreateFromDirectoryAsync(srcDir, tempPath,
                CompressionLevel.Fastest, false, token), token);
            token.ThrowIfCancellationRequested();
            File.Move(tempPath, zipPath);
            return zipPath;
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    [RelayCommand]
    private void OpenBackupsFolder() => OpenFolder(GetBackupsDir());

    [RelayCommand]
    private void OpenLogsFolder() => OpenFolder(GetLogsDir());

    [RelayCommand]
    private void ClearLogs()
    {
        LogLines.Clear();
        Status = "Лог очищен";
    }

    [RelayCommand]
    private void RefreshCurrent()
    {
        RefreshStats();
        Status = "Данные экземпляра обновлены";
    }

    [RelayCommand]
    private void CancelOperation()
    {
        if (!IsBusy) return;
        _operationCancellation?.Cancel();
        Status = "Отмена операции...";
    }

    [RelayCommand]
    private void StopGame()
    {
        if (_gameProcess is null || !IsRunning) return;
        try
        {
            _stopRequested = true;
            _gameProcess.Kill(entireProcessTree: true);
            Status = "Остановка игры...";
        }
        catch (Exception ex)
        {
            _stopRequested = false;
            Status = "Не удалось остановить игру: " + ex.Message;
        }
    }

    private BackupsWindow? _backupsWindow;

    [RelayCommand]
    private void OpenBackups()
    {
        if (_backupsWindow is { IsVisible: true })
        {
            _backupsWindow.Activate();
            return;
        }
        var vm = new BackupsViewModel(this);
        _backupsWindow = new BackupsWindow(vm);
        _backupsWindow.Closed += (_, _) => _backupsWindow = null;
        if (OwnerWindow is not null) _backupsWindow.Show(OwnerWindow);
        else _backupsWindow.Show();
    }

    [RelayCommand]
    private void OpenLogs()
    {
        if (_logWindow is { IsVisible: true })
        {
            _logWindow.Activate();
            return;
        }
        _logWindow = new LogWindow { DataContext = this };
        _logWindow.Closed += (_, _) => _logWindow = null;
        if (OwnerWindow is not null) _logWindow.Show(OwnerWindow);
        else _logWindow.Show();
    }

    private ModPresetsWindow? _presetsWindow;

    [RelayCommand]
    private void OpenPresets()
    {
        if (_presetsWindow is { IsVisible: true })
        {
            _presetsWindow.Activate();
            return;
        }
        var vm = new ModPresetsViewModel(this);
        _presetsWindow = new ModPresetsWindow(vm);
        _presetsWindow.Closed += (_, _) => _presetsWindow = null;
        if (OwnerWindow is not null) _presetsWindow.Show(OwnerWindow);
        else _presetsWindow.Show();
    }

    [RelayCommand]
    private Task EditAsync() => EditInstanceAsync("Основное");

    [RelayCommand]
    private Task EditAtPageAsync(string? page) => EditInstanceAsync(string.IsNullOrWhiteSpace(page) ? "Основное" : page!);

    private async Task EditInstanceAsync(string page)
    {
        if (SelectedInstance is null || OwnerWindow is null) return;
        var inst = SelectedInstance;
        var oldName = inst.Name;

        var vm = new InstanceSettingsViewModel(inst) { SelectedPage = page };
        var win = new InstanceSettingsWindow(vm);
        var ok = await win.ShowDialog<bool>(OwnerWindow);
        if (!ok) return;

        var requestedName = string.IsNullOrWhiteSpace(vm.Name) ? oldName : vm.Name.Trim();
        var usesDefaultDir = string.IsNullOrWhiteSpace(inst.GameDir);
        var nameChanged = !string.Equals(oldName, requestedName, StringComparison.OrdinalIgnoreCase);
        var root = Path.Combine(GetRootDir(), "instances");
        var oldDir = Path.Combine(root, oldName);
        var newDir = Path.Combine(root, requestedName);
        if (usesDefaultDir && nameChanged && Directory.Exists(oldDir) && Directory.Exists(newDir))
        {
            Status = $"Папка «{requestedName}» уже существует. Выберите другое имя.";
            return;
        }

        vm.Apply();

        if (usesDefaultDir && nameChanged && Directory.Exists(oldDir))
        {
            try
            {
                Directory.Move(oldDir, newDir);
            }
            catch (Exception ex)
            {
                inst.Name = oldName;
                Status = "Не удалось переименовать папку экземпляра: " + ex.Message;
                return;
            }
        }

        _store.Save(Instances.ToList());
        ReloadInstances(inst.Name);
        Status = "Настройки экземпляра сохранены";
    }

    [RelayCommand]
    private void OpenInstanceFolder()
    {
        if (SelectedInstance is null) return;
        OpenFolder(GetInstanceDir(SelectedInstance));
    }

    [RelayCommand]
    private void OpenSubfolder(string? sub)
    {
        if (SelectedInstance is null) return;
        var dir = Path.Combine(GetInstanceDir(SelectedInstance), sub ?? "");
        OpenFolder(dir);
    }

    [RelayCommand]
    private void OpenRootFolder()
    {
        OpenFolder(Path.Combine(GetRootDir(), "instances"));
    }

    [RelayCommand]
    private async Task OpenCatalogAsync() => await OpenCatalogInternalAsync("mod", "");

    [RelayCommand]
    private async Task OpenCatalogModpacksAsync() => await OpenCatalogInternalAsync("modpack", "");

    [RelayCommand]
    private async Task OpenCatalogResourcePacksAsync() => await OpenCatalogInternalAsync("resourcepack", "");

    [RelayCommand]
    private async Task OpenCatalogShadersAsync() => await OpenCatalogInternalAsync("shader", "");

    [RelayCommand]
    private async Task OpenCatalogSearchAsync() => await OpenCatalogInternalAsync("mod", CatalogQuery?.Trim() ?? "");

    private async Task OpenCatalogInternalAsync(string type, string query)
    {
        if (OwnerWindow is null) return;
        var vm = new ModrinthCatalogViewModel(this, type, query);
        var win = new ModrinthCatalogWindow(vm);
        await win.ShowDialog(OwnerWindow);
        RefreshStats();
    }

    [RelayCommand]
    private async Task OpenCreateProfileAsync()
    {
        if (OwnerWindow is null) return;
        var win = new CreateProfileWindow(this);
        await win.ShowDialog(OwnerWindow);
    }

    [RelayCommand]
    private async Task OpenGameSettingsAsync()
    {
        if (OwnerWindow is null) return;
        var vm = new GameSettingsViewModel(SelectedInstance);
        var win = new GameSettingsWindow(vm);
        await win.ShowDialog(OwnerWindow);
        Settings = _settingsStore.Load();
        ReloadInstances();
        Status = "Настройки сохранены";
    }

    [RelayCommand]
    private async Task OpenAccountAsync()
    {
        if (OwnerWindow is null) return;
        var vm = new AccountViewModel();
        var win = new AccountWindow(vm);
        await win.ShowDialog(OwnerWindow);
        Settings = _settingsStore.Load();
        RefreshAccount();
    }

    // ---------- Импорт модпаков ----------

    [RelayCommand]
    private async Task ImportModpackAsync()
    {
        if (IsBusy || OwnerWindow is null) return;

        var dialog = await OwnerWindow.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Выберите файл .mrpack",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Модпак Modrinth") { Patterns = new[] { "*.mrpack" } }
            }
        });
        if (dialog.Count == 0) return;

        var path = dialog[0].Path.LocalPath;
        IsBusy = true;
        try
        {
            Status = "Импорт модпака...";
            _operationCancellation?.Dispose();
            _operationCancellation = new CancellationTokenSource();
            var inst = await ImportModpackFileAsync(path, _operationCancellation.Token);
            Status = $"Модпак установлен: {inst.Name}";
        }
        catch (OperationCanceledException)
        {
            Status = "Импорт отменён";
        }
        catch (Exception ex)
        {
            Status = "Ошибка импорта: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
            _operationCancellation?.Dispose();
            _operationCancellation = null;
        }
    }

    private async Task<InstanceModel> ImportModpackFileAsync(string mrpackPath, CancellationToken cancellationToken = default)
    {
        var instancesRoot = Path.Combine(GetRootDir(), "instances");
        Directory.CreateDirectory(instancesRoot);
        var progress = new Progress<ImportProgress>(p =>
        {
            if (cancellationToken.IsCancellationRequested) return;
            ProgressValue = p.CompletedFiles;
            ProgressMax = Math.Max(1, p.TotalFiles);
            Status = p.TotalBytes is > 0
                ? $"Загрузка: {p.CurrentFile} ({FormatSize(p.BytesReceived)} / {FormatSize(p.TotalBytes.Value)})"
                : $"Загрузка: {p.CurrentFile}";
        });
        var inst = await _modpack.ImportAsync(mrpackPath, instancesRoot, progress, cancellationToken);
        try
        {
            if (string.IsNullOrWhiteSpace(inst.Nick)) inst.Nick = Settings.OfflineNick;
            if (inst.RamMb <= 0) inst.RamMb = Settings.DefaultRamMb;

            var list = _store.Load();
            list.Add(inst);
            _store.Save(list);
            ReloadInstances(inst.Name);
            return inst;
        }
        catch
        {
            try { if (Directory.Exists(inst.GameDir)) Directory.Delete(inst.GameDir, true); } catch { }
            throw;
        }
    }

    /// <summary>Импорт модпака из каталога Modrinth (без диалога выбора файла).</summary>
    public async Task<InstanceModel> ImportModpackFromCatalogAsync(string mrpackPath)
    {
        var inst = await ImportModpackFileAsync(mrpackPath);
        Status = $"Модпак установлен: {inst.Name}";
        return inst;
    }

    private static void ApplyGameLanguage(string directory, string language)
    {
        if (string.IsNullOrWhiteSpace(language)) return;
        if (!System.Text.RegularExpressions.Regex.IsMatch(language, @"\A[a-z]{2}_[a-z]{2}\z"))
            throw new InvalidDataException("Выберите язык заново в настройках сборки.");
        var path = Path.Combine(directory, "options.txt");
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
        var index = lines.FindIndex(line => line.StartsWith("lang:", StringComparison.Ordinal));
        var setting = "lang:" + language;
        if (index < 0) lines.Add(setting);
        else if (lines[index] == setting) return;
        else lines[index] = setting;

        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllLines(temp, lines);
            File.Move(temp, path, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    // ---------- Запуск ----------

    [RelayCommand(CanExecute = nameof(CanLaunch))]
    private async Task LaunchAsync()
    {
        if (SelectedInstance is null) return;
        var inst = SelectedInstance;
        if (IsRunning || IsBusy) return;

        if (string.IsNullOrWhiteSpace(inst.Version))
        {
            Status = "У экземпляра не указана версия Minecraft";
            return;
        }

        if (!_auth.CanAuthenticate)
        {
            Status = "Запуск игры недоступен: в этой сборке не настроен вход Microsoft.";
            return;
        }

        var session = IsLoggedIn ? _auth.LoadSession() : null;
        if (session is null)
        {
            Status = "Сначала войдите в Microsoft с аккаунтом, на котором есть Minecraft Java.";
            return;
        }

        var javaPath = !string.IsNullOrWhiteSpace(inst.JavaPath) ? inst.JavaPath : Settings.JavaPath;
        if (!string.IsNullOrWhiteSpace(javaPath) && !File.Exists(javaPath))
        {
            Status = "Указанный файл Java не найден. Выбери Java в настройках сборки или включи автоматический выбор.";
            return;
        }

        IsBusy = true;
        _operationCancellation?.Dispose();
        _operationCancellation = new CancellationTokenSource();
        var cancellationToken = _operationCancellation.Token;
        ProgressValue = 0;
        ProgressMax = 1;
        LogLines.Clear();
        _logFilePath = Path.Combine(GetLogsDir(), $"launch-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        AppendLog($"Запуск: {inst.Name} · Minecraft {inst.Version} · {inst.Loader}");
        Status = "Подготовка к запуску...";

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Settings.AutoBackupBeforeLaunch)
            {
                Status = "Резервная копия перед запуском...";
                try
                {
                    var zip = await CreateZipBackupAsync(inst, _operationCancellation.Token);
                    AppendLog("Резервная копия: " + Path.GetFileName(zip));
                }
                catch (Exception bex) when (bex is not OperationCanceledException)
                {
                    AppendLog("Резервная копия не создана: " + bex.Message);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            var instanceDir = GetInstanceDir(inst);
            if (Settings.NativeGameHudEnabled && inst.Loader == "Fabric")
            {
                Status = "Подготовка меню SDVG…";
                var menuStatus = await Task.Run(() => GameMenuInstaller.Install(
                    Path.Combine(AppContext.BaseDirectory, "MinecraftHud"), instanceDir, inst.Version), cancellationToken);
                AppendLog(menuStatus);
                cancellationToken.ThrowIfCancellationRequested();
            }
            var path = new MinecraftPath(instanceDir);
            var launcher = new MinecraftLauncher(path);

            launcher.FileProgressChanged += (_, e) =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (_operationCancellation?.Token != cancellationToken || cancellationToken.IsCancellationRequested) return;
                    ProgressMax = Math.Max(1, e.TotalTasks);
                    ProgressValue = e.ProgressedTasks;
                    Status = $"Загрузка: {e.Name}";
                });
            };

            var launchVersion = inst.Version;
            if (inst.Loader != "Vanilla")
            {
                Status = $"Установка {inst.Loader}...";
                ProgressValue = 0;
                ProgressMax = 1;
                launchVersion = await _modLoader.InstallAsync(inst.Loader, inst.Version, path);
            }

            cancellationToken.ThrowIfCancellationRequested();

            var extraArgs = new List<MArgument>();
            foreach (var a in ParseJvmArguments(string.IsNullOrWhiteSpace(inst.JvmArgs) ? Settings.JvmArgs : inst.JvmArgs))
                extraArgs.Add(new MArgument(a));

            var options = new MLaunchOption
            {
                Session = session,
                MaximumRamMb = inst.RamMb > 0 ? inst.RamMb : Settings.DefaultRamMb,
                ExtraJvmArguments = extraArgs,
                ScreenWidth = inst.ScreenWidth > 0 ? inst.ScreenWidth : Settings.ScreenWidth > 0 ? Settings.ScreenWidth : 1280,
                ScreenHeight = inst.ScreenHeight > 0 ? inst.ScreenHeight : Settings.ScreenHeight > 0 ? Settings.ScreenHeight : 720,
                FullScreen = Settings.FullScreen
            };

            if (!string.IsNullOrWhiteSpace(javaPath)) options.JavaPath = javaPath;

            Status = "Проверка файлов и сборка процесса...";
            cancellationToken.ThrowIfCancellationRequested();
            var process = await launcher.InstallAndBuildProcessAsync(launchVersion, options, cancellationToken);
            if (cancellationToken.IsCancellationRequested)
            {
                process.Dispose();
                cancellationToken.ThrowIfCancellationRequested();
            }
            _stopRequested = false;

            _launchStartedAt = DateTime.Now;
            _gameProcess = process;
            _launchedInstance = inst;
            process.EnableRaisingEvents = true;
            process.Exited += OnGameExited;
            try
            {
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.CreateNoWindow = true;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.RedirectStandardError = true;
                process.OutputDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) AppendLog(e.Data!); };
                process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) AppendLog("[stderr] " + e.Data); };
            }
            catch { }
            ApplyGameLanguage(instanceDir, inst.GameLanguage);
            process.Start();
            try
            {
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            catch { }

            inst.LastPlayedAt = _launchStartedAt;
            SaveInstancesQuiet();

            IsRunning = true;
            _ = _discordRpc.SetActivityAsync($"Играет в Minecraft {inst.Version}", inst.Name, _launchStartedAt);
            Status = $"Игра запущена ({inst.Name})";
        }
        catch (OperationCanceledException)
        {
            AppendLog("Операция отменена пользователем.");
            Status = "Операция отменена";
        }
        catch (Exception ex)
        {
            AppendLog("Ошибка запуска: " + ex.Message);
            Status = "Ошибка запуска: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
            _operationCancellation?.Dispose();
            _operationCancellation = null;
        }
    }

    private void OnGameExited(object? sender, EventArgs e)
    {
        var elapsed = DateTime.Now - _launchStartedAt;
        Dispatcher.UIThread.Post(() =>
        {
            var target = Instances.FirstOrDefault(i => i.Name == _launchedInstance?.Name);
            var exitCode = _gameProcess?.ExitCode ?? 0;
            if (target is not null)
            {
                target.PlaytimeMinutes += (long)Math.Max(1, Math.Round(elapsed.TotalMinutes));
                target.LastPlayedAt = DateTime.Now;
                SaveInstancesQuiet();
                ApplyInstanceFilter();
                RefreshStats();
            }
            IsRunning = false;
            _ = _discordRpc.SetActivityAsync("Готов к запуску", "SDVG Launcher", DateTime.Now);
            var sessionText = FormatPlaytime((long)Math.Max(1, Math.Round(elapsed.TotalMinutes)));
            Status = _stopRequested ? "Игра остановлена" :
                exitCode == 0 ? $"Игра завершена · сессия {sessionText}" :
                $"Игра завершилась с ошибкой (код {exitCode}). Откройте «Логи»";
            AppendLog($"{Status} · код {exitCode}");
            _logFilePath = null;
            _gameProcess?.Dispose();
            _gameProcess = null;
            _launchedInstance = null;
        });
    }

    public static void OpenFolder(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS())
                Process.Start("open", dir);
            else
                Process.Start("xdg-open", dir);
        }
        catch { }
    }
}
