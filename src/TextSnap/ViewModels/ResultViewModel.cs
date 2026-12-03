using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using TextSnap.Models;

namespace TextSnap.ViewModels;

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
    private bool _isBusy;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string _languageTag = string.Empty;

    [ObservableProperty]
    private bool _isCopied;

    [ObservableProperty]
    private bool _enterCopies = true;

    public OcrOutcome? Outcome { get; set; }

    public BitmapSource? Fragment { get; set; }

    public string? SelectedLanguageTag { get; set; }

    public string LanguageDisplay { get; set; } = string.Empty;

    public bool HasText => State == ResultState.Text;

    public bool IsNotFound => State == ResultState.NotFound;

    public bool IsError => State == ResultState.Error;

    public bool IsLoading => State == ResultState.Loading;

    partial void OnStateChanged(ResultState value)
    {
        OnPropertyChanged(nameof(HasText));
        OnPropertyChanged(nameof(IsNotFound));
        OnPropertyChanged(nameof(IsError));
        OnPropertyChanged(nameof(IsLoading));
    }
}
