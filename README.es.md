# TinyAsrSharp

Reconocimiento de voz para .NET que se ejecuta en tu propio equipo, con [TinyASR](https://github.com/dkaraush/tinyasr).
Transcribe grabaciones y audio en vivo en 75 idiomas, con los tiempos de cada palabra. El audio nunca sale del dispositivo.

Es un envoltorio no oficial de la biblioteca original, que hace todo el reconocimiento. No está afiliado a TinyASR ni a su
autor.

[English](README.md)

## Instalación

```shell
dotnet add package TinyAsrSharp --prerelease
```

| Sistema | Arquitecturas | Notas |
| --- | --- | --- |
| Windows | x64, Arm64 | |
| Linux | x64, Arm64 | glibc 2.17 o posterior. Alpine (musl) aún no es compatible. |
| macOS | x64, Arm64 | |

Funciona en .NET 8 y posteriores. Microsoft [terminó el soporte](https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/)
de .NET 8 y 9 en noviembre de 2026, así que se recomienda .NET 10 o posterior.

Para Blazor WebAssembly, donde el reconocimiento se ejecuta en el navegador, usa
[TinyAsrSharp.Browser](src/TinyAsrSharp.Browser/README.md) (en inglés).

## Descargar los modelos

El paquete no incluye modelos, porque cada uno pesa unos 30 MiB y solo necesitas los de tus idiomas. Hacen falta dos archivos
del [repositorio de TinyASR](https://github.com/dkaraush/tinyasr/tree/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models):

- Un modelo de reconocimiento, como [`en-es-it-pt.tzf.gz`](https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/en-es-it-pt.tzf.gz) para inglés, español, italiano y portugués. Consulta la
  [lista de modelos](docs/models.md).
- [`silero_vad.onnx.gz`](https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/silero_vad.onnx.gz), que encuentra la voz en el audio.

Otros dos son opcionales: [`tinylid.bin.gz`](https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/tinylid.bin.gz) detecta el idioma y [`tinypar.tpar.gz`](https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/tinypar.tpar.gz) divide en párrafos los textos largos.

Guárdalos en una carpeta de tu aplicación, como `models`. No hace falta descomprimirlos.

## Transcribir una grabación

```csharp
using TinyAsrSharp;

await using var engine = await TinyAsrEngine.LoadAsync(new TinyAsrOptions
{
    ModelPath = "models/en-es-it-pt.tzf.gz",
    VadModelPath = "models/silero_vad.onnx.gz",
    DefaultLanguage = "es",
});

var result = await engine.TranscribeWavFileAsync("reunion.wav");
Console.WriteLine(result.Text);
```

Carga el motor una sola vez y compártelo: se puede usar desde varios hilos.

El motor recibe audio mono a 16 kHz, en muestras `float` de -1 a 1. `TinyAsrAudio` convierte archivos WAV de cualquier
frecuencia y PCM de 16 bits. Para otros formatos, como MP3, decodifica antes el audio con una biblioteca como NAudio o FFmpeg.

## Transcribir el micrófono

```csharp
await using var session = engine.CreateStreamingSession(new StreamingOptions { Language = "es" });
var updates = await session.PushAsync(samples); // cada bloque de audio, según llega
var last = await session.FinishAsync(); // al terminar, los últimos textos
```

Las dos llamadas devuelven los textos parciales, que aún pueden cambiar, y los finales. El [README en
inglés](README.md#transcribe-live-audio) explica cada aviso. El [ejemplo del micrófono](samples/Microphone) está completo y
funciona en Windows:

```shell
dotnet run eng/download-models.cs
dotnet run --project samples/Microphone -- models es
```

## Inyección de dependencias

```csharp
builder.Services.Configure<TinyAsrOptions>(builder.Configuration.GetSection("TinyAsr"));
builder.Services.AddTinyAsr();
```

Después, pide `ITinyAsrEngine` en tus constructores.

El [README en inglés](README.md) explica además el audio en vivo, la detección del idioma, todos los ajustes, los errores y las
limitaciones.

## Licencia

[Apache License 2.0](LICENSE), la misma que TinyASR. Consulta también los [avisos de terceros](THIRD-PARTY-NOTICES.md).
