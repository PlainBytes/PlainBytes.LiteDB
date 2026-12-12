using System.Text;

namespace PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;

/// <summary>
/// What a rebuild changes. By default it keeps the password and the collation, and adds an error
/// report to the rebuilt file if the engine finds damaged data.
/// </summary>
public sealed record RebuildRequest
{
    /// <summary>A rebuild that keeps the password and the collation.</summary>
    public static RebuildRequest Keep { get; } = new();

    /// <summary>Whether the rebuilt file keeps the current password, or stays unencrypted. Default true.</summary>
    public bool KeepPassword { get; init; } = true;

    /// <summary>
    /// The password of the rebuilt file when <see cref="KeepPassword"/> is false. Null or empty
    /// removes the encryption. Never store it.
    /// </summary>
    public string? NewPassword { get; init; }

    /// <summary>The collation of the rebuilt file, such as <c>en-US/IgnoreCase</c>. Null keeps the current one.</summary>
    public string? Collation { get; init; }

    /// <summary>Whether the engine writes what it could not read to a <c>_rebuild_errors</c> collection. Default true.</summary>
    public bool IncludeErrorReport { get; init; } = true;

    /// <summary>A rebuild that sets a new password, encrypting the file if it was not.</summary>
    public static RebuildRequest WithPassword(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        return new RebuildRequest { KeepPassword = false, NewPassword = password };
    }

    /// <summary>A rebuild that removes the encryption.</summary>
    public static RebuildRequest WithoutPassword() => new() { KeepPassword = false };

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"KeepPassword = {KeepPassword}, NewPassword = {(string.IsNullOrEmpty(NewPassword) ? "" : "***")}, ");
        builder.Append($"Collation = {Collation}, IncludeErrorReport = {IncludeErrorReport}");
        return true;
    }
}
