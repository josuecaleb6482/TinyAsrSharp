using System.Text.Json;

namespace TinyAsrSharp.Browser;

/// <summary>Reads the JSON of the C API. The same as <c>EventParser</c> of TinyAsrSharp, which is internal there.</summary>
internal static class EventReader
{
    public static List<TranscriptionUpdate> ReadEvents(JsonElement events)
    {
        var updates = new List<TranscriptionUpdate>();
        foreach (var item in events.EnumerateArray())
        {
            TranscriptionUpdate? update = item.GetProperty("type").GetString() switch
            {
                "commit" => new TranscriptionCommitted { Words = ReadWords(item.GetProperty("words")) },
                "replace" => new TranscriptionReplaced { Words = ReadWords(item.GetProperty("words")) },
                "partial" => new TranscriptionPartial
                {
                    Words = ReadWords(item.GetProperty("open")),
                    TentativeWords = ReadWords(item.GetProperty("tail")),
                },
                "eou" => new EndOfTurnEstimated
                {
                    Position = TimeSpan.FromSeconds(item.GetProperty("at").GetDouble()),
                    Probability = item.GetProperty("p").GetSingle(),
                },
                _ => null, // an event of a later version
            };
            if (update is not null)
            {
                updates.Add(update);
            }
        }

        return updates;
    }

    public static List<TranscribedWord> ReadWords(JsonElement words) =>
        [.. words.EnumerateArray().Select(item => new TranscribedWord
        {
            Text = item.GetProperty("text").GetString() ?? string.Empty,
            Start = TimeSpan.FromSeconds(item.GetProperty("start").GetDouble()),
            End = TimeSpan.FromSeconds(item.GetProperty("end").GetDouble()),
            IsJoinedToPrevious = item.TryGetProperty("join", out var join) && join.GetBoolean(),
        })];
}
