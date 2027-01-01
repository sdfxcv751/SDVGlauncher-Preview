using System;
using System.IO;
using System.Text.Json;
using SDVGLauncher.Models;

namespace SDVGLauncher.Services;

public class SettingsStore
{
    private readonly string _path;

    public SettingsStore()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SDVGLauncher");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "settings.json");
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path)) return new AppSettings();
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            try
            {
                var backupPath = _path + ".bak";
                if (File.Exists(backupPath))
                    return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(backupPath)) ?? new AppSettings();
            }
            catch { }
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
        var tempPath = _path + ".tmp";
        var backupPath = _path + ".bak";
        try
        {
            File.WriteAllText(tempPath, json);
            if (File.Exists(_path)) File.Copy(_path, backupPath, overwrite: true);
            File.Move(tempPath, _path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }
}
