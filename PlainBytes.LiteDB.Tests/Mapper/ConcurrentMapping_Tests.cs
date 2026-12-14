using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Xunit;

namespace PlainBytes.LiteDB.Tests.Mapper;

public class ConcurrentMapping_Tests
{
    public class Address
    {
        public string Street { get; set; }
        public string City { get; set; }
        public int Zip { get; set; }
    }

    public class Customer
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public decimal Balance { get; set; }
        public Address Home { get; set; }
        public List<Address> Others { get; set; }
        public Customer Referrer { get; set; }
    }

    // Threads that map the same type on one mapper at the same time must all
    // get a fully built mapper, never the empty shell that is still being built.
    [Fact]
    public async Task Concurrent_First_Use_Of_A_Type_Maps_Every_Member()
    {
        const int threads = 16;
        const int rounds = 200;

        var expected = new BsonMapper().ToDocument(NewCustomer()).ToString();

        for (var round = 0; round < rounds; round++)
        {
            // A new mapper each round: like BsonMapper.Global on first use, its cache is empty
            var mapper = new BsonMapper();
            using var start = new Barrier(threads);

            var results = Enumerable.Range(0, threads)
                .Select(_ => Task.Factory.StartNew(() =>
                {
                    start.SignalAndWait();
                    var doc = mapper.ToDocument(NewCustomer());
                    var back = mapper.ToObject<Customer>(doc);
                    return (doc, back);
                }, TaskCreationOptions.LongRunning))
                .ToArray();

            foreach (var (doc, back) in await Task.WhenAll(results))
            {
                doc.ToString().Should().Be(expected);
                back.Should().BeEquivalentTo(NewCustomer());
            }
        }
    }

    private static Customer NewCustomer() => new()
    {
        Id = 1,
        Name = "John",
        Email = "john@example.com",
        Balance = 12.5m,
        Home = new Address { Street = "Main", City = "Springfield", Zip = 1234 },
        Others = [new Address { Street = "Side", City = "Shelbyville", Zip = 5678 }],
        Referrer = new Customer { Id = 2, Name = "Jane" }
    };
}
