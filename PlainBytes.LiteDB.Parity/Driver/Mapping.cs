#if UPSTREAM
namespace LiteDbParity.Upstream;
#else
namespace LiteDbParity.Current;
#endif

using System.Linq.Expressions;

#region Models

public enum Color { Red, Green = 5, Blue = -1 }

[Flags]
public enum Perm { None = 0, Read = 1, Write = 2, Exec = 4 }

public class AllTypes
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string Padded { get; set; }
    public string Empty { get; set; }
    public string NullString { get; set; }
    public DateTime Created { get; set; }
    public DateTime CreatedLocal { get; set; }
    public DateTimeOffset Offset { get; set; }
    public decimal Price { get; set; }
    public double Ratio { get; set; }
    public float Single { get; set; }
    public bool Active { get; set; }
    public Guid Key { get; set; }
    public ObjectId Oid { get; set; }
    public byte[] Data { get; set; }
    public char Letter { get; set; }
    public long Big { get; set; }
    public uint UInt { get; set; }
    public ulong ULong { get; set; }
    public short Short { get; set; }
    public ushort UShort { get; set; }
    public byte Byte { get; set; }
    public sbyte SByte { get; set; }
    public TimeSpan Span { get; set; }
    public int? NullableSet { get; set; }
    public int? NullableNull { get; set; }
    public Color Color { get; set; }
    public Perm Perm { get; set; }
    public Uri Uri { get; set; }
    public BsonDocument RawDoc { get; set; }
    public BsonValue RawValue { get; set; }
    public object Dynamic { get; set; }
}

public class Child
{
    public string Name { get; set; }
    public int Qty { get; set; }
}

public class Collections
{
    public int Id { get; set; }
    public List<int> Ints { get; set; }
    public int[] Array { get; set; }
    public IList<string> IList { get; set; }
    public IEnumerable<int> Enumerable { get; set; }
    public ICollection<string> ICollection { get; set; }
    public HashSet<string> Set { get; set; }
    public ISet<int> ISet { get; set; }
    public Dictionary<string, int> Dict { get; set; }
    public IDictionary<string, Child> IDict { get; set; }
    public Dictionary<int, string> IntKeyDict { get; set; }
    public List<Child> Children { get; set; }
    public Child[] ChildArray { get; set; }
    public List<List<int>> Jagged { get; set; }
    public List<object> Objects { get; set; }
    public List<int> EmptyList { get; set; }
    public List<int> NullList { get; set; }
}

public abstract class Shape
{
    public int Id { get; set; }
    public string Label { get; set; }
}

public class Circle : Shape
{
    public double Radius { get; set; }
}

public class Square : Shape
{
    public double Side { get; set; }
}

public class Drawing
{
    public int Id { get; set; }
    public List<Shape> Shapes { get; set; }
    public Shape Main { get; set; }
    public object Anything { get; set; }
}

public class Attributed
{
    [BsonId]
    public string Code { get; set; }

    [BsonField("renamed_field")]
    public string Original { get; set; }

    [BsonIgnore]
    public string Ignored { get; set; }

    public string ReadOnlyComputed => "computed";

    public string PrivateSetter { get; private set; } = "private";

    internal string InternalProp { get; set; } = "internal";

    public string PublicField = "field";
}

public class CtorOnly
{
    [BsonCtor]
    public CtorOnly(int id, string name)
    {
        Id = id;
        Name = name;
    }

    public int Id { get; }
    public string Name { get; }
}

public record PersonRecord(int Id, string First, string Last);

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; }
}

public class Order
{
    public int Id { get; set; }

    [BsonRef("customers")]
    public Customer Customer { get; set; }

    [BsonRef("customers")]
    public List<Customer> Others { get; set; }
}

public class NamingStyles
{
    public int Id { get; set; }
    public string FirstName { get; set; }
    public string HTTPServerURL { get; set; }
    public int someValue { get; set; }
}

public class CustomIdName
{
    public int CustomIdNameId { get; set; }
    public string Value { get; set; }
}

public class GuidIdEntity
{
    public Guid Id { get; set; }
    public string Value { get; set; }
}

public class LinqModel
{
    public int Id { get; set; }
    public string Name { get; set; }
    public int Age { get; set; }
    public decimal Price { get; set; }
    public double Ratio { get; set; }
    public bool Active { get; set; }
    public DateTime Created { get; set; }
    public int? NInt { get; set; }
    public Color Color { get; set; }
    public List<string> Tags { get; set; }
    public int[] Ints { get; set; }
    public List<Child> Children { get; set; }
    public Dictionary<string, string> Dict { get; set; }
    public Child Single { get; set; }
    public Guid Key { get; set; }
    public ObjectId Oid { get; set; }
    public long Big { get; set; }
}

#endregion

internal static class Mapping
{
    private static readonly DateTime Fixed = new DateTime(2021, 3, 4, 5, 6, 7, 890, DateTimeKind.Utc);

    private sealed record Case(Func<BsonMapper> Mapper, Type Type, Func<object> Create);

    private static readonly Dictionary<string, Case> Cases = new(StringComparer.Ordinal)
    {
        ["AllTypes"] = new(() => new BsonMapper(), typeof(AllTypes), CreateAllTypes),
        ["AllTypes_NoTrim_NoEmptyNull_EnumInt"] = new(() => new BsonMapper { TrimWhitespace = false, EmptyStringToNull = false, EnumAsInteger = true }, typeof(AllTypes), CreateAllTypes),
        ["AllTypes_SerializeNull"] = new(() => new BsonMapper { SerializeNullValues = true }, typeof(AllTypes), CreateAllTypes),
        ["AllTypes_LocalDates"] = new(() => new BsonMapper(), typeof(AllTypes), () => { var x = CreateAllTypes(); x.Created = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Local); return x; }),
        ["Collections"] = new(() => new BsonMapper(), typeof(Collections), CreateCollections),
        ["Polymorphic"] = new(() => new BsonMapper(), typeof(Drawing), CreateDrawing),
        ["Attributed"] = new(() => new BsonMapper(), typeof(Attributed), () => new Attributed { Code = "C1", Original = "orig", Ignored = "ignored" }),
        ["Attributed_IncludeFields_NonPublic"] = new(() => new BsonMapper { IncludeFields = true, IncludeNonPublic = true }, typeof(Attributed), () => new Attributed { Code = "C1", Original = "orig", Ignored = "ignored" }),
        ["CtorOnly"] = new(() => new BsonMapper(), typeof(CtorOnly), () => new CtorOnly(7, "seven")),
        ["Record"] = new(() => new BsonMapper(), typeof(PersonRecord), () => new PersonRecord(3, "Ada", "Lovelace")),
        ["DbRef"] = new(() => new BsonMapper(), typeof(Order), () => new Order { Id = 1, Customer = new Customer { Id = 9, Name = "Cust" }, Others = new List<Customer> { new Customer { Id = 10 }, new Customer { Id = 11, Name = "x" } } }),
        ["DbRef_Null"] = new(() => new BsonMapper(), typeof(Order), () => new Order { Id = 2 }),
        ["CamelCase"] = new(() => new BsonMapper().UseCamelCase(), typeof(NamingStyles), () => new NamingStyles { Id = 1, FirstName = "f", HTTPServerURL = "u", someValue = 2 }),
        ["LowerCaseDelimiter"] = new(() => new BsonMapper().UseLowerCaseDelimiter('_'), typeof(NamingStyles), () => new NamingStyles { Id = 1, FirstName = "f", HTTPServerURL = "u", someValue = 2 }),
        ["TypeNameId"] = new(() => new BsonMapper(), typeof(CustomIdName), () => new CustomIdName { CustomIdNameId = 5, Value = "v" }),
        ["GuidId"] = new(() => new BsonMapper(), typeof(GuidIdEntity), () => new GuidIdEntity { Id = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"), Value = "v" }),
        ["EntityBuilder"] = new(() =>
        {
            var m = new BsonMapper();
            m.Entity<Customer>().Id(x => x.Name, false).Field(x => x.Id, "cust_no");
            return m;
        }, typeof(Customer), () => new Customer { Id = 4, Name = "key" }),
        ["RegisterType"] = new(() =>
        {
            var m = new BsonMapper();
            m.RegisterType<Uri>(u => "URI:" + u.AbsoluteUri, b => new Uri(b.AsString.Substring(4)));
            m.RegisterType<DateTimeOffset>(d => d.UtcTicks, b => new DateTimeOffset(b.AsInt64, TimeSpan.Zero));
            return m;
        }, typeof(AllTypes), CreateAllTypes),
        ["Anonymous"] = new(() => new BsonMapper(), null, () => new { Id = 1, Name = "anon", Nested = new { A = 1, B = new[] { 1, 2 } }, When = Fixed }),
        ["BsonDocumentAsEntity"] = new(() => new BsonMapper(), typeof(BsonDocument), () => new BsonDocument { ["_id"] = 1, ["x"] = "y" }),
        ["DictionaryAsEntity"] = new(() => new BsonMapper(), typeof(Dictionary<string, object>), () => new Dictionary<string, object> { ["_id"] = 1, ["a"] = "b", ["n"] = 2.5, ["list"] = new List<object> { 1, "x" } }),
    };

    public static IReadOnlyList<string> Names => Cases.Keys.ToList();

    private static AllTypes CreateAllTypes() => new AllTypes
    {
        Id = 1,
        Name = "Name",
        Padded = "  padded  ",
        Empty = "",
        NullString = null,
        Created = Fixed.AddTicks(4321),
        CreatedLocal = new DateTime(2019, 7, 1, 10, 0, 0, DateTimeKind.Local),
        Offset = new DateTimeOffset(2021, 3, 4, 5, 6, 7, 890, TimeSpan.FromHours(2)),
        Price = 12.345m,
        Ratio = 0.1,
        Single = 1.1f,
        Active = true,
        Key = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"),
        Oid = new ObjectId("507f1f77bcf86cd799439011"),
        Data = new byte[] { 1, 2, 3 },
        Letter = 'Ő',
        Big = long.MaxValue,
        UInt = uint.MaxValue,
        ULong = ulong.MaxValue,
        Short = short.MinValue,
        UShort = ushort.MaxValue,
        Byte = 200,
        SByte = -100,
        Span = TimeSpan.FromMinutes(90.5),
        NullableSet = 5,
        NullableNull = null,
        Color = Color.Blue,
        Perm = Perm.Read | Perm.Exec,
        Uri = new Uri("https://example.com/a?b=c"),
        RawDoc = new BsonDocument { ["inner"] = 1 },
        RawValue = new BsonArray { 1, "two" },
        Dynamic = new Child { Name = "dyn", Qty = 3 },
    };

    private static Collections CreateCollections() => new Collections
    {
        Id = 2,
        Ints = new List<int> { 3, 1, 2 },
        Array = new[] { 9, 8 },
        IList = new List<string> { "a", "b" },
        Enumerable = new[] { 1, 2, 3 }.Select(x => x * 2),
        ICollection = new List<string> { "c" },
        Set = new HashSet<string> { "s1" },
        ISet = new HashSet<int> { 42 },
        Dict = new Dictionary<string, int> { ["one"] = 1, ["two"] = 2 },
        IDict = new Dictionary<string, Child> { ["c"] = new Child { Name = "child", Qty = 1 } },
        IntKeyDict = new Dictionary<int, string> { [1] = "a", [2] = "b" },
        Children = new List<Child> { new Child { Name = "c1", Qty = 1 }, new Child { Name = "c2", Qty = 2 } },
        ChildArray = new[] { new Child { Name = "arr", Qty = 0 } },
        Jagged = new List<List<int>> { new List<int> { 1 }, new List<int>() },
        Objects = new List<object> { 1, "x", 2.5, new Child { Name = "o" }, null },
        EmptyList = new List<int>(),
        NullList = null,
    };

    private static Drawing CreateDrawing() => new Drawing
    {
        Id = 3,
        Shapes = new List<Shape> { new Circle { Id = 1, Label = "c", Radius = 2 }, new Square { Id = 2, Label = "s", Side = 3 } },
        Main = new Square { Id = 3, Side = 1 },
        Anything = new Circle { Id = 4, Radius = 0.5 },
    };

    public static string ToDocument(string name)
    {
        var c = Cases[name];
        var mapper = c.Mapper();
        var obj = c.Create();

        return Describe.Value(mapper.ToDocument(c.Type ?? obj.GetType(), obj));
    }

    public static string RoundTrip(string name)
    {
        var c = Cases[name];
        var mapper = c.Mapper();
        var obj = c.Create();
        var type = c.Type ?? obj.GetType();

        var doc = mapper.ToDocument(type, obj);
        var back = mapper.ToObject(type, doc);
        var doc2 = mapper.ToDocument(type, back);

        return "type=" + back.GetType().Name + "\n" + Describe.Value(doc2) + "\nserialize=" + Describe.Value(mapper.Serialize(type, obj));
    }

    #region LINQ

    private static readonly BsonMapper LinqMapper = new BsonMapper();

    private static string Expr<T>(Expression<Func<LinqModel, T>> e) => LinqMapper.GetExpression(e).Source;

    private static readonly Dictionary<string, Func<string>> Linq = BuildLinq();

    private static Dictionary<string, Func<string>> BuildLinq()
    {
        var captured = 30;
        var capturedName = "Jo";
        var date = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var ids = new[] { 1, 2, 3 };
        var list = new List<string> { "a", "b" };
        var child = new Child { Name = "c", Qty = 4 };

        return new Dictionary<string, Func<string>>(StringComparer.Ordinal)
        {
            ["id_eq"] = () => Expr(x => x.Id == 1),
            ["id_neq"] = () => Expr(x => x.Id != 1),
            ["captured"] = () => Expr(x => x.Age > captured),
            ["captured_member"] = () => Expr(x => x.Name == child.Name && x.Age < child.Qty),
            ["and_or_not"] = () => Expr(x => (x.Age > 18 && x.Active) || !x.Active),
            ["starts_with"] = () => Expr(x => x.Name.StartsWith("J")),
            ["starts_with_captured"] = () => Expr(x => x.Name.StartsWith(capturedName)),
            ["ends_with"] = () => Expr(x => x.Name.EndsWith("e")),
            ["contains"] = () => Expr(x => x.Name.Contains("oh")),
            ["equals_method"] = () => Expr(x => x.Name.Equals("John")),
            ["to_upper"] = () => Expr(x => x.Name.ToUpper() == "JOHN"),
            ["to_lower_trim"] = () => Expr(x => x.Name.ToLower().Trim()),
            ["substring"] = () => Expr(x => x.Name.Substring(1, 2)),
            ["length"] = () => Expr(x => x.Name.Length > 3),
            ["is_null_or_empty"] = () => Expr(x => string.IsNullOrEmpty(x.Name)),
            ["is_null_or_whitespace"] = () => Expr(x => string.IsNullOrWhiteSpace(x.Name)),
            ["string_format"] = () => Expr(x => string.Format("{0}-{1}", x.Name, x.Age)),
            ["concat"] = () => Expr(x => x.Name + "!" + x.Age),
            ["nullable_eq_null"] = () => Expr(x => x.NInt == null),
            ["nullable_has_value"] = () => Expr(x => x.NInt.HasValue),
            ["nullable_value"] = () => Expr(x => x.NInt.Value > 1),
            ["enum_eq"] = () => Expr(x => x.Color == Color.Green),
            ["date_cmp"] = () => Expr(x => x.Created > date),
            ["date_year"] = () => Expr(x => x.Created.Year == 2020),
            ["date_add"] = () => Expr(x => x.Created.AddDays(1)),
            ["date_now"] = () => Expr(x => x.Created < DateTime.Now),
            ["math"] = () => Expr(x => Math.Abs(x.Ratio) + Math.Round(x.Ratio, 2) + Math.Pow(x.Ratio, 2)),
            ["arith"] = () => Expr(x => (x.Age + 1) * 2 - x.Age / 3),
            ["decimal_cmp"] = () => Expr(x => x.Price >= 10.5m),
            ["array_any"] = () => Expr(x => x.Tags.Any(t => t == "a")),
            ["array_all"] = () => Expr(x => x.Ints.All(i => i > 0)),
            ["array_contains"] = () => Expr(x => x.Tags.Contains("a")),
            ["in_list"] = () => Expr(x => ids.Contains(x.Id)),
            ["in_list2"] = () => Expr(x => list.Contains(x.Name)),
            ["array_index"] = () => Expr(x => x.Ints[0]),
            ["list_index"] = () => Expr(x => x.Tags[1]),
            ["array_count"] = () => Expr(x => x.Tags.Count),
            ["array_length"] = () => Expr(x => x.Ints.Length),
            ["array_count_method"] = () => Expr(x => x.Children.Count()),
            ["select_sum"] = () => Expr(x => x.Children.Select(c => c.Qty).Sum()),
            ["where_select"] = () => Expr(x => x.Children.Where(c => c.Qty > 1).Select(c => c.Name)),
            ["dict"] = () => Expr(x => x.Dict["key"]),
            ["nested"] = () => Expr(x => x.Single.Name),
            ["guid_eq"] = () => Expr(x => x.Key == Guid.Empty),
            ["oid_eq"] = () => Expr(x => x.Oid == ObjectId.Empty),
            ["new_anon"] = () => Expr(x => new { x.Id, x.Name, Upper = x.Name.ToUpper() }),
            ["new_entity"] = () => Expr(x => new Child { Name = x.Name, Qty = x.Age }),
            ["identity"] = () => Expr(x => x),
            ["ternary"] = () => Expr(x => x.Age > 18 ? "adult" : "minor"),
            ["coalesce"] = () => Expr(x => x.Name ?? "none"),
            ["compare_to"] = () => Expr(x => x.Name.CompareTo("M") > 0),
            ["to_string"] = () => Expr(x => x.Age.ToString()),
            ["parse"] = () => Expr(x => int.Parse(x.Name)),
            ["convert"] = () => Expr(x => Convert.ToInt32(x.Ratio)),
            ["modulo"] = () => Expr(x => x.Big % 2 == 0),
            ["big_ops"] = () => Expr(x => x.Big * 2 > 100L),
            ["bool_member"] = () => Expr(x => x.Active),
            ["bool_eq_false"] = () => Expr(x => x.Active == false),
        };
    }

    public static IReadOnlyList<string> LinqNames => Linq.Keys.ToList();

    public static string LinqToExpression(string name) => Linq[name]();

    #endregion
}
