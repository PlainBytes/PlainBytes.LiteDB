using PlainBytes.LiteDB.Studio.Features.SqlEditor;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

/// <summary>Answers for the SQL tabs' close prompts, so a test that closes its window shows no dialog.</summary>
internal static class SqlEditorPrompts
{
    /// <summary>Closes a tab with unsaved changes without saving them.</summary>
    public static Task<UnsavedChoice> DontSave(SqlEditorViewModel query) => Task.FromResult(UnsavedChoice.DontSave);
}
