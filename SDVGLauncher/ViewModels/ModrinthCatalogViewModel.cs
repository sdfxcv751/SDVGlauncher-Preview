using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SDVGLauncher.Models;
using SDVGLauncher.Services;

namespace SDVGLauncher.ViewModels;

public partial class ModrinthItemViewModel : ObservableObject
{
    public ModrinthProject Project { get; }

    public string Title => Project.Title;
    public string Description => Project.Description;
    public string AuthorText => "Автор: " + (string.IsNullOrWhiteSpace(Project.Author) ? "не указан" : Project.Author);
    public string DownloadsText => FormatCompact(Project.Downloads) + " загрузок";
    public string Initial
    {
        get
        {
            var t = (Project.Title ?? "").Trim();
            return t.Length > 0 ? t[0].ToString().ToUpper() : "?";
        }
    }

    public string CategoriesText
    {
        get
        {
            var cats = Project.Categories;
            if (cats is null || cats.Count == 0) return TypeLabel(Project.ProjectType);
            return string.Join(" · ", cats.Take(5)) + " · " + TypeLabel(Project.ProjectType);
        }
    }

    [ObservableProperty] private Bitmap? _icon;

    public ModrinthItemViewModel(ModrinthProject project)
    {
        Project = project;
    }

    public async Task LoadIconAsync(ModrinthService service)
    {
        if (string.IsNullOrWhiteSpace(Project.IconUrl)) return;
        var bytes = await service.TryDownloadBytesAsync(Project.IconUrl!);
        if (bytes is null || bytes.Length == 0) return;
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            try
            {
                using var ms = new MemoryStream(bytes);
                Icon = new Bitmap(ms);
            }
            catch { }
        });
    }

    public static string TypeLabel(string type) => type switch
    {
        "mod" => "Мод",
        "modpack" => "Модпак",
        "resourcepack" => "Ресурспак",
        "shader" => "Шейдеры",
        _ => type
    };

    public static string FormatCompact(long n)
    {
        if (n >= 1_000_000) return $"{n / 1_000_000.0:0.#} млн";
        if (n >= 1_000) return $"{n / 1_000.0:0.#} тыс.";
        return n.ToString();
    }
}

public partial class ModrinthCatalogViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly ModrinthService _service = new();
    private bool _ready;
    private bool _initialized;

    private static readonly Dictionary<string, string> TypeToApi = new()
    {
        ["Моды"] = "mod",
        ["Модпаки"] = "modpack",
        ["Ресурспаки"] = "resourcepack",
        ["Шейдеры"] = "shader"
    };

    private static readonly Dictionary<string, string> SortToApi = new()
    {
        ["По загрузкам"] = "downloads",
        ["По релевантности"] = "relevance",
        ["По новизне"] = "newest",
        ["По обновлениям"] = "updated"
    };

    public ObservableCollection<ModrinthItemViewModel> Items { get; } = new();
    public ObservableCollection<string> Types { get; } = new() { "Моды", "Модпаки", "Ресурспаки", "Шейдеры" };
    public ObservableCollection<string> Sorts { get; } = new() { "По загрузкам", "По релевантности", "По новизне", "По обновлениям" };
    public ObservableCollection<InstanceModel> Instances => _main.Instances;

    [ObservableProperty] private string _searchText = "";
    [ObservableProperty] private string _selectedType = "Моды";
    [ObservableProperty] private string _selectedSort = "По загрузкам";
    [ObservableProperty] private ModrinthItemViewModel? _selectedItem;
    [ObservableProperty] private InstanceModel? _selectedInstance;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isInstalling;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _installStatus = "";
    [ObservableProperty] private bool _canLoadMore;
    private const int PageSize = 20;
    private int _loadedOffset;

    public bool HasSelection => SelectedItem is not null;
    public bool HasNoSelection => SelectedItem is null;
    public bool CanInstall => SelectedItem is not null && !IsInstalling && !IsLoading;
    public bool IsInstancePickerEnabled => SelectedType != "Модпаки";

    public string InstallButtonText => IsInstalling
        ? "Установка..."
        : SelectedType switch
        {
            "Модпаки" => "Установить модпак",
            "Ресурспаки" => "Установить ресурспак",
            "Шейдеры" => "Установить шейдеры",
            _ => "Установить мод"
        };

    public string TargetHint => SelectedType == "Модпаки"
        ? "Модпак будет скачан и добавлен как новый экземпляр."
        : SelectedType == "Моды"
            ? "Мод и его обязательные зависимости будут установлены в папку mods выбранного экземпляра."
            : "Файл будет установлен в папку выбранного экземпляра.";

    public string ProjectUrl => SelectedItem is null
        ? ""
        : $"https://modrinth.com/{SelectedItem.Project.ProjectType}/{(string.IsNullOrWhiteSpace(SelectedItem.Project.Slug) ? SelectedItem.Project.EffectiveId : SelectedItem.Project.Slug)}";

    public ModrinthCatalogViewModel(MainViewModel main, string initialType = "mod", string query = "")
    {
        _main = main;

        _selectedType = TypeToApi.FirstOrDefault(kv => kv.Value == initialType).Key ?? "Моды";
        _searchText = query ?? "";
        _selectedInstance = main.SelectedInstance ?? main.Instances.FirstOrDefault();
        _ready = true;
    }

    partial void OnSelectedTypeChanged(string value)
    {
        OnPropertyChanged(nameof(InstallButtonText));
        OnPropertyChanged(nameof(TargetHint));
        OnPropertyChanged(nameof(IsInstancePickerEnabled));
        OnPropertyChanged(nameof(CanInstall));
        if (_ready) _ = SearchAsync();
    }

    partial void OnSelectedSortChanged(string value)
    {
        if (_ready) _ = SearchAsync();
    }

    partial void OnSelectedItemChanged(ModrinthItemViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasNoSelection));
        OnPropertyChanged(nameof(CanInstall));
        OnPropertyChanged(nameof(InstallButtonText));
        OnPropertyChanged(nameof(ProjectUrl));
        InstallCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsInstallingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanInstall));
        OnPropertyChanged(nameof(InstallButtonText));
        InstallCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsLoadingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanInstall));
        InstallCommand.NotifyCanExecuteChanged();
    }

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;
        await SearchAsync();
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        Status = "Поиск...";
        try
        {
            var apiType = TypeToApi.GetValueOrDefault(SelectedType, "mod");
            var sort = SortToApi.GetValueOrDefault(SelectedSort, "downloads");
            var query = SearchText?.Trim() ?? "";

            var projects = await _service.SearchAsync(query, apiType, sort, 0);
            Items.Clear();
            foreach (var p in projects)
                Items.Add(new ModrinthItemViewModel(p));
            _loadedOffset = projects.Count;
            CanLoadMore = projects.Count >= PageSize;

            Status = Items.Count == 0 ? "Ничего не найдено" : $"Найдено: {Items.Count}";
            SelectedItem = Items.FirstOrDefault();

            foreach (var item in Items)
                _ = item.LoadIconAsync(_service);
        }
        catch (Exception ex)
        {
            Status = "Ошибка поиска";
            InstallStatus = "Не удалось выполнить поиск: " + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task LoadMoreAsync()
    {
        if (IsLoading) return;
        IsLoading = true;
        Status = "Загрузка...";
        try
        {
            var apiType = TypeToApi.GetValueOrDefault(SelectedType, "mod");
            var sort = SortToApi.GetValueOrDefault(SelectedSort, "downloads");
            var query = SearchText?.Trim() ?? "";
            var projects = await _service.SearchAsync(query, apiType, sort, _loadedOffset);
            foreach (var p in projects)
            {
                var item = new ModrinthItemViewModel(p);
                Items.Add(item);
                _ = item.LoadIconAsync(_service);
            }
            _loadedOffset += projects.Count;
            CanLoadMore = projects.Count >= PageSize;
            Status = $"Показано: {Items.Count}";
        }
        catch (Exception ex)
        {
            InstallStatus = "Не удалось загрузить ещё: " + ex.Message;
            Status = "Ошибка загрузки";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private void OpenInBrowser()
    {
        var url = ProjectUrl;
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync()
    {
        var item = SelectedItem;
        if (item is null) return;
        var apiType = TypeToApi.GetValueOrDefault(SelectedType, "mod");
        IsInstalling = true;
        InstallStatus = "Подготовка...";

        try
        {
            if (apiType == "modpack")
            {
                await InstallModpackAsync(item.Project);
                return;
            }

            var inst = SelectedInstance;
            if (inst is null)
            {
                InstallStatus = "Сначала выберите экземпляр, в который установить файл";
                return;
            }

            if (apiType == "mod")
            {
                var loader = LoaderToken(inst.Loader);
                if (loader is null)
                {
                    InstallStatus = "Моды нельзя установить на Vanilla. Выберите экземпляр с Fabric или NeoForge.";
                    return;
                }

                var modsDir = Path.Combine(MainViewModel.GetInstanceDir(inst), "mods");
                Directory.CreateDirectory(modsDir);
                InstallStatus = "Получение версии мода...";
                var visited = new HashSet<string>();
                await InstallModRecursiveAsync(item.Project, inst, loader, modsDir, visited, 0);
                _main.RefreshStats();
            }
            else
            {
                var folder = apiType == "resourcepack" ? "resourcepacks" : "shaderpacks";
                var dir = Path.Combine(MainViewModel.GetInstanceDir(inst), folder);
                Directory.CreateDirectory(dir);
                var version = await _service.GetLatestVersionAsync(item.Project.EffectiveId, inst.Version, null);
                if (version is null)
                {
                    InstallStatus = $"Нет подходящей версии для Minecraft {inst.Version}";
                    return;
                }
                InstallStatus = $"Скачивание: {version.FileName}...";
                await _service.DownloadFileAsync(version.Url, Path.Combine(dir, version.FileName));
                InstallStatus = $"Установлено в {folder}: {version.FileName}";
                _main.RefreshStats();
            }
        }
        catch (Exception ex)
        {
            InstallStatus = "Ошибка установки: " + ex.Message;
        }
        finally
        {
            IsInstalling = false;
        }
    }

    private async Task InstallModpackAsync(ModrinthProject project)
    {
        InstallStatus = "Получение версии модпака...";
        var version = await _service.GetLatestVersionAsync(project.EffectiveId, null, null);
        if (version is null)
        {
            InstallStatus = "Не удалось найти файл модпака";
            return;
        }

        var temp = Path.Combine(Path.GetTempPath(), "sdvg_catalog_" + version.FileName);
        InstallStatus = $"Скачивание: {version.FileName}...";
        await _service.DownloadFileAsync(version.Url, temp);

        InstallStatus = "Импорт модпака (скачивание файлов может занять время)...";
        var inst = await _main.ImportModpackFromCatalogAsync(temp);
        try { File.Delete(temp); } catch { }
        InstallStatus = $"Модпак установлен: {inst.Name}. Он уже выбран в главном окне.";
        SelectedInstance = inst;
    }

    private async Task InstallModRecursiveAsync(ModrinthProject project, InstanceModel inst, string loader, string modsDir, HashSet<string> visited, int depth)
    {
        if (depth > 3) return;
        var id = project.EffectiveId;
        if (string.IsNullOrWhiteSpace(id) || !visited.Add(id)) return;

        var version = await _service.GetLatestVersionAsync(id, inst.Version, loader);
        if (version is null)
        {
            if (depth == 0) InstallStatus = $"Нет версии для Minecraft {inst.Version} ({inst.Loader})";
            return;
        }

        var path = Path.Combine(modsDir, version.FileName);
        if (!File.Exists(path))
        {
            if (depth == 0) InstallStatus = $"Скачивание: {version.FileName}...";
            await _service.DownloadFileAsync(version.Url, path);
        }

        foreach (var depId in version.RequiredProjectIds)
        {
            var dep = await _service.GetProjectAsync(depId);
            if (dep is not null)
                await InstallModRecursiveAsync(dep, inst, loader, modsDir, visited, depth + 1);
        }

        if (depth == 0)
        {
            var depsCount = visited.Count - 1;
            var depsText = depsCount > 0 ? $" (+ зависимостей: {depsCount})" : "";
            InstallStatus = $"Установлено в mods: {version.FileName}{depsText}";
        }
    }

    private static string? LoaderToken(string loader) => loader switch
    {
        "Fabric" => "fabric",
        "Quilt" => "quilt",
        "NeoForge" => "neoforge",
        "Forge" => "forge",
        _ => null
    };
}
