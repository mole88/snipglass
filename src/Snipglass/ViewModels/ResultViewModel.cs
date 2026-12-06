using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using Snipglass.Models;
using Snipglass.Resources;

namespace Snipglass.ViewModels;

public enum ResultState
{
    Loading,
    Text,
    NotFound,
    Error
}

public partial class ResultViewModel : ObservableObject
{
    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private ResultState _state = ResultState.Loading;

    [ObservableProperty]
    private bool _mergeLines;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private bool _enterCopies = true;

    [ObservableProperty]
    private bool _canChangeLanguage = true;

    public OcrOutcome? Outcome { get; set; }

    public BitmapSource? Fragment { get; set; }

    public string? SelectedLanguageTag { get; set; }

    public bool HasText => State == ResultState.Text;

    public bool IsNotFound => State == ResultState.NotFound;

    public bool IsError => State == ResultState.Error;

    public bool IsLoading => State == ResultState.Loading;

    public string CopyShortcutHint => EnterCopies
        ? Strings.Result_CopyShortcutEnter
        : Strings.Result_CopyShortcutCtrlEnter;

    public string CopyToolTip => $"{Strings.Result_Copy} · {CopyShortcutHint}";

    public string MergeLinesToolTip => MergeLines
        ? Strings.Result_MergeLinesActive
        : Strings.Result_MergeLinesInactive;

    public string LanguageToolTip => CanChangeLanguage
        ? Strings.Result_Language
        : Strings.Result_LanguageUnavailable;

    partial void OnStateChanged(ResultState value)
    {
        OnPropertyChanged(nameof(HasText));
        OnPropertyChanged(nameof(IsNotFound));
        OnPropertyChanged(nameof(IsError));
        OnPropertyChanged(nameof(IsLoading));
    }

    partial void OnEnterCopiesChanged(bool value)
    {
        OnPropertyChanged(nameof(CopyShortcutHint));
        OnPropertyChanged(nameof(CopyToolTip));
    }

    partial void OnMergeLinesChanged(bool value) =>
        OnPropertyChanged(nameof(MergeLinesToolTip));

    partial void OnCanChangeLanguageChanged(bool value) =>
        OnPropertyChanged(nameof(LanguageToolTip));
}
