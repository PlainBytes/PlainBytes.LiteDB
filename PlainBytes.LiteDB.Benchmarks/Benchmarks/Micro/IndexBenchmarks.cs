using System.IO;
using System.Linq;
using BenchmarkDotNet.Attributes;

namespace PlainBytes.LiteDB.Benchmarks.Benchmarks.Micro
{
    /// <summary>Index maintenance: inserting documents into a collection with secondary indexes (in-memory database).</summary>
    [BenchmarkCategory(Constants.Categories.MICRO)]
    public class IndexBenchmarks
    {
        private BsonDocument[] _docs;

        [GlobalSetup]
        public void Setup()
        {
            _docs = Enumerable.Range(1, 2000).Select(i => new BsonDocument
            {
                ["_id"] = i,
                ["name"] = "name " + (i * 7919 % 2000),
                ["age"] = i % 90,
                ["tags"] = new BsonArray { "t" + i % 10, "t" + i % 7 },
            }).ToArray();
        }

        [Benchmark]
        public int Insert2000WithIndexes()
        {
            using var db = new LiteDatabase(new MemoryStream());
            var col = db.GetCollection("people");
            col.EnsureIndex("name");
            col.EnsureIndex("age");
            col.EnsureIndex("tags", "tags[*]");

            return col.Insert(_docs);
        }
    }
}
