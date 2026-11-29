using System.Collections.Generic;
using System.IO;
using System.Linq;
using BenchmarkDotNet.Attributes;

namespace PlainBytes.LiteDB.Benchmarks.Benchmarks.Micro
{
    /// <summary>Engine hot paths on a fixed-size database: point lookups, index range, sort without index, count.</summary>
    [BenchmarkCategory(Constants.Categories.MICRO)]
    public class EngineBenchmarks
    {
        private const int Documents = 5000;

        [Params(null, "SecurePassword")]
        public string Password;

        private string _path;
        private LiteDatabase _db;
        private ILiteCollection<MicroData.Person> _people;
        private int _next;

        [GlobalSetup]
        public void Setup()
        {
            _path = Path.Combine(Path.GetTempPath(), "litedb-engine-bench.db");
            File.Delete(_path);

            _db = new LiteDatabase(new ConnectionString { Filename = _path, Password = Password });
            _people = _db.GetCollection<MicroData.Person>("people");
            _people.EnsureIndex(x => x.Age);
            _people.EnsureIndex(x => x.Name);
            _people.InsertBulk(Enumerable.Range(1, Documents).Select(MicroData.NewPerson));
            _db.Checkpoint();
        }

        [GlobalCleanup]
        public void Cleanup()
        {
            _db.Dispose();
            File.Delete(_path);
        }

        [Benchmark]
        public MicroData.Person FindById() => _people.FindById(1 + _next++ % Documents);

        [Benchmark]
        public MicroData.Person FindOneByIndex() => _people.FindOne(x => x.Name == "John Doe 2500");

        [Benchmark]
        public List<MicroData.Person> IndexRange() => _people.Find(x => x.Age >= 30 && x.Age < 32).ToList();

        [Benchmark]
        public List<MicroData.Person> FullScanFilter() => _people.Find(x => x.Score > 7000).ToList();

        [Benchmark]
        public List<BsonDocument> OrderByWithoutIndex() =>
            _db.Execute("SELECT $ FROM people ORDER BY score DESC LIMIT 10").ToEnumerable().Select(x => x.AsDocument).ToList();

        [Benchmark]
        public int Count() => _people.Count(x => x.Active);

        [Benchmark]
        public int UpdateAndCheckpoint()
        {
            var person = _people.FindById(1 + _next++ % Documents);
            person.Score += 1;
            _people.Update(person);
            _db.Checkpoint();
            return person.Id;
        }
    }
}
