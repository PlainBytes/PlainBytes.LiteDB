using System.Collections.Generic;
using System.Linq;
using BenchmarkDotNet.Attributes;

namespace PlainBytes.LiteDB.Benchmarks.Benchmarks.Micro
{
    /// <summary>BsonMapper object/document conversion.</summary>
    [BenchmarkCategory(Constants.Categories.MICRO)]
    public class MapperBenchmarks
    {
        private readonly BsonMapper _mapper = new BsonMapper();
        private MicroData.Person _person;
        private BsonDocument _document;
        private List<MicroData.Person> _people;
        private List<BsonDocument> _documents;

        [GlobalSetup]
        public void Setup()
        {
            _person = MicroData.NewPerson(1);
            _document = _mapper.ToDocument(_person);
            _people = Enumerable.Range(0, 1000).Select(MicroData.NewPerson).ToList();
            _documents = _people.Select(x => _mapper.ToDocument(x)).ToList();
        }

        [Benchmark]
        public BsonDocument ToDocument() => _mapper.ToDocument(_person);

        [Benchmark]
        public MicroData.Person ToObject() => _mapper.ToObject<MicroData.Person>(_document);

        [Benchmark]
        public int ToDocument1000()
        {
            var count = 0;
            foreach (var person in _people) count += _mapper.ToDocument(person).Count;
            return count;
        }

        [Benchmark]
        public int ToObject1000()
        {
            var count = 0;
            foreach (var doc in _documents) count += _mapper.ToObject<MicroData.Person>(doc).Age;
            return count;
        }
    }
}
