using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.CollectionBrowser;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.CollectionBrowser;

public sealed class JsonEditorDialogTests
{
    private readonly List<BsonDocument> _saved = [];

    [AvaloniaFact]
    public void It_shows_the_json_in_code_type_in_a_surface_panel_with_a_line_edge()
    {
        var (dialog, _) = Show("{ \"_id\": 1 }");
        try
        {
            dialog.Title.Should().Be("Edit document in people");
            var box = Find<TextBox>(dialog, "JsonBox");
            box.Text.Should().Be("{ \"_id\": 1 }");
            box.AcceptsReturn.Should().BeTrue();
            box.TextWrapping.Should().Be(TextWrapping.NoWrap);
            box.FontFamily.Should().Be(Resource("FontMono"));
            Find<TextBlock>(dialog, "HintText").IsEffectivelyVisible.Should().BeTrue();
            Find<Button>(dialog, "SaveButton").Content.Should().Be("Save document");
            Find<Button>(dialog, "CancelButton").Content.Should().Be("Cancel");
            Find<TextBlock>(dialog, "ErrorText").IsVisible.Should().BeFalse();

            var panel = dialog.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("dialog"));
            panel.BorderThickness.Should().Be(new Thickness(1));
            panel.Background.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SurfaceBrush")!).Color);
            panel.BorderBrush.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("LineBrush")!).Color);
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("", DocumentJson.EmptyMessage)]
    [InlineData("42", DocumentJson.ScalarMessage)]
    [InlineData("[{}]", DocumentJson.ArrayMessage)]
    [InlineData("{} {}", DocumentJson.TrailingMessage)]
    [InlineData("{ \"a\": ", DocumentJson.InvalidPrefix)]
    public async Task Text_that_is_not_one_document_shows_why_in_words_and_the_dialog_stays_open(string text, string message)
    {
        var (dialog, editor) = Show("{}");
        try
        {
            Find<TextBox>(dialog, "JsonBox").Text = text;
            await Find<Button>(dialog, "SaveButton").Command.Should().BeAssignableTo<CommunityToolkit.Mvvm.Input.IAsyncRelayCommand>()
                .Which.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            var error = Find<TextBlock>(dialog, "ErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Text.Should().StartWith(message);
            error.Classes.Should().Contain("error");
            error.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalFailBrush")!).Color);
            dialog.IsVisible.Should().BeTrue();
            editor.IsSaved.Should().BeFalse();
            _saved.Should().BeEmpty();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_refusal_from_the_save_shows_and_a_good_save_closes_the_dialog()
    {
        var refusal = "The _id can't change in an edit.";
        var (dialog, editor) = Show("{}", document => document.ContainsKey("bad") ? refusal : null);
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        try
        {
            editor.Text = "{ \"bad\": true }";
            await editor.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Find<TextBlock>(dialog, "ErrorText").Text.Should().Be(refusal);
            closed.Should().BeFalse();

            Find<TextBox>(dialog, "JsonBox").Text = "{ \"good\": true }";
            await editor.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            closed.Should().BeTrue();
            editor.IsSaved.Should().BeTrue();
            _saved.Should().ContainSingle().Which["good"].AsBoolean.Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void Cancel_closes_without_saving()
    {
        var (dialog, editor) = Show("{ \"a\": 1 }");
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        try
        {
            Find<Button>(dialog, "CancelButton").Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();

            closed.Should().BeTrue();
            editor.IsSaved.Should().BeFalse();
            _saved.Should().BeEmpty();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("ConfirmButton", true)]
    [InlineData("CancelButton", false)]
    public void The_confirm_dialog_asks_in_words_and_tells_the_answer(string button, bool confirmed)
    {
        var dialog = new ConfirmDialog
        {
            RequestedThemeVariant = ThemeVariant.Light,
            DataContext = new ConfirmRequest("Delete documents", "Delete 2 documents from people? This can't be undone.", "Delete documents"),
        };
        var closed = false;
        dialog.Closed += (_, _) => closed = true;
        dialog.Show();
        try
        {
            dialog.Title.Should().Be("Delete documents");
            Find<TextBlock>(dialog, "MessageText").Text.Should().Be("Delete 2 documents from people? This can't be undone.");
            Find<Button>(dialog, "ConfirmButton").Content.Should().Be("Delete documents");
            dialog.GetVisualDescendants().OfType<Border>().Should().Contain(border => border.Classes.Contains("dialog"));

            Find<Button>(dialog, button).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            closed.Should().BeTrue();
            dialog.Confirmed.Should().Be(confirmed);
        }
        finally
        {
            dialog.Close();
        }
    }

    private (JsonEditorDialog Dialog, JsonEditorViewModel Editor) Show(string text, Func<BsonDocument, string?>? save = null)
    {
        var editor = new JsonEditorViewModel(
            "Edit document in people",
            "Save document",
            text,
            document =>
            {
                var refusal = save?.Invoke(document);
                if (refusal is null)
                {
                    _saved.Add(document);
                }

                return Task.FromResult(refusal);
            },
            "The _id can't change here.");
        var dialog = new JsonEditorDialog { RequestedThemeVariant = ThemeVariant.Light, DataContext = editor };
        dialog.Show();
        return (dialog, editor);
    }

    private static T Find<T>(Window window, string name)
        where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    private static object? Resource(string key)
    {
        Application.Current!.TryGetResource(key, ThemeVariant.Light, out var value).Should().BeTrue(key);
        return value;
    }
}
