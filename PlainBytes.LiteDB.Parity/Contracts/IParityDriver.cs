using System.Collections.Generic;

namespace PlainBytes.LiteDB.Parity;

/// <summary>
/// Library-neutral surface used by the parity tests. One implementation is compiled against upstream
/// LiteDB (NuGet) and one against PlainBytes.LiteDB, from the very same source files (see Driver/).
/// Every member only exchanges library-neutral data (strings, hex encoded bytes), so the outputs of the
/// two implementations can be compared for equality.
/// Members never throw: failures are returned as text starting with <see cref="ParityConstants.ErrorPrefix"/>.
/// </summary>
public interface IParityDriver
{
    string Name { get; }

    /// <summary>
    /// Force initialization of culture dependent statics (Collation.Default captures the current culture on first use).
    /// Returns the default collation.
    /// </summary>
    string Initialize();

    #region BSON / JSON

    /// <summary>Deterministically builds a document for the given seed/profile and returns its BSON bytes (hex).</summary>
    string GenerateDocument(int seed, DocumentProfile profile);

    /// <summary>Same document as <see cref="GenerateDocument"/>, described as a fully type-annotated tree.</summary>
    string DescribeGeneratedDocument(int seed, DocumentProfile profile);

    /// <summary>Deserialize BSON bytes, return a fully type-annotated description of the document.</summary>
    string DescribeBson(string bsonHex, bool utcDate);

    /// <summary>Deserialize then serialize again (hex).</summary>
    string BsonRoundTrip(string bsonHex);

    /// <summary>Deserialize with a field projection (BsonSerializer.Deserialize fields argument).</summary>
    string DescribeBsonWithFields(string bsonHex, string[] fields);

    /// <summary>BSON bytes to JSON text.</summary>
    string BsonToJson(string bsonHex, bool pretty);

    /// <summary>JSON text to type-annotated description of the parsed value.</summary>
    string DescribeJson(string json);

    #endregion

    #region Values

    /// <summary>Names of the curated values used by <see cref="CompareMatrix"/>.</summary>
    IReadOnlyList<string> CompareValueNames { get; }

    /// <summary>For each pair (i, j) of curated values: sign of CompareTo, Equals, == and GetHashCode equality.</summary>
    string CompareMatrix(string collation);

    /// <summary>Description of value conversions (AsInt32, AsDouble, ToString, implicit operators, arithmetic) of the curated values.</summary>
    string ValueConversions();

    /// <summary>ObjectId parsing/formatting/ordering for fixed vectors.</summary>
    string ObjectIdVectors();

    #endregion

    #region Expressions

    /// <summary>Parse an expression and describe it (Source, Type, IsScalar, Fields, ToString...).</summary>
    string ExpressionInfo(string expression);

    /// <summary>Evaluate an expression against the expression test document (see Driver/ExpressionData.cs).</summary>
    string Evaluate(string expression, string collation);

    #endregion

    #region Mapper / LINQ

    IReadOnlyList<string> MapperCases { get; }

    /// <summary>BsonMapper.ToDocument of the named case (type-annotated description).</summary>
    string MapperToDocument(string caseName);

    /// <summary>ToDocument, ToObject, ToDocument again (type-annotated description).</summary>
    string MapperRoundTrip(string caseName);

    IReadOnlyList<string> LinqCases { get; }

    /// <summary>LINQ predicate/selector translated to BsonExpression source.</summary>
    string LinqToExpression(string caseName);

    #endregion

    #region Database

    /// <summary>Run a deterministic workload and return the observable result of every operation.</summary>
    IReadOnlyList<string> RunWorkload(WorkloadOptions options);

    /// <summary>
    /// Open an existing database (read operations only, though opening may run recovery/checkpoint/upgrade)
    /// and return a full logical dump. With <paramref name="includePageDump"/> the $dump and $page_list
    /// system collections are included as well.
    /// </summary>
    string Dump(string filename, string password, bool includePageDump, bool upgrade = false);

    #endregion
}

public enum DocumentProfile
{
    /// <summary>All BSON types, small values, edge cases.</summary>
    Scalars,

    /// <summary>Nested documents and arrays.</summary>
    Nested,

    /// <summary>Large strings/binaries, documents bigger than a page.</summary>
    Large,

    /// <summary>Unicode keys and values, surrogate pairs, control characters.</summary>
    Unicode,

    /// <summary>Strings with unpaired surrogates (serializer is expected to fail).</summary>
    InvalidUnicode,
}

public sealed record WorkloadOptions
{
    public string Filename { get; init; }
    public string Password { get; init; }

    /// <summary>Collation string for new databases (e.g. "en-US/IgnoreCase"), null for default.</summary>
    public string Collation { get; init; }

    public int Seed { get; init; }
    public int Operations { get; init; } = 200;

    /// <summary>Upper bound for FileStorage uploads (keeps golden files small).</summary>
    public int MaxUploadBytes { get; init; } = 600_000;

    /// <summary>Run CHECKPOINT at the end (before closing).</summary>
    public bool CheckpointAtEnd { get; init; } = true;

    /// <summary>
    /// When set, the data file and log file are copied to this path (and its "-log" sibling) before the
    /// database is disposed, simulating a crash with an un-checkpointed log. Auto-checkpoint is disabled.
    /// </summary>
    public string CrashCopyFilename { get; init; }
}

public static class ParityConstants
{
    public const string ErrorPrefix = "!ERROR ";
}
