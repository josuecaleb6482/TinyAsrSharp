// Transcribes a recording with the package, as an application that installs it would.
using Microsoft.Extensions.DependencyInjection;
using TinyAsrSharp;

await using var services = new ServiceCollection()
    .AddTinyAsr(options =>
    {
        options.ModelPath = Path.Combine(args[0], "en-es-it-pt.tzf.gz");
        options.VadModelPath = Path.Combine(args[0], "silero_vad.onnx.gz");
        options.DefaultLanguage = "es";
    })
    .BuildServiceProvider();

var result = await services.GetRequiredService<ITinyAsrEngine>().TranscribeWavFileAsync(args[1]);
Console.WriteLine(result.Text);
return result.Text.Contains("reconocimiento de voz", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
