using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using SDVGLauncher.Models;

namespace SDVGLauncher.Services;

public class ModrinthService
{
    private readonly HttpClient _http = new();

    public ModrinthService()
    {
        _http.DefaultRequestHeaders.Add("User-Agent", "SDVGLauncher/1.0 (local)");
    }

    public async Task<List<ModrinthProject>> SearchAsync(string query, string projectType = "mod", string sortBy = "downloads", int offset = 0)
    {
        var facets = Uri.EscapeDataString($"[[\"project_type:{projectType}\"]]");
        var url = $"https://api.modrinth.com/v2/search?query={Uri.EscapeDataString(query ?? "")}&limit=20&offset={offset}&index={Uri.EscapeDataString(sortBy)}&facets={facets}";
        var json = await _http.GetStringAsync(url);
        var resp = JsonSerializer.Deserialize<ModrinthSearchResponse>(json);
        return resp?.Hits ?? new List<ModrinthProject>();
    }

    public async Task<ModrinthProject?> GetProjectAsync(string idOrSlug)
    {
        try
        {
            var json = await _http.GetStringAsync($"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(idOrSlug)}");
            return JsonSerializer.Deserialize<ModrinthProject>(json);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Возвращает самую свежую версию проекта под указанную версию игры и загрузчик.
    /// loader = null — без фильтра по загрузчику (модпаки, ресурспаки, шейдеры).
    /// </summary>
    public async Task<ModrinthVersion?> GetLatestVersionAsync(string projectId, string? mcVersion, string? loader)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(loader))
            query.Add("loaders=" + Uri.EscapeDataString($"[\"{loader}\"]"));
        if (!string.IsNullOrWhiteSpace(mcVersion))
            query.Add("game_versions=" + Uri.EscapeDataString($"[\"{mcVersion}\"]"));

        query.Add("limit=1");
        var url = $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(projectId)}/version";
        if (query.Count > 0) url += "?" + string.Join("&", query);

        try
        {
            var json = await _http.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0) return null;

            var first = root[0];
            var files = first.GetProperty("files");
            if (files.GetArrayLength() == 0) return null;

            JsonElement file = default;
            foreach (var candidate in files.EnumerateArray())
            {
                var fileName = candidate.TryGetProperty("filename", out var nameElement) ? nameElement.GetString() ?? "" : "";
                var isPrimary = candidate.TryGetProperty("primary", out var primaryElement) && primaryElement.ValueKind == JsonValueKind.True;
                if (fileName.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) && (file.ValueKind == JsonValueKind.Undefined || isPrimary))
                {
                    file = candidate;
                    if (isPrimary) break;
                }
            }
            if (file.ValueKind == JsonValueKind.Undefined) return null;

            var urlString = file.GetProperty("url").GetString() ?? "";
            if (string.IsNullOrWhiteSpace(urlString)) return null;

            var deps = new List<string>();
            if (first.TryGetProperty("dependencies", out var depsEl) && depsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var d in depsEl.EnumerateArray())
                {
                    if (d.TryGetProperty("dependency_type", out var dt) && dt.GetString() == "required"
                        && d.TryGetProperty("project_id", out var pid) && pid.GetString() is string depId
                        && !string.IsNullOrWhiteSpace(depId))
                    {
                        deps.Add(depId);
                    }
                }
            }

            return new ModrinthVersion
            {
                Name = first.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                VersionNumber = first.TryGetProperty("version_number", out var vn) ? vn.GetString() ?? "" : "",
                FileName = Path.GetFileName(file.GetProperty("filename").GetString() ?? "file.jar"),
                Url = urlString,
                Sha512 = file.TryGetProperty("hashes", out var hashes) && hashes.TryGetProperty("sha512", out var hash) ? hash.GetString() ?? "" : "",
                RequiredProjectIds = deps
            };
        }
        catch
        {
            return null;
        }
    }

    public async Task DownloadFileAsync(string url, string destinationPath, string? expectedSha512 = null)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var downloadUri) || downloadUri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException("Разрешены только HTTPS-ссылки для загрузки модов");

        using var response = await _http.GetAsync(downloadUri, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();

        var directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var tempPath = destinationPath + ".download";
        try
        {
            await using (var source = await response.Content.ReadAsStreamAsync())
            await using (var target = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await source.CopyToAsync(target);
            }

            if (new FileInfo(tempPath).Length == 0)
                throw new InvalidDataException("Сервер вернул пустой файл мода");

            if (!string.IsNullOrWhiteSpace(expectedSha512))
            {
                await using var file = File.OpenRead(tempPath);
                var actualHash = Convert.ToHexString(await SHA512.HashDataAsync(file));
                if (!string.Equals(actualHash, expectedSha512, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Контрольная сумма мода не совпала; файл отклонён");
            }

            var prefix = new byte[4];
            await using (var file = File.OpenRead(tempPath))
                if (await file.ReadAsync(prefix) < prefix.Length || prefix[0] != 0x50 || prefix[1] != 0x4B)
                    throw new InvalidDataException("Загруженный файл не похож на JAR/ZIP-мод");

            File.Move(tempPath, destinationPath, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    public async Task<byte[]?> TryDownloadBytesAsync(string url)
    {
        try
        {
            return await _http.GetByteArrayAsync(url);
        }
        catch
        {
            return null;
        }
    }
}
