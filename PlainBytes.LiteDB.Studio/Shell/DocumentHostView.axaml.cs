using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>
/// Shows the open documents. Each document gets one view, built once by the data templates
/// (the <see cref="ViewLocator"/>) and kept until its tab closes.
/// </summary>
public partial class DocumentHostView : UserControl
{
    private readonly Dictionary<IDocument, ContentControl> _pages = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IDocument, IInputElement> _lastFocused = new(ReferenceEqualityComparer.Instance);
    private DocumentHostViewModel? _host;
    private IDocument? _shown;

    public DocumentHostView() => InitializeComponent();

    /// <summary>The view kept for an open document, or null.</summary>
    public Control? GetPage(IDocument document) => _pages.GetValueOrDefault(document);

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_host is not null)
        {
            _host.Documents.CollectionChanged -= OnDocumentsChanged;
            _host.PropertyChanged -= OnHostPropertyChanged;
        }

        _host = DataContext as DocumentHostViewModel;
        Sync();

        if (_host is not null)
        {
            _host.Documents.CollectionChanged += OnDocumentsChanged;
            _host.PropertyChanged += OnHostPropertyChanged;
        }
    }

    private void OnDocumentsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Sync();

    private void OnHostPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DocumentHostViewModel.ActiveDocument))
        {
            ShowActive();
        }
    }

    private void Sync()
    {
        var open = _host?.Documents ?? [];

        foreach (var closed in _pages.Keys.Where(document => !open.Contains(document)).ToList())
        {
            Pages.Children.Remove(_pages[closed]);
            _pages.Remove(closed);
            _lastFocused.Remove(closed);
            if (ReferenceEquals(_shown, closed))
            {
                _shown = null;
            }
        }

        foreach (var document in open.Where(document => !_pages.ContainsKey(document)))
        {
            var page = new ContentControl { Content = document, IsVisible = false };
            _pages.Add(document, page);
            Pages.Children.Add(page);
        }

        ShowActive();
    }

    /// <summary>
    /// Shows the active document's page. The hidden page's focused element is remembered and
    /// focused again when the page comes back; a page without one gets focus on its first
    /// focusable element.
    /// </summary>
    private void ShowActive()
    {
        var active = _host?.ActiveDocument;
        if (ReferenceEquals(active, _shown))
        {
            return;
        }

        if (_shown is not null && _pages.TryGetValue(_shown, out var hiding)
            && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Visual focused
            && hiding.IsVisualAncestorOf(focused))
        {
            _lastFocused[_shown] = (IInputElement)focused;
        }

        foreach (var (document, page) in _pages)
        {
            page.IsVisible = ReferenceEquals(document, active);
        }

        _shown = active;
        if (active is not null && _pages.TryGetValue(active, out var showing))
        {
            RestoreFocus(active, showing);
        }
    }

    private void RestoreFocus(IDocument document, ContentControl page)
    {
        if (_lastFocused.Remove(document, out var remembered)
            && remembered is Visual visual && page.IsVisualAncestorOf(visual) && remembered.Focus())
        {
            return;
        }

        // A new page has no view until layout runs, so focus into it after that.
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(_shown, document))
            {
                return;
            }

            page.GetVisualDescendants().OfType<InputElement>()
                .FirstOrDefault(element => element.Focusable && element.IsEffectivelyEnabled && element.IsEffectivelyVisible)
                ?.Focus();
        }, DispatcherPriority.Loaded);
    }
}
