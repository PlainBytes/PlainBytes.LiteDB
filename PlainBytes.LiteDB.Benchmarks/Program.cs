using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Running;

namespace PlainBytes.LiteDB.Benchmarks
{
    class Program
    {
        /// <summary>
        /// Benchmarks run on the runtime selected with -f (the host runtime). Usage examples:
        ///   dotnet run -c Release -f net10.0 -- --filter *
        ///   dotnet run -c Release -f net10.0 -- --anyCategories MICRO --job short
        ///   dotnet run -c Release -f net11.0 -- --anyCategories MICRO --inProcess
        /// BenchmarkDotNet 0.15.x does not recognize .NET 11 yet (its SDK validator throws for the unknown runtime),
        /// so on net11 use --inProcess. To compare runtimes, run the same filter with -f net10.0 and -f net11.0
        /// (both --inProcess for a like-for-like comparison).
        /// </summary>
        static void Main(string[] args)
        {
            var config = DefaultConfig.Instance
                .AddDiagnoser(MemoryDiagnoser.Default)
                .AddExporter(BenchmarkReportExporter.Default, HtmlExporter.Default, MarkdownExporter.GitHub, JsonExporter.Full)
                .KeepBenchmarkFiles();

            BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
        }
    }
}
