using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace SDVGLauncher.ViewModels;

public partial class MainViewModel
{
    private bool dialogPending;
    private ModrinthCatalogViewModel? catalog;
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);

    private object Snapshot()
    {
        var i = SelectedInstance;
        return new {
            catalog = catalog == null ? null : new {
                catalog.Status, catalog.InstallStatus, catalog.IsLoading, catalog.IsInstalling,
                catalog.SelectedType, catalog.SelectedSort, catalog.Sorts, catalog.Types, catalog.CanLoadMore,
                items = catalog.Items.Select(v => new {
                    v.Title, v.Description, v.DownloadsText, v.AuthorText, v.CategoriesText,
                    v.Project.IconUrl, id = v.Project.EffectiveId
                })
            },
            instances = Instances.Select(v => new { v.Name, v.Version, v.Loader }), Versions, Loaders,
            defaultNick = IsLoggedIn ? LoggedInName : Settings.OfflineNick, Settings.DefaultRamMb,
            selected = i?.Name, LoggedInName, AccountStatus, Status, HasError, IsBusy, IsRunning,
            canAuthenticate = _auth.CanAuthenticate, hasMinecraftAccount = IsLoggedIn,
            dialogPending, CanLaunch, ProgressMax, ProgressValue, PlaytimeText, LastPlayedText,
            ModsCount, SavesCount, ResourcePacksCountText, ShaderPacksCountText, ScreenshotsCountText,
            GameMenuInfo, DiskInfoText, JavaInfoText, RamInfoText,
            settings = new {
                ram = i?.RamMb > 0 ? i.RamMb : Settings.DefaultRamMb,
                width = i?.ScreenWidth > 0 ? i.ScreenWidth : Settings.ScreenWidth,
                height = i?.ScreenHeight > 0 ? i.ScreenHeight : Settings.ScreenHeight,
                java = i?.JavaPath ?? Settings.JavaPath, args = i?.JvmArgs ?? Settings.JvmArgs,
                language = i?.GameLanguage ?? "", fullscreen = Settings.FullScreen,
                backup = Settings.AutoBackupBeforeLaunch, hud = Settings.NativeGameHudEnabled
            }
        };
    }

    internal async Task ServeDesktopAsync()
    {
        using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
        using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
        bool queued = false, closed = false;
        void Publish()
        {
            if (queued || closed) return;
            queued = true;
            Dispatcher.UIThread.Post(() =>
            {
                queued = false;
                if (closed) return;
                try { output.WriteLine("SDVG:" + JsonSerializer.Serialize(Snapshot(), Wire)); }
                catch (IOException) { closed = true; }
            });
        }
        PropertyChanged += (_, _) => Publish();
        Instances.CollectionChanged += (_, _) => Publish();
        Versions.CollectionChanged += (_, _) => Publish();
        Publish();
        while (await Task.Run(() => input.ReadLine()) is { } line)
        {
            try {
                using var doc = JsonDocument.Parse(line);
                var request = doc.RootElement;
                var action = request.GetProperty("action").GetString() ?? "";
                var value = request.GetProperty("value").GetString() ?? "";
                if (action == "quit") break;
                if (action == "passport")
                {
                    var instance = SelectedInstance;
                    object response;
                    if (instance is null)
                        response = new { id = value, error = "Сначала создай и выбери сборку Minecraft." };
                    else
                    {
                        try
                        {
                            var dir = string.IsNullOrWhiteSpace(instance.GameDir)
                                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                    "SDVGLauncher", "shared", "instances", instance.Name) : instance.GameDir;
                            var modsDir = Path.Combine(dir, "mods");
                            var mods = (await Task.Run(() => {
                                try {
                                    return Directory.EnumerateFiles(modsDir, "*", SearchOption.TopDirectoryOnly)
                                        .Where(file => string.Equals(Path.GetExtension(file), ".jar", StringComparison.OrdinalIgnoreCase))
                                        .Take(201).Select(file => Path.GetFileName(file)).ToArray();
                                } catch (DirectoryNotFoundException) { return Array.Empty<string>(); }
                            }));
                            response = mods.Length > 200
                                ? new { id = value, error = "В этой сборке больше 200 активных модов. Паспорт не создан." }
                                : new { id = value, build = new {
                                    format = "sdvg-build-passport-v1", version = instance.Version, loader = instance.Loader, mods
                                } };
                        }
                        catch (Exception)
                        {
                            response = new { id = value, error = "Не удалось прочитать имена модов выбранной сборки." };
                        }
                    }
                    output.WriteLine("SDVG-PASSPORT:" + JsonSerializer.Serialize(response, Wire));
                    continue;
                }
                if (action == "cancel") CancelOperation();
                else if (dialogPending) continue;
                else if (action == "stop") StopGame();
                else if (action == "logs") OpenLogs();
                else if (action == "folder") OpenInstanceFolder();
                else if (!IsRunning && !IsBusy && catalog?.IsInstalling != true)
                {
                    if (action.StartsWith("market.", StringComparison.Ordinal)) {
                        if (catalog == null) {
                            catalog = new ModrinthCatalogViewModel(this);
                            catalog.PropertyChanged += (_, _) => Publish();
                        }
                        if (!catalog.IsLoading) {
                            catalog.SelectedInstance = SelectedInstance;
                            switch (action) {
                                case "market.search":
                                    catalog.SearchText = value;
                                    _ = catalog.SearchCommand.ExecuteAsync(null);
                                    break;
                                case "market.more" when catalog.CanLoadMore:
                                    _ = catalog.LoadMoreCommand.ExecuteAsync(null);
                                    break;
                                case "market.type" when catalog.Types.Contains(value): catalog.SelectedType = value; break;
                                case "market.sort" when catalog.Sorts.Contains(value): catalog.SelectedSort = value; break;
                                case "market.install":
                                case "market.info":
                                    catalog.SelectedItem = catalog.Items.First(i => i.Project.EffectiveId == value);
                                    if (action == "market.info") catalog.OpenInBrowserCommand.Execute(null);
                                    else _ = catalog.InstallCommand.ExecuteAsync(null);
                                    break;
                            }
                        }
                        Publish();
                        continue;
                    }
                    if (action == "launch" && CanLaunch) _ = LaunchAsync();
                    else if (action == "backup" && CanLaunch) _ = BackupAsync();
                    else if (action == "select") SelectedInstance = Instances.First(v => v.Name == value);
                    else if (action == "save") SaveDesktopSettings(value);
                    else if (action == "create") CreateDesktopInstance(value);
                    else if (action == "import") _ = ImportDesktopAsync(Publish);
                    else {
                        dialogPending = true;
                        Publish();
                        try {
                            switch (action) {
                                case "add": await AddAsync(); break;
                                case "profile": await OpenCreateProfileAsync(); break;
                                case "catalog": await OpenCatalogAsync(); break;
                                case "packs": await OpenCatalogModpacksAsync(); break;
                                case "account": await OpenAccountAsync(); break;
                                case "advanced": await OpenGameSettingsAsync(); break;
                                case "delete": await DeleteAsync(); break;
                                case "copy": Duplicate(); break;
                                case "backups": OpenBackups(); break;
                                case "presets": OpenPresets(); break;
                                case "refresh": RefreshInstances(); break;
                                case "screens": OpenSubfolder("screenshots"); break;
                                case "resources": OpenSubfolder("resourcepacks"); break;
                                case "shaders": OpenSubfolder("shaderpacks"); break;
                                case "edit": await EditAtPageAsync(value); break;
                            }
                        } finally { dialogPending = false; }
                    }
                }
            } catch (Exception ex) { Status = "Ошибка: " + ex.Message; }
            Publish();
        }
        closed = true;
    }

    private async Task ImportDesktopAsync(Action publish)
    {
        dialogPending = true;
        try { await ImportModpackAsync(); }
        catch (Exception ex) { Status = "Ошибка импорта: " + ex.Message; }
        finally { dialogPending = false; publish(); }
    }

    private sealed record NewInstance(string Name, string Version, string Loader, string Nick, int Ram);

    private void CreateDesktopInstance(string json)
    {
        var input = JsonSerializer.Deserialize<NewInstance>(json, Wire) ?? throw new InvalidDataException();
        var vm = new InstanceCreateViewModel(Versions) {
            Name = input.Name.Trim(), SelectedVersion = input.Version, SelectedLoader = input.Loader,
            Nick = input.Nick, RamMb = input.Ram,
            ExistingNames = new(Instances.Select(i => i.Name), StringComparer.OrdinalIgnoreCase)
        };
        if (!vm.Validate()) throw new InvalidDataException(vm.Error);
        if (vm.Name.EndsWith('.') || !Versions.Contains(vm.SelectedVersion) ||
            !vm.Loaders.Contains(vm.SelectedLoader) || vm.RamMb > 16384)
            throw new InvalidDataException("Проверьте название, версию и объём памяти.");
        StoreNewInstance(vm);
    }

    private sealed record Form(string? Name, int Ram, int Width, int Height, string Java,
        string Args, string Language, bool Fullscreen, bool Backup, bool Hud);

    private void SaveDesktopSettings(string json)
    {
        var form = JsonSerializer.Deserialize<Form>(json, Wire) ?? throw new InvalidDataException();
        if (form.Name != SelectedInstance?.Name) throw new InvalidOperationException("Сборка изменилась. Откройте настройки заново.");
        if (form.Ram is < 512 or > 16384 || form.Width is < 320 or > 7680 || form.Height is < 240 or > 4320)
            throw new InvalidDataException("Проверьте память и размер окна.");
        var java = form.Java.Trim().Trim('"');
        ParseJvmArguments(form.Args);
        if (java.Length > 0 && !File.Exists(java)) throw new FileNotFoundException("Java не найдена. Проверьте путь.");
        if (form.Language is not ("" or "ru_ru" or "en_us" or "uk_ua" or "de_de" or "fr_fr" or "es_es"))
            throw new InvalidDataException("Неизвестный язык игры.");
        var settings = new GameSettingsViewModel(SelectedInstance) {
            DefaultRamMb = form.Ram, RamMb = form.Ram, ScreenWidth = form.Width, ScreenHeight = form.Height,
            JavaPath = java, JvmArgs = form.Args, FullScreen = form.Fullscreen,
            NativeGameHudEnabled = form.Hud, AutoBackupBeforeLaunch = form.Backup
        };
        settings.Apply();
        if (SelectedInstance is not null) {
            var list = _store.Load();
            list.First(v => v.Name == form.Name).GameLanguage = form.Language;
            _store.Save(list);
        }
        Settings = _settingsStore.Load();
        ReloadInstances(form.Name);
        Status = "Настройки сохранены";
    }
}
