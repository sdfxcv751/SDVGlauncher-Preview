using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SDVGLauncher.Models;
using SDVGLauncher.Services;

namespace SDVGLauncher.ViewModels;

public partial class PresetCardViewModel : ObservableObject
{
    private readonly ModPresetsViewModel _owner;

    public ModPreset Preset { get; }

    public string Title => Preset.Title;
    public string Subtitle => Preset.Subtitle;
    public string Glyph => Preset.Glyph;
    public string Description => Preset.Description;
    public string CountText => $"{Preset.Mods.Count} модов";
    public string ModsText => string.Join(" · ", Preset.Mods.Select(m => m.Name));
    public IRelayCommand InstallPresetCommand => _owner.InstallPresetCommand;

    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _details = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isSuccess;
    [ObservableProperty] private bool _isError;

    public bool HasStatus => !string.IsNullOrWhiteSpace(Status);
    public bool HasDetails => !string.IsNullOrWhiteSpace(Details);
    public bool CanInstall => _owner.CanInstall;

    public string ButtonText => IsBusy ? "Установка..." : "Установить набор";

    partial void OnStatusChanged(string value) => OnPropertyChanged(nameof(HasStatus));
    public void NotifyCanInstallChanged() => OnPropertyChanged(nameof(CanInstall));
    partial void OnDetailsChanged(string value) => OnPropertyChanged(nameof(HasDetails));
    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(ButtonText));

    public PresetCardViewModel(ModPreset preset, ModPresetsViewModel owner)
    {
        Preset = preset;
        _owner = owner;
    }
}

public partial class ModPresetsViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly ModPresetService _service = new(new ModrinthService());

    public ObservableCollection<PresetCardViewModel> Presets { get; } = new();
    public ObservableCollection<InstanceModel> Instances => _main.Instances;

    [ObservableProperty] private InstanceModel? _selectedInstance;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _status = "";

    public bool CanInstall => !IsBusy && SelectedInstance is not null && !ModPresetService.IsVanilla(SelectedInstance.Loader);
    public bool IsVanilla => SelectedInstance is not null && ModPresetService.IsVanilla(SelectedInstance.Loader);
    public bool HasNoInstances => Instances.Count == 0;

    public string TargetInfo => SelectedInstance is null
        ? "Экземпляр не выбран"
        : $"{SelectedInstance.Name} · {SelectedInstance.Loader} · Minecraft {SelectedInstance.Version}";

    public string CompatibilityHint
    {
        get
        {
            if (SelectedInstance is null) return "Создайте или выберите экземпляр слева.";
            if (IsVanilla) return "Vanilla-экземпляр не поддерживает моды. Выберите экземпляр с Fabric или NeoForge (или создайте новый профиль).";
            var mods = SelectedInstance.Loader switch
            {
                "NeoForge" => "Для NeoForge доступны только моды с поддержкой neoforge — остальные будут автоматически пропущены.",
                "Quilt" => "Для Quilt Fabric-моды устанавливаются автоматически, если у них нет отдельной сборки для Quilt.",
                "Forge" => "Для Forge доступны только моды с поддержкой forge — остальные будут автоматически пропущены.",
                _ => "Fabric: все моды набора ставятся автоматически вместе с обязательными зависимостями."
            };
            return mods;
        }
    }

    public ModPresetsViewModel(MainViewModel main)
    {
        _main = main;
        foreach (var p in ModPresetService.Presets)
            Presets.Add(new PresetCardViewModel(p, this));
        _selectedInstance = main.SelectedInstance ?? main.Instances.FirstOrDefault();
    }

    partial void OnSelectedInstanceChanged(InstanceModel? value)
    {
        OnPropertyChanged(nameof(TargetInfo));
        OnPropertyChanged(nameof(IsVanilla));
        OnPropertyChanged(nameof(CompatibilityHint));
        RefreshCanInstall();
    }

    partial void OnIsBusyChanged(bool value) => RefreshCanInstall();

    private void RefreshCanInstall()
    {
        OnPropertyChanged(nameof(CanInstall));
        foreach (var c in Presets)
            c.NotifyCanInstallChanged();
        InstallPresetCommand.NotifyCanExecuteChanged();
    }

    private bool CanInstallPreset(PresetCardViewModel? card) => card is not null && CanInstall;

    [RelayCommand(CanExecute = nameof(CanInstallPreset), AllowConcurrentExecutions = false)]
    private async Task InstallPresetAsync(PresetCardViewModel? card)
    {
        var inst = SelectedInstance;
        if (card is null || inst is null || IsBusy) return;
        if (ModPresetService.IsVanilla(inst.Loader))
        {
            Status = "Vanilla-экземпляр не поддерживает моды";
            return;
        }

        IsBusy = true;
        card.IsBusy = true;
        card.IsSuccess = false;
        card.IsError = false;
        card.Details = "";
        card.Status = "Подготовка...";
        Status = $"{card.Title}: подготовка...";

        try
        {
            var result = await _service.InstallAsync(card.Preset, inst, msg =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    card.Status = msg + "...";
                    Status = $"{card.Title}: {msg}...";
                });
            });

            var parts = new List<string>();
            if (result.Installed.Count > 0) parts.Add($"установлено {result.Installed.Count}");
            if (result.Dependencies > 0) parts.Add($"зависимостей {result.Dependencies}");
            if (result.Already.Count > 0) parts.Add($"уже были {result.Already.Count}");
            if (result.Skipped.Count > 0) parts.Add($"пропущено {result.Skipped.Count}");

            card.IsSuccess = result.Installed.Count > 0 || result.Dependencies > 0 || result.Already.Count > 0;
            card.IsError = !card.IsSuccess;
            card.Status = $"Установлено {result.Installed.Count + result.Already.Count} из {card.Preset.Mods.Count} → {inst.Name}" + (parts.Count > 0 ? " · " + string.Join(", ", parts) : "");
            card.Details = result.Skipped.Count > 0 ? "Пропущены: " + string.Join("; ", result.Skipped) : "";
            Status = $"{card.Title}: {card.Status}";
            _main.RefreshStats();
        }
        catch (Exception ex)
        {
            card.IsError = true;
            card.Status = "Ошибка установки: " + ex.Message;
            Status = card.Status;
        }
        finally
        {
            card.IsBusy = false;
            IsBusy = false;
            RefreshCanInstall();
        }
    }
}
