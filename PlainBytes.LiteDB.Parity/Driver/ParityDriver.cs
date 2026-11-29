#if UPSTREAM
namespace LiteDbParity.Upstream;
#else
namespace LiteDbParity.Current;
#endif

#if UPSTREAM
/// <summary>Parity driver compiled against upstream LiteDB.</summary>
public sealed class UpstreamDriver : IParityDriver
{
    public string Name => "upstream";
#else
/// <summary>Parity driver compiled against PlainBytes.LiteDB.</summary>
public sealed class CurrentDriver : IParityDriver
{
    public string Name => "current";
#endif

    /// <summary>Replace driver specific namespaces/assembly names (e.g. in mapper "_type" values) with a neutral token.</summary>
    private static string Neutral(string text) => text
        .Replace("PlainBytes.LiteDB.Parity.Driver.Upstream", "<driver-assembly>")
        .Replace("PlainBytes.LiteDB.Parity.Driver.Current", "<driver-assembly>")
        .Replace("LiteDbParity.Upstream", "<driver-ns>")
        .Replace("LiteDbParity.Current", "<driver-ns>");

    public string Initialize() => Collation.Default.ToString() + " / " + BsonMapper.Global.GetType().Name;

    public string GenerateDocument(int seed, DocumentProfile profile) =>
        Describe.Guard(() => Describe.Hex(BsonSerializer.Serialize(Generator.Create(seed, profile))));

    public string DescribeGeneratedDocument(int seed, DocumentProfile profile) =>
        Describe.Guard(() => Describe.Value(Generator.Create(seed, profile)));

    public string DescribeBson(string bsonHex, bool utcDate) =>
        Describe.Guard(() => Describe.Value(BsonSerializer.Deserialize(Describe.FromHex(bsonHex), utcDate)));

    public string BsonRoundTrip(string bsonHex) =>
        Describe.Guard(() => Describe.Hex(BsonSerializer.Serialize(BsonSerializer.Deserialize(Describe.FromHex(bsonHex)))));

    public string DescribeBsonWithFields(string bsonHex, string[] fields) =>
        Describe.Guard(() => Describe.Value(BsonSerializer.Deserialize(Describe.FromHex(bsonHex), false, new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase))));

    public string BsonToJson(string bsonHex, bool pretty) =>
        Describe.Guard(() => JsonSerializer.Serialize(BsonSerializer.Deserialize(Describe.FromHex(bsonHex)), pretty));

    public string DescribeJson(string json) =>
        Describe.Guard(() => Describe.Value(JsonSerializer.Deserialize(json)));

    public IReadOnlyList<string> CompareValueNames => Values.Curated.Select(x => x.Key).ToList();

    public string CompareMatrix(string collation) => Describe.Guard(() => Values.CompareMatrix(collation));

    public string ValueConversions() => Describe.Guard(Values.Conversions);

    public string ObjectIdVectors() => Describe.Guard(Values.ObjectIdVectors);

    public string ExpressionInfo(string expression) => Describe.Guard(() => Expressions.Info(expression));

    public string Evaluate(string expression, string collation) => Describe.Guard(() => Expressions.Evaluate(expression, collation));

    public IReadOnlyList<string> MapperCases => Mapping.Names;

    public string MapperToDocument(string caseName) => Neutral(Describe.Guard(() => Mapping.ToDocument(caseName)));

    public string MapperRoundTrip(string caseName) => Neutral(Describe.Guard(() => Mapping.RoundTrip(caseName)));

    public IReadOnlyList<string> LinqCases => Mapping.LinqNames;

    public string LinqToExpression(string caseName) => Neutral(Describe.Guard(() => Mapping.LinqToExpression(caseName)));

    public IReadOnlyList<string> RunWorkload(WorkloadOptions options)
    {
        try
        {
            return Workload.Run(options).Select(Neutral).ToList();
        }
        catch (Exception ex)
        {
            return new[] { Describe.Error(ex) };
        }
    }

    public string Dump(string filename, string password, bool includePageDump, bool upgrade = false) =>
        Neutral(Describe.Guard(() => Workload.Dump(filename, password, includePageDump, upgrade)));
}
