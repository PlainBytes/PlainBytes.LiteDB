using System.Collections.Concurrent;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace PlainBytes.LiteDB.Studio;

/// <summary>
/// Finds a view for a view model by name: <c>Namespace.FooViewModel</c> shows
/// <c>Namespace.FooView</c> from the same assembly, created with its parameterless constructor.
/// A view model without such a view is left to the other data templates.
/// </summary>
public sealed class ViewLocator : IDataTemplate
{
    private const string Suffix = "ViewModel";
    private static readonly ConcurrentDictionary<Type, Type?> Views = new();

    public bool Match(object? data) => data is not null && FindView(data.GetType()) is not null;

    public Control? Build(object? param) =>
        param is not null && FindView(param.GetType()) is { } view
            ? (Control)Activator.CreateInstance(view)!
            : null;

    private static Type? FindView(Type viewModel) =>
        Views.GetOrAdd(viewModel, static type =>
        {
            if (type.FullName is not { } name || !name.EndsWith(Suffix, StringComparison.Ordinal))
            {
                return null;
            }

            var view = type.Assembly.GetType(name[..^Suffix.Length] + "View");
            return view is not null && typeof(Control).IsAssignableFrom(view) ? view : null;
        });
}
