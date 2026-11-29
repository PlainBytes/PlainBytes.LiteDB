using System;
using System.Collections.Generic;
using System.Linq;
using PlainBytes.LiteDB.Parity.Tests.Infrastructure;
using Xunit;

namespace PlainBytes.LiteDB.Parity.Tests;

public class BsonJsonParityTests
{
    public static IEnumerable<object[]> Documents()
    {
        foreach (var profile in Enum.GetValues<DocumentProfile>())
        {
            var count = profile switch
            {
                DocumentProfile.Large => 5,
                DocumentProfile.InvalidUnicode => 2,
                _ => 25,
            };

            for (var seed = 0; seed < count; seed++)
            {
                yield return new object[] { profile, seed };
            }
        }
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Serialize_Bytes_Are_Identical(DocumentProfile profile, int seed)
    {
        var key = $"bson/{profile}/{seed}";

        Check.Same(key + "/describe", d => d.DescribeGeneratedDocument(seed, profile));
        Check.Same(key + "/bytes", d => d.GenerateDocument(seed, profile));
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Deserialize_Each_Others_Bytes(DocumentProfile profile, int seed)
    {
        var key = $"bson/{profile}/{seed}";
        var upstreamBytes = Drivers.Upstream.GenerateDocument(seed, profile);
        var currentBytes = Drivers.Current.GenerateDocument(seed, profile);

        if (upstreamBytes.StartsWith(ParityConstants.ErrorPrefix, StringComparison.Ordinal))
        {
            return; // serializer failure itself is checked by Serialize_Bytes_Are_Identical
        }

        foreach (var (source, bytes) in new[] { ("upstream", upstreamBytes), ("current", currentBytes) })
        {
            foreach (var utc in new[] { false, true })
            {
                Check.Same($"{key}/read-{source}-utc{utc}", d => d.DescribeBson(bytes, utc));
            }

            Check.Same($"{key}/roundtrip-{source}", d => d.BsonRoundTrip(bytes));
            Check.Same($"{key}/fields-{source}", d => d.DescribeBsonWithFields(bytes, new[] { "_id", "NAME", "x", "tree", "big_ascii", "w1", "missing" }));
        }
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Json_Is_Identical(DocumentProfile profile, int seed)
    {
        var key = $"json/{profile}/{seed}";
        var bytes = Drivers.Upstream.GenerateDocument(seed, profile);

        if (bytes.StartsWith(ParityConstants.ErrorPrefix, StringComparison.Ordinal))
        {
            return;
        }

        foreach (var culture in new[] { "en-US", "de-DE", "hu-HU" })
        {
            using var _ = new CultureScope(culture);

            foreach (var pretty in new[] { false, true })
            {
                Check.Same($"{key}/{culture}/pretty{pretty}", d => d.BsonToJson(bytes, pretty));

                var json = Drivers.Upstream.BsonToJson(bytes, pretty);
                Check.Same($"{key}/{culture}/parse-pretty{pretty}", d => d.DescribeJson(json));
            }
        }
    }

    public static IEnumerable<object[]> JsonInputs() => new[]
    {
        "", " ", "null", "true", "false", "TRUE", "nul", "1", "-1", "0", "-0", "01", "1.0", "1.5", "-1.5e3", "1E400", "1e-400",
        "2147483647", "2147483648", "-2147483648", "-2147483649", "9223372036854775807", "9223372036854775808", "0x10", ".5", "5.", "+1",
        "\"\"", "\"abc\"", "'single'", "\"esc \\\" \\\\ \\/ \\b \\f \\n \\r \\t\"", "\"\\u00e1\\u00C9\"", "\"\\ud83d\\ude00\"", "\"\\ud800\"", "\"\\uZZZZ\"",
        "\"unterminated", "\"raw\ttab\"", "\"Árvíztűrő 日本 😀\"",
        "[]", "[1,2,3]", "[1,]", "[,1]", "[[[[[]]]]]", "[1 2]", "{}", "{\"a\":1}", "{a:1}", "{'a':1}", "{\"a\":1,}", "{\"a\" 1}", "{\"a\":1 \"b\":2}",
        "{\"a\":1,\"A\":2}", "{\"_id\":5,\"x\":{\"y\":[1,{\"z\":null}]}}", "{\"b\":1,\"_id\":2,\"a\":3}", "{\"$id\":1}", "{\"a.b\":1}", "{\"\":1}",
        "{\"$date\":\"2020-01-01T00:00:00Z\"}", "{\"$date\":\"2020-01-01T10:00:00.1234567+02:00\"}", "{\"$date\":\"2020-01-01\"}",
        "{\"$date\":{\"$numberLong\":\"1577836800000\"}}", "{\"$date\":1577836800000}", "{\"$date\":\"invalid\"}",
        "{\"$numberLong\":\"123\"}", "{\"$numberLong\":\"abc\"}", "{\"$numberLong\":123}", "{\"$numberDecimal\":\"1.10\"}", "{\"$numberDecimal\":\"1e2\"}",
        "{\"$oid\":\"507f1f77bcf86cd799439011\"}", "{\"$oid\":\"bad\"}", "{\"$guid\":\"0f8fad5b-d9cb-469f-a165-70867728950e\"}", "{\"$guid\":\"bad\"}",
        "{\"$binary\":\"AQID\"}", "{\"$binary\":\"!!\"}", "{\"$minValue\":\"1\"}", "{\"$maxValue\":\"1\"}", "{\"$minValue\":1}",
        "{\"$date\":\"2020-01-01T00:00:00Z\",\"extra\":1}", "{\"$numberLong\":\"1\",\"$numberDecimal\":\"2\"}",
        "{\"a\":/* comment */1}", "// c\n1", "[1] trailing", "{\"a\":1}{\"b\":2}", "  {  \"a\"  :  [  1  ,  2  ]  }  ",
        "{\"a\":NaN}", "{\"a\":Infinity}", "{\"a\":undefined}",
    }.Select(x => new object[] { x });

    [Theory]
    [MemberData(nameof(JsonInputs))]
    public void Json_Parse_Is_Identical(string json)
    {
        Check.Same("json-parse/" + json, d => d.DescribeJson(json));
    }

    [Fact]
    public void Edge_Case_Values_Json_And_Bson()
    {
        // all edge case values together in a single document, under several cultures
        foreach (var culture in new[] { "en-US", "de-DE", "fr-FR", "ar-SA", "th-TH", "fa-IR" })
        {
            using var _ = new CultureScope(culture);

            var bytes = Drivers.Upstream.GenerateDocument(1, DocumentProfile.Scalars);

            Check.Same($"edge/{culture}/bytes", d => d.GenerateDocument(1, DocumentProfile.Scalars));
            Check.Same($"edge/{culture}/json", d => d.BsonToJson(bytes, false));
            Check.Same($"edge/{culture}/json-pretty", d => d.BsonToJson(bytes, true));
        }
    }
}
