using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using PlainBytes.LiteDB.Parity.Tests.Infrastructure;
using Xunit;

namespace PlainBytes.LiteDB.Parity.Tests;

/// <summary>
/// Committed data files written by upstream LiteDB 5.0.21 (Golden/*.db, embedded) and by LiteDB v4 (shared with
/// PlainBytes.LiteDB.Tests/Resources). Both libraries must read them identically, so future changes cannot break
/// reading files produced by older versions, independently of the upstream package used by the other tests.
///
/// To regenerate the golden files: set PARITY_GENERATE_GOLDEN=1 and run <see cref="Generate_Golden_Files"/>.
/// </summary>
[Collection(nameof(DatabaseParityTests))]
public class GoldenFileParityTests
{
    public const string GoldenPassword = "golden-Pässwörd";

    private sealed record Golden(string Name, string Password, string Collation, int Seed, bool Crash);

    private static readonly Golden[] GoldenFiles =
    {
        new("upstream-5.0.21-plain", null, null, 501, false),
        new("upstream-5.0.21-aes", GoldenPassword, null, 502, false),
        new("upstream-5.0.21-ordinal", null, "en-US/Ordinal", 503, false),
        new("upstream-5.0.21-hu-ignorecase", null, "hu-HU/IgnoreCase", 504, false),
        new("upstream-5.0.21-crash", null, null, 505, true),
        new("upstream-5.0.21-crash-aes", GoldenPassword, null, 506, true),
    };

    private sealed record Legacy(string ResourceName, string Password, bool Upgrade);

    private static readonly Legacy[] LegacyFiles =
    {
        new("v4.db", null, true),
        new("Issue_2494_EncryptedV4.db", "pass123", true),
        new("Issue2417_MyData.db", null, false),
    };

    public static IEnumerable<object[]> GoldenNames() => GoldenFiles.Select(x => new object[] { x.Name });

    public static IEnumerable<object[]> LegacyNames() => LegacyFiles.Select(x => new object[] { x.ResourceName });

    [Theory]
    [MemberData(nameof(GoldenNames))]
    public void Golden_Files_Are_Read_Identically(string name)
    {
        var golden = GoldenFiles.Single(x => x.Name == name);
        var data = Resource($"Golden/{name}.db");
        var log = TryResource($"Golden/{name}-log.db");

        Assert.True(data != null, $"missing golden file {name}.db, regenerate with PARITY_GENERATE_GOLDEN=1");
        Assert.Equal(golden.Crash, log != null);

        using var forUpstream = TempDb.FromBytes("golden-up", data, log);
        using var forCurrent = TempDb.FromBytes("golden-cur", data, log);

        Check.Equal("golden/" + name,
            Drivers.Upstream.Dump(forUpstream.Filename, golden.Password, includePageDump: true),
            Drivers.Current.Dump(forCurrent.Filename, golden.Password, includePageDump: true));
    }

    [Theory]
    [MemberData(nameof(GoldenNames))]
    public void Golden_Files_Accept_New_Writes_Identically(string name)
    {
        var golden = GoldenFiles.Single(x => x.Name == name);
        var data = Resource($"Golden/{name}.db");
        var log = TryResource($"Golden/{name}-log.db");

        using var forUpstream = TempDb.FromBytes("golden-w-up", data, log);
        using var forCurrent = TempDb.FromBytes("golden-w-cur", data, log);

        WorkloadOptions Options(string file) => new()
        {
            Filename = file,
            Password = golden.Password,
            Seed = golden.Seed + 1000,
            Operations = 80,
            MaxUploadBytes = 20_000,
        };

        Check.Equal("golden-write/" + name + "/workload",
            Drivers.Upstream.RunWorkload(Options(forUpstream.Filename)),
            Drivers.Current.RunWorkload(Options(forCurrent.Filename)));

        Check.Equal("golden-write/" + name + "/dump",
            Drivers.Upstream.Dump(forUpstream.Filename, golden.Password, includePageDump: true),
            Drivers.Upstream.Dump(forCurrent.Filename, golden.Password, includePageDump: true));
    }

    [Theory]
    [MemberData(nameof(LegacyNames))]
    public void Legacy_Files_Are_Read_Identically(string resourceName)
    {
        var legacy = LegacyFiles.Single(x => x.ResourceName == resourceName);
        var data = Resource("Legacy/" + resourceName);

        using var forUpstream = TempDb.FromBytes("legacy-up", data);
        using var forCurrent = TempDb.FromBytes("legacy-cur", data);

        var upstream = Drivers.Upstream.Dump(forUpstream.Filename, legacy.Password, includePageDump: true, upgrade: legacy.Upgrade);
        var current = Drivers.Current.Dump(forCurrent.Filename, legacy.Password, includePageDump: true, upgrade: legacy.Upgrade);

        Check.Equal("legacy/" + resourceName, upstream, current);
    }

    [Fact]
    public void Generate_Golden_Files()
    {
        if (Environment.GetEnvironmentVariable("PARITY_GENERATE_GOLDEN") != "1")
        {
            return;
        }

        var folder = Path.Combine(SourceFolder(), "Golden");
        Directory.CreateDirectory(folder);

        foreach (var golden in GoldenFiles)
        {
            using var db = new TempDb("golden-gen");
            using var crash = new TempDb("golden-gen-crash");

            var log = Drivers.Upstream.RunWorkload(new WorkloadOptions
            {
                Filename = db.Filename,
                Password = golden.Password,
                Collation = golden.Collation,
                Seed = golden.Seed,
                // without checkpoints every change is a full page in the log: keep crash files small
                Operations = golden.Crash ? 40 : 150,
                MaxUploadBytes = 20_000,
                CrashCopyFilename = golden.Crash ? crash.Filename : null,
            });

            Assert.DoesNotContain(log, x => x.StartsWith(ParityConstants.ErrorPrefix, StringComparison.Ordinal));

            var source = golden.Crash ? crash : db;

            File.Copy(source.Filename, Path.Combine(folder, golden.Name + ".db"), true);

            if (golden.Crash)
            {
                File.Copy(source.LogFilename, Path.Combine(folder, golden.Name + "-log.db"), true);
            }
        }
    }

    private static string SourceFolder([CallerFilePath] string path = null) => Path.GetDirectoryName(path)!;

    private static byte[] Resource(string name) =>
        TryResource(name) ?? throw new InvalidOperationException($"embedded resource {name} not found");

    private static byte[] TryResource(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);

        if (stream == null) return null;

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }
}
