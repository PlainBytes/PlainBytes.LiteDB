using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using PlainBytes.LiteDB.Studio.Features.Workspace;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.SqlEditor;

/// <summary>
/// The splitter between the editor and the results moves only those two: the editor grows by
/// what the results lose and the other way round, and the parameters bar under the editor keeps
/// its height.
/// </summary>
public sealed class SqlEditorSplitterTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaTheory]
    [InlineData(80)]
    [InlineData(-80)]
    public async Task The_results_splitter_moves_only_the_editor_and_the_results(double drag)
    {
        var file = _folder.CreateDatabase("orders.db", null, "orders");
        var shell = new MainWindowViewModel([new WorkspaceFeature(), new SqlEditorFeature(null, confirmSave: SqlEditorPrompts.DontSave)]);
        var window = new MainWindow { DataContext = shell, Width = 1000, Height = 700 };
        try
        {
            window.Show();
            await shell.OpenAsync(new ConnectionOptions(file));
            shell.OpenDocument(SqlEditorFeature.DocumentKind, shell.Workspace.Databases[0].Node);
            Settle();
            var view = window.GetVisualDescendants().OfType<SqlEditorView>().Single();
            var editor = Named<Grid>(view, "EditorGrid");
            var parameters = Named<Border>(view, "ParametersBar");
            var splitter = view.GetVisualDescendants().OfType<GridSplitter>()
                .Single(s => s.ResizeDirection == GridResizeDirection.Rows);
            var root = (Grid)splitter.Parent!;
            var results = root.Children.Single(child => Grid.GetRow(child) == 2);
            double editorBefore = editor.Bounds.Height;
            double parametersBefore = parameters.Bounds.Height;
            double resultsBefore = results.Bounds.Height;
            editorBefore.Should().BeGreaterThan(100);
            resultsBefore.Should().BeGreaterThan(100);

            var start = splitter.TranslatePoint(new Point(splitter.Bounds.Width / 2, splitter.Bounds.Height / 2), window)!.Value;
            window.MouseMove(start);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(start + new Point(0, drag / 2));
            window.MouseMove(start + new Point(0, drag));
            window.MouseUp(start + new Point(0, drag), MouseButton.Left);
            Settle();

            editor.Bounds.Height.Should().BeApproximately(editorBefore + drag, 1);
            results.Bounds.Height.Should().BeApproximately(resultsBefore - drag, 1);
            parameters.Bounds.Height.Should().Be(parametersBefore);
            root.RowDefinitions[1].ActualHeight.Should().Be(1);
        }
        finally
        {
            window.Close();
            await shell.ShutdownAsync();
        }
    }

    private static T Named<T>(Visual view, string name) where T : Control =>
        view.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    // Lays the window out and renders it, as hit testing reads the rendered scene.
    private static void Settle()
    {
        for (int i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }
}
