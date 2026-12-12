using PlainBytes.LiteDB.Studio.Features.OpenDatabase;

namespace PlainBytes.LiteDB.Studio.Features;

/// <summary>
/// Every Studio feature, in menu order. Add one line per feature.
/// </summary>
public static class FeatureRegistrations
{
    public static IReadOnlyList<IStudioFeature> All { get; } =
    [
        new OpenDatabaseFeature(),
    ];
}
