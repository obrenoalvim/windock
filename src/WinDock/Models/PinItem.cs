using System.Text.Json.Serialization;

namespace WinDock.Models;

public sealed class PinItem
{
    public string Name { get; set; } = "";
    public string Target { get; set; } = "";
    public string? Args { get; set; }
    public string? Icon { get; set; }
    public string? AppId { get; set; }
    public string? Favorites { get; set; }
    public string? Resolve { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Separator { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CustomIcon { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PinItem>? Group { get; set; }

    [JsonIgnore]
    public bool IsRaw => Favorites is not null && Resolve is not null;

    [JsonIgnore]
    public bool IsLauncher => !IsRaw && Args is not null && AppId is not null;

    [JsonIgnore]
    public bool IsUriLauncher =>
        IsLauncher
        && !Args!.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
        && Uri.TryCreate(Args, UriKind.Absolute, out var uri)
        && !uri.IsFile
        && uri.Scheme.Length > 1;

    [JsonIgnore]
    public string? ResolvedTarget =>
        string.IsNullOrWhiteSpace(Target) ? null : Environment.ExpandEnvironmentVariables(Target);

    [JsonIgnore]
    public string? ResolvedIcon =>
        string.IsNullOrWhiteSpace(Icon) ? null : Environment.ExpandEnvironmentVariables(Icon);

    [JsonIgnore]
    public bool IsFolder => !IsRaw && !IsLauncher && ResolvedTarget is { } t && Directory.Exists(t);

    [JsonIgnore]
    public bool Exists => IsRaw || Group is not null || (ResolvedTarget is { } t && (File.Exists(t) || Directory.Exists(t)));

    [JsonIgnore]
    public string Identity => (IsRaw || IsLauncher ? AppId ?? Name : ResolvedTarget ?? Name).ToLowerInvariant();
}
