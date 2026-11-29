#if UPSTREAM
namespace LiteDbParity.Upstream;
#else
namespace LiteDbParity.Current;
#endif

internal static class Expressions
{
    /// <summary>Special expression text: returns the registered method/function signatures instead of parsing.</summary>
    public const string MethodsToken = "::methods";

    public static BsonDocument Root() => new BsonDocument
    {
        ["_id"] = 1,
        ["name"] = "John Doe",
        ["first"] = "John",
        ["last"] = "Doe",
        ["age"] = 42,
        ["height"] = 1.82,
        ["salary"] = 1234.56m,
        ["big"] = 1L << 40,
        ["active"] = true,
        ["born"] = new DateTime(1980, 5, 17, 10, 30, 15, 250, DateTimeKind.Utc),
        ["local"] = new DateTime(1999, 12, 31, 23, 59, 59, DateTimeKind.Local),
        ["tags"] = new BsonArray { "a", "b", "C", "b" },
        ["scores"] = new BsonArray { 10, 20, 30.5, 5L, 2.5m },
        ["mixed"] = new BsonArray { 1, "1", BsonValue.Null, true, new BsonDocument { ["x"] = 1 } },
        ["empty_arr"] = new BsonArray(),
        ["address"] = new BsonDocument { ["street"] = "Main St", ["city"] = "Springfield", ["zip"] = "12345", ["geo"] = new BsonArray { 1.5, -2.25 } },
        ["items"] = new BsonArray
        {
            new BsonDocument { ["name"] = "x", ["qty"] = 2, ["price"] = 1.5, ["tags"] = new BsonArray { "t1", "t2" } },
            new BsonDocument { ["name"] = "Y", ["qty"] = 3, ["price"] = 2.25m, ["tags"] = new BsonArray { "t2" } },
            new BsonDocument { ["name"] = "z", ["qty"] = 0, ["price"] = BsonValue.Null },
        },
        ["nil"] = BsonValue.Null,
        ["oid"] = new ObjectId("507f1f77bcf86cd799439011"),
        ["guid"] = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"),
        ["bin"] = new byte[] { 1, 2, 3, 255 },
        ["empty"] = "",
        ["ws"] = "  pad me  ",
        ["unicode"] = "Árvíztűrő Tükörfúrógép",
        ["num_str"] = "123.45",
        ["date_str"] = "2020-02-29T12:34:56",
        ["json_str"] = "{\"a\":1,\"b\":[1,2]}",
        ["minv"] = BsonValue.MinValue,
        ["maxv"] = BsonValue.MaxValue,
        ["neg"] = -7,
        ["dbl_nan"] = double.NaN,
    };

    /// <summary>Positional parameters @0..@4 available to every evaluated expression.</summary>
    public static BsonValue[] Args() => new BsonValue[]
    {
        10,
        "Doe",
        new BsonArray { 1, 2, 3 },
        new BsonDocument { ["k"] = "v" },
        BsonValue.Null,
    };

    public static string Info(string expression)
    {
        if (expression == MethodsToken)
        {
            var methods = BsonExpression.Methods.Select(m => m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")")
                .Concat(BsonExpression.Functions.Select(m => "fn:" + m.Name + "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")"))
                .OrderBy(x => x, StringComparer.Ordinal);

            return string.Join("\n", methods);
        }

        var expr = BsonExpression.Create(expression, Args());

        return "source=" + expr.Source +
            "\ntype=" + expr.Type +
            "\nscalar=" + expr.IsScalar +
            "\nimmutable=" + expr.IsImmutable +
            "\nfields=" + string.Join(",", expr.Fields.OrderBy(x => x, StringComparer.Ordinal)) +
            "\ntostring=" + expr.ToString() +
            "\nparams=" + Describe.Value(expr.Parameters);
    }

    public static string Evaluate(string expression, string collation)
    {
        var col = collation == null ? null : new Collation(collation);
        var expr = BsonExpression.Create(expression, Args());
        var root = Root();

        var sb = new StringBuilder();

        sb.Append("execute=").Append(Describe.Guard(() => Describe.Values(expr.Execute(root, col).ToList())));
        sb.Append("\nsource=").Append(Describe.Guard(() => Describe.Values(expr.Execute(new[] { root, Root(), new BsonDocument { ["_id"] = 2, ["name"] = "Ana", ["age"] = 7 } }, col).ToList())));

        if (expr.IsScalar)
        {
            sb.Append("\nscalar=").Append(Describe.Guard(() => Describe.Value(expr.ExecuteScalar(root, col))));
        }

        // evaluating the same instance twice must give the same answer (compiled delegates are cached)
        sb.Append("\nagain=").Append(Describe.Guard(() => Describe.Values(BsonExpression.Create(expression, Args()).Execute(root, col).ToList())));

        return sb.ToString();
    }
}
