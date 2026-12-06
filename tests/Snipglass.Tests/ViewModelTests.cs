using Snipglass.Resources;
using Snipglass.ViewModels;

namespace Snipglass.Tests;

[Collection("Localization")]
public class ViewModelTests
{
    [Fact]
    public void ResultViewModel_copy_shortcut_hint_tracks_enter_copies()
    {
        var vm = new ResultViewModel { EnterCopies = true };
        Assert.Equal(Strings.Result_CopyShortcutEnter, vm.CopyShortcutHint);

        vm.EnterCopies = false;
        Assert.Equal(Strings.Result_CopyShortcutCtrlEnter, vm.CopyShortcutHint);
    }

    [Fact]
    public void ResultViewModel_merge_lines_tooltip_tracks_state()
    {
        var vm = new ResultViewModel { MergeLines = false };
        Assert.Equal(Strings.Result_MergeLinesInactive, vm.MergeLinesToolTip);

        vm.MergeLines = true;
        Assert.Equal(Strings.Result_MergeLinesActive, vm.MergeLinesToolTip);
    }

    [Fact]
    public void ResultViewModel_state_booleans_match_current_state()
    {
        var vm = new ResultViewModel();
        Assert.True(vm.IsLoading);
        Assert.False(vm.HasText);
        Assert.False(vm.IsNotFound);
        Assert.False(vm.IsError);

        vm.State = ResultState.Text;
        Assert.False(vm.IsLoading);
        Assert.True(vm.HasText);

        vm.State = ResultState.NotFound;
        Assert.True(vm.IsNotFound);
        Assert.False(vm.HasText);

        vm.State = ResultState.Error;
        Assert.True(vm.IsError);
        Assert.False(vm.IsNotFound);
    }

    [Fact]
    public void ResultViewModel_language_tooltip_tracks_availability()
    {
        var vm = new ResultViewModel { CanChangeLanguage = true };
        Assert.Equal(Strings.Result_Language, vm.LanguageToolTip);

        vm.CanChangeLanguage = false;
        Assert.Equal(Strings.Result_LanguageUnavailable, vm.LanguageToolTip);
    }
}
