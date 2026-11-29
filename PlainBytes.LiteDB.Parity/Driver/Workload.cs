#if UPSTREAM
namespace LiteDbParity.Upstream;
#else
namespace LiteDbParity.Current;
#endif

using System.Security.Cryptography;

/// <summary>
/// Deterministic database workload: every random decision comes from System.Random(seed) and every
/// generated id is explicit (or Int32 auto-id), so both drivers perform exactly the same operations.
/// The observable result of every operation is logged for comparison.
/// </summary>
internal sealed class Workload
{
    private static readonly (string Name, string Expr, bool Unique)[] IndexPool =
    {
        ("idx_name", "name", false),
        ("idx_age", "age", false),
        ("idx_lower", "LOWER(name)", false),
        ("idx_tags", "tags[*]", false),
        ("idx_email", "email", true),
        ("idx_city", "address.city", false),
        ("idx_score", "score", false),
        ("idx_created", "created", false),
        ("idx_mixed", "mixed", false),
    };

    private static readonly string[] Queries =
    {
        "SELECT $ FROM people WHERE name = @0",
        "SELECT _id, name, age FROM people WHERE age BETWEEN @1 AND @2 ORDER BY age",
        "SELECT $ FROM people WHERE name LIKE @3",
        "SELECT $ FROM people ORDER BY name DESC LIMIT 10 OFFSET 3",
        "SELECT $ FROM people ORDER BY name",
        "SELECT $ FROM people ORDER BY LOWER(name)",
        "SELECT $ FROM people ORDER BY mixed",
        "SELECT { age: @key, c: COUNT(*) } FROM people GROUP BY age",
        "SELECT { city: @key, names: ARRAY(*.name), total: SUM(*.age) } FROM people GROUP BY address.city",
        "SELECT $ FROM people WHERE tags ANY = @0",
        "SELECT $ FROM people WHERE tags ALL LIKE '%a%'",
        "SELECT $ FROM people WHERE score > @4 ORDER BY score DESC",
        "SELECT COUNT(*) FROM people",
        "SELECT COUNT(*) FROM people WHERE age > @1",
        "SELECT $ FROM people WHERE _id IN [1, 2, 3, @1]",
        "SELECT $ FROM people WHERE LOWER(name) = LOWER(@0)",
        "SELECT $ FROM people WHERE address.city = @5",
        "SELECT $ FROM people WHERE name > @0 AND name < 'z'",
        "SELECT $ FROM people WHERE created > @6",
        "SELECT MIN(*.age) AS mn, MAX(*.age) AS mx, AVG(*.score) AS av, SUM(*.age) AS sm FROM people",
        "SELECT DISTINCT(*.address.city) AS cities FROM people",
        "SELECT $ FROM people WHERE email = @7",
        "SELECT $ FROM people WHERE mixed = @1 OR mixed = @0",
        "SELECT name, UPPER(name) AS up, LENGTH(name) AS len, FORMAT(score, 'N2') AS fmt FROM people WHERE _id < 20",
        "SELECT $ FROM orders INCLUDE customer",
        "SELECT $ FROM auto ORDER BY _id DESC",
        "SELECT $ FROM $cols",
        "SELECT name, expression, unique, maxLevel FROM $indexes",
        "EXPLAIN SELECT $ FROM people WHERE name = @0",
        "EXPLAIN SELECT $ FROM people WHERE age > @1 ORDER BY name",
        "SELECT $ FROM people WHERE name = @0 FOR UPDATE",
    };

    private readonly Random _rnd;
    private readonly WorkloadOptions _options;
    private readonly List<string> _log = new();
    private LiteDatabase _db;
    private int _nextId = 1;
    private int _nextCustomer = 1;
    private int _nextOrder = 1;
    private int _nextFile = 1;
    private int _step;

    private Workload(WorkloadOptions options)
    {
        _options = options;
        _rnd = new Random(options.Seed);
    }

    public static IReadOnlyList<string> Run(WorkloadOptions options) => new Workload(options).Run();

    public static ConnectionString Connection(string filename, string password, string collation = null)
    {
        var cs = new ConnectionString
        {
            Filename = filename,
            Password = password,
            Connection = ConnectionType.Direct,
        };

        if (collation != null)
        {
            cs.Collation = new Collation(collation);
        }

        return cs;
    }

    private IReadOnlyList<string> Run()
    {
        Determinism.ResetRandomizer();

        _db = new LiteDatabase(Connection(_options.Filename, _options.Password, _options.Collation));

        try
        {
            if (_options.CrashCopyFilename != null)
            {
                _db.CheckpointSize = 0;
            }

            Step("collation", () => _db.Collation.ToString());
            Step("pragma_user_version", () => { _db.UserVersion = 7; return _db.UserVersion.ToString(CultureInfo.InvariantCulture); });

            for (var i = 0; i < _options.Operations; i++)
            {
                if (i == _options.Operations / 2 && _options.CrashCopyFilename == null)
                {
                    Step("rebuild", () => _db.Rebuild().ToString(CultureInfo.InvariantCulture));
                }

                RandomOperation();
            }

            // final state
            Step("final_people", () => Describe.Values(_db.GetCollection("people").FindAll()));
            Step("final_count", () => _db.GetCollection("people").Count().ToString(CultureInfo.InvariantCulture));
            Step("final_collections", () => string.Join(",", _db.GetCollectionNames().OrderBy(x => x, StringComparer.Ordinal)));

            if (_options.CheckpointAtEnd && _options.CrashCopyFilename == null)
            {
                Step("checkpoint", () => { _db.Checkpoint(); return "ok"; });
            }

            if (_options.CrashCopyFilename != null)
            {
                CopyForCrash(_options.Filename, _options.CrashCopyFilename);
            }
        }
        finally
        {
            _db.Dispose();
        }

        return _log;
    }

    private static void CopyForCrash(string source, string target)
    {
        File.Copy(source, target, true);

        var sourceLog = LogFile(source);
        var targetLog = LogFile(target);

        if (File.Exists(sourceLog))
        {
            File.Copy(sourceLog, targetLog, true);
        }
    }

    public static string LogFile(string filename) =>
        Path.Combine(Path.GetDirectoryName(filename) ?? "", Path.GetFileNameWithoutExtension(filename) + "-log" + Path.GetExtension(filename));

    private void Step(string name, Func<string> action)
    {
        _log.Add((_step++).ToString(CultureInfo.InvariantCulture) + " " + name + ": " + Describe.Guard(action));
    }

    private int RandomExistingId() => _rnd.Next(1, Math.Max(2, _nextId + 3));

    private BsonDocument NewPerson(int id)
    {
        var doc = new BsonDocument
        {
            ["_id"] = id,
            ["name"] = Generator.RandomWord(_rnd),
            ["age"] = _rnd.Next(0, 100),
            ["email"] = "user" + _rnd.Next(0, 5000).ToString(CultureInfo.InvariantCulture) + "@example.com",
            ["tags"] = new BsonArray(Enumerable.Range(0, _rnd.Next(0, 4)).Select(_ => new BsonValue(Generator.RandomWord(_rnd)))),
            ["address"] = new BsonDocument { ["city"] = Generator.RandomWord(_rnd), ["zip"] = _rnd.Next(1000, 9999) },
            ["score"] = Math.Round(_rnd.NextDouble() * 100, 3),
            ["created"] = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMinutes(_rnd.Next(0, 10_000_000)),
            ["mixed"] = Generator.RandomScalar(_rnd),
        };

        switch (_rnd.Next(20))
        {
            case 0:
                doc["blob"] = new string((char)('a' + _rnd.Next(26)), _rnd.Next(9000, 30000));
                break;
            case 1:
                var bytes = new byte[_rnd.Next(1, 20000)];
                _rnd.NextBytes(bytes);
                doc["bin"] = bytes;
                break;
            case 2:
                doc["nested"] = Generator.Create(_rnd.Next(), DocumentProfile.Nested);
                break;
        }

        return doc;
    }

    private BsonValue[] QueryArgs() => new BsonValue[]
    {
        Generator.RandomWord(_rnd),
        _rnd.Next(0, 50),
        _rnd.Next(50, 100),
        new string[] { "a%", "A%", "%e%", "_a%", "á%", "%" }[_rnd.Next(6)],
        _rnd.NextDouble() * 100,
        Generator.RandomWord(_rnd),
        new DateTime(2005, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddDays(_rnd.Next(0, 3000)),
        "user" + _rnd.Next(0, 5000).ToString(CultureInfo.InvariantCulture) + "@example.com",
    };

    private static string Read(IBsonDataReader reader)
    {
        var list = new List<BsonValue>();

        using (reader)
        {
            while (reader.Read())
            {
                list.Add(reader.Current);
            }
        }

        return Describe.Values(list);
    }

    private void RandomOperation()
    {
        var people = _db.GetCollection("people");

        switch (_rnd.Next(30))
        {
            case 0:
            case 1:
            case 2:
            case 3:
                {
                    var doc = NewPerson(_nextId++);
                    Step("insert", () => Describe.Value(people.Insert(doc)));
                    break;
                }
            case 4:
                {
                    var docs = Enumerable.Range(0, _rnd.Next(1, 40)).Select(_ => NewPerson(_nextId++)).ToList();
                    Step("insert_bulk", () => people.InsertBulk(docs, _rnd.Next(1, 20)).ToString(CultureInfo.InvariantCulture));
                    break;
                }
            case 5:
                {
                    var doc = NewPerson(RandomExistingId());
                    Step("update", () => people.Update(doc).ToString());
                    break;
                }
            case 6:
                {
                    var doc = NewPerson(RandomExistingId());
                    Step("upsert", () => people.Upsert(doc).ToString());
                    break;
                }
            case 7:
                {
                    var limit = _rnd.Next(0, 100);
                    Step("sql_update", () => Read(_db.Execute("UPDATE people SET age = age + 1, tags = UNION(tags, ['upd']) WHERE age > @0", limit)));
                    break;
                }
            case 8:
                {
                    var id = RandomExistingId();
                    Step("delete", () => people.Delete(id).ToString());
                    break;
                }
            case 9:
                {
                    var age = _rnd.Next(0, 15);
                    Step("delete_many", () => people.DeleteMany("age < @0 AND LENGTH(name) > 3", age).ToString(CultureInfo.InvariantCulture));
                    break;
                }
            case 10:
            case 11:
                {
                    var (name, expr, unique) = IndexPool[_rnd.Next(IndexPool.Length)];
                    Step("ensure_index " + name, () => people.EnsureIndex(name, expr, unique).ToString());
                    break;
                }
            case 12:
                {
                    var name = IndexPool[_rnd.Next(IndexPool.Length)].Name;
                    Step("drop_index " + name, () => people.DropIndex(name).ToString());
                    break;
                }
            case 13:
            case 14:
            case 15:
            case 16:
            case 17:
                {
                    var sql = Queries[_rnd.Next(Queries.Length)];
                    var args = QueryArgs();
                    Step("sql " + sql, () => Read(_db.Execute(sql, args)));
                    break;
                }
            case 18:
                {
                    var args = QueryArgs();
                    var skip = _rnd.Next(0, 5);
                    var limit = _rnd.Next(1, 20);
                    var field = new[] { "name", "age", "score", "LOWER(name)", "address.city", "created" }[_rnd.Next(6)];
                    var order = _rnd.Next(2) == 0 ? Query.Ascending : Query.Descending;
                    Step("api_queries", () =>
                        Describe.Values(people.Find(Query.All(field, order), skip, limit)) + " | " +
                        Describe.Value(people.FindById(args[1])) + " | " +
                        Describe.Value(people.FindOne("name = @0", args[0])) + " | " +
                        people.Count("age > @0", args[1]).ToString(CultureInfo.InvariantCulture) + " | " +
                        people.Exists("tags ANY = @0", args[0]).ToString() + " | " +
                        Describe.Values(people.Query().Where("age >= @0", args[1]).OrderBy("name").Select("{ n: name, a: age }").Skip(skip).Limit(limit).ToList()) + " | " +
                        Describe.Values(people.Query().Where("address.city = @0", args[5]).ToList()) + " | " +
                        Describe.Values(people.Find(Query.And(Query.GTE("age", args[1]), Query.LT("age", args[2])))) + " | " +
                        Describe.Values(people.Find(Query.StartsWith("name", "A"))) + " | " +
                        Describe.Values(people.Find(Query.In("age", new BsonArray { 1, 2, 3, args[1] }))));
                    break;
                }
            case 19:
                {
                    var commit = _rnd.Next(2) == 0;
                    var docs = Enumerable.Range(0, 3).Select(_ => NewPerson(_nextId++)).ToList();
                    Step("transaction " + (commit ? "commit" : "rollback"), () =>
                    {
                        var began = _db.BeginTrans();
                        var inserted = people.Insert(docs);
                        var result = commit ? _db.Commit() : _db.Rollback();
                        return began + "," + inserted + "," + result + "," + people.Count();
                    });
                    break;
                }
            case 20:
                {
                    // duplicate key (unique index may or may not exist) + duplicate _id
                    var doc = NewPerson(RandomExistingId());
                    Step("insert_duplicate", () => Describe.Value(people.Insert(doc)));
                    break;
                }
            case 21:
                {
                    var id = "file" + (_nextFile++).ToString(CultureInfo.InvariantCulture);
                    var bytes = new byte[_rnd.Next(0, _options.MaxUploadBytes)];
                    _rnd.NextBytes(bytes);
                    Step("file_upload", () =>
                    {
                        using var ms = new MemoryStream(bytes);
                        var info = _db.FileStorage.Upload(id, id + ".bin", ms, new BsonDocument { ["k"] = id });
                        return info.Id + " " + info.Length + " " + info.Chunks + " " + info.MimeType;
                    });
                    break;
                }
            case 22:
                {
                    var id = "file" + _rnd.Next(1, _nextFile + 1).ToString(CultureInfo.InvariantCulture);
                    var delete = _rnd.Next(4) == 0;
                    Step("file_read", () =>
                    {
                        if (!_db.FileStorage.Exists(id)) return "missing";
                        using var ms = new MemoryStream();
                        _db.FileStorage.Download(id, ms);
                        var hash = Convert.ToHexString(SHA256.HashData(ms.ToArray()));
                        var deleted = delete && _db.FileStorage.Delete(id);
                        return hash + " deleted=" + deleted + " files=" + string.Join(",", _db.FileStorage.FindAll().Select(f => f.Id));
                    });
                    break;
                }
            case 23:
                {
                    var customers = _db.GetCollection<Customer>("customers");
                    var orders = _db.GetCollection<Order>("orders");
                    var customer = new Customer { Id = _nextCustomer++, Name = Generator.RandomWord(_rnd) };
                    var order = new Order { Id = _nextOrder++, Customer = new Customer { Id = _rnd.Next(1, _nextCustomer + 1) }, Others = new List<Customer> { customer } };
                    Step("typed_insert", () =>
                    {
                        customers.Insert(customer);
                        orders.Insert(order);
                        var all = orders.Include(x => x.Customer).Include(x => x.Others).FindAll().ToList();
                        return string.Join(";", all.Select(o => o.Id + ":" + (o.Customer?.Name ?? "<null>") + ":" + string.Join(",", o.Others?.Select(x => x?.Name ?? "<null>") ?? Array.Empty<string>())));
                    });
                    break;
                }
            case 24:
                {
                    var auto = _db.GetCollection("auto", BsonAutoId.Int32);
                    var docs = Enumerable.Range(0, _rnd.Next(1, 5)).Select(_ => new BsonDocument { ["v"] = Generator.RandomScalar(_rnd) }).ToList();
                    Step("auto_id", () => auto.Insert(docs).ToString(CultureInfo.InvariantCulture) + " " + Describe.Values(auto.FindAll().Select(x => x["_id"])));
                    break;
                }
            case 25:
                {
                    var action = _rnd.Next(3);
                    Step("collections " + action, () =>
                    {
                        switch (action)
                        {
                            case 0:
                                var tmp = _db.GetCollection("temp");
                                tmp.Upsert(new BsonDocument { ["_id"] = _rnd.Next(1, 5), ["x"] = 1 });
                                return tmp.Count().ToString(CultureInfo.InvariantCulture);
                            case 1:
                                return _db.RenameCollection("temp", "temp_renamed").ToString();
                            default:
                                return _db.DropCollection("temp_renamed").ToString() + _db.DropCollection("temp").ToString();
                        }
                    });
                    break;
                }
            case 26:
                {
                    if (_options.CrashCopyFilename == null && _rnd.Next(3) == 0)
                    {
                        Step("checkpoint", () => { _db.Checkpoint(); return "ok"; });
                    }
                    break;
                }
            case 27:
                {
                    var id = RandomExistingId();
                    var key = new[] { "name", "age", "tags", "nested", "new_field" }[_rnd.Next(5)];
                    var value = Generator.RandomScalar(_rnd);
                    Step("partial_update", () =>
                    {
                        var doc = people.FindById(id);
                        if (doc == null) return "missing";
                        doc[key] = value;
                        doc.Remove("score");
                        return people.Update(doc).ToString();
                    });
                    break;
                }
            case 28:
                {
                    var p = _rnd.Next(0, 100);
                    Step("update_many_expr", () => people.UpdateMany("{ age: age * 2, flag: true }", "age < @0".Replace("@0", p.ToString(CultureInfo.InvariantCulture))).ToString(CultureInfo.InvariantCulture));
                    break;
                }
            default:
                {
                    Step("sql_insert", () => Read(_db.Execute("INSERT INTO people VALUES { _id: @0, name: @1, age: 1, tags: [] }", _nextId++, Generator.RandomWord(_rnd))));
                    break;
                }
        }
    }

    /// <summary>Full logical dump of a database. Only reads.</summary>
    public static string Dump(string filename, string password, bool includePageDump, bool upgrade)
    {
        var sb = new StringBuilder();

        var cs = Connection(filename, password);
        cs.Upgrade = upgrade;

        // opening may write (upgrade, log recovery): make index node levels reproducible
        Determinism.ResetRandomizer();

        using var db = new LiteDatabase(cs);

        foreach (var pragma in new[] { "USER_VERSION", "COLLATION", "TIMEOUT", "LIMIT_SIZE", "UTC_DATE", "CHECKPOINT" })
        {
            sb.Append("pragma ").Append(pragma).Append('=').AppendLine(Describe.Guard(() => Describe.Value(db.Pragma(pragma))));
        }

        foreach (var name in db.GetCollectionNames().OrderBy(x => x, StringComparer.Ordinal))
        {
            var col = db.GetCollection(name);

            sb.Append("collection ").Append(name).Append(" count=").Append(col.Count()).AppendLine();
            // FileStorage stores DateTime.Now as uploadDate: not comparable between runs
            sb.AppendLine(Describe.Guard(() => Describe.Values(col.FindAll().Select(x => { x.Remove("uploadDate"); return x; }))));

            var indexes = Describe.Guard(() => Read(db.Execute("SELECT name, expression, unique, maxLevel FROM $indexes WHERE collection = @0 ORDER BY name", name)));
            sb.Append("indexes ").AppendLine(indexes);

            foreach (var index in db.Execute("SELECT $ FROM $indexes WHERE collection = @0", name).ToEnumerable().ToList())
            {
                var expr = index["expression"].AsString;

                foreach (var order in new[] { Query.Ascending, Query.Descending })
                {
                    sb.Append("  order ").Append(index["name"].AsString).Append(' ').Append(order).Append(": ");
                    sb.AppendLine(Describe.Guard(() => Describe.Values(col.Find(Query.All(expr, order)).Select(x => x["_id"]))));
                }
            }
        }

        if (includePageDump)
        {
            sb.AppendLine("pages:");
            sb.AppendLine(Describe.Guard(() => Read(db.Execute("SELECT $ FROM $dump"))));
            sb.AppendLine(Describe.Guard(() => Read(db.Execute("SELECT $ FROM $page_list"))));
        }

        return sb.ToString();
    }
}
