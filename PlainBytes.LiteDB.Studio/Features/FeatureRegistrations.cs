using PlainBytes.LiteDB.Studio.Features.CloseTab;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using PlainBytes.LiteDB.Studio.Features.DatabaseAdmin;
using PlainBytes.LiteDB.Studio.Features.FileStorage;
using PlainBytes.LiteDB.Studio.Features.ImportExport;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.SystemCollections;
using PlainBytes.LiteDB.Studio.Features.Workspace;

namespace PlainBytes.LiteDB.Studio.Features;

/// <summary>
/// Every Studio feature, in menu order. Add one line per feature.
/// </summary>
public static class FeatureRegistrations
{
    public static IReadOnlyList<IStudioFeature> All { get; } =
    [
        new OpenDatabaseFeature(),
        new WorkspaceFeature(),
        new CollectionBrowserFeature(),
        new FileStorageFeature(),
        new SqlEditorFeature(),
        new DatabaseAdminFeature(),
        new SystemCollectionsFeature(),
        new ImportExportFeature(),
        new CloseTabFeature(),
    ];
}
