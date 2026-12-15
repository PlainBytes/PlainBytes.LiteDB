using System.Text;

namespace PlainBytes.LiteDB.Studio.Services;

/// <summary>
/// How to open a database file. Every option except <see cref="Password"/> is safe to store,
/// for example in the recent files list: store <see cref="WithoutPassword"/>.
/// </summary>
public sealed record ConnectionOptions(string Filename)
{
    /// <summary>The password of an encrypted file. Never store it.</summary>
    public string? Password { get; init; }

    public bool ReadOnly { get; init; }

    public ConnectionType Connection { get; init; } = ConnectionType.Direct;

    /// <summary>The collation for a new file, such as <c>en-US/IgnoreCase</c>. Null uses the default.</summary>
    public string? Collation { get; init; }

    public bool Upgrade { get; init; }

    /// <summary>The initial size in bytes for a new file. Zero leaves it unset.</summary>
    public long InitialSize { get; init; }

    public bool AutoRebuild { get; init; }

    public bool HasPassword => !string.IsNullOrEmpty(Password);

    /// <summary>The same options with the password removed.</summary>
    public ConnectionOptions WithoutPassword() => this with { Password = null };

    public ConnectionString ToConnectionString() => new()
    {
        Filename = Filename,
        Password = HasPassword ? Password : null,
        ReadOnly = ReadOnly,
        Connection = Connection,
        Collation = string.IsNullOrWhiteSpace(Collation) ? null : new Collation(Collation),
        Upgrade = Upgrade,
        InitialSize = InitialSize,
        AutoRebuild = AutoRebuild,
    };

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append($"Filename = {Filename}, Password = {(HasPassword ? "***" : "")}, ReadOnly = {ReadOnly}, ");
        builder.Append($"Connection = {Connection}, Collation = {Collation}, Upgrade = {Upgrade}, ");
        builder.Append($"InitialSize = {InitialSize}, AutoRebuild = {AutoRebuild}");
        return true;
    }
}
