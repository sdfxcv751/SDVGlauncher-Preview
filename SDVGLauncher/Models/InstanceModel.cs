using System;
using System.Text.Json.Serialization;

namespace SDVGLauncher.Models;

public class InstanceModel
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public string Loader { get; set; } = "Vanilla";
    public string IconPath { get; set; } = "";
    public string Emoji { get; set; } = "";
    public string Nick { get; set; } = "Player";
    public int RamMb { get; set; } = 4096;
    public int ScreenWidth { get; set; }
    public int ScreenHeight { get; set; }
    public string JvmArgs { get; set; } = "";
    public string GameDir { get; set; } = "";
    public string GameLanguage { get; set; } = "";
    public string JavaPath { get; set; } = "";
    // Authentication is owned by AuthService and must never be persisted per instance.
    [JsonIgnore]
    public string AccessToken { get; set; } = "";
    [JsonIgnore]
    public string Uuid { get; set; } = "";
    [JsonIgnore]
    public bool IsOnline { get; set; } = false;

    // Состояние для бейджа: ready / running / error
    public string Status { get; set; } = "ready";

    // Статистика
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LastPlayedAt { get; set; }
    public long PlaytimeMinutes { get; set; }

    [JsonIgnore]
    public string Initial
    {
        get
        {
            var n = (Name ?? "").Trim();
            return n.Length > 0 ? n[0].ToString().ToUpper() : "?";
        }
    }

    [JsonIgnore]
    public string DisplayIcon => string.IsNullOrWhiteSpace(Emoji) ? Initial : Emoji.Trim();

    [JsonIgnore]
    public string MetaText => $"{Loader} · {Version}";

    public override string ToString() => string.IsNullOrWhiteSpace(Name) ? "Экземпляр" : Name;
}
