using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SDVGLauncher.Models;

namespace SDVGLauncher.Services;

public class InstanceStore
{
    private readonly string _path;

    public InstanceStore()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SDVGLauncher");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "instances.json");
    }

    public List<InstanceModel> Load()
    {
        if (!File.Exists(_path)) return new List<InstanceModel>();
        try
        {
            var json = File.ReadAllText(_path);
            var instances = JsonSerializer.Deserialize<List<InstanceModel>>(json) ?? new();
            return instances.Where(instance => instance is not null).ToList();
        }
        catch
        {
            try
            {
                var backupPath = _path + ".bak";
                if (File.Exists(backupPath))
                {
                    var recovered = JsonSerializer.Deserialize<List<InstanceModel>>(File.ReadAllText(backupPath));
                    if (recovered is not null) return recovered.Where(instance => instance is not null).ToList();
                }
            }
            catch { }
            throw;
        }
    }

    public void Save(List<InstanceModel> list)
    {
        var json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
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