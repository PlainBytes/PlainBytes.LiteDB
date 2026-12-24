namespace PlainBytes.LiteDB.Studio.Services;

/// <summary>Why a form was refused or failed, in words.</summary>
/// <param name="Message">The words to show.</param>
/// <param name="Input">The view model's property the error is about, or null when it is about the whole form.</param>
public sealed record FormError(string Message, string? Input = null);

/// <summary>Picks the error to show at an input.</summary>
public static class FormErrorExtensions
{
    /// <summary>The words of the error when it is about the input, or null. A null input asks for one about the whole form.</summary>
    public static string? At(this FormError? error, string? input) => error is not null && error.Input == input ? error.Message : null;
}
