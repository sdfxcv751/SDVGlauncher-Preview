using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SDVGLauncher.Models;

namespace SDVGLauncher.Services;

public sealed record ImportProgress(int CompletedFiles, int TotalFiles, string CurrentFile, long BytesReceived, long? TotalBytes);

public class ModpackImporter
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(10) };

    public async Task<InstanceModel> ImportAsync(
        string mrpackPath,
        string instancesRoot,
        IProgress<ImportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(mrpackPath))
            throw new Exception("Файл .mrpack не найден");

        var tempDir = Path.Combine(Path.GetTempPath(), "sdvg_modpack_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string? instanceDir = null;
        var importCompleted = false;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            ZipFile.ExtractToDirectory(mrpackPath, tempDir, overwriteFiles: true);

            var indexFile = Path.Combine(tempDir, "modrinth.index.json");
            if (!File.Exists(indexFile))
                throw new Exception("В архиве нет modrinth.index.json — это не файл .mrpack");

            var json = await File.ReadAllTextAsync(indexFile);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var name = root.GetProperty("name").GetString() ?? "Imported Modpack";
            var deps = root.GetProperty("dependencies");
            var mcVersion = deps.TryGetProperty("minecraft", out var mcEl) ? mcEl.GetString() ?? "" : "";

            var loader = "Vanilla";
            if (deps.TryGetProperty("fabric-loader", out _)) loader = "Fabric";
            else if (deps.TryGetProperty("quilt-loader", out _)) loader = "Quilt";
            else if (deps.TryGetProperty("neoforge", out _)) loader = "NeoForge";
            else if (deps.TryGetProperty("forge", out _)) loader = "Forge";

            // Безопасное имя папки
            var safeName = SanitizeFolderName(name);
            instanceDir = Path.Combine(instancesRoot, safeName);
            var counter = 2;
            while (Directory.Exists(instanceDir))
            {
                safeName = $"{SanitizeFolderName(name)} ({counter++})";
                instanceDir = Path.Combine(instancesRoot, safeName);
            }
            Directory.CreateDirectory(instanceDir);

            // Скачиваем файлы из modrinth.index.json
            if (root.TryGetProperty("files", out var filesEl) && filesEl.ValueKind == JsonValueKind.Array)
            {
                var totalFiles = filesEl.GetArrayLength();
                var completedFiles = 0;
                foreach (var file in filesEl.EnumerateArray())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var relPath = file.GetProperty("path").GetString() ?? "";
                    if (string.IsNullOrWhiteSpace(relPath)) continue;
                    var normalizedPath = relPath.Replace('\\', '/');
                    if (normalizedPath.StartsWith('/') ||
                        Path.IsPathRooted(relPath) ||
                        normalizedPath.Split('/').Any(part => part == ".."))
                        throw new InvalidDataException($"Недопустимый путь в модпаке: {relPath}");
                    var downloads = file.GetProperty("downloads");
                    if (downloads.GetArrayLength() == 0) continue;

                    var url = downloads[0].GetString() ?? "";
                    if (string.IsNullOrWhiteSpace(url)) continue;
                    if (!Uri.TryCreate(url, UriKind.Absolute, out var downloadUri) || downloadUri.Scheme != Uri.UriSchemeHttps)
                        throw new InvalidDataException("Модпак содержит небезопасную ссылку загрузки");

                    var targetPath = Path.GetFullPath(Path.Combine(instanceDir, normalizedPath.Replace('/', Path.DirectorySeparatorChar)));
                    var instanceRoot = Path.GetFullPath(instanceDir) + Path.DirectorySeparatorChar;
                    if (!targetPath.StartsWith(instanceRoot, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Путь файла выходит за пределы экземпляра: {relPath}");
                    var targetDir = Path.GetDirectoryName(targetPath);
                    if (targetDir is not null) Directory.CreateDirectory(targetDir);

                    progress?.Report(new ImportProgress(completedFiles, totalFiles, relPath, 0, null));
                    using var response = await _http.GetAsync(downloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                    response.EnsureSuccessStatusCode();
                    var totalBytes = response.Content.Headers.ContentLength;
                    var temporaryPath = targetPath + ".download";
                    long bytesReceived = 0;
                    try
                    {
                        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
                        await using var output = File.Create(temporaryPath);
                        var buffer = new byte[81920];
                        int read;
                        while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                        {
                            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                            bytesReceived += read;
                            progress?.Report(new ImportProgress(completedFiles, totalFiles, relPath, bytesReceived, totalBytes));
                        }
                    }
                    catch
                    {
                        try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); } catch { }
                        throw;
                    }

                    if (file.TryGetProperty("hashes", out var hashes))
                    {
                        var algorithm = hashes.TryGetProperty("sha512", out var sha512) ? HashAlgorithmName.SHA512
                            : hashes.TryGetProperty("sha1", out _) ? HashAlgorithmName.SHA1
                            : default;
                        var expectedHash = algorithm == HashAlgorithmName.SHA512 ? sha512.GetString()
                            : algorithm == HashAlgorithmName.SHA1 && hashes.TryGetProperty("sha1", out var sha1) ? sha1.GetString()
                            : null;
                        if (!string.IsNullOrWhiteSpace(expectedHash))
                        {
                            await using var hashStream = File.OpenRead(temporaryPath);
                            var actualHash = Convert.ToHexString(HashAlgorithmName.SHA512 == algorithm
                                ? await SHA512.HashDataAsync(hashStream, cancellationToken)
                                : await SHA1.HashDataAsync(hashStream, cancellationToken));
                            if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException($"Контрольная сумма файла не совпала: {relPath}");
                        }
                    }
                    File.Move(temporaryPath, targetPath, overwrite: true);
                    completedFiles++;
                    progress?.Report(new ImportProgress(completedFiles, totalFiles, relPath, bytesReceived, totalBytes));
                }
            }

            // Копируем overrides и client-overrides (если есть)
            foreach (var folder in new[] { "overrides", "client-overrides" })
            {
                var src = Path.Combine(tempDir, folder);
                if (Directory.Exists(src)) CopyDirectory(src, instanceDir);
            }

            var instance = new InstanceModel
            {
                Name = safeName,
                Version = mcVersion,
                Loader = loader,
                Nick = "Player",
                RamMb = 4096,
                GameDir = instanceDir,
                CreatedAt = DateTime.Now
            };
            importCompleted = true;
            return instance;
        }
        finally
        {
            try { Directory.Delete(tempDir, true); } catch { }
            if (!importCompleted && instanceDir is not null)
            {
                try { if (Directory.Exists(instanceDir)) Directory.Delete(instanceDir, true); } catch { }
            }
        }
    }

    private static string SanitizeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Trim().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
            if (Array.IndexOf(invalid, chars[i]) >= 0 || chars[i] < 32) chars[i] = '_';
        var result = new string(chars).Trim().TrimEnd('.', ' ');
        return string.IsNullOrWhiteSpace(result) ? "Modpack" : result;
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(source, dir);
            Directory.CreateDirectory(Path.Combine(target, rel));
        }
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(source, file);
            var dest = Path.Combine(target, rel);
            var destDir = Path.GetDirectoryName(dest);
            if (destDir is not null) Directory.CreateDirectory(destDir);
            File.Copy(file, dest, overwrite: true);
        }
    }
}
