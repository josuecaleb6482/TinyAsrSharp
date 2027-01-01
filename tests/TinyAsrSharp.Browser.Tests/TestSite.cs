using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

namespace TinyAsrSharp.Browser.Tests;

/// <summary>Serves the published test application, the models and the recordings.</summary>
internal sealed class TestSite : IAsyncDisposable
{
    private readonly WebApplication _server;
    private readonly ConcurrentQueue<string> _models = [];

    private TestSite(bool isolated)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = typeof(TestSite).Assembly.GetName().Name });
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        _server = builder.Build();
        _server.Use(async (context, next) =>
        {
            if (isolated)
            {
                context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
                context.Response.Headers["Cross-Origin-Embedder-Policy"] = "require-corp";
            }

            if (context.Request.Path.StartsWithSegments("/models", out var model))
            {
                _models.Enqueue(model.Value!);
            }

            await next();
        });
        _server.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new PhysicalFileProvider(Paths.App) });
        Serve(Paths.App, "");
        Serve(Paths.Models, "/models");
        Serve(Paths.Recordings, "/assets");

        void Serve(string folder, string path) => _server.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(folder),
            RequestPath = path,
            ServeUnknownFileTypes = true,
            ContentTypeProvider = new FileExtensionContentTypeProvider { Mappings = { [".wasm"] = "application/wasm" } },
        });
    }

    public string Address => _server.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
        .Features.Get<IServerAddressesFeature>()!.Addresses.First();

    /// <summary>The models that the browser has asked for.</summary>
    public IReadOnlyCollection<string> ModelRequests => _models;

    /// <param name="isolated">Whether to send the headers that threads need.</param>
    public static async Task<TestSite> StartAsync(bool isolated = true)
    {
        var site = new TestSite(isolated);
        await site._server.StartAsync();
        return site;
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}
