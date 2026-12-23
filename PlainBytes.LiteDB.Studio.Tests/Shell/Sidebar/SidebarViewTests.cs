using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Shell;
using PlainBytes.LiteDB.Studio.Shell.Sidebar;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Shell.Sidebar;

public sealed class SidebarViewTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public async Task The_sidebar_shows_two_databases_with_their_groups()
    {
        var first = _folder.CreateDatabase("first.db", null, "orders", "customers");
        var second = _folder.CreateDatabase("second.db", null, "notes");
        var shell = new MainWindowViewModel([]);
        var window = new MainWindow { DataContext = shell };
        window.Show();
        try
        {
            await shell.OpenAsync(new ConnectionOptions(first));
            await shell.OpenAsync(new ConnectionOptions(second) { ReadOnly = true });
            Dispatcher.UIThread.RunJobs();

            var tree = window.GetVisualDescendants().OfType<TreeView>().Single();
            var texts = tree.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible).Select(text => text.Text).ToList();
            texts.Should().ContainInOrder("first.db", "Collections", "customers", "orders", "System collections", "second.db", "read-only", "Collections", "notes", "System collections");

            var databaseItems = tree.GetVisualDescendants().OfType<TreeViewItem>().Where(item => item.DataContext is DatabaseNodeViewModel).ToList();
            databaseItems.Should().HaveCount(2);
            var firstHeader = databaseItems[0].GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "first.db").Parent as Control;
            ToolTip.GetTip(firstHeader!).Should().Be(FilePaths.Normalize(first));

            tree.GetVisualDescendants().OfType<TreeViewItem>().Where(item => item.IsEffectivelyVisible)
                .Select(item => ControlAutomationPeer.CreatePeerForElement(item).GetName())
                .Should().Equal("first.db", "Collections", "customers", "orders", "System collections", "second.db, read-only", "Collections", "notes", "System collections");

            // A name too long for the sidebar is cut, so its tooltip shows it.
            var customers = tree.GetVisualDescendants().OfType<TextBlock>().First(text => text.Text == "customers");
            customers.TextTrimming.Should().Be(TextTrimming.CharacterEllipsis);
            ToolTip.GetTip((Control)customers.Parent!).Should().Be("customers");

            var orders = shell.Workspace.Databases[0].Collections.Items[1];
            tree.SelectedItem = orders;
            Dispatcher.UIThread.RunJobs();
            shell.SelectedNode.Should().Be(orders.Node);
            shell.Sidebar.SelectedItem.Should().BeSameAs(orders);

            shell.SelectedNode = shell.Workspace.Databases[1].Node;
            Dispatcher.UIThread.RunJobs();
            tree.SelectedItem.Should().BeSameAs(shell.Workspace.Databases[1]);
        }
        finally
        {
            await shell.ShutdownAsync();
            window.Close();
        }
    }
}
