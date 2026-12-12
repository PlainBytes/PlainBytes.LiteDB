namespace PlainBytes.LiteDB.Studio.Features.FileStorage;

/// <summary>
/// How far an upload or download has got. <see cref="BytesTotal"/> is -1 while the size is not
/// known, such as for a source stream that cannot seek; the last report of a finished transfer
/// always has <see cref="BytesDone"/> equal to <see cref="BytesTotal"/>.
/// </summary>
public readonly record struct TransferProgress(long BytesDone, long BytesTotal)
{
    public bool IsTotalKnown => BytesTotal >= 0;

    /// <summary>The share done, from 0 to 1, or null while the total is not known.</summary>
    public double? Fraction => BytesTotal switch
    {
        < 0 => null,
        0 => 1,
        _ => Math.Min(1, (double)BytesDone / BytesTotal),
    };
}
