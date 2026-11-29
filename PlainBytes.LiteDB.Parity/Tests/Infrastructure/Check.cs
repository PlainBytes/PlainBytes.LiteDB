using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using LiteDbParity.Current;
using LiteDbParity.Upstream;
using Xunit.Sdk;

namespace PlainBytes.LiteDB.Parity.Tests.Infrastructure;

public static class Drivers
{
    public static readonly IParityDriver Upstream = new UpstreamDriver();
    public static readonly IParityDriver Current = new CurrentDriver();
}

internal static class TestSetup
{
    /// <summary>
    /// Both libraries capture culture-dependent statics (e.g. Collation.Default) on first use, so the process culture
    /// is pinned before any test runs. Individual tests switch culture with <see cref="CultureScope"/>.
    /// </summary>
    [ModuleInitializer]
    internal static void Init()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");

        Drivers.Upstream.Initialize();
        Drivers.Current.Initialize();
    }
}

public sealed class CultureScope : IDisposable
{
    private readonly CultureInfo _culture;
    private readonly CultureInfo _uiCulture;

    public CultureScope(string name)
    {
        _culture = CultureInfo.CurrentCulture;
        _uiCulture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(name);
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }
}

/// <summary>Assertions comparing upstream and current outputs, honouring <see cref="KnownDivergences"/>.</summary>
public static class Check
{
    /// <summary>Run the same function against both drivers and require identical output.</summary>
    public static void Same(string key, Func<IParityDriver, string> scenario)
    {
        var upstream = scenario(Drivers.Upstream);
        var current = scenario(Drivers.Current);

        Equal(key, upstream, current);
    }

    public static void Same(string key, Func<IParityDriver, IReadOnlyList<string>> scenario)
    {
        var upstream = scenario(Drivers.Upstream);
        var current = scenario(Drivers.Current);

        Equal(key, upstream, current);
    }

    public static void Equal(string key, IReadOnlyList<string> upstream, IReadOnlyList<string> current) =>
        Equal(key, string.Join("\n", upstream), string.Join("\n", current));

    public static void Equal(string key, string upstream, string current)
    {
        var divergence = KnownDivergences.Find(key);
        var equal = string.Equals(upstream, current, StringComparison.Ordinal);

        if (equal && divergence != null && divergence.MustDiffer)
        {
            throw new XunitException($"[{key}] is registered as a known divergence ({divergence.Reason}) but the outputs are now identical. Remove the entry from KnownDivergences.");
        }

        if (!equal && divergence == null)
        {
            throw new XunitException($"[{key}] upstream and current differ:\n{Diff(upstream, current)}");
        }
    }

    /// <summary>Line based diff: reports the first differing lines (and a character position inside the line).</summary>
    public static string Diff(string upstream, string current, int maxLines = 8)
    {
        upstream ??= "<null>";
        current ??= "<null>";

        var a = upstream.Split('\n');
        var b = current.Split('\n');
        var sb = new StringBuilder();
        var reported = 0;

        for (var i = 0; i < Math.Max(a.Length, b.Length) && reported < maxLines; i++)
        {
            var la = i < a.Length ? a[i] : "<missing line>";
            var lb = i < b.Length ? b[i] : "<missing line>";

            if (la == lb) continue;

            var pos = 0;
            while (pos < la.Length && pos < lb.Length && la[pos] == lb[pos]) pos++;

            sb.AppendLine($"line {i + 1}, first difference at char {pos}:");
            sb.AppendLine("  upstream: " + Excerpt(la, pos));
            sb.AppendLine("  current : " + Excerpt(lb, pos));
            reported++;
        }

        if (a.Length != b.Length)
        {
            sb.AppendLine($"line count: upstream={a.Length} current={b.Length}");
        }

        return sb.ToString();
    }

    private static string Excerpt(string line, int pos)
    {
        const int context = 120;
        var start = Math.Max(0, pos - context);
        var length = Math.Min(line.Length - start, context * 3);
        var text = line.Substring(start, Math.Max(0, length));

        return (start > 0 ? "…" : "") + text + (start + length < line.Length ? "…" : "");
    }
}

/// <summary>Temporary database file(s); deletes the file and its log sibling on dispose.</summary>
public sealed class TempDb : IDisposable
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "litedb-parity");

    public TempDb(string tag)
    {
        Directory.CreateDirectory(Root);
        Filename = Path.Combine(Root, $"{tag}-{Guid.NewGuid():N}.db");
    }

    public string Filename { get; }

    public string LogFilename => Path.Combine(Path.GetDirectoryName(Filename)!, Path.GetFileNameWithoutExtension(Filename) + "-log" + Path.GetExtension(Filename));

    /// <summary>Copy this database (and its log, if any) into a new temp file.</summary>
    public TempDb CopyAs(string tag)
    {
        var copy = new TempDb(tag);

        if (File.Exists(Filename)) File.Copy(Filename, copy.Filename);
        if (File.Exists(LogFilename)) File.Copy(LogFilename, copy.LogFilename);

        return copy;
    }

    public static TempDb FromBytes(string tag, byte[] data, byte[] log = null)
    {
        var db = new TempDb(tag);
        File.WriteAllBytes(db.Filename, data);
        if (log != null) File.WriteAllBytes(db.LogFilename, log);
        return db;
    }

    public void Dispose()
    {
        foreach (var file in new[] { Filename, LogFilename })
        {
            try
            {
                if (File.Exists(file)) File.Delete(file);
            }
            catch (IOException)
            {
                // best effort
            }
        }
    }
}
