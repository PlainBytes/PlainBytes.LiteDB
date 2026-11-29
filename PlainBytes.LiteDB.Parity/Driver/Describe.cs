#if UPSTREAM
namespace LiteDbParity.Upstream;
#else
namespace LiteDbParity.Current;
#endif

/// <summary>
/// Lossless, fully type-annotated, culture-invariant text representation of BSON values.
/// Two values have the same description if and only if they have the same type and the same content
/// (including document key order, DateTime kind, double bit pattern and decimal scale).
/// </summary>
internal static class Describe
{
    public static string Value(BsonValue value)
    {
        var sb = new StringBuilder();
        Append(sb, value);
        return sb.ToString();
    }

    public static string Values(IEnumerable<BsonValue> values)
    {
        var sb = new StringBuilder("[");
        var first = true;

        foreach (var value in values)
        {
            if (!first) sb.Append(',');
            Append(sb, value);
            first = false;
        }

        return sb.Append(']').ToString();
    }

    public static void Append(StringBuilder sb, BsonValue value)
    {
        if (value is null)
        {
            sb.Append("<c#null>");
            return;
        }

        switch (value.Type)
        {
            case BsonType.MinValue: sb.Append("min"); break;
            case BsonType.Null: sb.Append("null"); break;
            case BsonType.MaxValue: sb.Append("max"); break;
            case BsonType.Int32: sb.Append("i32:").Append(value.AsInt32.ToString(CultureInfo.InvariantCulture)); break;
            case BsonType.Int64: sb.Append("i64:").Append(value.AsInt64.ToString(CultureInfo.InvariantCulture)); break;
            case BsonType.Double:
                var d = value.AsDouble;
                sb.Append("dbl:").Append(d.ToString("R", CultureInfo.InvariantCulture))
                    .Append('|').Append(BitConverter.DoubleToInt64Bits(d).ToString("x16"));
                break;
            case BsonType.Decimal:
                var m = value.AsDecimal;
                sb.Append("dec:").Append(m.ToString(CultureInfo.InvariantCulture)).Append('|');
                foreach (var bit in decimal.GetBits(m)) sb.Append(bit.ToString("x8"));
                break;
            case BsonType.String: sb.Append("str:"); AppendString(sb, value.AsString); break;
            case BsonType.Binary: sb.Append("bin:").Append(Convert.ToHexString(value.AsBinary)); break;
            case BsonType.ObjectId: sb.Append("oid:").Append(Convert.ToHexString(value.AsObjectId.ToByteArray())); break;
            case BsonType.Guid: sb.Append("guid:").Append(value.AsGuid.ToString("D")); break;
            case BsonType.Boolean: sb.Append(value.AsBoolean ? "true" : "false"); break;
            case BsonType.DateTime:
                var dt = value.AsDateTime;
                sb.Append("date:").Append(dt.Ticks.ToString(CultureInfo.InvariantCulture)).Append('|').Append(dt.Kind);
                break;
            case BsonType.Document:
                sb.Append('{');
                var firstKey = true;
                foreach (var element in value.AsDocument)
                {
                    if (!firstKey) sb.Append(',');
                    AppendString(sb, element.Key);
                    sb.Append(':');
                    Append(sb, element.Value);
                    firstKey = false;
                }
                sb.Append('}');
                break;
            case BsonType.Array:
                sb.Append('[');
                var firstItem = true;
                foreach (var item in value.AsArray)
                {
                    if (!firstItem) sb.Append(',');
                    Append(sb, item);
                    firstItem = false;
                }
                sb.Append(']');
                break;
            default:
                sb.Append("unknown-type:").Append((int)value.Type);
                break;
        }
    }

    public static void AppendString(StringBuilder sb, string value)
    {
        sb.Append('"');

        foreach (var c in value)
        {
            if (c == '"' || c == '\\')
            {
                sb.Append('\\').Append(c);
            }
            else if (c < 0x20 || c > 0x7e)
            {
                sb.Append("\\u").Append(((int)c).ToString("x4"));
            }
            else
            {
                sb.Append(c);
            }
        }

        sb.Append('"');
    }

    public static string Hex(byte[] bytes) => Convert.ToHexString(bytes);

    public static byte[] FromHex(string hex) => Convert.FromHexString(hex);

    /// <summary>Exception description used for error parity: type name, LiteDB error code and message.</summary>
    public static string Error(Exception ex)
    {
        // unwrap reflection/aggregate wrappers so that the meaningful exception is compared
        while ((ex is System.Reflection.TargetInvocationException || ex is AggregateException) && ex.InnerException != null)
        {
            ex = ex.InnerException;
        }

        var code = ex is LiteException lite ? lite.ErrorCode.ToString(CultureInfo.InvariantCulture) : "-";

        // type names inside messages differ only by namespace between the two libraries
        var message = ex.Message.Replace("PlainBytes.LiteDB.", "LiteDB.");

        // PARITY_STACK=1 appends stack traces (diagnostics only: makes upstream/current outputs differ)
        var stack = Environment.GetEnvironmentVariable("PARITY_STACK") == "1" ? "\n" + ex : "";

        return ParityConstants.ErrorPrefix + ex.GetType().Name + " [" + code + "] " + message + stack;
    }

    public static string Guard(Func<string> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex)
        {
            return Error(ex);
        }
    }
}
