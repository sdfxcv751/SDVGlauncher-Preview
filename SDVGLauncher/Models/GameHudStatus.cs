using System;
using System.Text.Json.Serialization;

namespace SDVGLauncher.Models;

public sealed class GameHudStatus
{
    [JsonPropertyName("schema")]
    public int Schema { get; set; }

    [JsonPropertyName("minecraftVersion")]
    public string MinecraftVersion { get; set; } = "";

    [JsonPropertyName("player")]
    public string Player { get; set; } = "";

    [JsonPropertyName("dimension")]
    public string Dimension { get; set; } = "";

    [JsonPropertyName("health")]
    public double Health { get; set; }

    [JsonPropertyName("maxHealth")]
    public double MaxHealth { get; set; }

    [JsonPropertyName("coordinates")]
    public Coordinates Coordinates { get; set; } = new();

    [JsonPropertyName("leftCps")]
    public int LeftCps { get; set; }

    [JsonPropertyName("rightCps")]
    public int RightCps { get; set; }

    [JsonPropertyName("forward")]
    public bool Forward { get; set; }

    [JsonPropertyName("left")]
    public bool Left { get; set; }

    [JsonPropertyName("back")]
    public bool Back { get; set; }

    [JsonPropertyName("right")]
    public bool Right { get; set; }

    [JsonPropertyName("jump")]
    public bool Jump { get; set; }

    [JsonPropertyName("updatedAtUtc")]
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class Coordinates
{
    [JsonPropertyName("x")]
    public double X { get; set; }

    [JsonPropertyName("y")]
    public double Y { get; set; }

    [JsonPropertyName("z")]
    public double Z { get; set; }
}
