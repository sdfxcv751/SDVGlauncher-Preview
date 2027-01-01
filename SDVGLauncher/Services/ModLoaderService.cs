using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using CmlLib.Core;
using CmlLib.Core.Installer.NeoForge;

namespace SDVGLauncher.Services;

public class ModLoaderService
{
    private readonly HttpClient _http = new();

    public async Task<string> InstallAsync(string loader, string mcVersion, MinecraftPath path)
    {
        return loader switch
        {
            "Vanilla" => mcVersion,
            "Fabric" => await InstallFabricLikeAsync("Fabric", "https://meta.fabricmc.net/v2/versions/loader", mcVersion, path),
            "Quilt" => await InstallFabricLikeAsync("Quilt", "https://meta.quiltmc.org/v3/versions/loader", mcVersion, path),
            "NeoForge" => await InstallNeoForgeAsync(mcVersion, path),
            "Forge" => throw new NotSupportedException("Загрузчик Forge пока не поддерживается. Выберите Fabric, Quilt или NeoForge."),
            _ => throw new NotSupportedException($"Загрузчик «{loader}» не поддерживается.")
        };
    }

    private async Task<string> InstallFabricLikeAsync(string name, string metaBase, string mcVersion, MinecraftPath path)
    {
        var loaderJson = await _http.GetStringAsync($"{metaBase}/{mcVersion}");
        using var loaderDoc = JsonDocument.Parse(loaderJson);
        var root = loaderDoc.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
            throw new Exception($"Нет доступных версий {name} для Minecraft {mcVersion}");

        var loaderVersion = root[0].GetProperty("loader").GetProperty("version").GetString()
                            ?? throw new Exception($"Не удалось определить версию {name}");

        var profileJson = await _http.GetStringAsync($"{metaBase}/{mcVersion}/{loaderVersion}/profile/json");
        var versionName = $"{name.ToLowerInvariant()}-loader-{loaderVersion}-{mcVersion}";
        var versionsDir = Path.Combine(path.BasePath, "versions", versionName);
        Directory.CreateDirectory(versionsDir);
        await File.WriteAllTextAsync(Path.Combine(versionsDir, $"{versionName}.json"), profileJson);
        return versionName;
    }

    private async Task<string> InstallNeoForgeAsync(string mcVersion, MinecraftPath path)
    {
        var launcher = new MinecraftLauncher(path);
        var neoForge = new NeoForgeInstaller(launcher);
        return await neoForge.Install(mcVersion);
    }
}
