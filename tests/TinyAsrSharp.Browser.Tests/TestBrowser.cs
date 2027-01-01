using Microsoft.Playwright;

namespace TinyAsrSharp.Browser.Tests;

/// <summary>
/// A browser with the test application open. It is Edge, unless TINYASR_BROWSER has another channel of Playwright (such as
/// <c>chrome</c>) or the path of a browser.
/// </summary>
internal sealed class TestBrowser : IAsyncDisposable
{
    private readonly IPlaywright _playwright;
    private readonly IBrowser _browser;
    private readonly IPage _page;

    private TestBrowser(IPlaywright playwright, IBrowser browser, IPage page) =>
        (_playwright, _browser, _page) = (playwright, browser, page);

    /// <summary>What went wrong in the page without the test asking for it.</summary>
    public List<string> Errors { get; } = [];

    public static async Task<TestBrowser> OpenAsync(TestSite site, string? microphone = null, params string[] arguments)
    {
        var playwright = await Playwright.CreateAsync();
        var browserName = Environment.GetEnvironmentVariable("TINYASR_BROWSER") is { Length: > 0 } name ? name : "msedge";
        var isPath = Path.IsPathRooted(browserName);
        if (microphone is not null)
        {
            arguments =
            [
                .. arguments, "--use-fake-ui-for-media-stream", "--use-fake-device-for-media-stream",
                $"--use-file-for-fake-audio-capture={microphone}",
            ];
        }

        var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Channel = isPath ? null : browserName,
            ExecutablePath = isPath ? browserName : null,
            Args = arguments,
        });
        var page = await browser.NewPageAsync();
        var result = new TestBrowser(playwright, browser, page);
        page.PageError += (_, error) => result.Errors.Add(error);
        await page.GotoAsync(site.Address);
        await result.WaitForAppAsync();
        return result;
    }

    public async Task ReloadAsync()
    {
        await _page.ReloadAsync();
        await WaitForAppAsync();
    }

    /// <summary>Runs a method of <c>Scenarios</c>.</summary>
    public async Task<T> RunAsync<T>(string scenario, params object?[] arguments) =>
        await _page.EvaluateAsync<T>(
            "([name, args]) => DotNet.invokeMethodAsync('BrowserTestApp', name, ...args)", new object[] { scenario, arguments });

    public Task<string> RunAsync(string scenario, params object?[] arguments) => RunAsync<string>(scenario, arguments);

    public async ValueTask DisposeAsync()
    {
        await _browser.DisposeAsync();
        _playwright.Dispose();
    }

    /// <summary>The application marks the page once its methods can be called.</summary>
    private async Task WaitForAppAsync() =>
        await _page.WaitForSelectorAsync("body[data-ready]", new PageWaitForSelectorOptions { State = WaitForSelectorState.Attached });
}
