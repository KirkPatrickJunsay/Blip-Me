using System.Collections.ObjectModel;
using Microsoft.Maui.Storage;

namespace BlipMe.App.Views;

public sealed record OnboardingSlide(string Emoji, string Title, string Body);

public partial class OnboardingPage : ContentPage
{
    public const string SeenKey = "onboarding_seen";

    private readonly ObservableCollection<OnboardingSlide> _slides = new()
    {
        new("🚀", "Blip Me",
            "Get a heads-up on your phone the moment Claude finishes a task — or needs you — even with the screen off."),
        new("🔵🟠🟢", "Three signals",
            "Working means a task is running. Needs you means Claude is waiting for input. Done means it finished. The Home screen shows the current state and notifies you on every change."),
        new("🖥️", "Connect your computer",
            "On the machine running Claude, start an MQTT broker and add the status hooks (see the project README's hooks snippet). Then open the Connection tab and set that machine's IP address."),
        new("🔔", "Stay reliable",
            "Allow notifications when prompted. Under Notifications → Reliability, tap “Allow background activity” so alerts still arrive when the screen is off."),
        new("✅", "You're all set",
            "Trigger a task and watch the Home screen. You can choose which states notify you under the Notifications tab.")
    };

    public OnboardingPage()
    {
        InitializeComponent();
        Carousel.ItemsSource = _slides;
    }

    private void OnPositionChanged(object? sender, PositionChangedEventArgs e)
    {
        bool last = e.CurrentPosition == _slides.Count - 1;
        NextButton.Text = last ? "Get started" : "Next";
        SkipButton.IsVisible = !last;
    }

    private async void OnNextClicked(object? sender, EventArgs e)
    {
        if (Carousel.Position < _slides.Count - 1)
            Carousel.Position++;
        else
            await FinishAsync();
    }

    private async void OnFinishClicked(object? sender, EventArgs e) => await FinishAsync();

    private async Task FinishAsync()
    {
        Preferences.Set(SeenKey, true);
        try { await Navigation.PopModalAsync(); } catch { /* not modal */ }
    }
}
