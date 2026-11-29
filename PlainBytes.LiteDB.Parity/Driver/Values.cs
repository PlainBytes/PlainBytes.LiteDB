#if UPSTREAM
namespace LiteDbParity.Upstream;
#else
namespace LiteDbParity.Current;
#endif

/// <summary>Curated values for comparison / conversion parity.</summary>
internal static class Values
{
    public static readonly IReadOnlyList<KeyValuePair<string, Func<BsonValue>>> Curated = Build();

    private static IReadOnlyList<KeyValuePair<string, Func<BsonValue>>> Build()
    {
        var list = new List<KeyValuePair<string, Func<BsonValue>>>();

        void Add(string name, Func<BsonValue> factory) => list.Add(new(name, factory));

        Add("null", () => BsonValue.Null);
        Add("min", () => BsonValue.MinValue);
        Add("max", () => BsonValue.MaxValue);

        Add("i32:0", () => 0);
        Add("i32:1", () => 1);
        Add("i32:-1", () => -1);
        Add("i32:2", () => 2);
        Add("i32:max", () => int.MaxValue);
        Add("i32:min", () => int.MinValue);
        Add("i64:1", () => 1L);
        Add("i64:2", () => 2L);
        Add("i64:big", () => 1L << 40);
        Add("i64:max", () => long.MaxValue);
        Add("i64:min", () => long.MinValue);
        Add("dbl:1", () => 1d);
        Add("dbl:1.5", () => 1.5d);
        Add("dbl:-0", () => -0d);
        Add("dbl:0.1", () => 0.1d);
        Add("dbl:1/3", () => 1d / 3d);
        Add("dbl:1e15+0.3", () => 1e15 + 0.3);
        Add("dbl:2^53", () => 9007199254740992d);
        Add("dbl:2^53+1(long)", () => 9007199254740993L);
        Add("dbl:1e30", () => 1e30);
        Add("dbl:nan", () => double.NaN);
        Add("dbl:+inf", () => double.PositiveInfinity);
        Add("dbl:-inf", () => double.NegativeInfinity);
        Add("dbl:max", () => double.MaxValue);
        Add("dec:1", () => 1m);
        Add("dec:1.0", () => 1.0m);
        Add("dec:1.5", () => 1.5m);
        Add("dec:0.1", () => 0.1m);
        Add("dec:1/3", () => 1m / 3m);
        Add("dec:max", () => decimal.MaxValue);

        foreach (var s in new[] { "", " ", "a", "A", "b", "B", "á", "Á", "a\u0301", "ana", "Ana", "ANA", "Ána", "ß", "ss", "SS", "æ", "ae", "ä", "z", "10", "9", "ı", "i", "I", "İ", "日本", "😀", "a\0", "a\0b" })
        {
            Add("str:" + s, () => s);
        }

        Add("bin:empty", () => Array.Empty<byte>());
        Add("bin:00", () => new byte[] { 0 });
        Add("bin:01", () => new byte[] { 1 });
        Add("bin:0102", () => new byte[] { 1, 2 });
        Add("bin:02", () => new byte[] { 2 });
        Add("bin:ff", () => new byte[] { 0xff });

        Add("oid:empty", () => ObjectId.Empty);
        Add("oid:a", () => new ObjectId("507f1f77bcf86cd799439011"));
        Add("oid:b", () => new ObjectId("507f1f77bcf86cd799439012"));
        Add("oid:c", () => new ObjectId("607f1f77bcf86cd799439000"));
        Add("oid:max", () => new ObjectId("ffffffffffffffffffffffff"));

        Add("guid:empty", () => Guid.Empty);
        Add("guid:a", () => new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"));
        Add("guid:b", () => new Guid("ff8fad5b-d9cb-469f-a165-70867728950e"));
        Add("guid:c", () => new Guid("0f8fad5b-d9cb-469f-a165-70867728950f"));

        Add("bool:false", () => false);
        Add("bool:true", () => true);

        Add("date:min", () => DateTime.MinValue);
        Add("date:max", () => DateTime.MaxValue);
        Add("date:utc", () => new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc));
        Add("date:utc+1ms", () => new DateTime(2020, 1, 1, 12, 0, 0, 1, DateTimeKind.Utc));
        Add("date:utc+1tick", () => new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Utc).AddTicks(1));
        Add("date:local", () => new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Local));
        Add("date:unspecified", () => new DateTime(2020, 1, 1, 12, 0, 0, DateTimeKind.Unspecified));

        Add("doc:{}", () => new BsonDocument());
        Add("doc:{a:1}", () => new BsonDocument { ["a"] = 1 });
        Add("doc:{A:1}", () => new BsonDocument { ["A"] = 1 });
        Add("doc:{a:1.0}", () => new BsonDocument { ["a"] = 1.0 });
        Add("doc:{a:2}", () => new BsonDocument { ["a"] = 2 });
        Add("doc:{b:1}", () => new BsonDocument { ["b"] = 1 });
        Add("doc:{a:1,b:2}", () => new BsonDocument { ["a"] = 1, ["b"] = 2 });
        Add("doc:{b:2,a:1}", () => new BsonDocument { ["b"] = 2, ["a"] = 1 });
        Add("doc:{a:'x'}", () => new BsonDocument { ["a"] = "x" });
        Add("doc:{a:'X'}", () => new BsonDocument { ["a"] = "X" });

        Add("arr:[]", () => new BsonArray());
        Add("arr:[1]", () => new BsonArray { 1 });
        Add("arr:[1.0]", () => new BsonArray { 1.0 });
        Add("arr:[1,2]", () => new BsonArray { 1, 2 });
        Add("arr:[2]", () => new BsonArray { 2 });
        Add("arr:[2,1]", () => new BsonArray { 2, 1 });
        Add("arr:['a']", () => new BsonArray { "a" });
        Add("arr:['A']", () => new BsonArray { "A" });
        Add("arr:[null]", () => new BsonArray { BsonValue.Null });

        return list;
    }

    private static string Sign(Func<int> compare)
    {
        try
        {
            var r = compare();
            return r < 0 ? "<" : r > 0 ? ">" : "=";
        }
        catch (Exception ex)
        {
            return "E(" + ex.GetType().Name + ")";
        }
    }

    private static string Bool(Func<bool> f)
    {
        try
        {
            return f() ? "T" : "F";
        }
        catch (Exception ex)
        {
            return "E(" + ex.GetType().Name + ")";
        }
    }

    public static string CompareMatrix(string collation)
    {
        var col = collation == null ? null : new Collation(collation);
        var sb = new StringBuilder();

        foreach (var left in Curated)
        {
            sb.Append(left.Key).Append(" =>");

            foreach (var right in Curated)
            {
                var l = left.Value();
                var r = right.Value();

                sb.Append(' ')
                    .Append(Sign(() => col == null ? l.CompareTo(r) : l.CompareTo(r, col)))
                    .Append(Bool(() => l.Equals(r)))
                    .Append(Bool(() => l == r))
                    .Append(Bool(() => l != r))
                    .Append(Bool(() => l < r))
                    .Append(Bool(() => l >= r));

                if (col != null)
                {
                    sb.Append(Bool(() => col.Equals(l, r)));
                }
            }

            sb.AppendLine();
        }

        // string-only comparer
        if (col != null)
        {
            var strings = Curated.Where(x => x.Key.StartsWith("str:", StringComparison.Ordinal)).Select(x => x.Value().AsString).ToArray();

            foreach (var l in strings)
            {
                sb.Append("cmp ");
                Describe.AppendString(sb, l);
                sb.Append(" =>");

                foreach (var r in strings)
                {
                    sb.Append(' ').Append(Sign(() => col.Compare(l, r)));
                }

                sb.AppendLine();
            }

            sb.Append("collation: ").Append(col.LCID).Append(' ').Append(col.Culture.Name).Append(' ').Append(col.SortOptions).Append(' ').Append(col.ToString()).AppendLine();
        }

        return sb.ToString();
    }

    private static string Try(Func<string> f)
    {
        try
        {
            return f();
        }
        catch (Exception ex)
        {
            return "E(" + ex.GetType().Name + ")";
        }
    }

    public static string Conversions()
    {
        var sb = new StringBuilder();

        foreach (var pair in Curated)
        {
            var v = pair.Value();

            sb.Append(pair.Key).Append(':');
            sb.Append(" type=").Append(v.Type);
            sb.Append(" i32=").Append(Try(() => v.AsInt32.ToString(CultureInfo.InvariantCulture)));
            sb.Append(" i64=").Append(Try(() => v.AsInt64.ToString(CultureInfo.InvariantCulture)));
            sb.Append(" dbl=").Append(Try(() => v.AsDouble.ToString("R", CultureInfo.InvariantCulture)));
            sb.Append(" dec=").Append(Try(() => v.AsDecimal.ToString(CultureInfo.InvariantCulture)));
            sb.Append(" bool=").Append(Try(() => v.AsBoolean.ToString()));
            sb.Append(" str=").Append(Try(() => v.AsString));
            sb.Append(" date=").Append(Try(() => v.AsDateTime.Ticks.ToString(CultureInfo.InvariantCulture)));
            sb.Append(" oid=").Append(Try(() => v.AsObjectId?.ToString()));
            sb.Append(" guid=").Append(Try(() => v.AsGuid.ToString()));
            sb.Append(" bin=").Append(Try(() => v.AsBinary == null ? "<null>" : Convert.ToHexString(v.AsBinary)));
            sb.Append(" doc=").Append(Try(() => v.AsDocument == null ? "<null>" : Describe.Value(v.AsDocument)));
            sb.Append(" arr=").Append(Try(() => v.AsArray == null ? "<null>" : Describe.Value(v.AsArray)));
            sb.Append(" isnum=").Append(v.IsNumber);
            sb.Append(" tostring=").Append(Try(() => v.ToString()));
            sb.Append(" raw=").Append(Try(() => v.RawValue?.GetType().Name ?? "<null>"));
            sb.Append(" plus=").Append(Try(() => Describe.Value(v + v)));
            sb.Append(" minus1=").Append(Try(() => Describe.Value(v - 1)));
            sb.Append(" mul2=").Append(Try(() => Describe.Value(v * 2)));
            sb.Append(" div2=").Append(Try(() => Describe.Value(v / 2)));
            sb.Append(" plusdbl=").Append(Try(() => Describe.Value(v + 0.5)));
            sb.Append(" plusdec=").Append(Try(() => Describe.Value(v + 0.5m)));
            sb.Append(" plusstr=").Append(Try(() => Describe.Value(v + "s")));
            sb.AppendLine();
        }

        return sb.ToString();
    }

    public static string ObjectIdVectors()
    {
        var sb = new StringBuilder();

        string Info(ObjectId o) =>
            $"{o} ts={o.Timestamp} m={o.Machine} pid={o.Pid} inc={o.Increment} created={o.CreationTime.Ticks}|{o.CreationTime.Kind} bytes={Convert.ToHexString(o.ToByteArray())}";

        foreach (var hex in new[] { "000000000000000000000000", "507f1f77bcf86cd799439011", "FFFFFFFFFFFFFFFFFFFFFFFF", "5f3a1b2c3d4e5f6a7b8c9d0e", "0123456789abcdef01234567" })
        {
            sb.AppendLine(Try(() => Info(new ObjectId(hex))));
        }

        foreach (var bad in new[] { "", "xyz", "507f1f77bcf86cd79943901", "507f1f77bcf86cd7994390111", "zz7f1f77bcf86cd799439011" })
        {
            sb.AppendLine("bad '" + bad + "': " + Try(() => Info(new ObjectId(bad))));
        }

        sb.AppendLine(Try(() => Info(new ObjectId(1600000000, 0x123456, 0x7fff, 0x00abcdef))));
        sb.AppendLine(Try(() => Info(new ObjectId(-1, -1, -1, -1))));
        sb.AppendLine(Try(() => Info(new ObjectId(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }, 2))));
        sb.AppendLine(Try(() => Info(new ObjectId(new ObjectId("507f1f77bcf86cd799439011")))));
        sb.AppendLine("empty: " + Info(ObjectId.Empty));

        var ordered = new[]
        {
            "507f1f77bcf86cd799439011", "507f1f77bcf86cd799439012", "407f1f77bcf86cd799439012", "507f1f77bdf86cd799439011",
            "507f1f77bcf86ce799439011", "507f1f77bcf86cd799439111", "FFFFFFFF0000000000000000", "8000000000000000000000ff",
        }.Select(x => new ObjectId(x)).ToList();

        foreach (var a in ordered)
        {
            sb.Append(a).Append(':');
            foreach (var b in ordered)
            {
                sb.Append(' ').Append(Sign(() => a.CompareTo(b))).Append(Bool(() => a.Equals(b))).Append(Bool(() => a == b));
            }
            sb.AppendLine();
        }

        // NewObjectId: only structural properties are deterministic
        var n1 = ObjectId.NewObjectId();
        var n2 = ObjectId.NewObjectId();
        sb.AppendLine($"new: increasing={n2.CompareTo(n1) > 0} sameMachine={n1.Machine == n2.Machine} samePid={n1.Pid == n2.Pid} len={n1.ToString().Length}");

        return sb.ToString();
    }
}
