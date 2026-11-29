using System.Linq;
using BenchmarkDotNet.Attributes;

namespace PlainBytes.LiteDB.Benchmarks.Benchmarks.Micro
{
    /// <summary>BsonExpression parsing/evaluation and LINQ translation.</summary>
    [BenchmarkCategory(Constants.Categories.MICRO)]
    public class ExpressionBenchmarks
    {
        private const string Simple = "_id = @0";
        private const string Complex = "age > 18 AND (LOWER(name) LIKE 'john%' OR tags ANY = 'b') AND address.city = @0";

        private readonly BsonMapper _mapper = new BsonMapper();
        private BsonDocument _doc;
        private BsonExpression _simple;
        private BsonExpression _complex;
        private BsonExpression _projection;

        [GlobalSetup]
        public void Setup()
        {
            _doc = MicroData.SmallDocument();
            _simple = BsonExpression.Create(Simple, 1);
            _complex = BsonExpression.Create(Complex, "Springfield");
            _projection = BsonExpression.Create("{ n: UPPER(name), a: age + 1, t: JOIN(tags, ',') }");
        }

        [Benchmark]
        public BsonExpression ParseSimple() => BsonExpression.Create(Simple, 1);

        [Benchmark]
        public BsonExpression ParseComplex() => BsonExpression.Create(Complex, "Springfield");

        [Benchmark]
        public BsonValue EvaluateSimple() => _simple.ExecuteScalar(_doc);

        [Benchmark]
        public BsonValue EvaluateComplex() => _complex.ExecuteScalar(_doc);

        [Benchmark]
        public BsonValue EvaluateProjection() => _projection.ExecuteScalar(_doc);

        [Benchmark]
        public BsonValue ParseAndEvaluate() => BsonExpression.Create(Complex, "Springfield").ExecuteScalar(_doc);

        [Benchmark]
        public string LinqToExpression()
        {
            var city = "Springfield";
            return _mapper.GetExpression<MicroData.Person, bool>(x => x.Age > 18 && x.Name.StartsWith("John") && x.Address.City == city && x.Tags.Any(t => t == "b")).Source;
        }
    }
}
