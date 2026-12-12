using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PlainBytes.LiteDB.Studio.Features;

namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>The main window: the menu built from the feature registrations, the sidebar and the document host.</summary>
public sealed partial class MainWindowViewModel : ObservableObject, IStudioShell
{
    public MainWindowViewModel()
        : this(FeatureRegistrations.All)
    {
    }

    public MainWindowViewModel(IEnumerable<IStudioFeature> features)
    {
        Registry = new StudioRegistry(features);
        Menus = BuildMenus(Registry.Menus);
        DocumentHost.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DocumentHostViewModel.ActiveDocument))
            {
                InvalidateCommands();
            }
        };
    }

    /// <summary>The separator header: a menu item with this header draws as a separator.</summary>
    public const string Separator = "-";

    public StudioRegistry Registry { get; }

    /// <summary>The top-level menus, in the order features first used them.</summary>
    public IReadOnlyList<MenuItemViewModel> Menus { get; }

    public SidebarViewModel Sidebar { get; } = new();

    public DocumentHostViewModel DocumentHost { get; } = new();

    [ObservableProperty]
    public partial SidebarNode? SelectedNode { get; set; }

    public IReadOnlyList<IDocument> Documents => DocumentHost.Documents;

    public IDocument? ActiveDocument => DocumentHost.ActiveDocument;

    public void OpenDocument(IDocument document) => DocumentHost.Open(document);

    public IDocument OpenDocument(string kind, SidebarNode? node = null)
    {
        if (!Registry.Documents.TryGetValue(kind, out var registration))
        {
            throw new KeyNotFoundException($"No feature registered a document kind named '{kind}'.");
        }

        var document = registration.Create(new StudioContext(this, node));
        DocumentHost.Open(document);
        return document;
    }

    public Task<bool> CloseDocumentAsync(IDocument document) => DocumentHost.CloseAsync(document);

    /// <summary>The context menu items that apply to a sidebar node, in registration order.</summary>
    public IReadOnlyList<MenuItemViewModel> GetSidebarContext(SidebarNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return Registry.SidebarContexts
            .Where(registration => registration.AppliesTo(node))
            .Select(registration =>
            {
                var context = new StudioContext(this, node);
                return new MenuItemViewModel(registration.Header, Command(registration.Execute, registration.CanExecute, () => context));
            })
            .ToList();
    }

    public void InvalidateCommands()
    {
        foreach (var item in Menus.SelectMany(menu => menu.Items))
        {
            (item.Command as IRelayCommand)?.NotifyCanExecuteChanged();
        }
    }

    partial void OnSelectedNodeChanged(SidebarNode? value) => InvalidateCommands();

    private static AsyncRelayCommand Command(
        Func<StudioContext, Task> execute,
        Func<StudioContext, bool>? canExecute,
        Func<StudioContext> context) =>
        canExecute is null
            ? new AsyncRelayCommand(() => execute(context()))
            : new AsyncRelayCommand(() => execute(context()), () => canExecute(context()));

    private List<MenuItemViewModel> BuildMenus(IReadOnlyList<MenuRegistration> registrations)
    {
        var menuNames = registrations.Select(r => r.Menu).Distinct(StringComparer.Ordinal).ToList();
        var ordered = StudioRegistry.MenuOrder.Where(menuNames.Contains)
            .Concat(menuNames.Where(name => !StudioRegistry.MenuOrder.Contains(name)));

        var menus = new List<MenuItemViewModel>();
        foreach (var name in ordered)
        {
            var menu = new MenuItemViewModel(name);
            var groups = registrations.Where(r => r.Menu == name).GroupBy(r => r.Group, StringComparer.Ordinal);
            foreach (var group in groups)
            {
                if (menu.Items.Count > 0)
                {
                    menu.Items.Add(new MenuItemViewModel(Separator));
                }

                foreach (var registration in group)
                {
                    var command = Command(registration.Execute, registration.CanExecute, () => new StudioContext(this, SelectedNode));
                    menu.Items.Add(new MenuItemViewModel(registration.Header, command, registration.Gesture));
                }
            }

            menus.Add(menu);
        }

        return menus;
    }
}
