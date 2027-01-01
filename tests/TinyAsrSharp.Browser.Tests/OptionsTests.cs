namespace TinyAsrSharp.Browser.Tests;

public class OptionsTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Thread_count_must_be_positive(int count) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new BrowserTinyAsrOptions { ModelUrl = "a", VadModelUrl = "b", ThreadCount = count });

    [Fact]
    public void Thread_count_is_up_to_the_engine_by_default() =>
        Assert.Null(new BrowserTinyAsrOptions { ModelUrl = "a", VadModelUrl = "b" }.ThreadCount);
}
