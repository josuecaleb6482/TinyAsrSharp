namespace TinyAsrSharp.Browser.Tests;

/// <summary>What needs a page, or a browser, of its own.</summary>
public class PageTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public async Task Microphone_gives_text_while_speaking(int threads)
    {
        Paths.Require();
        await using var site = await TestSite.StartAsync();
        await using var browser = await TestBrowser.OpenAsync(site, microphone: Path.Combine(Paths.Recordings, "es.wav"));
        Assert.Contains($"threads={threads} ", await browser.RunAsync("Load", threads), StringComparison.Ordinal);

        await browser.RunAsync<object?>("StartMicrophone");
        var live = "";
        for (var i = 0; i < 100 && !live.Contains("buenos", StringComparison.OrdinalIgnoreCase); i++)
        {
            await Task.Delay(200, TestContext.Current.CancellationToken);
            live = await browser.RunAsync("LiveText");
        }

        var result = (await browser.RunAsync("StopMicrophone")).Split('|');

        Assert.Contains("buenos", live, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("es", result[0]);
        Assert.Contains("buenos", result[1], StringComparison.OrdinalIgnoreCase);
        Assert.Empty(browser.Errors);
    }

    [Fact]
    public async Task Live_audio_gives_partial_and_final_words()
    {
        Paths.Require();
        await using var site = await TestSite.StartAsync();
        await using var browser = await TestBrowser.OpenAsync(site);
        await browser.RunAsync("Load", 4);

        var result = (await browser.RunAsync("Live")).Split('|');

        Assert.Equal("es", result[0]);
        Assert.Contains("reconocimiento de voz", result[1], StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual("0", result[2]);
        Assert.StartsWith("InvalidOperationException", result[3], StringComparison.Ordinal); // it was finished
    }

    [Fact]
    public async Task Models_are_downloaded_once()
    {
        Paths.Require();
        await using var site = await TestSite.StartAsync();
        await using var browser = await TestBrowser.OpenAsync(site);

        Assert.False(await browser.RunAsync<bool>("IsCached"));
        await browser.RunAsync("Load", 1);
        Assert.Equal(4, site.ModelRequests.Count);

        await browser.ReloadAsync();
        Assert.True(await browser.RunAsync<bool>("IsCached"));
        await browser.RunAsync("Load", 1);
        Assert.Equal(4, site.ModelRequests.Count);
    }

    [Fact]
    public async Task Page_that_is_not_isolated_uses_one_thread()
    {
        Paths.Require();
        await using var site = await TestSite.StartAsync(isolated: false);
        await using var browser = await TestBrowser.OpenAsync(site);

        Assert.Contains("threads=1 ", await browser.RunAsync("Load", 4), StringComparison.Ordinal);
        Assert.Contains("reconocimiento de voz", await browser.RunAsync("Transcribe", "es.wav", null, null, 4), StringComparison.Ordinal);
    }

    /// <summary>Edge turns the compiler off on sites under its enhanced security.</summary>
    [Fact]
    public async Task Browser_without_compiler_is_noticed()
    {
        Paths.Require();
        await using var site = await TestSite.StartAsync();
        await using var browser = await TestBrowser.OpenAsync(site, arguments: "--js-flags=--jitless --wasm-jitless");

        Assert.Contains("interpreted=True", await browser.RunAsync("Load", 4), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Disposed_engine_stops()
    {
        Paths.Require();
        await using var site = await TestSite.StartAsync();
        await using var browser = await TestBrowser.OpenAsync(site);
        await browser.RunAsync("Load", 2);

        var errors = (await browser.RunAsync("DisposeWhileBusy")).Split('|');

        Assert.StartsWith("TinyAsrException", errors[0], StringComparison.Ordinal);
        Assert.StartsWith("ObjectDisposedException", errors[1], StringComparison.Ordinal);
    }
}
