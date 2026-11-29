using BenchmarkDotNet.Attributes;

namespace PlainBytes.LiteDB.Benchmarks.Benchmarks.Micro
{
    /// <summary>BSON and JSON serialization without any database involved.</summary>
    [BenchmarkCategory(Constants.Categories.MICRO)]
    public class SerializationBenchmarks
    {
        [Params("small", "large")]
        public string Document;

        private BsonDocument _doc;
        private byte[] _bson;
        private string _json;
        private string _jsonPretty;

        [GlobalSetup]
        public void Setup()
        {
            _doc = Document == "small" ? MicroData.SmallDocument() : MicroData.LargeDocument();
            _bson = BsonSerializer.Serialize(_doc);
            _json = JsonSerializer.Serialize(_doc);
            _jsonPretty = JsonSerializer.Serialize(_doc, true);
        }

        [Benchmark]
        public byte[] BsonSerialize() => BsonSerializer.Serialize(_doc);

        [Benchmark]
        public BsonDocument BsonDeserialize() => BsonSerializer.Deserialize(_bson);

        [Benchmark]
        public string JsonSerialize() => JsonSerializer.Serialize(_doc);

        [Benchmark]
        public string JsonSerializePretty() => JsonSerializer.Serialize(_doc, true);

        [Benchmark]
        public BsonValue JsonDeserialize() => JsonSerializer.Deserialize(_json);

        [Benchmark]
        public BsonValue JsonDeserializePretty() => JsonSerializer.Deserialize(_jsonPretty);

        [Benchmark]
        public int CompareDocuments() => _doc.CompareTo(BsonSerializer.Deserialize(_bson));
    }
}
