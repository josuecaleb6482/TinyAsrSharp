namespace TinyAsrSharp;

/// <summary>The loaded model does not have the requested language.</summary>
public sealed class TinyAsrLanguageNotSupportedException : TinyAsrException
{
    /// <summary>Initializes a new instance of the <see cref="TinyAsrLanguageNotSupportedException"/> class.</summary>
    /// <param name="language">The language that was requested.</param>
    /// <param name="supportedLanguages">The languages that the model has.</param>
    public TinyAsrLanguageNotSupportedException(string language, IReadOnlyList<string> supportedLanguages)
        : base($"The model does not have the language '{language}'. It has: {string.Join(", ", supportedLanguages)}.")
    {
        Language = language;
        SupportedLanguages = supportedLanguages;
    }

    /// <summary>Gets the language that was requested.</summary>
    public string Language { get; }

    /// <summary>Gets the languages that the model has.</summary>
    public IReadOnlyList<string> SupportedLanguages { get; }
}
