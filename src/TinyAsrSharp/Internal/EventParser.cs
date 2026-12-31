using System.Text.Json;

namespace TinyAsrSharp.Internal;

/// <summary>Reads the JSON that the C API returns (documented in <c>tinyasr.h</c>).</summary>
internal static class EventParser
{
    public static List<TranscribedWord> ParseWords(ReadOnlySpan<byte> json)
    {
        using var document = Parse(json);
        return ReadWords(document.RootElement);
    }

    public static List<TranscriptionUpdate> ParseEvents(ReadOnlySpan<byte> json)
    {
        using var document = Parse(json);
        var updates = new List<TranscriptionUpdate>(document.RootElement.GetArrayLength());
        foreach (var item in document.RootElement.EnumerateArray())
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

    private static JsonDocument Parse(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json);
        return JsonDocument.ParseValue(ref reader);
    }

    private static List<TranscribedWord> ReadWords(JsonElement array)
    {
        var words = new List<TranscribedWord>(array.GetArrayLength());
        foreach (var item in array.EnumerateArray())
        {
            words.Add(new TranscribedWord
            {
                Text = item.GetProperty("text").GetString() ?? string.Empty,
                Start = TimeSpan.FromSeconds(item.GetProperty("start").GetDouble()),
                End = TimeSpan.FromSeconds(item.GetProperty("end").GetDouble()),
                IsJoinedToPrevious = item.TryGetProperty("join", out var join) && join.GetBoolean(),
            });
        }

        return words;
    }
}
