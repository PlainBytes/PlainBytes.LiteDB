using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using PlainBytes.LiteDB.Benchmarks.Benchmarks.Micro;
using Up = global::LiteDB;

namespace PlainBytes.LiteDB.Benchmarks.Benchmarks.Upstream
{
    /// <summary>
    /// Same workload on upstream LiteDB 5.0.21 (baseline) and on PlainBytes.LiteDB: BSON/JSON, expressions, mapper.
    /// Each pair shares a category, so the Ratio column is PlainBytes / upstream.
    /// </summary>
    [BenchmarkCategory(Constants.Categories.UPSTREAM)]
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
    [CategoriesColumn]
    public class VsUpstreamCoreBenchmarks
    {
        private const string Complex = "age > 18 AND (LOWER(name) LIKE 'john%' OR tags ANY = 'b') AND address.city = @0";
        private const string Projection = "{ n: UPPER(name), a: age + 1, t: JOIN(tags, ',') }";

        [Params("small", "large")]
        public string Document;

        private BsonDocument _doc;
        private Up.BsonDocument _upDoc;
        private byte[] _bson;
        private string _json;

        private BsonExpression _complex, _projection;
        private Up.BsonExpression _upComplex, _upProjection;

        private readonly BsonMapper _mapper = new BsonMapper();
        private readonly Up.BsonMapper _upMapper = new Up.BsonMapper();
        private MicroData.Person _person;
        private BsonDocument _personDoc;
        private Up.BsonDocument _upPersonDoc;

        [GlobalSetup]
        public void Setup()
        {
            _doc = Document == "small" ? MicroData.SmallDocument() : MicroData.LargeDocument();
            _bson = BsonSerializer.Serialize(_doc);
            _upDoc = Up.BsonSerializer.Deserialize(_bson);
            _json = JsonSerializer.Serialize(_doc);

            _complex = BsonExpression.Create(Complex, "Springfield");
            _projection = BsonExpression.Create(Projection);
            _upComplex = Up.BsonExpression.Create(Complex, "Springfield");
            _upProjection = Up.BsonExpression.Create(Projection);

            _person = MicroData.NewPerson(1);
            _personDoc = _mapper.ToDocument(_person);
            _upPersonDoc = _upMapper.ToDocument(_person);
        }

        // BSON / JSON

        [Benchmark(Baseline = true), BenchmarkCategory("BsonSerialize")]
        public byte[] Upstream_BsonSerialize() => Up.BsonSerializer.Serialize(_upDoc);

        [Benchmark, BenchmarkCategory("BsonSerialize")]
        public byte[] Current_BsonSerialize() => BsonSerializer.Serialize(_doc);

        [Benchmark(Baseline = true), BenchmarkCategory("BsonDeserialize")]
        public Up.BsonDocument Upstream_BsonDeserialize() => Up.BsonSerializer.Deserialize(_bson);

        [Benchmark, BenchmarkCategory("BsonDeserialize")]
        public BsonDocument Current_BsonDeserialize() => BsonSerializer.Deserialize(_bson);

        [Benchmark(Baseline = true), BenchmarkCategory("JsonSerialize")]
        public string Upstream_JsonSerialize() => Up.JsonSerializer.Serialize(_upDoc);

        [Benchmark, BenchmarkCategory("JsonSerialize")]
        public string Current_JsonSerialize() => JsonSerializer.Serialize(_doc);

        [Benchmark(Baseline = true), BenchmarkCategory("JsonDeserialize")]
        public Up.BsonValue Upstream_JsonDeserialize() => Up.JsonSerializer.Deserialize(_json);

        [Benchmark, BenchmarkCategory("JsonDeserialize")]
        public BsonValue Current_JsonDeserialize() => JsonSerializer.Deserialize(_json);

        // Expressions (evaluated over the small/large document)

        [Benchmark(Baseline = true), BenchmarkCategory("ExprParse")]
        public Up.BsonExpression Upstream_ExprParse() => Up.BsonExpression.Create(Complex, "Springfield");

        [Benchmark, BenchmarkCategory("ExprParse")]
        public BsonExpression Current_ExprParse() => BsonExpression.Create(Complex, "Springfield");

        [Benchmark(Baseline = true), BenchmarkCategory("ExprEvaluate")]
        public Up.BsonValue Upstream_ExprEvaluate() => _upComplex.ExecuteScalar(_upDoc);

        [Benchmark, BenchmarkCategory("ExprEvaluate")]
        public BsonValue Current_ExprEvaluate() => _complex.ExecuteScalar(_doc);

        [Benchmark(Baseline = true), BenchmarkCategory("ExprProjection")]
        public Up.BsonValue Upstream_ExprProjection() => _upProjection.ExecuteScalar(_upDoc);

        [Benchmark, BenchmarkCategory("ExprProjection")]
        public BsonValue Current_ExprProjection() => _projection.ExecuteScalar(_doc);

        // Mapper (independent of the Document parameter)

        [Benchmark(Baseline = true), BenchmarkCategory("MapToDocument")]
        public Up.BsonDocument Upstream_MapToDocument() => _upMapper.ToDocument(_person);

        [Benchmark, BenchmarkCategory("MapToDocument")]
        public BsonDocument Current_MapToDocument() => _mapper.ToDocument(_person);

        [Benchmark(Baseline = true), BenchmarkCategory("MapToObject")]
        public MicroData.Person Upstream_MapToObject() => _upMapper.ToObject<MicroData.Person>(_upPersonDoc);

        [Benchmark, BenchmarkCategory("MapToObject")]
        public MicroData.Person Current_MapToObject() => _mapper.ToObject<MicroData.Person>(_personDoc);
    }
}
