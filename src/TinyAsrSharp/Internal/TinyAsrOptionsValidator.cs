using Microsoft.Extensions.Options;

namespace TinyAsrSharp.Internal;

internal sealed class TinyAsrOptionsValidator : IValidateOptions<TinyAsrOptions>
{
    public ValidateOptionsResult Validate(string? name, TinyAsrOptions options)
    {
        var errors = options.Validate();
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
