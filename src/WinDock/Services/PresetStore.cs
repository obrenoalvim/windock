using System.Text.Json;
using System.Windows.Media;
using WinDock.Models;

namespace WinDock.Services;

public sealed class PresetStore
{
    public string Dir { get; } = Path.Combine(Settings.Dir, "presets");
    public bool Seeded { get; private set; }
    public bool Frozen { get; set; }

    static readonly Preset Fresh = new();

    static bool IsColor(string? text)
    {
        try { return text is not null && ColorConverter.ConvertFromString(text) is Color; }
        catch (Exception e) when (e is FormatException or NotSupportedException) { return false; }
    }

    public List<Preset> Load()
    {
        Seed();
        var list = new List<Preset>();
        foreach (var file in Directory.GetFiles(Dir, "*.json").Order(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var text = File.ReadAllText(file);
                if (!SafeFile.IsValid(text)) text = SafeFile.Repair(file) ?? text;
                var p = JsonSerializer.Deserialize<Preset>(text, Json.Options);
                if (p is null) continue;
                p.FilePath = file;
                p.Items = PinGroups.Clean((p.Items ?? []).OfType<PinItem>());
                foreach (var item in p.Items.Concat(PinGroups.Flatten(p.Items)))
                {
                    item.Name ??= "";
                    item.Target ??= "";
                }
                p.Schedule = (p.Schedule ?? []).OfType<Slot>().ToList();
                p.Widgets = p.Widgets?.Where(w => w?.Kind is not null).ToList();
                p.Triggers = p.Triggers?.OfType<string>().ToList();
                p.Places = WindowPlaces.Clean(p.Places);
                p.Wallpaper = string.IsNullOrWhiteSpace(p.Wallpaper) ? null : p.Wallpaper;
                p.Output = p.Output is { Id: { Length: > 0 } } output ? new SoundOutput { Id = output.Id, Name = output.Name } : null;
                p.Glyph ??= Fresh.Glyph;
                if (!IsColor(p.Accent)) p.Accent = Fresh.Accent;
                if (string.IsNullOrEmpty(p.Id)) p.Id = Path.GetFileNameWithoutExtension(file);
                if (string.IsNullOrEmpty(p.Name)) p.Name = p.Id;
                list.Add(p);
            }
            catch (Exception e) when (e is JsonException or IOException or FormatException)
            {
                App.Log(new InvalidDataException($"Preset {file} could not be read", e));
            }
        }
        return list;
    }

    public void Save(Preset p)
    {
        if (Frozen) return;
        SafeFile.Backup(p.FilePath, DateTime.Today);
        SafeFile.Write(p.FilePath, JsonSerializer.Serialize(p, Json.Options));
    }

    public bool Delete(Preset p)
    {
        if (Frozen || !SafeFile.Backup(p.FilePath, DateTime.Today)) return false;
        File.Delete(p.FilePath);
        return true;
    }

    public string NewPath(string id)
    {
        var next = Directory.GetFiles(Dir, "*.json")
            .Select(f => Path.GetFileName(f).Split('-')[0])
            .Select(n => int.TryParse(n, out var v) ? v : 0)
            .DefaultIfEmpty(0)
            .Max() + 1;
        return Path.Combine(Dir, $"{next:00}-{id}.json");
    }

    public static IEnumerable<string> BundledNames() =>
        typeof(PresetStore).Assembly.GetManifestResourceNames().Where(n => n.StartsWith("Presets/")).Order(StringComparer.Ordinal);

    public static string ReadBundled(string name)
    {
        using var stream = typeof(PresetStore).Assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    void Seed()
    {
        if (Directory.Exists(Dir) && Directory.EnumerateFiles(Dir, "*.json").Any()) return;
        Directory.CreateDirectory(Dir);
        Seeded = true;
        foreach (var name in BundledNames())
        {
            var preset = JsonSerializer.Deserialize<Preset>(ReadBundled(name), Json.Options);
            if (preset is null) continue;
            preset.Items = preset.Items.Where(i => i.Exists).ToList();
            File.WriteAllText(Path.Combine(Dir, name["Presets/".Length..]), JsonSerializer.Serialize(preset, Json.Options));
        }
    }
}
