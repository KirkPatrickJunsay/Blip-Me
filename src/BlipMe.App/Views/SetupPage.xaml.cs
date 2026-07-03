using BlipMe.App.ViewModels;

namespace BlipMe.App.Views;

public partial class SetupPage : ContentPage
{
    public SetupPage(SetupViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    private async void OnShowGuideClicked(object? sender, EventArgs e)
    {
        try { await Navigation.PushModalAsync(new OnboardingPage()); }
        catch { /* ignore */ }
    }
}
