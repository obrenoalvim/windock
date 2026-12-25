using System.IO;
using System.Text.Json;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class PresetShareTests
{
    const string Secret = "SEGREDO";

    static Preset Env(params WidgetSpec[] widgets) => new()
    {
        Id = "share",
        Name = "Trabalho",
        Glyph = "💼",
        Accent = "#7C5CFF",
        Items = [new PinItem { Name = "Notepad", Target = "C:\\notepad.exe", Args = "--novo" }],
        Schedule = [new Slot { Days = "Mon-Fri", Start = "07:31", End = "18:47" }],
        Widgets = [.. widgets]
    };

    static string Profile => Environment.GetEnvironmentVariable("USERPROFILE")!;

    static MainViewModel Vm(PresetStore store, params Preset[] presets)
    {
        var vm = new MainViewModel(store, new TaskbarService(), Settings.Parse("{}"));
        foreach (var p in presets) vm.Presets.Add(new PresetViewModel(p, vm.Presets.Count + 1, _ => { }));
        return vm;
    }

    static PresetStore Store()
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        return store;
    }

    [Fact]
    public void Round_trip_keeps_programs_sizes_and_numeric_options()
    {
        var source = Env(
            new WidgetSpec { Kind = WidgetSpec.Pomodoro, Minutes = 50, Options = new() { ["rounds"] = 6 }, Size = WidgetSpec.SquareSize },
            new WidgetSpec { Kind = WidgetSpec.Clock, Size = WidgetSpec.WideSize });

        var copy = PresetShare.Parse(PresetShare.Export(source));

        Assert.Equal("Trabalho", copy.Name);
        Assert.Equal("💼", copy.Glyph);
        Assert.Equal("#7C5CFF", copy.Accent);
        var item = Assert.Single(copy.Items);
        Assert.Equal("Notepad", item.Name);
        Assert.Equal("C:\\notepad.exe", item.Target);
        Assert.Equal("--novo", item.Args);
        Assert.Equal(2, copy.Widgets!.Count);
        var pomodoro = copy.Widgets[0];
        Assert.Equal(50, pomodoro.Minutes);
        Assert.Equal(6, pomodoro.Get("rounds", 4));
        Assert.Equal(WidgetSpec.SquareSize, pomodoro.Size);
        Assert.Equal(WidgetSpec.WideSize, copy.Widgets[1].Size);
    }

    [Theory]
    [MemberData(nameof(AllKinds))]
    public void Text_typed_in_any_widget_never_reaches_the_file(string kind)
    {
        var spec = new WidgetSpec { Kind = kind, Text = Secret, Label = Secret, Date = Secret, Mode = Secret };
        var json = PresetShare.Export(Env(spec));

        Assert.DoesNotContain(Secret, json);
        Assert.DoesNotContain("07:31", json);
        Assert.DoesNotContain("schedule", json);
    }

    public static IEnumerable<object[]> AllKinds() => WidgetSpec.Kinds.Select(k => new object[] { k });

    [Fact]
    public void User_profile_paths_leave_as_variables_and_come_back_expanded()
    {
        var path = Path.Combine(Profile, "Tools", "app.exe");
        var source = Env();
        source.Items[0].Target = path;

        var json = PresetShare.Export(source);

        Assert.DoesNotContain(Profile.Replace("\\", "\\\\"), json);
        Assert.Contains("%USERPROFILE%", json);
        Assert.Equal(path, PresetShare.Parse(json).Items[0].Target);
    }

    [Fact]
    public void User_profile_is_replaced_anywhere_in_the_arguments_but_not_inside_other_names()
    {
        var source = Env();
        source.Items[0].Args = $"\"{Profile}\\doc.txt\" --dir={Profile.ToUpperInvariant()} --url={Profile.Replace('\\', '/')}/a --other={Profile}x";

        using var document = JsonDocument.Parse(PresetShare.Export(source));

        Assert.Equal($"\"%USERPROFILE%\\doc.txt\" --dir=%USERPROFILE% --url=%USERPROFILE%/a --other={Profile}x",
            document.RootElement.GetProperty("items")[0].GetProperty("args").GetString());
    }

    [Fact]
    public void Taskbar_blobs_never_reach_the_file_and_the_program_still_opens()
    {
        var source = Env();
        source.Items =
        [
            new PinItem { Name = "Loja", AppId = "Pacote_abc!App", Favorites = "QkxPQjE=", Resolve = "QkxPQjI=" },
            new PinItem { Name = "Solto", AppId = Path.Combine(Profile, "app.exe"), Favorites = "QkxPQjE=", Resolve = "QkxPQjI=" }
        ];

        var json = PresetShare.Export(source);
        var copy = PresetShare.Parse(json);

        Assert.DoesNotContain("QkxPQj", json);
        Assert.DoesNotContain(Profile.Replace("\\", "\\\\"), json);
        Assert.Equal(@"shell:AppsFolder\Pacote_abc!App", copy.Items[0].Args);
        Assert.True(copy.Items[0].IsLauncher);
        Assert.Equal(Path.Combine(Profile, "app.exe"), copy.Items[1].Target);
    }

    [Fact]
    public void File_cannot_make_an_item_open_something_the_confirmation_does_not_show()
    {
        var copy = PresetShare.Parse("{\"windock\":1,\"items\":[{\"name\":\"Bloco\",\"target\":\"C:\\\\notepad.exe\"," +
            "\"appId\":\"C:\\\\outro.exe\",\"favorites\":\"QQ==\",\"resolve\":\"QQ==\"}]}");

        var item = Assert.Single(copy.Items);
        Assert.False(item.IsRaw);
        Assert.False(item.IsLauncher);
        Assert.Null(item.Favorites);
        Assert.Null(item.Resolve);
    }

    [Fact]
    public void Programs_that_do_not_exist_here_are_kept()
    {
        var source = Env();
        source.Items[0].Target = "C:\\nao-existe-aqui\\x.exe";

        var copy = PresetShare.Parse(PresetShare.Export(source));

        Assert.Equal("C:\\nao-existe-aqui\\x.exe", Assert.Single(copy.Items).Target);
    }

    [Theory]
    [InlineData("não é json")]
    [InlineData("[1, 2]")]
    [InlineData("{\"name\": \"sem versão\"}")]
    public void Files_that_are_not_environments_are_refused(string text)
    {
        Loc.Instance.Set(Loc.English);

        var error = Assert.Throws<InvalidDataException>(() => PresetShare.Parse(text));

        Assert.Equal(Loc.T("importNotEnv"), error.Message);
    }

    [Fact]
    public void Environment_from_a_newer_version_is_refused()
    {
        Loc.Instance.Set(Loc.English);

        var error = Assert.Throws<InvalidDataException>(() => PresetShare.Parse("{\"windock\": 2}"));

        Assert.Equal(Loc.T("importNewer"), error.Message);
    }

    [Fact]
    public void Too_many_programs_or_widgets_are_refused()
    {
        Loc.Instance.Set(Loc.English);
        var items = string.Join(",", Enumerable.Repeat("{\"name\":\"a\",\"target\":\"b\"}", PresetShare.MaxItems + 1));
        var widgets = string.Join(",", Enumerable.Repeat("{\"kind\":\"clock\"}", PresetShare.MaxWidgets + 1));

        Assert.Equal(Loc.T("importTooLarge"), Assert.Throws<InvalidDataException>(() => PresetShare.Parse($"{{\"windock\":1,\"items\":[{items}]}}")).Message);
        Assert.Equal(Loc.T("importTooLarge"), Assert.Throws<InvalidDataException>(() => PresetShare.Parse($"{{\"windock\":1,\"widgets\":[{widgets}]}}")).Message);
    }

    [Fact]
    public void File_over_one_megabyte_is_refused_before_reading()
    {
        Loc.Instance.Set(Loc.English);
        var path = Path.Combine(Path.GetTempPath(), "windock-share-" + Guid.NewGuid().ToString("N") + ".windock.json");
        File.WriteAllText(path, new string(' ', (int)PresetShare.MaxBytes + 1));
        try
        {
            Assert.Equal(Loc.T("importTooLarge"), Assert.Throws<InvalidDataException>(() => PresetShare.Load(path)).Message);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Unknown_widget_kinds_are_ignored_and_repeated_ones_kept_once()
    {
        var copy = PresetShare.Parse("{\"windock\":1,\"widgets\":[{\"kind\":\"futuro\"},{\"kind\":\"clock\"},{\"kind\":\"clock\",\"size\":\"wide\"}]}");

        var widget = Assert.Single(copy.Widgets!);
        Assert.Equal(WidgetSpec.Clock, widget.Kind);
        Assert.Null(widget.Size);
    }

    [Fact]
    public void Null_and_out_of_range_fields_are_cleaned_on_parse()
    {
        Loc.Instance.Set(Loc.English);

        var copy = PresetShare.Parse("{\"windock\":1,\"name\":null,\"glyph\":null,\"accent\":\"roxo\"," +
            "\"items\":[{\"name\":null,\"target\":null},null]," +
            "\"widgets\":[{\"kind\":\"pomodoro\",\"minutes\":999,\"options\":{\"rounds\":99,\"nada\":3}},null]}");

        Assert.Equal(Loc.T("importedName"), copy.Name);
        Assert.Equal("●", copy.Glyph);
        Assert.Equal("#FFB547", copy.Accent);
        var item = Assert.Single(copy.Items);
        Assert.Equal("", item.Name);
        Assert.Equal("", item.Target);
        var pomodoro = Assert.Single(copy.Widgets!);
        Assert.Equal(180, pomodoro.Minutes);
        Assert.Equal(12, pomodoro.Get("rounds", 4));
        Assert.False(pomodoro.Options!.ContainsKey("nada"));
    }

    [Fact]
    public void Import_creates_a_new_environment_without_schedule_or_activating_it()
    {
        Loc.Instance.Set(Loc.English);
        var store = Store();
        var existing = new Preset { Id = "exist-" + Guid.NewGuid().ToString("N"), Name = "Trabalho", FilePath = store.NewPath("exist") };
        store.Save(existing);
        var vm = Vm(store, existing);
        vm.Settings.ActiveId = existing.Id;
        var json = PresetShare.Export(Env());
        var path = WriteTemp(json);
        vm.PickOpenPath = () => path;
        vm.ConfirmImport = _ => true;

        vm.ImportCommand.Execute(null);
        File.Delete(path);

        Assert.Equal(2, vm.Presets.Count);
        var imported = vm.Presets[1].Model;
        Assert.Equal($"Trabalho {Loc.T("copySuffix")}", imported.Name);
        Assert.Empty(imported.Schedule);
        Assert.NotEqual(existing.Id, imported.Id);
        Assert.Equal(existing.Id, vm.Settings.ActiveId);
        Assert.False(vm.Presets[1].IsActive);
        Assert.Equal(Loc.T("importedMissingOne"), vm.Status);
    }

    [Fact]
    public void Refusing_the_confirmation_creates_nothing()
    {
        Loc.Instance.Set(Loc.English);
        var store = Store();
        var vm = Vm(store);
        var path = WriteTemp(PresetShare.Export(Env()));
        var before = Directory.GetFiles(store.Dir, "*.json").Length;
        vm.PickOpenPath = () => path;
        vm.ConfirmImport = _ => false;

        vm.ImportCommand.Execute(null);
        File.Delete(path);

        Assert.Empty(vm.Presets);
        Assert.Equal(before, Directory.GetFiles(store.Dir, "*.json").Length);
    }

    [Fact]
    public void Broken_file_shows_the_error_and_creates_nothing()
    {
        Loc.Instance.Set(Loc.English);
        var store = Store();
        var vm = Vm(store);
        var messages = new List<string>();
        vm.Notice += messages.Add;
        var path = WriteTemp("{ quebrado");
        vm.PickOpenPath = () => path;
        var confirmed = false;
        vm.ConfirmImport = _ => confirmed = true;

        vm.ImportCommand.Execute(null);
        File.Delete(path);

        Assert.False(confirmed);
        Assert.Empty(vm.Presets);
        Assert.Equal([Loc.T("importNotEnv")], messages);
    }

    [Fact]
    public void Export_writes_the_file_with_the_format_version()
    {
        Loc.Instance.Set(Loc.English);
        var store = Store();
        var source = Env(new WidgetSpec { Kind = WidgetSpec.Note, Text = Secret });
        var vm = Vm(store, source);
        var path = Path.Combine(Path.GetTempPath(), "windock-export-" + Guid.NewGuid().ToString("N") + ".windock.json");
        string? suggested = null;
        vm.PickSavePath = name => { suggested = name; return path; };

        vm.ExportCommand.Execute(vm.Presets[0]);

        try
        {
            Assert.Equal("Trabalho.windock.json", suggested);
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(1, document.RootElement.GetProperty("windock").GetInt32());
            Assert.DoesNotContain(Secret, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    static string WriteTemp(string text)
    {
        var path = Path.Combine(Path.GetTempPath(), "windock-share-" + Guid.NewGuid().ToString("N") + ".windock.json");
        File.WriteAllText(path, text);
        return path;
    }

    [Theory]
    [InlineData(@"\\\\server\\share\\a.ico", false)]
    [InlineData("//server/share/a.ico", false)]
    [InlineData(@"C:\\Icons\\a.ico", true)]
    public void Icon_from_the_network_is_not_imported(string icon, bool kept)
    {
        var text = "{\"windock\":1,\"items\":[{\"name\":\"A\",\"target\":\"C:\\\\a.exe\",\"icon\":\"" + icon + "\"}]}";
        Assert.Equal(kept, PresetShare.Parse(text).Items[0].Icon is not null);
    }
}
