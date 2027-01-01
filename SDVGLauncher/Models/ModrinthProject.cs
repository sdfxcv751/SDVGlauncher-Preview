using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SDVGLauncher.Models;

public class ModrinthSearchResponse
{
    [JsonPropertyName("hits")]
    public List<ModrinthProject> Hits { get; set; } = new();
}

public class ModrinthProject
{
    [JsonPropertyName("project_id")]
    public string ProjectId { get; set; } = "";

    // Поле "id" приходит из /v2/project/{id}
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("slug")]
    public string Slug { get; set; } = "";

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("project_type")]
    public string ProjectType { get; set; } = "";

    [JsonPropertyName("icon_url")]
    public string? IconUrl { get; set; }

    [JsonPropertyName("downloads")]
    public long Downloads { get; set; }

    [JsonPropertyName("author")]
    public string Author { get; set; } = "";

    [JsonPropertyName("categories")]
    public List<string>? Categories { get; set; }

    [JsonPropertyName("versions")]
    public List<string>? Versions { get; set; }

    [JsonIgnore]
    public string EffectiveId => !string.IsNullOrWhiteSpace(ProjectId) ? ProjectId : Id;
}

public class ModrinthVersion
{
    public string Name { get; set; } = "";
    public string VersionNumber { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Url { get; set; } = "";
    public string Sha512 { get; set; } = "";
    public List<string> RequiredProjectIds { get; set; } = new();
}
