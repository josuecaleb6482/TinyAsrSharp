using TinyAsrSharp.Internal;

namespace TinyAsrSharp.Tests.Unit;

public class EventParserTests
{
    [Fact]
    public void Reads_every_documented_event_and_skips_unknown_ones()
    {
        var updates = EventParser.ParseEvents("""
            [{"type":"commit","words":[{"text":"Hola,","start":0.52,"end":0.90},{"text":"\u4f60","start":1.00,"end":1.24,"join":true}]},
             {"type":"partial","open":[{"text":"a","start":0.00,"end":0.10}],"tail":[{"text":"b","start":0.10,"end":0.20}]},
             {"type":"eou","at":3.10,"p":0.930},
             {"type":"from-the-future","x":1},
             {"type":"replace","words":[]}]
            """u8);

        Assert.Equal(4, updates.Count);
        var committed = Assert.IsType<TranscriptionCommitted>(updates[0]);
        Assert.Equal("Hola,你", committed.Text);
        Assert.Equal(TimeSpan.FromMilliseconds(520), committed.Words[0].Start);
        Assert.Equal("a b", Assert.IsType<TranscriptionPartial>(updates[1]).Text);
        var pause = Assert.IsType<EndOfTurnEstimated>(updates[2]);
        Assert.True(pause.IsEndOfTurn);
        Assert.Equal(TimeSpan.FromSeconds(3.1), pause.Position);
        Assert.Empty(Assert.IsType<TranscriptionReplaced>(updates[3]).Words);
    }

    [Fact]
    public void Line_breaks_are_part_of_the_text_but_not_of_the_times()
    {
        var segment = new TranscriptionSegment
        {
            Words =
            [
                new TranscribedWord { Text = "\n\n", IsJoinedToPrevious = true },
                new TranscribedWord { Text = "One.", Start = TimeSpan.FromSeconds(1), End = TimeSpan.FromSeconds(2), IsJoinedToPrevious = true },
                new TranscribedWord { Text = "\n", IsJoinedToPrevious = true },
                new TranscribedWord { Text = "Two.", Start = TimeSpan.FromSeconds(3), End = TimeSpan.FromSeconds(4), IsJoinedToPrevious = true },
            ],
        };
        Assert.Equal("One.\nTwo.", segment.Text);
        Assert.Equal(TimeSpan.FromSeconds(1), segment.Start);
        Assert.Equal(TimeSpan.FromSeconds(4), segment.End);
    }
}
