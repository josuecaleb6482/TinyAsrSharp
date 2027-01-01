using BrowserTestApp;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
var host = builder.Build();
var js = host.Services.GetRequiredService<IJSRuntime>();
Scenarios.Start(js, new Uri(builder.HostEnvironment.BaseAddress));
await js.InvokeVoidAsync("document.body.setAttribute", "data-ready", "");
await host.RunAsync();
