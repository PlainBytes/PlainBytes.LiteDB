using System;
using System.Collections.Generic;
using System.Linq;

namespace PlainBytes.LiteDB.Parity.Tests.Infrastructure;

/// <summary>
/// Intentional, documented behavior differences between upstream LiteDB 5.0.21 and PlainBytes.LiteDB.
/// A parity check whose key matches an entry is allowed to differ. Entries with <see cref="Divergence.MustDiffer"/>
/// fail when the outputs become identical, so that stale entries are removed.
///
/// Keys are matched exactly, or as prefix when the entry key ends with '*'.
/// Every entry must state why the difference is intended (bug fix, feature, ...) and reference the commit/issue.
/// </summary>
public static class KnownDivergences
{
    public sealed record Divergence(string Key, string Reason, bool MustDiffer = true);

    private static readonly Divergence[] Entries =
    {
        // b167504b "Added modulo operator to BsonValue": upstream throws InvalidCastException for Int64 % Int32,
        // PlainBytes.LiteDB evaluates it (result is a Double)
        new("expr-eval/big % 7", "Int64 modulo supported (b167504b)"),
        new("expr-eval-ordinal/big % 7", "Int64 modulo supported (b167504b)"),
        new("expr-eval-de/big % 7", "Int64 modulo supported (b167504b)"),

        // ENSURE(cond, format, args) threw the unformatted format string ("Detected loop in FindAll({0})");
        // PlainBytes.LiteDB throws the formatted message. Same exception type and error code.
        new("legacy/Issue2417_MyData.db", "ENSURE throws the formatted message (corrupted file error text)"),
    };

    public static Divergence Find(string key) =>
        Entries.FirstOrDefault(x => x.Key == key) ??
        Entries.Where(x => x.Key.EndsWith("*", StringComparison.Ordinal))
            .OrderByDescending(x => x.Key.Length)
            .FirstOrDefault(x => key.StartsWith(x.Key.Substring(0, x.Key.Length - 1), StringComparison.Ordinal));

    public static IReadOnlyList<Divergence> All => Entries;
}
