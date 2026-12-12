using Avalonia.Controls;
using Avalonia.Input;
using PlainBytes.LiteDB.Studio.Features;
using PlainBytes.LiteDB.Studio.Shell;

namespace PlainBytes.LiteDB.Studio.Tests.Shell;

/// <summary>A feature registered the way later features are: a menu item, a context item and a document.</summary>
internal sealed class TestFeature : IStudioFeature
{
    public const string Kind = "test-document";

    public List<StudioContext> ContextCalls { get; } = [];

    public void Register(IStudioRegistrar registrar)
    {
        registrar.AddDocument(Kind, context => new TestDocumentViewModel(context.Node));
        registrar.AddMenu("Tools", "Open test document", context =>
        {
            context.Shell.OpenDocument(Kind, context.Node);
            return Task.CompletedTask;
        }, new KeyGesture(Key.T, KeyModifiers.Control));
        registrar.AddSidebarContext(node => node.Kind == SidebarNodeKind.Collection, "Inspect collection", context =>
        {
            ContextCalls.Add(context);
            return Task.CompletedTask;
        });
    }
}

/// <summary>A feature whose items need a writable database.</summary>
internal sealed class WritingFeature : IStudioFeature
{
    public void Register(IStudioRegistrar registrar)
    {
        registrar.AddMenu("Edit", "Drop collection", _ => Task.CompletedTask, canExecute: IsWritable);
        registrar.AddSidebarContext(node => node.Kind == SidebarNodeKind.Collection, "Drop collection", _ => Task.CompletedTask, IsWritable);
    }

    private static bool IsWritable(StudioContext context) => context.Node is { Database.Options.ReadOnly: false };
}

/// <summary>Registers menu items as given: (menu, header, group).</summary>
internal sealed class MenuFeature(params (string Menu, string Header, string? Group)[] items) : IStudioFeature
{
    public void Register(IStudioRegistrar registrar)
    {
        foreach (var (menu, header, group) in items)
        {
            registrar.AddMenu(menu, header, _ => Task.CompletedTask, group: group);
        }
    }
}

internal sealed class TestDocumentViewModel(SidebarNode? node) : IDocument, IDisposable
{
    public SidebarNode? Node { get; } = node;

    public string Title => "Test document";

    public bool IsDisposed { get; private set; }

    public void Dispose() => IsDisposed = true;
}

internal sealed class TestDocumentView : UserControl
{
    public TestDocumentView() => Content = new TextBlock { Text = "Test document view" };
}

/// <summary>A document with unsaved changes: it refuses to close until allowed.</summary>
internal sealed class GuardedDocumentViewModel : IDocument, ICloseGuard, IDisposable
{
    public string Title => "Unsaved";

    public bool AllowClose { get; set; }

    public int Asked { get; private set; }

    public bool IsDisposed { get; private set; }

    /// <summary>When set, the answer waits for this task, as a dialog would.</summary>
    public TaskCompletionSource<bool>? Answer { get; set; }

    public Task<bool> CanCloseAsync()
    {
        Asked++;
        return Answer?.Task ?? Task.FromResult(AllowClose);
    }

    public void Dispose() => IsDisposed = true;
}

internal sealed class GuardedDocumentView : UserControl;

/// <summary>A document whose view has two text boxes, to follow focus across tab switches.</summary>
internal sealed class FocusDocumentViewModel(string title) : IDocument
{
    public string Title { get; } = title;
}

internal sealed class FocusDocumentView : UserControl
{
    public FocusDocumentView() =>
        Content = new StackPanel { Children = { new TextBox { Name = "First" }, new TextBox { Name = "Second" } } };

    public TextBox First => (TextBox)((StackPanel)Content!).Children[0];

    public TextBox Second => (TextBox)((StackPanel)Content!).Children[1];
}

/// <summary>A feature whose menu item needs an open document, and whose own state can disable it.</summary>
internal sealed class DocumentCommandFeature : IStudioFeature
{
    public bool Paused { get; set; }

    public void Register(IStudioRegistrar registrar) =>
        registrar.AddMenu("Edit", "Format document", _ => Task.CompletedTask,
            canExecute: context => !Paused && context.Shell.ActiveDocument is not null);
}
