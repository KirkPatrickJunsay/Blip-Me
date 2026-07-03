using BlipMe.Shared;

namespace BlipMe.App.Services;

/// <summary>Plays per-state sound + haptic feedback (channels are silent; the app owns the feel).</summary>
public interface IFeedbackService
{
    void Play(ClaudeState state);
}

public sealed class NoopFeedbackService : IFeedbackService
{
    public void Play(ClaudeState state) { }
}
