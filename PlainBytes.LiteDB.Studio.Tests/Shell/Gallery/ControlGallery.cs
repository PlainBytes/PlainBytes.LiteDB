using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.CodeCompletion;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;

namespace PlainBytes.LiteDB.Studio.Tests.Shell.Gallery;

/// <summary>The groups of controls the gallery shows, one window each.</summary>
public enum GalleryFamily
{
    Accent,
    Buttons,
    Choices,
    Lists,
    Popups,
    ScrollBars,
    Splitters,
}

/// <summary>A popup the gallery opened, and the control it shows, found once it is open.</summary>
public sealed record GalleryPopup(string Name, Func<Control?> Root);

/// <summary>A control that scrolls, and the orientations of the scroll bars it should show.</summary>
public sealed record GalleryScroller(Control Scroller, params Orientation[] Bars);

/// <summary>The pointer state a stage puts the family's controls in.</summary>
public enum GalleryState
{
    Rest,
    Hover,
    Pressed,
}

/// <summary>
/// A state of the gallery: the popups it opens together. A popup that needs focus, such as the
/// completion window or the auto-complete list, closes when another control takes it, so those
/// open in stages of their own, one after the other.
/// </summary>
public sealed class GalleryStage(string name, GalleryState state = GalleryState.Rest)
{
    private readonly List<Action> _openers = [];
    private readonly List<Action> _closers = [];
    private readonly List<GalleryPopup> _popups = [];

    public string Name { get; } = name;

    /// <summary>
    /// The render frames the stage settles for before its frame is taken. A stage with a
    /// transition, such as a tooltip's fade-in, settles longer, so its frame shows the end of it.
    /// </summary>
    public int SettleFrames { get; init; } = 5;

    /// <summary>
    /// Hover and pressed stages force the :pointerover or :pressed pseudo-class on the family's
    /// controls and on their template parts, as a pointer over them would set it.
    /// </summary>
    public GalleryState State { get; } = state;

    /// <summary>The popups this stage opens, by name.</summary>
    public IReadOnlyList<GalleryPopup> Popups => _popups;

    /// <summary>Opens the stage's popups. The window must be showing.</summary>
    public void Open()
    {
        foreach (var open in _openers)
        {
            open();
            Dispatcher.UIThread.RunJobs();
        }
    }

    /// <summary>Closes the popups <see cref="Open"/> opened.</summary>
    public void Close()
    {
        foreach (var close in Enumerable.Reverse(_closers))
        {
            close();
        }

        Dispatcher.UIThread.RunJobs();
    }

    internal void Opens(Action open, Action close)
    {
        _openers.Add(open);
        _closers.Add(close);
    }

    internal void Shows(string name, Func<Control?> root) => _popups.Add(new GalleryPopup(name, root));

    /// <summary>Names popups the caller opened itself, for the stage to check.</summary>
    public GalleryStage AddPopups(IEnumerable<GalleryPopup> popups)
    {
        _popups.AddRange(popups);
        return this;
    }
}

/// <summary>A row of the gallery's data grid.</summary>
public sealed record GalleryRow(string Name, int Count);

/// <summary>
/// One panel of the controls the Studio uses, built for a family of style rules. The panel
/// is shown in a window first; each of its <see cref="Stages"/> then opens some of its popups,
/// which headless windows host in their overlay layer, so they are in the window's tree and frame,
/// or puts its controls in a pointer state. Only the family's subjects are audited, so a family
/// passes once its own rules are met, whatever the other controls on show still look like.
/// </summary>
public sealed class ControlGallery
{
    private readonly List<GalleryStage> _stages = [];
    private readonly List<Control> _subjects = [];
    private readonly List<GalleryScroller> _scrollers = [];
    private readonly WrapPanel _panel = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(16) };

    private readonly Control? _screen;

    private ControlGallery(GalleryFamily family)
    {
        Family = family;
    }

    private ControlGallery(Control screen)
    {
        _screen = screen;
        _subjects.Add(screen);
    }

    /// <summary>The family the gallery shows, or none for a real screen, which every family's rules apply to.</summary>
    public GalleryFamily? Family { get; }

    /// <summary>Whether this is a real screen rather than a panel of the gallery's own.</summary>
    public bool IsScreen => _screen is not null;

    public Control Content => _screen ?? _panel;

    /// <summary>The gallery's states, in order. There is always at least one.</summary>
    public IReadOnlyList<GalleryStage> Stages => _stages;

    /// <summary>Every popup the stages open.</summary>
    public IEnumerable<GalleryPopup> Popups => _stages.SelectMany(stage => stage.Popups);

    /// <summary>
    /// The scrollers of the scroll bar family, with the bars each should show. A screen's are the
    /// controls that own the bars on show, which must show none in particular.
    /// </summary>
    public IReadOnlyList<GalleryScroller> Scrollers => _screen is null
        ? _scrollers
        : _screen.GetVisualDescendants().OfType<ScrollBar>()
            .Where(bar => bar.IsEffectivelyVisible && bar.TemplatedParent is Control)
            .Select(bar => (Control)bar.TemplatedParent!)
            .Distinct()
            .Select(owner => new GalleryScroller(owner))
            .ToList();

    /// <summary>
    /// The controls the family's rules are about in a stage: the ones it placed as subjects, and
    /// the stage's open popups. The other controls are on show only to put the subjects in context.
    /// </summary>
    public IEnumerable<Control> Subjects(GalleryStage stage) =>
        _subjects.Concat(stage.Popups.Select(popup => popup.Root()).OfType<Control>().Where(root => TopLevel.GetTopLevel(root) is not null));

    /// <summary>The visuals the generic checks walk in a stage, hidden ones included.</summary>
    public IEnumerable<Visual> GenericScope(GalleryStage stage) => Family switch
    {
        // A screen is restyled throughout, so all of it.
        null => _screen!.GetSelfAndVisualDescendants(),

        // A list's own parts belong to Lists: only its scroll bars belong here.
        GalleryFamily.ScrollBars => _scrollers.SelectMany(s => s.Scroller.GetVisualDescendants().OfType<ScrollBar>())
            .SelectMany(bar => bar.GetSelfAndVisualDescendants()),

        // Scroll bars inside a subject belong to ScrollBars, which audits them on their own.
        _ => Subjects(stage).SelectMany(subject => subject.GetSelfAndVisualDescendants()
            .Where(v => !v.GetSelfAndVisualAncestors().TakeWhile(a => a != subject).Any(a => a is ScrollBar))),
    };

    /// <summary>
    /// A real screen, such as the main window or a dialog, audited by every family's rules. Its
    /// stages are the caller's, added with <see cref="AddStage"/>.
    /// </summary>
    public static ControlGallery ForScreen(Control screen) => new(screen);

    /// <summary>Adds a stage to a screen: its popups and pointer states are the caller's to set up.</summary>
    public GalleryStage AddStage(string name, GalleryState state = GalleryState.Rest, int settleFrames = 5) =>
        Stage(name, state, settleFrames);

    public static ControlGallery For(GalleryFamily family)
    {
        var gallery = new ControlGallery(family);
        switch (family)
        {
            case GalleryFamily.Accent:
                gallery.AddAccent();
                break;
            case GalleryFamily.Buttons:
                gallery.AddButtons();
                break;
            case GalleryFamily.Choices:
                gallery.AddChoices();
                break;
            case GalleryFamily.Lists:
                gallery.AddLists();
                break;
            case GalleryFamily.Popups:
                gallery.AddPopups();
                break;
            case GalleryFamily.ScrollBars:
                gallery.AddScrollBars();
                break;
            case GalleryFamily.Splitters:
                gallery.AddSplitters();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(family), family, null);
        }

        if (gallery._stages.Count == 0)
        {
            gallery.Stage("plain");
        }

        return gallery;
    }

    private GalleryStage Stage(string name, GalleryState state = GalleryState.Rest, int settleFrames = 5)
    {
        var stage = new GalleryStage(name, state) { SettleFrames = settleFrames };
        _stages.Add(stage);
        return stage;
    }

    // A hover and a pressed stage over the controls the targets name, once the window shows.
    private void AddPointerStages(Func<IEnumerable<Control>> targets)
    {
        if (_stages.Count == 0)
        {
            Stage("rest");
        }

        foreach (var (name, state, pseudoClass) in new[] { ("hover", GalleryState.Hover, ":pointerover"), ("pressed", GalleryState.Pressed, ":pressed") })
        {
            var stage = Stage(name, state);
            stage.Opens(() => Force(targets(), pseudoClass, true), () => Force(targets(), pseudoClass, false));
        }
    }

    // Sets the pseudo-class on each control and on the parts of its template, but not on the
    // items it holds, as a pointer over the control, rather than over one of its items, would.
    internal static void Force(IEnumerable<Control> controls, string pseudoClass, bool on)
    {
        foreach (var control in controls.ToList())
        {
            // A pointer over a menu item selects it, and its hover look comes from :selected, so
            // the item is selected as well.
            if (control is MenuItem item)
            {
                item.IsSelected = on;
            }

            var parts = control.GetSelfAndVisualDescendants().OfType<StyledElement>()
                .Where(part => part == control || !((Visual)part).GetVisualAncestors().TakeWhile(a => a != control)
                    .Prepend((Visual)part).Any(a => a is ListBoxItem or TreeViewItem or DataGridRow));
            foreach (var part in parts)
            {
                ((IPseudoClasses)part.Classes).Set(pseudoClass, on);
                if (pseudoClass == ":pressed" && HasNoPressedLook(control))
                {
                    ((IPseudoClasses)part.Classes).Set(":pointerover", on);
                }
            }
        }
    }

    // The controls whose PlainBytesTheme theme has a :pointerover rule and none for :pressed, by
    // design: a press keeps the hover look, so only a press under the pointer has a look to check.
    // Rows, menu items and tabs have none either. What the Studio styles itself, such as the grid's
    // rows and headers, takes :pressed alone, as Space held on a focused control does.
    private static bool HasNoPressedLook(Control control) => control switch
    {
        RadioButton radio => !radio.Classes.Contains("segment"),
        ToggleButton toggle => toggle.Classes.Contains("icon"),
        Button or TextBox or ComboBox or AutoCompleteBox => true,
        ListBoxItem or TreeViewItem or MenuItem => true,
        _ => false,
    };

    private IEnumerable<T> Placed<T>() where T : Control =>
        _subjects.SelectMany(subject => subject.GetSelfAndVisualDescendants()).OfType<T>().Where(c => c.TemplatedParent is null);

    // Controls that take the accent colour in Fluent: checked, selected and focused states.
    private void AddAccent()
    {
        // Accent's rules are the accent keys and the frame's pixels: none of these is a subject.
        Show("PrimaryButton", new Button { Content = "Run", Classes = { "primary" } });
        Show("CheckedToggle", new ToggleButton { Content = "H", Classes = { "icon" }, IsChecked = true });
        Show("CheckedBox", new CheckBox { Content = "Indent", IsChecked = true });
        Show("CheckedRadio", new RadioButton { Content = "Grid", GroupName = "accent", IsChecked = true });
        Show("Segments", Segments("accent-segment"));
        var focused = new TextBox { Text = "selected text", Width = 180 };
        Show("FocusedTextBox", focused);
        Show("ComboBox", new ComboBox { ItemsSource = new[] { "Shared", "Direct" }, SelectedIndex = 0, Width = 160 });
        Show("ListBox", new ListBox { ItemsSource = new[] { "customers", "orders", "products" }, SelectedIndex = 1, Width = 160 });
        Show("TabStrip", new TabStrip { ItemsSource = new[] { "Query 1", "customers" }, SelectedIndex = 0 });
        Show("DataGrid", DataGridOf(selected: 1));
        Stage("focus").Opens(
            () =>
            {
                focused.Focus();
                focused.SelectAll();
            },
            () => { });
    }

    private void AddButtons()
    {
        Add("SecondaryButton", new Button { Content = "Refresh" });
        Add("PrimaryButton", new Button { Content = "Run", Classes = { "primary" } });
        Add("DangerButton", new Button { Content = "Delete", Classes = { "danger" } });
        Add("DisabledSecondary", new Button { Content = "Previous", IsEnabled = false });
        Add("DisabledPrimary", new Button { Content = "Save", Classes = { "primary" }, IsEnabled = false });
        Add("DisabledDanger", new Button { Content = "Drop index", Classes = { "danger" }, IsEnabled = false });
        Add("IconButton", new Button { Content = "x", Classes = { "icon" } });
        Add("DisabledIconButton", new Button { Content = "x", Classes = { "icon" }, IsEnabled = false });
        Add("PressedIconToggle", new ToggleButton { Content = "H", Classes = { "icon" }, IsChecked = true });
        Add("IconToggle", new ToggleButton { Content = "W", Classes = { "icon" } });
        Add("SmallIconButton", new Button { Content = "x", Classes = { "icon", "s" } });
        Add("SmallPressedIconToggle", new ToggleButton { Content = "H", Classes = { "icon", "s" }, IsChecked = true });
        Add("Segments", Segments("buttons-segment"));
        Add("TextBox", new TextBox { Text = "customers", Width = 160 });
        Add("ComboBox", new ComboBox { ItemsSource = new[] { "Shared", "Direct" }, SelectedIndex = 0, Width = 160 });
        Add("AutoCompleteBox", new AutoCompleteBox { ItemsSource = new[] { "en-US", "hu-HU" }, Width = 160 });
        Add("DisabledComboBox", new ComboBox { ItemsSource = new[] { "Shared", "Direct" }, SelectedIndex = 0, Width = 160, IsEnabled = false });
        // Inputs hover too: their edge turns muted ink.
        AddPointerStages(() => Placed<Control>().Where(c => c is Button and not CheckBox or TextBox or ComboBox or AutoCompleteBox));
    }

    private void AddChoices()
    {
        Add("CheckBox", new CheckBox { Content = "Indent" });
        Add("CheckedBox", new CheckBox { Content = "History", IsChecked = true });
        Add("RadioButton", new RadioButton { Content = "Shared", GroupName = "choices" });
        Add("CheckedRadio", new RadioButton { Content = "Direct", GroupName = "choices", IsChecked = true });
        Add("IndeterminateBox", new CheckBox { Content = "Some", IsThreeState = true, IsChecked = null });
        Add("DisabledBox", new CheckBox { Content = "Upgrade", IsEnabled = false });
        Add("DisabledCheckedBox", new CheckBox { Content = "Ignore case", IsChecked = true, IsEnabled = false });
        Add("DisabledRadio", new RadioButton { Content = "CSV", GroupName = "disabled-choices", IsEnabled = false });
        Add("DisabledIndeterminateBox", new CheckBox { Content = "Some", IsThreeState = true, IsChecked = null, IsEnabled = false });
        Add("DisabledCheckedRadio", new RadioButton { Content = "JSON", GroupName = "disabled-choices", IsChecked = true, IsEnabled = false });
        AddPointerStages(() => Placed<ToggleButton>().Where(c => c is CheckBox or RadioButton));
    }

    private void AddLists()
    {
        var list = new ListBox { ItemsSource = new[] { "customers", "orders", "products" }, SelectedIndex = 1, Width = 160 };
        Add("ListBox", list);
        var tree = new TreeView { Width = 180 };
        var selected = new TreeViewItem { Header = "orders" };
        tree.ItemsSource = new[]
        {
            new TreeViewItem { Header = "Collections", IsExpanded = true, ItemsSource = new[] { new TreeViewItem { Header = "customers" }, selected } },
            new TreeViewItem { Header = "System" },
        };
        tree.SelectedItem = selected;
        Add("TreeView", tree);
        var grid = DataGridOf(selected: 1, sorted: true);
        Add("DataGrid", grid);
        Add("TabStrip", new TabStrip { Items = { ClosableTab("Query 1"), ClosableTab("customers") }, SelectedIndex = 0 });
        var file = new MenuItem
        {
            Header = "File",
            ItemsSource = new object[] { new MenuItem { Header = "Open" }, new MenuItem { Header = "Close" }, new MenuItem { Header = "Save", IsEnabled = false } },
        };
        Add("Menu", new Menu { ItemsSource = new[] { file } });

        // The items of lists, the tree, the grid, the tab strip and the menu bar, and the grid's
        // column headers, hover.
        AddPointerStages(() => _subjects.SelectMany(s => s.GetVisualDescendants()).OfType<Control>()
            .Where(c => c is ListBoxItem or TreeViewItem or DataGridRow or DataGridColumnHeader || c is MenuItem { Parent: Menu }));

        // The selected items while their list has focus, which Fluent draws apart from unfocused.
        Stage("list-focus").Opens(() => Container(list, 1).FirstOrDefault()?.Focus(), () => { });
        Stage("tree-focus").Opens(() => selected.Focus(), () => { });
        Stage("grid-focus").Opens(() => grid.Focus(), () => { });

        // The drop-down with an unselected item hovered.
        var combo = AddComboBoxDropDown(Stage("combobox"), selectedIndex: 1);
        _stages[^1].Opens(
            () => Force(Container(combo, 0), ":pointerover", true),
            () => Force(Container(combo, 0), ":pointerover", false));

        // The menu bar's item open, with the first item of its menu hovered.
        var menu = Stage("menu");
        menu.Opens(
            () =>
            {
                file.Open();
                Dispatcher.UIThread.RunJobs();
                Force(Container(file, 0), ":pointerover", true);
            },
            () =>
            {
                Force(Container(file, 0), ":pointerover", false);
                file.Close();
            });
        menu.Shows("menu item", () => Container(file, 0).FirstOrDefault());
        menu.Shows("disabled menu item", () => Container(file, 2).FirstOrDefault());

        AddCompletion(Stage("completion"));
    }

    // A tab with a close button, as DocumentHostView builds its own.
    private static TabStripItem ClosableTab(string title) => new()
    {
        Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                new TextBlock { Text = title },
                new Button
                {
                    Classes = { "close" },
                    [AutomationProperties.NameProperty] = $"Close {title}",
                    Content = new PathIcon { Data = Geometry.Parse("M0 0M24 24M12 10.94L6 4.94L4.94 6L10.94 12L4.94 18L6 19.06L12 13.06L18 19.06L19.06 18L13.06 12L19.06 6L18 4.94L12 10.94Z") },
                },
            },
        },
    };

    private static IEnumerable<Control> Container(ItemsControl items, int index) =>
        items.ContainerFromIndex(index) is { } container ? [container] : [];

    // The menus, the drop-down and the search panel stay open together. The tooltip, the
    // auto-complete list and the completion window each open alone: the tooltip doesn't open
    // while a menu is open, and the other two close when focus moves elsewhere.
    private void AddPopups()
    {
        var tip = Stage("tooltip");
        var tipped = new Button { Content = "Tip", [ToolTip.TipProperty] = "Close tab" };
        Show("ToolTipTarget", tipped);
        tip.Opens(() => ToolTip.SetIsOpen(tipped, true), () => ToolTip.SetIsOpen(tipped, false));
        tip.Shows("ToolTip", () => TopLevel.GetTopLevel(tipped)?.GetVisualDescendants().OfType<ToolTip>().FirstOrDefault());

        // Built in code, as the sidebar builds its own. It opens last, as it takes focus.
        var target = new Border { Width = 120, Height = 40, Child = new TextBlock { Text = "Context menu target" } };
        Show("ContextMenuTarget", target);
        var context = new ContextMenu { Placement = PlacementMode.Bottom };
        context.Items.Add(new MenuItem { Header = "Rename" });
        context.Items.Add(new MenuItem { Header = "Drop" });

        var menus = Stage("menus");
        // Wide and tall enough that the search panel, its replace row and its buttons all show.
        var search = Editor("SELECT * FROM customers", width: 540, height: 150);
        Show("SearchPanel", search);
        menus.Opens(
            () =>
            {
                search.SearchPanel.SearchPattern = "customers";
                search.SearchPanel.Open();
            },
            () => search.SearchPanel.Close());
        menus.Shows("SearchPanel", () => search.SearchPanel);

        AddSearchStages(search);
        AddComboBoxDropDown(menus, selectedIndex: 0);

        var submenu = new MenuItem { Header = "Recent", ItemsSource = new[] { new MenuItem { Header = "orders.db" } } };
        var file = new MenuItem { Header = "File", ItemsSource = new object[] { new MenuItem { Header = "Open" }, submenu } };
        Show("Menu", new Menu { ItemsSource = new[] { file } });
        menus.Opens(
            () =>
            {
                file.Open();
                Dispatcher.UIThread.RunJobs();
                submenu.Open();
            },
            file.Close);
        menus.Shows("Menu", () => PopupChild(file));
        menus.Shows("Submenu", () => PopupChild(submenu));
        menus.Opens(() => context.Open(target), context.Close);
        menus.Shows("ContextMenu", () => context);

        var autoComplete = new AutoCompleteBox
        {
            ItemsSource = new[] { "en-US", "en-GB", "hu-HU" },
            MinimumPrefixLength = 1,
            MinimumPopulateDelay = TimeSpan.Zero,
            Width = 160,
        };
        Show("AutoCompleteBox", autoComplete);
        var suggestions = Stage("autocomplete");
        suggestions.Opens(
            () =>
            {
                autoComplete.Focus();
                autoComplete.Text = "en";
                Dispatcher.UIThread.RunJobs();
                autoComplete.IsDropDownOpen = true;
            },
            () => autoComplete.IsDropDownOpen = false);
        suggestions.Shows("AutoCompleteBox", () => PopupChild(autoComplete));

        AddCompletion(Stage("completion"));
    }

    private void AddScrollBars()
    {
        var viewer = new ScrollViewer
        {
            Width = 200,
            Height = 160,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Border { Width = 800, Height = 800 },
        };
        Show("ScrollViewer", viewer);
        _scrollers.Add(new GalleryScroller(viewer, Orientation.Horizontal, Orientation.Vertical));
        var list = new ListBox { ItemsSource = Enumerable.Range(1, 40).Select(i => $"document {i}").ToArray(), Width = 160, Height = 160 };
        Show("ListBox", list);
        _scrollers.Add(new GalleryScroller(list, Orientation.Vertical));
        var grid = DataGridOf(selected: -1, rows: 40);
        grid.Width = 200;
        grid.Height = 160;
        Show("DataGrid", grid);
        _scrollers.Add(new GalleryScroller(grid, Orientation.Vertical));
        var tree = new TreeView
        {
            Width = 160,
            Height = 160,
            ItemsSource = Enumerable.Range(1, 40).Select(i => new TreeViewItem { Header = $"collection {i}" }).ToArray(),
        };
        Show("TreeView", tree);
        _scrollers.Add(new GalleryScroller(tree, Orientation.Vertical));
        var lines = Enumerable.Range(1, 40).Select(i => $"SELECT * FROM customers WHERE id = {i} AND name LIKE 'a%' ORDER BY name;");
        var editor = Editor(string.Join("\n", lines));
        Show("TextEditor", editor);
        _scrollers.Add(new GalleryScroller(editor, Orientation.Horizontal, Orientation.Vertical));

        // Star columns size from the headers' width and the cells lay out in the rows' width, so
        // with the vertical bar showing the two must still agree.
        var stars = new DataGrid
        {
            ItemsSource = Enumerable.Range(1, 40).Select(i => new GalleryRow($"document {i}", i * 10)).ToArray(),
            AutoGenerateColumns = false,
            Width = 300,
            Height = 160,
        };
        foreach (var header in new[] { "Name", "Count", "Label" })
        {
            stars.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = new ReflectionBinding(header == "Count" ? nameof(GalleryRow.Count) : nameof(GalleryRow.Name)),
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
            });
        }

        Show("StarColumns", stars);
        _scrollers.Add(new GalleryScroller(stars, Orientation.Vertical));

        // A completion list long enough to scroll, open in each pointer stage, as it stays open
        // while the editor keeps focus.
        var completion = Completion(Enumerable.Range(1, 40).Select(i => $"SELECT_{i}"));
        GalleryScroller? completionScroller = null;
        var bars = () => _scrollers.SelectMany(s => s.Scroller.GetVisualDescendants().OfType<ScrollBar>());
        foreach (var (name, state, pseudoClass) in new[] { ("rest", GalleryState.Rest, ""), ("hover", GalleryState.Hover, ":pointerover"), ("pressed", GalleryState.Pressed, ":pressed") })
        {
            var stage = Stage(name, state);
            stage.Opens(
                () =>
                {
                    completion.Open();
                    if (completion.List() is { } list)
                    {
                        completionScroller = new GalleryScroller(list, Orientation.Vertical);
                        _scrollers.Add(completionScroller);
                    }
                },
                () =>
                {
                    _scrollers.Remove(completionScroller!);
                    completion.Close();
                });

            // The bars hovered and pressed, as a pointer over them or dragging their thumb.
            if (pseudoClass.Length > 0)
            {
                stage.Opens(() => Force(bars(), pseudoClass, true), () => Force(bars(), pseudoClass, false));
            }
        }

        // The last star column resized in code, as a drag of its header's edge would.
        var resized = Stage("column-resized");
        var last = stars.Columns[^1];
        resized.Opens(() => last.Width = new DataGridLength(60), () => last.Width = new DataGridLength(1, DataGridLengthUnitType.Star));
    }

    // A splitter between two panes in a fixed 1px column, one in an Auto row, and one in an
    // Auto column after the pane it overlaps, as the SQL editor's history splitter is.
    private void AddSplitters()
    {
        Splitter("ColumnSplitter", GridResizeDirection.Columns, "*,1,*");
        Splitter("RowSplitter", GridResizeDirection.Rows, "*,Auto,*");
        Splitter("AutoColumnSplitter", GridResizeDirection.Columns, "*,Auto,*");

        AddPointerStages(() => _subjects.OfType<GridSplitter>());
    }

    private void Splitter(string name, GridResizeDirection direction, string definitions)
    {
        bool columns = direction == GridResizeDirection.Columns;
        var grid = new Grid { Width = 240, Height = 120 };
        var splitter = new GridSplitter { ResizeDirection = direction };
        if (columns)
        {
            grid.ColumnDefinitions = new ColumnDefinitions(definitions);
        }
        else
        {
            grid.RowDefinitions = new RowDefinitions(definitions);
        }

        // The panes are declared after the splitter, so they would draw over its reach.
        grid.Children.Add(splitter);
        foreach (var index in new[] { 0, 2 })
        {
            var pane = new Border { Background = Brushes.Transparent };
            if (columns)
            {
                Grid.SetColumn(pane, index);
            }
            else
            {
                Grid.SetRow(pane, index);
            }

            grid.Children.Add(pane);
        }

        if (columns)
        {
            Grid.SetColumn(splitter, 1);
        }
        else
        {
            Grid.SetRow(splitter, 1);
        }

        Show(name, grid);
        _subjects.Add(splitter);
    }

    // The search panel with its replace row open and Match case on, at rest, hovered and pressed,
    // and with the replace row closed, hovered: its expander toggle, checked and not, and its
    // other buttons in each state.
    private void AddSearchStages(TextEditor search)
    {
        IEnumerable<Control> Buttons() => search.SearchPanel.GetVisualDescendants().OfType<Button>();
        foreach (var (name, replace, state, pseudoClass) in new[]
        {
            ("search-replace", true, GalleryState.Rest, (string?)null),
            ("search-replace-hover", true, GalleryState.Hover, ":pointerover"),
            ("search-replace-pressed", true, GalleryState.Pressed, ":pressed"),
            ("search-hover", false, GalleryState.Hover, ":pointerover"),
        })
        {
            var stage = Stage(name, state);
            stage.Opens(
                () =>
                {
                    search.SearchPanel.SearchPattern = "customers";
                    search.SearchPanel.Open();
                    search.SearchPanel.IsReplaceMode = replace;
                    search.SearchPanel.MatchCase = replace;
                    Dispatcher.UIThread.RunJobs();
                    if (pseudoClass is not null)
                    {
                        Force(Buttons(), pseudoClass, true);
                    }
                },
                () =>
                {
                    if (pseudoClass is not null)
                    {
                        Force(Buttons(), pseudoClass, false);
                    }

                    search.SearchPanel.MatchCase = false;
                    search.SearchPanel.IsReplaceMode = false;
                    search.SearchPanel.Close();
                });
            stage.Shows("SearchPanel", () => search.SearchPanel);
        }
    }

    private ComboBox AddComboBoxDropDown(GalleryStage stage, int selectedIndex)
    {
        var combo = new ComboBox { ItemsSource = new[] { "Shared", "Direct", "Read only" }, SelectedIndex = selectedIndex, Width = 160 };
        Show("ComboBox", combo);
        stage.Opens(() => combo.IsDropDownOpen = true, () => combo.IsDropDownOpen = false);
        stage.Shows("ComboBox", () => PopupChild(combo));
        return combo;
    }

    // The completion window, opened as the SQL editor opens it.
    private void AddCompletion(GalleryStage stage)
    {
        var completion = Completion(["SELECT", "SELECT_ALL", "SET"]);
        stage.Opens(completion.Open, completion.Close);
        stage.Shows("Completion", completion.Root);
    }

    // An editor that opens a completion window of the words, all starting with "SEL" or "SE".
    private GalleryCompletion Completion(IEnumerable<string> words)
    {
        var editor = Editor("SEL");
        Show("Completion", editor);
        return new GalleryCompletion(editor, words.ToArray());
    }

    private sealed class GalleryCompletion(TextEditor editor, string[] words)
    {
        private CompletionWindow? _window;

        public Control? Root() => _window?.Child as Control;

        public Control? List() => _window?.CompletionList.ListBox;

        public void Open()
        {
            editor.TextArea.Focus();
            editor.CaretOffset = editor.Document.TextLength;
            _window = new CompletionWindow(editor.TextArea) { StartOffset = 0, EndOffset = editor.CaretOffset };
            foreach (var word in words)
            {
                _window.CompletionList.CompletionData.Add(new SqlCompletionData(word, SqlCompletionKind.Keyword));
            }

            // As SqlEditorView does: the window's logical parent is the top level, so it takes the
            // AvaloniaEdit theme itself, and attaches its list again to get its template at once.
            _window.Styles.Add(AvaloniaEditTheme());
            var list = _window.CompletionList;
            _window.Child = null;
            _window.Child = list;
            _window.Show();
            _window.CompletionList.ApplyTemplate();
            _window.CompletionList.SelectItem("SEL");
        }

        public void Close() => _window?.Close();
    }

    private static TextEditor Editor(string text, double width = 260, double height = 120)
    {
        var editor = new TextEditor { Width = width, Height = height, Classes = { "sql" } };
        editor.Document.Text = text;
        // The SQL editor view's own styles, which its editor sees.
        editor.Styles.Add(AvaloniaEditTheme());
        editor.Styles.Add(new StyleInclude(new Uri("avares://PlainBytes.LiteDB.Studio/"))
        {
            Source = new Uri("avares://PlainBytes.LiteDB.Studio/Features/SqlEditor/Styles/SqlEditorStyles.axaml"),
        });
        return editor;
    }

    private static StyleInclude AvaloniaEditTheme() => new(new Uri("avares://PlainBytes.LiteDB.Studio/"))
    {
        Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml"),
    };

    private static StackPanel Segments(string group) => new()
    {
        Orientation = Orientation.Horizontal,
        Children =
        {
            new RadioButton { Content = "Grid", GroupName = group, IsChecked = true, Classes = { "segment" } },
            new RadioButton { Content = "JSON", GroupName = group, Classes = { "segment" } },
        },
    };

    // A sorted grid sorts its name column once it shows, as a click on the header does: the rows
    // keep their order and the header shows its sort icon.
    private static DataGrid DataGridOf(int selected, int rows = 3, bool sorted = false)
    {
        var items = Enumerable.Range(1, rows).Select(i => new GalleryRow($"document {i}", i * 10)).ToArray();
        var grid = new DataGrid { ItemsSource = items, AutoGenerateColumns = true, Width = 240, Height = 140 };
        if (sorted)
        {
            grid.Loaded += (_, _) => grid.Columns.FirstOrDefault()?.Sort(ListSortDirection.Ascending);
        }

        if (selected >= 0)
        {
            grid.SelectedIndex = selected;
        }

        return grid;
    }

    private static Control? PopupChild(Control owner) =>
        owner.GetVisualDescendants().OfType<Popup>().FirstOrDefault()?.Child as Control;

    // Places a subject of the family's rules.
    private void Add(string name, Control control)
    {
        Show(name, control);
        _subjects.Add(control);
    }

    // Places a control that is on show for context, or that opens a subject.
    private void Show(string name, Control control)
    {
        control.Name = name;
        _panel.Children.Add(new StackPanel
        {
            Margin = new Thickness(8),
            Spacing = 4,
            Children = { new TextBlock { Text = name }, control },
        });
    }
}
