using System;
using System.Collections.Generic;
using System.Linq;

namespace PlainBytes.LiteDB.Benchmarks.Benchmarks.Micro
{
    /// <summary>Deterministic data shared by the micro benchmarks.</summary>
    public static class MicroData
    {
        public static BsonDocument SmallDocument(int id = 1) => new BsonDocument
        {
            ["_id"] = id,
            ["name"] = "John Doe " + id,
            ["age"] = 42,
            ["active"] = true,
            ["score"] = 123.456,
            ["price"] = 99.95m,
            ["created"] = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            ["key"] = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"),
            ["oid"] = new ObjectId("507f1f77bcf86cd799439011"),
            ["tags"] = new BsonArray { "a", "b", "c" },
            ["address"] = new BsonDocument { ["street"] = "Main St", ["city"] = "Springfield", ["zip"] = "12345" },
        };

        public static BsonDocument LargeDocument()
        {
            var random = new Random(42);
            var bytes = new byte[16 * 1024];
            random.NextBytes(bytes);

            return new BsonDocument
            {
                ["_id"] = 1,
                ["text"] = new string('x', 20_000),
                ["unicode"] = string.Concat(Enumerable.Repeat("Árvíztűrő tükörfúrógép 日本語 ", 300)),
                ["binary"] = bytes,
                ["numbers"] = new BsonArray(Enumerable.Range(0, 2000).Select(i => new BsonValue(i))),
                ["items"] = new BsonArray(Enumerable.Range(0, 200).Select(i => (BsonValue)SmallDocument(i))),
            };
        }

        public class Person
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public int Age { get; set; }
            public bool Active { get; set; }
            public double Score { get; set; }
            public decimal Price { get; set; }
            public DateTime Created { get; set; }
            public Guid Key { get; set; }
            public List<string> Tags { get; set; }
            public Address Address { get; set; }
            public Dictionary<string, int> Counters { get; set; }
            public int? Optional { get; set; }
        }

        public class Address
        {
            public string Street { get; set; }
            public string City { get; set; }
            public string Zip { get; set; }
        }

        public static Person NewPerson(int id) => new Person
        {
            Id = id,
            Name = "John Doe " + id,
            Age = 20 + id % 50,
            Active = id % 2 == 0,
            Score = id * 1.5,
            Price = id * 0.25m,
            Created = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(id),
            Key = new Guid(id, 0, 0, new byte[8]),
            Tags = new List<string> { "t" + id % 10, "common" },
            Address = new Address { Street = "Main St " + id, City = "City" + id % 100, Zip = (10000 + id).ToString() },
            Counters = new Dictionary<string, int> { ["a"] = id, ["b"] = id * 2 },
            Optional = id % 3 == 0 ? null : id,
        };
    }
}
