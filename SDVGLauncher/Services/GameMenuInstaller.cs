using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace SDVGLauncher.Services;

public static class GameMenuInstaller
{
    public static string Describe(string bundle, string version, string loader, bool autoInstall)
    {
        if (loader != "Fabric") return "Меню SDVG доступно только в сборках Fabric.";
        if (!autoInstall) return "Автоустановка SDVG выключена. Установленный мод остаётся в папке mods.";
        var jar = FindNativeHudJar(bundle, version);
        if (jar == null) return $"Для Fabric {version} в лаунчере нет подходящего мода SDVG.";
        try
        {
            using var archive = ZipFile.OpenRead(jar);
            if (archive.GetEntry("com/sdvglauncher/hud/SdvgMenuScreen.class") != null)
                return "Полный HUD · Right Shift по умолчанию. Смена клавиши в управлении Minecraft.";
            if (archive.GetEntry("com/sdvglauncher/portable/Bridge.class") != null)
                return "Базовый HUD · Right Shift по умолчанию. Смена в разделе «Клавиша» игрового меню.";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return "Не удалось прочитать файл мода SDVG.";
        }
        return "В файле мода SDVG не найдено игровое меню.";
    }

    private static string? FindNativeHudJar(string bundle, string minecraftVersion)
    {
        if (!Version.TryParse(minecraftVersion, out _)) return null;
        var path = Path.Combine(bundle, $"sdvg-hud-{minecraftVersion}-0.1.0.jar");
        return IsMatchingHudJar(path, minecraftVersion) ? path : null;
    }

    private static bool IsMatchingHudJar(string path, string minecraftVersion)
    {
        if (!File.Exists(path)) return false;
        try
        {
            using var archive = ZipFile.OpenRead(path);
            var entry = archive.GetEntry("fabric.mod.json");
            if (entry is null) return false;
            using var stream = entry.Open();
            using var json = System.Text.Json.JsonDocument.Parse(stream);
            var root = json.RootElement;
            return root.TryGetProperty("id", out var id) && id.GetString() == "sdvg_hud"
                && root.TryGetProperty("depends", out var depends)
                && depends.TryGetProperty("minecraft", out var version)
                && version.ValueKind == System.Text.Json.JsonValueKind.String
                && version.GetString() == minecraftVersion;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    private static string? FabricModId(string path)
    {
        try
        {
            using var archive = ZipFile.OpenRead(path);
            var entry = archive.GetEntry("fabric.mod.json");
            if (entry == null || entry.Length > 1024 * 1024) return null;
            using var stream = entry.Open();
            using var json = System.Text.Json.JsonDocument.Parse(stream);
            return json.RootElement.TryGetProperty("id", out var id) ? id.GetString() : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static void InstallModFile(string source, string destination)
    {
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.Copy(source, temporary);
            File.Move(temporary, destination, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }


    public static string Install(string bundle, string instanceDir, string version)
    {
        var source = FindNativeHudJar(bundle, version);
        if (source == null) return "Для этой версии нет сборки SDVG HUD";
        var mods = Directory.CreateDirectory(Path.Combine(instanceDir, "mods")).FullName;
        var destination = Path.Combine(mods, Path.GetFileName(source));
        if (File.Exists(destination + ".disabled")) return "Мод SDVG HUD отключён";

        var api = Directory.EnumerateFiles(bundle, "fabric-api-*+" + version + ".jar").SingleOrDefault();
        var marker = Path.Combine(instanceDir, ".sdvg-fabric-api");
        var managedApi = File.Exists(marker) ? File.ReadAllText(marker) : "";
        var previous = new List<string>();
        bool hasApi = false;
        foreach (var existing in Directory.EnumerateFiles(mods, "*.jar"))
        {
            var id = FabricModId(existing);
            var name = Path.GetFileName(existing);
            var original = Path.Combine(bundle, name);
            if (id == "fabric-api")
            {
                if (name == managedApi && name != Path.GetFileName(api) && File.Exists(original) &&
                    File.ReadAllBytes(original).AsSpan().SequenceEqual(File.ReadAllBytes(existing)))
                    previous.Add(existing);
                else hasApi = true;
            }
            if (id != "sdvg_hud" || existing.Equals(destination, StringComparison.OrdinalIgnoreCase)) continue;
            if (!File.Exists(original) || FabricModId(original) != "sdvg_hud")
                return "Используется установленная вручную версия SDVG HUD";
            previous.Add(existing);
        }

        if (!hasApi && api != null)
        {
            var apiTarget = Path.Combine(mods, Path.GetFileName(api));
            if (File.Exists(apiTarget + ".disabled")) return "Для меню включите Fabric API";
            InstallModFile(api, apiTarget);
            File.WriteAllText(marker, Path.GetFileName(api));
        }
        InstallModFile(source, destination);
        foreach (var old in previous)
        {
            var backup = old + ".previous";
            if (File.Exists(backup)) backup += "." + Guid.NewGuid().ToString("N");
            File.Move(old, backup);
        }
        return "SDVG HUD · " + version;
    }
}
