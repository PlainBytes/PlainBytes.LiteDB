using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlainBytes.LiteDB.Parity.Tests.Infrastructure;
using Xunit;

namespace PlainBytes.LiteDB.Parity.Tests;

/// <summary>
/// Database tests must not run in parallel with each other: both libraries use a process wide random generator
/// for skip list levels (reset by the drivers before each workload).
/// </summary>
[CollectionDefinition(nameof(DatabaseParityTests), DisableParallelization = true)]
public class DatabaseCollection
{
}

[Collection(nameof(DatabaseParityTests))]
public class DatabaseParityTests
{
    private const string Password = "parity-Pässwörd";

    public static IEnumerable<object[]> Variants()
    {
        var collations = new[] { null, "en-US/Ordinal", "hu-HU/IgnoreCase", "tr-TR/None" };

        for (var seed = 1; seed <= 4; seed++)
        {
            yield return new object[] { seed, collations[seed - 1], false };
            yield return new object[] { seed + 100, collations[seed - 1], true };
        }
    }

    private static WorkloadOptions Options(string filename, int seed, string collation, bool encrypted, int operations = 250) => new()
    {
        Filename = filename,
        Password = encrypted ? Password : null,
        Collation = collation,
        Seed = seed,
        Operations = operations,
    };

    private static string Key(int seed, string collation, bool encrypted) => $"db/{seed}/{collation ?? "default"}/{(encrypted ? "aes" : "plain")}";

    [Theory]
    [MemberData(nameof(Variants))]
    public void Workload_Results_And_Files_Are_Identical(int seed, string collation, bool encrypted)
    {
        var key = Key(seed, collation, encrypted);
        var password = encrypted ? Password : null;

        using var upstreamDb = new TempDb("up");
        using var currentDb = new TempDb("cur");

        var upstreamLog = Drivers.Upstream.RunWorkload(Options(upstreamDb.Filename, seed, collation, encrypted));
        var currentLog = Drivers.Current.RunWorkload(Options(currentDb.Filename, seed, collation, encrypted));

        Check.Equal(key + "/workload", upstreamLog, currentLog);

        // each library reads the file written by the other one (and its own), copies keep the sources untouched
        foreach (var (writer, file) in new[] { ("upstream", upstreamDb), ("current", currentDb) })
        {
            using var forUpstream = file.CopyAs("read-up");
            using var forCurrent = file.CopyAs("read-cur");

            Check.Equal($"{key}/read-{writer}-file",
                Drivers.Upstream.Dump(forUpstream.Filename, password, includePageDump: true),
                Drivers.Current.Dump(forCurrent.Filename, password, includePageDump: true));
        }

        // the two written files have the same logical content (physical layout is checked below for plain files)
        using (var a = upstreamDb.CopyAs("logical-up"))
        using (var b = currentDb.CopyAs("logical-cur"))
        {
            Check.Equal(key + "/logical-content",
                Drivers.Upstream.Dump(a.Filename, password, includePageDump: false),
                Drivers.Upstream.Dump(b.Filename, password, includePageDump: false));
        }

        if (!encrypted)
        {
            // same operations => same pages; random salt makes encrypted files differ by design
            Check.Equal(key + "/file-bytes", Hex(upstreamDb.Filename), Hex(currentDb.Filename));
        }
    }

    [Theory]
    [MemberData(nameof(Variants))]
    public void Crash_Recovery_From_Log_Is_Identical(int seed, string collation, bool encrypted)
    {
        var key = Key(seed, collation, encrypted) + "/crash";
        var password = encrypted ? Password : null;

        using var upstreamDb = new TempDb("up");
        using var upstreamCrash = new TempDb("up-crash");
        using var currentDb = new TempDb("cur");
        using var currentCrash = new TempDb("cur-crash");

        var upstreamLog = Drivers.Upstream.RunWorkload(Options(upstreamDb.Filename, seed, collation, encrypted, 120) with { CrashCopyFilename = upstreamCrash.Filename });
        var currentLog = Drivers.Current.RunWorkload(Options(currentDb.Filename, seed, collation, encrypted, 120) with { CrashCopyFilename = currentCrash.Filename });

        Check.Equal(key + "/workload", upstreamLog, currentLog);

        Assert.True(File.Exists(upstreamCrash.LogFilename), "crash copy must contain a log file");

        foreach (var (writer, file) in new[] { ("upstream", upstreamCrash), ("current", currentCrash) })
        {
            using var forUpstream = file.CopyAs("crash-up");
            using var forCurrent = file.CopyAs("crash-cur");

            Check.Equal($"{key}/recover-{writer}-file",
                Drivers.Upstream.Dump(forUpstream.Filename, password, includePageDump: true),
                Drivers.Current.Dump(forCurrent.Filename, password, includePageDump: true));
        }

        if (!encrypted)
        {
            Check.Equal(key + "/log-bytes", Hex(upstreamCrash.LogFilename), Hex(currentCrash.LogFilename));
            Check.Equal(key + "/data-bytes", Hex(upstreamCrash.Filename), Hex(currentCrash.Filename));
        }
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    public void Continue_Writing_Each_Others_Files(int seed, bool encrypted)
    {
        var password = encrypted ? Password : null;

        // phase 1: one library creates the file
        foreach (var (writerName, writer) in new[] { ("upstream", Drivers.Upstream), ("current", Drivers.Current) })
        {
            var key = $"db/continue/{seed}/{(encrypted ? "aes" : "plain")}/created-by-{writerName}";

            using var original = new TempDb("orig");
            writer.RunWorkload(Options(original.Filename, seed, null, encrypted, 150));

            // phase 2: both libraries continue with another workload on identical copies
            using var forUpstream = original.CopyAs("cont-up");
            using var forCurrent = original.CopyAs("cont-cur");

            var upstreamLog = Drivers.Upstream.RunWorkload(Options(forUpstream.Filename, seed + 1000, null, encrypted, 150));
            var currentLog = Drivers.Current.RunWorkload(Options(forCurrent.Filename, seed + 1000, null, encrypted, 150));

            Check.Equal(key + "/workload", upstreamLog, currentLog);

            // phase 3: the other library must read both results identically
            using var a = forUpstream.CopyAs("final-a");
            using var b = forCurrent.CopyAs("final-b");

            Check.Equal(key + "/dump",
                Drivers.Upstream.Dump(a.Filename, password, includePageDump: false),
                Drivers.Upstream.Dump(b.Filename, password, includePageDump: false));

            if (!encrypted)
            {
                Check.Equal(key + "/file-bytes", Hex(forUpstream.Filename), Hex(forCurrent.Filename));
            }
        }
    }

    private static string Hex(string filename)
    {
        if (!File.Exists(filename)) return "<missing>";

        // one line per 8KB page, so that a difference is reported per page
        var bytes = File.ReadAllBytes(filename);
        const int pageSize = 8192;
        const int pageTypeOffset = 4, headerPageType = 1, creationTimeOffset = 68;

        // FileStorage stores DateTime.Now as "uploadDate" (BSON element: 0x09 "uploadDate" 0x00 + 8 bytes): mask it
        var marker = new byte[] { 0x09 }.Concat(System.Text.Encoding.ASCII.GetBytes("uploadDate")).Append((byte)0).ToArray();
        for (var i = bytes.AsSpan().IndexOf(marker); i >= 0;)
        {
            var valueStart = i + marker.Length;
            Array.Clear(bytes, valueStart, Math.Min(8, bytes.Length - valueStart));
            var next = bytes.AsSpan(valueStart).IndexOf(marker);
            i = next < 0 ? -1 : valueStart + next;
        }

        // header pages store DateTime.UtcNow as creation time: mask it
        for (var page = 0; page * pageSize < bytes.Length; page++)
        {
            if (bytes[page * pageSize + pageTypeOffset] == headerPageType)
            {
                Array.Clear(bytes, page * pageSize + creationTimeOffset, 8);
            }
        }

        return string.Join("\n", Enumerable.Range(0, (bytes.Length + pageSize - 1) / pageSize)
            .Select(i => $"page {i}: " + Convert.ToHexString(bytes, i * pageSize, Math.Min(pageSize, bytes.Length - i * pageSize))));
    }
}
