#if UPSTREAM
namespace LiteDbParity.Upstream;
#else
namespace LiteDbParity.Current;
#endif

/// <summary>
/// Deterministic document generator. The same seed/profile yields the same logical document in both drivers,
/// because it only uses System.Random(seed) and the shared BsonValue API.
/// </summary>
internal static class Generator
{
    private static readonly string[] AsciiWords =
    {
        "alpha", "Bravo", "CHARLIE", "delta", "echo", "Foxtrot", "golf", "hotel", "India", "juliet",
        "", " ", "  padded  ", "a", "A", "ab", "Ab", "aB", "10", "9", "-1", "1e3", "null", "true",
        "O'Reilly", "back\\slash", "quote\"inside", "tab\there", "line\nbreak", "cr\rlf\n",
    };

    private static readonly string[] UnicodeWords =
    {
        "Árpád", "árvíztűrő tükörfúrógép", "ÁRVÍZTŰRŐ TÜKÖRFÚRÓGÉP", "Ana", "Ána", "Ánã", "ana lucia",
        "straße", "STRASSE", "ß", "ss", "æble", "Æble", "ø", "ç", "Ç", "İstanbul", "ıi", "Iİ",
        "日本語", "中文字符", "한국어", "Ελληνικά", "русский", "עברית", "العربية",
        "emoji 😀", "👍🏽", "𝄞 clef", "\u0000zero", "ctl\u0001\u0002\u001f", "del\u007f", "\u2028sep\u2029",
        "combining e\u0301", "precomposed é", "\ufeffbom", "\ufffd",
    };

    private static readonly string[] Keys =
    {
        "name", "Name2", "value", "x", "y", "z", "nested", "list", "a_b", "a-b", "a.b?", "$sys", "_hidden", "camelCase",
        "PascalCase", "UPPER", "with space", "1number", "k", "kk", "kkk",
    };

    private static readonly string[] UnicodeKeys =
    {
        "név", "ÁRVÍZ", "日本", "ключ", "κλειδί", "emoji😀", "straße", "ç", "combining_e\u0301",
    };

    public static BsonDocument Create(int seed, DocumentProfile profile)
    {
        var rnd = new Random(seed);

        return profile switch
        {
            DocumentProfile.Scalars => Scalars(rnd, seed),
            DocumentProfile.Nested => Nested(rnd, seed),
            DocumentProfile.Large => Large(rnd, seed),
            DocumentProfile.Unicode => Unicode(rnd, seed),
            DocumentProfile.InvalidUnicode => InvalidUnicode(rnd, seed),
            _ => throw new ArgumentOutOfRangeException(nameof(profile)),
        };
    }

    /// <summary>Every BSON type with its edge-case values, plus a few random ones.</summary>
    public static IEnumerable<KeyValuePair<string, BsonValue>> EdgeCaseValues()
    {
        yield return new("null", BsonValue.Null);
        yield return new("min", BsonValue.MinValue);
        yield return new("max", BsonValue.MaxValue);

        yield return new("i32_0", new BsonValue(0));
        yield return new("i32_1", new BsonValue(1));
        yield return new("i32_m1", new BsonValue(-1));
        yield return new("i32_min", new BsonValue(int.MinValue));
        yield return new("i32_max", new BsonValue(int.MaxValue));

        yield return new("i64_0", new BsonValue(0L));
        yield return new("i64_min", new BsonValue(long.MinValue));
        yield return new("i64_max", new BsonValue(long.MaxValue));
        yield return new("i64_i32max_p1", new BsonValue((long)int.MaxValue + 1));
        yield return new("i64_i32min_m1", new BsonValue((long)int.MinValue - 1));

        yield return new("dbl_0", new BsonValue(0d));
        yield return new("dbl_neg0", new BsonValue(-0d));
        yield return new("dbl_1_5", new BsonValue(1.5d));
        yield return new("dbl_1299_995", new BsonValue(1299.995d));
        yield return new("dbl_0_1", new BsonValue(0.1d));
        yield return new("dbl_1e_10", new BsonValue(1e-10d));
        yield return new("dbl_1e30", new BsonValue(1e30d));
        yield return new("dbl_min", new BsonValue(double.MinValue));
        yield return new("dbl_max", new BsonValue(double.MaxValue));
        yield return new("dbl_eps", new BsonValue(double.Epsilon));
        yield return new("dbl_nan", new BsonValue(double.NaN));
        yield return new("dbl_pinf", new BsonValue(double.PositiveInfinity));
        yield return new("dbl_ninf", new BsonValue(double.NegativeInfinity));
        yield return new("dbl_int_like", new BsonValue(42d));

        yield return new("dec_0", new BsonValue(0m));
        yield return new("dec_0_1", new BsonValue(0.1m));
        yield return new("dec_scale", new BsonValue(1.000m));
        yield return new("dec_min", new BsonValue(decimal.MinValue));
        yield return new("dec_max", new BsonValue(decimal.MaxValue));
        yield return new("dec_small", new BsonValue(0.0000000000000000000000000001m));

        yield return new("str_empty", new BsonValue(""));
        yield return new("str_ascii", new BsonValue("hello world"));
        yield return new("str_accent", new BsonValue("Árvíztűrő"));
        yield return new("str_emoji", new BsonValue("😀👍🏽"));
        yield return new("str_zero", new BsonValue("a\0b"));

        yield return new("bin_empty", new BsonValue(Array.Empty<byte>()));
        yield return new("bin_small", new BsonValue(new byte[] { 0, 1, 2, 0xfe, 0xff }));

        yield return new("oid_empty", new BsonValue(ObjectId.Empty));
        yield return new("oid_fixed", new BsonValue(new ObjectId("507f1f77bcf86cd799439011")));
        yield return new("oid_max", new BsonValue(new ObjectId("ffffffffffffffffffffffff")));

        yield return new("guid_empty", new BsonValue(Guid.Empty));
        yield return new("guid_fixed", new BsonValue(new Guid("0f8fad5b-d9cb-469f-a165-70867728950e")));

        yield return new("bool_false", new BsonValue(false));
        yield return new("bool_true", new BsonValue(true));

        yield return new("date_min", new BsonValue(DateTime.MinValue));
        yield return new("date_max", new BsonValue(DateTime.MaxValue));
        yield return new("date_utc", new BsonValue(new DateTime(2020, 2, 29, 23, 59, 58, 999, DateTimeKind.Utc)));
        yield return new("date_utc_subms", new BsonValue(new DateTime(2020, 2, 29, 23, 59, 58, 999, DateTimeKind.Utc).AddTicks(1234)));
        yield return new("date_unspecified", new BsonValue(new DateTime(2001, 1, 1, 12, 0, 0, DateTimeKind.Unspecified)));
        yield return new("date_local", new BsonValue(new DateTime(2010, 6, 15, 8, 30, 0, DateTimeKind.Local)));
        yield return new("date_epoch", new BsonValue(new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        yield return new("date_pre_epoch", new BsonValue(new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

        yield return new("doc_empty", new BsonDocument());
        yield return new("arr_empty", new BsonArray());
    }

    private static BsonDocument Scalars(Random rnd, int seed)
    {
        var doc = new BsonDocument { ["_id"] = seed };

        foreach (var pair in EdgeCaseValues())
        {
            doc[pair.Key] = pair.Value;
        }

        // random values, appended in random order
        for (var i = 0; i < 20; i++)
        {
            doc["r" + i.ToString(CultureInfo.InvariantCulture)] = RandomScalar(rnd);
        }

        return doc;
    }

    private static BsonDocument Nested(Random rnd, int seed)
    {
        var doc = new BsonDocument { ["_id"] = new BsonValue((long)seed) };

        doc["tree"] = RandomTree(rnd, 0, 5);
        doc["array_of_docs"] = new BsonArray(Enumerable.Range(0, rnd.Next(1, 6)).Select(_ => (BsonValue)RandomTree(rnd, 2, 4)));
        doc["array_of_arrays"] = new BsonArray(Enumerable.Range(0, 3).Select(_ => (BsonValue)new BsonArray(Enumerable.Range(0, rnd.Next(0, 4)).Select(__ => RandomScalar(rnd)))));
        doc["deep"] = Deep(20);
        doc["mixed"] = new BsonArray(Enumerable.Range(0, 10).Select(_ => RandomScalar(rnd)));

        // _id not first: serializer must still write _id first
        var reordered = new BsonDocument();
        reordered["first"] = 1;
        foreach (var element in doc) reordered[element.Key] = element.Value;
        reordered["removed"] = "will be removed";
        reordered["after_removed"] = 2;
        reordered.Remove("removed");
        reordered["re_added"] = 3;

        return reordered;
    }

    private static BsonDocument Large(Random rnd, int seed)
    {
        var doc = new BsonDocument { ["_id"] = new BsonValue(new Guid(seed, 0, 0, new byte[8])) };

        doc["big_ascii"] = new string('x', 9000 + rnd.Next(0, 5000));
        doc["big_unicode"] = string.Concat(Enumerable.Range(0, 3000).Select(i => UnicodeWords[(i + seed) % UnicodeWords.Length]));

        var bytes = new byte[20000 + rnd.Next(0, 10000)];
        rnd.NextBytes(bytes);
        doc["big_binary"] = bytes;

        doc["many_ints"] = new BsonArray(Enumerable.Range(0, 3000).Select(i => new BsonValue(i * (seed + 1))));
        doc["many_keys"] = new BsonDocument(Enumerable.Range(0, 500).ToDictionary(i => "key" + i.ToString(CultureInfo.InvariantCulture), i => RandomScalar(rnd)));

        return doc;
    }

    private static BsonDocument Unicode(Random rnd, int seed)
    {
        var doc = new BsonDocument { ["_id"] = UnicodeWords[seed % UnicodeWords.Length] + seed.ToString(CultureInfo.InvariantCulture) };

        foreach (var key in UnicodeKeys)
        {
            doc[key] = UnicodeWords[rnd.Next(UnicodeWords.Length)];
        }

        for (var i = 0; i < UnicodeWords.Length; i++)
        {
            doc["w" + i.ToString(CultureInfo.InvariantCulture)] = UnicodeWords[i];
        }

        doc["words"] = new BsonArray(UnicodeWords.Select(x => new BsonValue(x)));

        return doc;
    }

    private static BsonDocument InvalidUnicode(Random rnd, int seed)
    {
        return new BsonDocument
        {
            ["_id"] = seed,
            ["lone_high"] = "abc\ud800def",
            ["lone_low"] = "\udc00",
            ["reversed_pair"] = "\ude00\ud83d",
        };
    }

    public static BsonValue RandomScalar(Random rnd)
    {
        switch (rnd.Next(12))
        {
            case 0: return BsonValue.Null;
            case 1: return rnd.Next(int.MinValue, int.MaxValue);
            case 2: return (long)rnd.Next() * rnd.Next() * (rnd.Next(2) == 0 ? -1 : 1);
            case 3: return Math.Round((rnd.NextDouble() - 0.5) * 1e6, rnd.Next(0, 8));
            case 4: return (decimal)Math.Round((rnd.NextDouble() - 0.5) * 1e6, 4);
            case 5: return AsciiWords[rnd.Next(AsciiWords.Length)];
            case 6: return UnicodeWords[rnd.Next(UnicodeWords.Length)];
            case 7:
                var bytes = new byte[rnd.Next(0, 40)];
                rnd.NextBytes(bytes);
                return bytes;
            case 8:
                var oid = new byte[12];
                rnd.NextBytes(oid);
                return new ObjectId(oid);
            case 9:
                var g = new byte[16];
                rnd.NextBytes(g);
                return new Guid(g);
            case 10: return rnd.Next(2) == 0;
            default:
                return new DateTime(1950, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(rnd.NextDouble() * 4e12);
        }
    }

    private static BsonValue RandomTree(Random rnd, int depth, int maxDepth)
    {
        if (depth >= maxDepth || rnd.Next(4) == 0)
        {
            return RandomScalar(rnd);
        }

        if (rnd.Next(2) == 0)
        {
            var doc = new BsonDocument();
            var count = rnd.Next(0, 6);
            for (var i = 0; i < count; i++)
            {
                doc[Keys[rnd.Next(Keys.Length)]] = RandomTree(rnd, depth + 1, maxDepth);
            }
            return doc;
        }
        else
        {
            var arr = new BsonArray();
            var count = rnd.Next(0, 6);
            for (var i = 0; i < count; i++)
            {
                arr.Add(RandomTree(rnd, depth + 1, maxDepth));
            }
            return arr;
        }
    }

    private static BsonValue Deep(int depth)
    {
        BsonValue current = "leaf";

        for (var i = 0; i < depth; i++)
        {
            current = i % 2 == 0
                ? new BsonDocument { ["level"] = i, ["child"] = current }
                : new BsonArray { i, current };
        }

        return current;
    }

    public static string RandomWord(Random rnd) =>
        rnd.Next(3) == 0 ? UnicodeWords[rnd.Next(UnicodeWords.Length)] : AsciiWords[rnd.Next(AsciiWords.Length)];

    public static IReadOnlyList<string> Words => AsciiWords.Concat(UnicodeWords).ToArray();
}
