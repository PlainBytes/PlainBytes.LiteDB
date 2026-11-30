using System.Collections.Generic;
using System.IO;
using System.Linq;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using PlainBytes.LiteDB.Benchmarks.Benchmarks.Micro;
using Up = global::LiteDB;

namespace PlainBytes.LiteDB.Benchmarks.Benchmarks.Upstream
{
    /// <summary>
    /// Same database workload on upstream LiteDB 5.0.21 (baseline) and on PlainBytes.LiteDB.
    /// Both databases live in the same temp folder (same file system). Ratio column is PlainBytes / upstream.
    /// </summary>
    [BenchmarkCategory(Constants.Categories.UPSTREAM)]
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
    [CategoriesColumn]
    public class VsUpstreamEngineBenchmarks
    {
        private const int Documents = 5000;
        private const int BulkDocuments = 1000;

        [Params(null, "SecurePassword")]
        public string Password;

        private string _path, _upPath, _bulkPath, _upBulkPath;
        private LiteDatabase _db;
        private Up.LiteDatabase _upDb;
        private ILiteCollection<MicroData.Person> _people;
        private Up.ILiteCollection<MicroData.Person> _upPeople;
        private List<MicroData.Person> _bulk;
        private int _next, _upNext;

        [GlobalSetup]
        public void Setup()
        {
            var dir = Path.GetTempPath();
            _path = Path.Combine(dir, "litedb-vs-current.db");
            _upPath = Path.Combine(dir, "litedb-vs-upstream.db");
            _bulkPath = Path.Combine(dir, "litedb-vs-bulk-current.db");
            _upBulkPath = Path.Combine(dir, "litedb-vs-bulk-upstream.db");
            DeleteAll();

            var people = Enumerable.Range(1, Documents).Select(MicroData.NewPerson).ToList();
            _bulk = Enumerable.Range(1, BulkDocuments).Select(MicroData.NewPerson).ToList();

            _db = new LiteDatabase(new ConnectionString { Filename = _path, Password = Password });
            _people = _db.GetCollection<MicroData.Person>("people");
            _people.EnsureIndex(x => x.Age);
            _people.EnsureIndex(x => x.Name);
            _people.InsertBulk(people);
            _db.Checkpoint();

            _upDb = new Up.LiteDatabase(new Up.ConnectionString { Filename = _upPath, Password = Password });
            _upPeople = _upDb.GetCollection<MicroData.Person>("people");
            _upPeople.EnsureIndex(x => x.Age);
            _upPeople.EnsureIndex(x => x.Name);
            _upPeople.InsertBulk(people);
            _upDb.Checkpoint();
        }

        [GlobalCleanup]
        public void Cleanup()
        {
            _db.Dispose();
            _upDb.Dispose();
            DeleteAll();
        }

        private void DeleteAll()
        {
            foreach (var path in new[] { _path, _upPath, _bulkPath, _upBulkPath })
            {
                File.Delete(path);
                File.Delete(Path.ChangeExtension(path, null) + "-log.db");
            }
        }

        [Benchmark(Baseline = true), BenchmarkCategory("FindById")]
        public MicroData.Person Upstream_FindById() => _upPeople.FindById(1 + _upNext++ % Documents);

        [Benchmark, BenchmarkCategory("FindById")]
        public MicroData.Person Current_FindById() => _people.FindById(1 + _next++ % Documents);

        [Benchmark(Baseline = true), BenchmarkCategory("FindOneByIndex")]
        public MicroData.Person Upstream_FindOneByIndex() => _upPeople.FindOne(x => x.Name == "John Doe 2500");

        [Benchmark, BenchmarkCategory("FindOneByIndex")]
        public MicroData.Person Current_FindOneByIndex() => _people.FindOne(x => x.Name == "John Doe 2500");

        [Benchmark(Baseline = true), BenchmarkCategory("IndexRange")]
        public List<MicroData.Person> Upstream_IndexRange() => _upPeople.Find(x => x.Age >= 30 && x.Age < 32).ToList();

        [Benchmark, BenchmarkCategory("IndexRange")]
        public List<MicroData.Person> Current_IndexRange() => _people.Find(x => x.Age >= 30 && x.Age < 32).ToList();

        [Benchmark(Baseline = true), BenchmarkCategory("FullScanFilter")]
        public List<MicroData.Person> Upstream_FullScanFilter() => _upPeople.Find(x => x.Score > 7000).ToList();

        [Benchmark, BenchmarkCategory("FullScanFilter")]
        public List<MicroData.Person> Current_FullScanFilter() => _people.Find(x => x.Score > 7000).ToList();

        [Benchmark(Baseline = true), BenchmarkCategory("OrderByWithoutIndex")]
        public int Upstream_OrderByWithoutIndex() =>
            Up.BsonDataReaderExtensions.ToEnumerable(_upDb.Execute("SELECT $ FROM people ORDER BY score DESC LIMIT 10")).Count();

        [Benchmark, BenchmarkCategory("OrderByWithoutIndex")]
        public int Current_OrderByWithoutIndex() =>
            _db.Execute("SELECT $ FROM people ORDER BY score DESC LIMIT 10").ToEnumerable().Count();

        [Benchmark(Baseline = true), BenchmarkCategory("Count")]
        public int Upstream_Count() => _upPeople.Count(x => x.Active);

        [Benchmark, BenchmarkCategory("Count")]
        public int Current_Count() => _people.Count(x => x.Active);

        [Benchmark(Baseline = true), BenchmarkCategory("UpdateAndCheckpoint")]
        public int Upstream_UpdateAndCheckpoint()
        {
            var person = _upPeople.FindById(1 + _upNext++ % Documents);
            person.Score += 1;
            _upPeople.Update(person);
            _upDb.Checkpoint();
            return person.Id;
        }

        [Benchmark, BenchmarkCategory("UpdateAndCheckpoint")]
        public int Current_UpdateAndCheckpoint()
        {
            var person = _people.FindById(1 + _next++ % Documents);
            person.Score += 1;
            _people.Update(person);
            _db.Checkpoint();
            return person.Id;
        }

        /// <summary>Open a new database file, create two indexes, insert 1000 documents, close.</summary>
        [Benchmark(Baseline = true), BenchmarkCategory("NewDbInsertBulk1000")]
        public int Upstream_NewDbInsertBulk1000()
        {
            File.Delete(_upBulkPath);
            using var db = new Up.LiteDatabase(new Up.ConnectionString { Filename = _upBulkPath, Password = Password });
            var col = db.GetCollection<MicroData.Person>("people");
            col.EnsureIndex(x => x.Age);
            col.EnsureIndex(x => x.Name);
            return col.InsertBulk(_bulk);
        }

        [Benchmark, BenchmarkCategory("NewDbInsertBulk1000")]
        public int Current_NewDbInsertBulk1000()
        {
            File.Delete(_bulkPath);
            using var db = new LiteDatabase(new ConnectionString { Filename = _bulkPath, Password = Password });
            var col = db.GetCollection<MicroData.Person>("people");
            col.EnsureIndex(x => x.Age);
            col.EnsureIndex(x => x.Name);
            return col.InsertBulk(_bulk);
        }
    }
}
