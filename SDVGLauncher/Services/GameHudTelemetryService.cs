using System;
using System.IO;
using System.Text.Json;
using SDVGLauncher.Models;

namespace SDVGLauncher.Services;

public sealed class GameHudTelemetryService
{
    private static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(3);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private string _statusPath = "";
    private DateTime _lastReadUtc = DateTime.MinValue;
    public GameHudStatus? Current { get; private set; }

    public void SetInstancePath(string instancePath)
    {
        _statusPath = string.IsNullOrWhiteSpace(instancePath)
            ? ""
            : Path.Combine(instancePath, "sdvg-hud", "status.json");
        Current = null;
        _lastReadUtc = DateTime.MinValue;
    }

    public GameHudStatus? ReadLatest()
    {
        if (DateTime.UtcNow - _lastReadUtc < TimeSpan.FromMilliseconds(200))
            return Current;

        _lastReadUtc = DateTime.UtcNow;
        Current = null;
        try
        {
            if (string.IsNullOrWhiteSpace(_statusPath) || !File.Exists(_statusPath)) return null;
            using var stream = new FileStream(_statusPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var status = JsonSerializer.Deserialize<GameHudStatus>(stream, JsonOptions);
            if (status is null || status.Schema != 1 ||
                !string.Equals(status.MinecraftVersion, "1.21.1", StringComparison.Ordinal) ||
                DateTimeOffset.UtcNow - status.UpdatedAtUtc > MaxAge ||
                status.UpdatedAtUtc > DateTimeOffset.UtcNow.AddSeconds(2) ||
                status.Coordinates is null || string.IsNullOrWhiteSpace(status.Player))
                return null;

            Current = status;
            return Current;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (JsonException) { return null; }
    }
}
