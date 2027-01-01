using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SDVGLauncher.Models;
using SDVGLauncher.Views;

namespace SDVGLauncher.ViewModels;

public class BackupEntry
{
    public string FilePath { get; init; } = "";
    public string FileName => Path.GetFileName(FilePath);
    public DateTime CreatedAt { get; init; }
    public long SizeBytes { get; init; }
    public string SizeText => FormatSize(SizeBytes);
    public string MetaText => $"{CreatedAt:dd.MM.yyyy HH:mm} · {SizeText}";

    public static string FormatSize(long bytes)
    {
        var mb = bytes / 1024.0 / 1024.0;
        return mb >= 1024 ? $"{mb / 1024.0:0.##} ГБ" : $"{mb:0.#} МБ";
    }
}

public partial class BackupsViewModel : ViewModelBase
{
    private readonly MainViewModel _main;

    public ObservableCollection<BackupEntry> Items { get; } = new();
    public ObservableCollection<InstanceModel> Instances => _main.Instances;

    [ObservableProperty] private BackupEntry? _selectedBackup;
    [ObservableProperty] private InstanceModel? _targetInstance;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isEmpty = true;

    public bool HasSelection => SelectedBackup is not null;
    public bool CanRestore => SelectedBackup is not null && TargetInstance is not null && !IsBusy;

    partial void OnSelectedBackupChanged(BackupEntry? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(CanRestore));
        RestoreCommand.NotifyCanExecuteChanged();
    }

    partial void OnTargetInstanceChanged(InstanceModel? value)
    {
        OnPropertyChanged(nameof(CanRestore));
        RestoreCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRestore));
        RestoreCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    public BackupsViewModel(MainViewModel main)
    {
        _main = main;
        TargetInstance = main.SelectedInstance ?? main.Instances.FirstOrDefault();
        Refresh();
    }

    [RelayCommand]
    private void Refresh()
    {
        var dir = MainViewModel.GetBackupsDir();
        var list = new List<BackupEntry>();
        try
        {
            foreach (var f in Directory.GetFiles(dir, "*.zip"))
            {
                var fi = new FileInfo(f);
                list.Add(new BackupEntry { FilePath = f, CreatedAt = fi.LastWriteTime, SizeBytes = fi.Length });
            }
        }
        catch { }

        Items.Clear();
        foreach (var b in list.OrderByDescending(x => x.CreatedAt)) Items.Add(b);
        IsEmpty = Items.Count == 0;
        SelectedBackup = Items.FirstOrDefault();
        Status = Items.Count == 0 ? "Резервных копий пока нет" : $"Сохранённых копий: {Items.Count}";
    }

    [RelayCommand]
    private void OpenFolder() => MainViewModel.OpenFolder(MainViewModel.GetBackupsDir());

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task DeleteAsync()
    {
        var b = SelectedBackup;
        if (b is null || IsBusy || MainViewModel.OwnerWindow is null) return;

        var confirm = new ConfirmWindow(
            "Удалить резервную копию?",
            $"Файл «{b.FileName}» будет удалён с диска без возможности восстановления.",
            "Удалить");
        if (!await confirm.ShowDialog<bool>(MainViewModel.OwnerWindow)) return;

        try
        {
            File.Delete(b.FilePath);
            Status = $"Удалено: {b.FileName}";
        }
        catch (Exception ex)
        {
            Status = "Не удалось удалить: " + ex.Message;
        }
        Refresh();
    }

    private static void RestoreBackupSafely(string archivePath, string targetDirectory)
    {
        var fullTarget = Path.GetFullPath(targetDirectory);
        Directory.CreateDirectory(fullTarget);
        var targetPrefix = fullTarget.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                          + Path.DirectorySeparatorChar;

        using var archive = ZipFile.OpenRead(archivePath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            var destination = Path.GetFullPath(Path.Combine(fullTarget, entry.FullName));
            if (!destination.StartsWith(targetPrefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Архив содержит недопустимый путь: {entry.FullName}");

            var parent = Path.GetDirectoryName(destination);
            if (parent is not null) Directory.CreateDirectory(parent);
            entry.ExtractToFile(destination, overwrite: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanRestore))]
    private async Task RestoreAsync()
    {
        var b = SelectedBackup;
        var inst = TargetInstance;
        if (b is null || inst is null || IsBusy || MainViewModel.OwnerWindow is null) return;
        if (_main.IsRunning || _main.IsBusy)
        {
            Status = "Дождитесь завершения игры или другой операции";
            return;
        }

        var confirm = new ConfirmWindow(
            "Восстановить резервную копию?",
            $"Файлы из «{b.FileName}» будут распакованы в папку экземпляра «{inst.Name}» с перезаписью существующих файлов.",
            "Восстановить");
        if (!await confirm.ShowDialog<bool>(MainViewModel.OwnerWindow)) return;

        IsBusy = true;
        Status = "Восстановление резервной копии...";
        try
        {
            var dir = MainViewModel.GetInstanceDir(inst);
            await Task.Run(() => RestoreBackupSafely(b.FilePath, dir));
            Status = $"Восстановлено в «{inst.Name}»: {b.FileName}";
            _main.RefreshStats();
        }
        catch (Exception ex)
        {
            Status = "Ошибка восстановления: " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
