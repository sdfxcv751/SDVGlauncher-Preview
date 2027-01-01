using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using SDVGLauncher.Models;

namespace SDVGLauncher.Services;

public sealed record PresetMod(string Slug, string Name);

public sealed class ModPreset
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Glyph { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public string Description { get; init; } = "";
    public IReadOnlyList<PresetMod> Mods { get; init; } = Array.Empty<PresetMod>();
}

public sealed class PresetInstallResult
{
    public List<string> Installed { get; } = new();
    public List<string> Already { get; } = new();
    public List<string> Skipped { get; } = new();
    public int Dependencies { get; set; }
}

/// <summary>
/// Установка готовых наборов модов с Modrinth (оптимизация, PvP, CIT/косметика)
/// с автоматической установкой обязательных зависимостей.
/// </summary>
public class ModPresetService
{
    private readonly ModrinthService _modrinth;

    public ModPresetService(ModrinthService modrinth)
    {
        _modrinth = modrinth;
    }

    private static readonly string PresetsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SDVGLauncher", "presets.json");

    public static IReadOnlyList<ModPreset> Presets { get; } = LoadPresets();

    public static void SavePresets(IEnumerable<ModPreset> presets)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PresetsPath)!);
        var tempPath = PresetsPath + ".tmp";
        try
        {
            File.WriteAllText(tempPath, JsonSerializer.Serialize(presets, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tempPath, PresetsPath, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    private static IReadOnlyList<ModPreset> LoadPresets()
    {
        try
        {
            if (File.Exists(PresetsPath))
            {
                var saved = JsonSerializer.Deserialize<List<ModPreset>>(File.ReadAllText(PresetsPath));
                if (saved is { Count: > 0 }) return saved;
            }
        }
        catch { }
        var defaults = new List<ModPreset>
    {
        new()
        {
            Id = "optimization",
            Title = "Оптимизация",
            Glyph = "⚡",
            Subtitle = "Максимальный FPS",
            Description = "Sodium, Lithium и другие проверенные моды для плавной игры и быстрой загрузки чанков. Работает на слабых ПК.",
            Mods = new List<PresetMod>
            {
                new("sodium", "Sodium"),
                new("lithium", "Lithium"),
                new("ferrite-core", "FerriteCore"),
                new("immediatelyfast", "ImmediatelyFast"),
                new("entityculling", "Entity Culling"),
                new("krypton", "Krypton"),
                new("modernfix", "ModernFix"),
                new("c2me-fabric", "C2ME"),
                new("dynamic-fps", "Dynamic FPS"),
                new("clumps", "Clumps"),
                new("badoptimizations", "BadOptimizations"),
                new("moreculling", "More Culling"),
                new("noisium", "Noisium")
            }
        },
        new()
        {
            Id = "pvp",
            Title = "PvP и удобство",
            Glyph = "⚔",
            Subtitle = "Бой и информация на экране",
            Description = "Индикатор щита, HUD брони и тотемов, FPS/CPS/keystrokes, зум, кастомный прицел и полезные мелочи для PvP.",
            Mods = new List<PresetMod>
            {
                new("shield-statuses", "Shield Statuses"),
                new("custom-crosshair-mod", "Custom Crosshair"),
                new("dynamiccrosshair", "Dynamic Crosshair"),
                new("armor-hud", "Armor Hud"),
                new("totemcounter", "TotemCounter"),
                new("evergreenhud", "EvergreenHUD"),
                new("zoomify", "Zoomify"),
                new("appleskin", "AppleSkin"),
                new("mouse-tweaks", "Mouse Tweaks")
            }
        },
        new()
        {
            Id = "cit",
            Title = "CIT и косметика",
            Glyph = "✨",
            Subtitle = "Внешний вид и атмосфера",
            Description = "Варианты текстур предметов (CIT), соединённые текстуры, динамический свет, шейдеры Iris, звук и листья.",
            Mods = new List<PresetMod>
            {
                new("variants-cit", "Variants-CIT"),
                new("cit-resewn", "CIT Resewn"),
                new("continuity", "Continuity"),
                new("lambdynamiclights", "LambDynamicLights"),
                new("falling-leaves", "Falling Leaves"),
                new("sound-physics-remastered", "Sound Physics Remastered"),
                new("presence-footsteps", "Presence Footsteps"),
                new("iris", "Iris Shaders")
            }
        }
    };
        defaults.Add(new ModPreset
        {
            Id = "building",
            Title = "Строительство",
            Glyph = "▦",
            Subtitle = "Инструменты для построек",
            Description = "Планирование схем и инструменты для крупных проектов.",
            Mods = new[] { new PresetMod("litematica", "Litematica"), new PresetMod("worldedit", "WorldEdit") }
        });
        defaults.Add(new ModPreset
        {
            Id = "adventure",
            Title = "Приключения",
            Glyph = "◇",
            Subtitle = "Исследование мира",
            Description = "Карта, мини-карта и полезные инструменты для путешествий.",
            Mods = new[] { new PresetMod("xaeros-minimap", "Xaero's Minimap"), new PresetMod("xaeros-world-map", "Xaero's World Map"), new PresetMod("journeymap", "JourneyMap") }
        });
        SavePresets(defaults);
        return defaults;
    }

    public static string? LoaderToken(string loader) => loader switch
    {
        "Fabric" => "fabric",
        "Quilt" => "quilt",
        "NeoForge" => "neoforge",
        "Forge" => "forge",
        _ => null
    };

    public static bool IsVanilla(string loader) =>
        string.Equals(loader, "Vanilla", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(loader);

    public async Task<PresetInstallResult> InstallAsync(ModPreset preset, InstanceModel inst, Action<string>? progress = null)
    {
        var result = new PresetInstallResult();
        var loader = LoaderToken(inst.Loader);
        if (loader is null)
        {
            result.Skipped.Add("экземпляр без загрузчика (Vanilla)");
            return result;
        }

        var modsDir = Path.Combine(GetInstanceDir(inst), "mods");
        Directory.CreateDirectory(modsDir);

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var depIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var mod in preset.Mods)
        {
            progress?.Invoke($"Поиск: {mod.Name}");
            var project = await _modrinth.GetProjectAsync(mod.Slug);
            if (project is null || string.IsNullOrWhiteSpace(project.EffectiveId))
            {
                result.Skipped.Add($"{mod.Name} — не найден на Modrinth");
                continue;
            }

            progress?.Invoke($"Установка: {mod.Name}");
            var outcome = await InstallRecursiveAsync(project, inst.Version, loader, modsDir, visited, depIds, 0);
            switch (outcome)
            {
                case InstallOutcome.Installed:
                    result.Installed.Add(mod.Name);
                    break;
                case InstallOutcome.Already:
                    result.Already.Add(mod.Name);
                    break;
                default:
                    result.Skipped.Add($"{mod.Name} — нет версии для Minecraft {inst.Version} ({inst.Loader})");
                    break;
            }
        }

        result.Dependencies = depIds.Count;
        return result;
    }

    private enum InstallOutcome { Installed, Already, NoVersion }

    private async Task<InstallOutcome> InstallRecursiveAsync(
        ModrinthProject project, string mcVersion, string loader, string modsDir,
        HashSet<string> visited, HashSet<string> depIds, int depth)
    {
        if (depth > 4) return InstallOutcome.NoVersion;
        var id = project.EffectiveId;
        if (string.IsNullOrWhiteSpace(id) || !visited.Add(id)) return InstallOutcome.NoVersion;

        var version = await FindVersionAsync(id, mcVersion, loader);
        if (version is null) return InstallOutcome.NoVersion;

        if (string.IsNullOrWhiteSpace(version.FileName) ||
            !string.Equals(Path.GetFileName(version.FileName), version.FileName, StringComparison.Ordinal) ||
            !version.FileName.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Modrinth вернул недопустимое имя JAR-файла");

        var path = Path.Combine(modsDir, version.FileName);
        var outcome = File.Exists(path) ? InstallOutcome.Already : InstallOutcome.Installed;
        if (outcome == InstallOutcome.Installed)
            await _modrinth.DownloadFileAsync(version.Url, path, version.Sha512);

        if (depth > 0) depIds.Add(id);

        foreach (var depId in version.RequiredProjectIds)
        {
            var dep = await _modrinth.GetProjectAsync(depId);
            if (dep is not null)
                await InstallRecursiveAsync(dep, mcVersion, loader, modsDir, visited, depIds, depth + 1);
        }

        return outcome;
    }

    private async Task<ModrinthVersion?> FindVersionAsync(string projectId, string mcVersion, string loader)
    {
        var version = await _modrinth.GetLatestVersionAsync(projectId, mcVersion, loader);
        // Многие Fabric-моды не публикуют отдельную метку quilt — пробуем fabric-сборку.
        if (version is null)
        {
            var fallback = loader switch
            {
                "quilt" => "fabric",
                "neoforge" => "forge",
                _ => null
            };
            if (fallback is not null)
                version = await _modrinth.GetLatestVersionAsync(projectId, mcVersion, fallback);
        }
        return version;
    }

    private static string GetInstanceDir(InstanceModel instance)
    {
        var dir = string.IsNullOrWhiteSpace(instance.GameDir)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SDVGLauncher", "shared", "instances", instance.Name)
            : instance.GameDir;
        Directory.CreateDirectory(dir);
        return dir;
    }
}
