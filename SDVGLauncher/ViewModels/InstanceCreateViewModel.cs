using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SDVGLauncher.ViewModels;

public partial class InstanceCreateViewModel : ViewModelBase
{
    public ObservableCollection<string> Versions { get; }

    public ObservableCollection<string> Loaders { get; } = new()
    {
        "Vanilla", "Fabric", "NeoForge"
    };

    public HashSet<string> ExistingNames { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty] private string _name = "New Instance";
    [ObservableProperty] private string _selectedVersion = "";
    [ObservableProperty] private string _selectedLoader = "Vanilla";
    [ObservableProperty] private string _nick = "Player";
    [ObservableProperty] private int _ramMb = 4096;
    [ObservableProperty] private string _error = "";

    public string LoaderHint => SelectedLoader switch
    {
        "Fabric" => "Лёгкий загрузчик модов — совместим с большинством модов на Fabric.",
        "Quilt" => "Современный загрузчик, форк Fabric.",
        "NeoForge" => "Загрузчик для крупных сборок и модов под NeoForge.",
        _ => "Чистая игра без модов."
    };

    partial void OnSelectedLoaderChanged(string value) => OnPropertyChanged(nameof(LoaderHint));

    public InstanceCreateViewModel(ObservableCollection<string> versions)
    {
        Versions = versions;
        if (versions.Count > 0) SelectedVersion = versions[0];
    }

    public bool Validate()
    {
        var name = (Name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            Error = "Укажите название экземпляра";
            return false;
        }
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            Error = "Название содержит недопустимые символы: \\ / : * ? \" < > |";
            return false;
        }
        if (ExistingNames.Contains(name))
        {
            Error = "Экземпляр с таким названием уже существует";
            return false;
        }
        if (string.IsNullOrWhiteSpace(SelectedVersion))
        {
            Error = "Выберите версию Minecraft";
            return false;
        }
        if (string.IsNullOrWhiteSpace(Nick))
        {
            Error = "Укажите ник игрока";
            return false;
        }
        if (RamMb < 512)
        {
            Error = "Минимум 512 МБ памяти";
            return false;
        }
        Error = "";
        return true;
    }
}
