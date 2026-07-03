using BlipMe.Shared;
using Xunit;

namespace BlipMe.Shared.Tests;

public class StatusContractTests
{
    [Theory]
    [InlineData("busy", ClaudeState.Busy)]
    [InlineData("BUSY", ClaudeState.Busy)]
    [InlineData("  waiting  ", ClaudeState.Waiting)]
    [InlineData("done", ClaudeState.Done)]
    public void TryParseState_parses_known_payloads(string raw, ClaudeState expected)
    {
        Assert.True(StatusEvent.TryParseState(raw, out var state));
        Assert.Equal(expected, state);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("thinking")]
    public void TryParseState_rejects_unknown_payloads(string? raw)
    {
        Assert.False(StatusEvent.TryParseState(raw, out _));
    }

    [Fact]
    public void Json_round_trips_all_fields()
    {
        var original = new StatusEvent(ClaudeState.Waiting, "MyProject",
            new DateTimeOffset(2026, 7, 3, 12, 0, 0, TimeSpan.Zero));

        var restored = StatusEvent.FromJson(original.ToJson());

        Assert.NotNull(restored);
        Assert.Equal(original.State, restored!.State);
        Assert.Equal(original.Project, restored.Project);
        Assert.Equal(original.TimestampUtc, restored.TimestampUtc);
    }

    [Fact]
    public void Json_serializes_state_as_camelcase_string()
    {
        var json = new StatusEvent(ClaudeState.Done).ToJson();
        Assert.Contains("\"state\":\"done\"", json);
    }

    [Fact]
    public void FromJson_returns_null_on_garbage()
    {
        Assert.Null(StatusEvent.FromJson("not json at all"));
    }
}
