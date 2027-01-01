using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CmlLib.Core;
using SDVGLauncher.Services;
using SDVGLauncher.Models;

namespace SDVGLauncher.ViewModels;

public partial class GameSettingsViewModel : ViewModelBase
{
    private readonly SettingsStore _store = new();
    private readonly InstanceModel? _instance;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RamText))]
    private double _defaultRamMb = 4096;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RamText))]
    private double _ramMb = 4096;

    [ObservableProperty] private int _screenWidth = 1280;
    [ObservableProperty] private int _screenHeight = 720;
    [ObservableProperty] private bool _fullScreen = false;
    [ObservableProperty] private string _javaPath = "";
    [ObservableProperty] private string _jvmArgs = "";
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _memoryInfo = "";
    [ObservableProperty] private string _systemInfo = "";
    [ObservableProperty] private bool _autoBackupBeforeLaunch = false;
    [ObservableProperty] private bool _nativeGameHudEnabled = true;

    public string RamText => $"{(int)Math.Round(_instance is null ? DefaultRamMb : RamMb)} МБ";
    public string RootPath => MainViewModel.GetRootDir();

    public GameSettingsViewModel(InstanceModel? instance = null)
    {
        _instance = instance;
        var s = _store.Load();
        RamMb = instance?.RamMb > 0 ? instance.RamMb : s.DefaultRamMb;
        DefaultRamMb = s.DefaultRamMb;
        ScreenWidth = instance?.ScreenWidth > 0 ? instance.ScreenWidth : s.ScreenWidth > 0 ? s.ScreenWidth : 1280;
        ScreenHeight = instance?.ScreenHeight > 0 ? instance.ScreenHeight : s.ScreenHeight > 0 ? s.ScreenHeight : 720;
        FullScreen = s.FullScreen;
        JavaPath = !string.IsNullOrWhiteSpace(instance?.JavaPath) ? instance.JavaPath : s.JavaPath;
        JvmArgs = !string.IsNullOrWhiteSpace(instance?.JvmArgs) ? instance.JvmArgs : s.JvmArgs;
        AutoBackupBeforeLaunch = s.AutoBackupBeforeLaunch;
        NativeGameHudEnabled = s.NativeGameHudEnabled;

        try
        {
            var totalGb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024.0 / 1024.0 / 1024.0;
            MemoryInfo = $"Доступно памяти: {totalGb:0.#} ГБ";
            SystemInfo = $"Потоков CPU: {Environment.ProcessorCount} · {RuntimeInformation.OSDescription} · .NET {Environment.Version.Major}";
        }
        catch
        {
            MemoryInfo = "";
            SystemInfo = "";
        }
    }

    [RelayCommand]
    private void DetectJava()
    {
        try
        {
            var launcher = new MinecraftLauncher(new MinecraftPath(MainViewModel.GetRootDir()));
            var path = launcher.GetDefaultJavaPath();
            if (!string.IsNullOrWhiteSpace(path))
            {
                JavaPath = path;
                Status = "Java найдена автоматически";
            }
            else
            {
                Status = "Java не найдена — укажите путь вручную";
            }
        }
        catch (Exception ex)
        {
            Status = "Не удалось найти Java: " + ex.Message;
        }
    }

    [RelayCommand]
    private void SetPreset(string? preset)
    {
        if (string.IsNullOrWhiteSpace(preset)) return;
        var parts = preset.Split('x');
        if (parts.Length != 2) return;
        if (int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h))
        {
            ScreenWidth = w;
            ScreenHeight = h;
            FullScreen = false;
            Status = $"Разрешение: {w}×{h}";
        }
    }

    [RelayCommand]
    private void ResetJvmArgs()
    {
        JvmArgs = "-XX:+UseG1GC -XX:+UnlockExperimentalVMOptions -XX:G1NewSizePercent=20 -XX:G1ReservePercent=20 -XX:MaxGCPauseMillis=50 -XX:G1HeapRegionSize=32M";
        Status = "Установлены рекомендуемые JVM-аргументы";
    }

    [RelayCommand]
    private void ResetAll()
    {
        JavaPath = "";
        DefaultRamMb = 4096;
        ScreenWidth = 1280;
        ScreenHeight = 720;
        FullScreen = false;
        JvmArgs = "";
        AutoBackupBeforeLaunch = false;
        NativeGameHudEnabled = true;
        Status = "Значения сброшены — нажмите «Сохранить»";
    }

    [RelayCommand]
    private void Save()
    {
        Apply();
        Status = "Настройки сохранены";
    }

    [RelayCommand]
    private void ApplyRamToAll()
    {
        Apply();
        var ram = (int)Math.Round(DefaultRamMb / 512.0) * 512;
        try
        {
            var store = new InstanceStore();
            var list = store.Load();
            foreach (var i in list) i.RamMb = ram;
            store.Save(list);
            Status = $"Память {ram} МБ применена ко всем экземплярам";
        }
        catch (Exception ex)
        {
            Status = "Не удалось применить память: " + ex.Message;
        }
    }

    [RelayCommand]
    private void OpenRoot() => MainViewModel.OpenFolder(MainViewModel.GetRootDir());

    [RelayCommand]
    private void OpenInstances()
    {
        var dir = Path.Combine(MainViewModel.GetRootDir(), "instances");
        MainViewModel.OpenFolder(dir);
    }

    [RelayCommand]
    private void OpenBackups() => MainViewModel.OpenFolder(MainViewModel.GetBackupsDir());

    [RelayCommand]
    private void OpenLogs() => MainViewModel.OpenFolder(MainViewModel.GetLogsDir());

    public void Apply()
    {
        var s = _store.Load();
        var javaPath = (JavaPath ?? "").Trim();
        if (_instance is null) s.JavaPath = javaPath;
        else _instance.JavaPath = javaPath;
        var ram = Math.Clamp((int)Math.Round((_instance is null ? DefaultRamMb : RamMb) / 512.0) * 512, 512, 16384);
        if (_instance is null) s.DefaultRamMb = ram;
        else
        {
            _instance.RamMb = ram;
            var instances = new InstanceStore();
            var list = instances.Load();
            var saved = list.FirstOrDefault(i => i.Name == _instance.Name);
            if (saved is not null)
            {
                saved.RamMb = ram;
                saved.ScreenWidth = Math.Clamp(ScreenWidth, 320, 7680);
                saved.ScreenHeight = Math.Clamp(ScreenHeight, 240, 4320);
                saved.JavaPath = _instance.JavaPath;
                saved.JvmArgs = (JvmArgs ?? "").Trim();
            }
            instances.Save(list);
            _instance.JvmArgs = (JvmArgs ?? "").Trim();
        }
        if (_instance is null)
        {
            s.ScreenWidth = Math.Clamp(ScreenWidth, 320, 7680);
            s.ScreenHeight = Math.Clamp(ScreenHeight, 240, 4320);
        }
        else
        {
            _instance.ScreenWidth = Math.Clamp(ScreenWidth, 320, 7680);
            _instance.ScreenHeight = Math.Clamp(ScreenHeight, 240, 4320);
        }
        s.FullScreen = FullScreen;
        var jvmArgs = (JvmArgs ?? "").Trim();
        if (_instance is null) s.JvmArgs = jvmArgs;
        s.AutoBackupBeforeLaunch = AutoBackupBeforeLaunch;
        s.NativeGameHudEnabled = NativeGameHudEnabled;
        _store.Save(s);
    }
}
