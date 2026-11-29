using System;
using System.Linq;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.CsProj;
using BenchmarkDotNet.Toolchains.DotNetCli;

namespace PlainBytes.LiteDB.Benchmarks
{
    class Program
    {
        /// <summary>
        /// Usage examples:
        ///   dotnet run -c Release -f net10.0 -- --filter *              (all benchmarks, net10 + net11 jobs)
        ///   dotnet run -c Release -f net10.0 -- --filter *Query* --job short
        ///   dotnet run -c Release -f net10.0 -- --filter * --runtimes net10.0
        /// When --runtimes / -r / --job is passed on the command line, the default jobs below are not added.
        /// </summary>
        static void Main(string[] args)
        {
            var config = DefaultConfig.Instance
                .AddDiagnoser(MemoryDiagnoser.Default)
                .AddExporter(BenchmarkReportExporter.Default, HtmlExporter.Default, MarkdownExporter.GitHub, JsonExporter.Full)
                .KeepBenchmarkFiles();

            var jobsFromArgs = args.Any(a => a is "--runtimes" or "-r" or "--job" or "-j");

            if (!jobsFromArgs)
            {
                config = config
                    .AddJob(CreateJob("net10.0", ".NET 10.0").AsBaseline())
                    .AddJob(CreateJob("net11.0", ".NET 11.0"));
            }

            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        }

        private static Job CreateJob(string tfm, string name) =>
            Job.Default
                .WithRuntime(CoreRuntime.CreateForNewVersion(tfm, name))
                .WithToolchain(CsProjCoreToolchain.From(new NetCoreAppSettings(tfm, null, name)))
                .WithJit(Jit.RyuJit)
                .WithGcForce(true)
                .WithId(name);
    }
}
