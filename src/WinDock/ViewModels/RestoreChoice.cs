using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using WinDock.Services;

namespace WinDock.ViewModels;

public sealed partial class RestoreChoice(string day, int environments) : ObservableObject
{
    public string Day { get; } = day;
    public string Title => DateTime.ParseExact(Day, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("d", Loc.Instance.Culture);
    public string Text => $"{Title}  ·  {(environments == 1 ? Loc.T("copyCountOne") : Loc.F("copyCountMany", environments))}";
    public string Hint => Loc.F("restoreNamed", Title);
    public string ButtonText => Armed ? Loc.T("copyConfirm") : Loc.T("restoreCopy");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonText))]
    bool armed;
}
