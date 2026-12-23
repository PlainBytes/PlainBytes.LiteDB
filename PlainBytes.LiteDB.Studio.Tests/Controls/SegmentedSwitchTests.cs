using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AwesomeAssertions;
using CommunityToolkit.Mvvm.ComponentModel;
using PlainBytes.LiteDB.Studio.Controls;
using PlainBytes.LiteDB.Studio.Features.SqlEditor;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Controls;

public sealed class SegmentedSwitchTests
{
    [AvaloniaFact]
    public void It_shows_the_view_model_s_choice_and_writes_only_the_user_s()
    {
        var model = new Model(ResultView.Json);
        var (window, strip) = Show(model);
        try
        {
            Chosen(strip).Should().Be("JSON");
            model.Writes.Should().BeEmpty("loading chooses nothing");

            model.View = ResultView.Text;
            Chosen(strip).Should().Be("Text");
            model.Writes.Clear();

            Option(strip, "Grid").Click();
            model.View.Should().Be(ResultView.Grid);
            model.Writes.Should().Equal(ResultView.Grid);
            Chosen(strip).Should().Be("Grid");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void It_shows_none_when_no_option_has_the_value()
    {
        var model = new Model(ResultView.Plan);
        var (window, strip) = Show(model);
        try
        {
            Chosen(strip).Should().BeNull();
            model.View = ResultView.Json;
            Chosen(strip).Should().Be("JSON");
            model.View = ResultView.Plan;
            Chosen(strip).Should().BeNull();
            model.Writes.Should().Equal([ResultView.Json, ResultView.Plan], "the strip wrote nothing itself");

            Option(strip, "Grid").Click();
            model.View.Should().Be(ResultView.Grid);
        }
        finally
        {
            window.Close();
        }
    }

    // A strip that writes back while its data context changes would change the old or the new one.
    [AvaloniaFact]
    public void Another_data_context_or_none_changes_no_view_model()
    {
        var first = new Model(ResultView.Json);
        var second = new Model(ResultView.Grid);
        var third = new Model(ResultView.Text);
        var (window, strip) = Show(first);
        try
        {
            foreach (var (model, chosen) in new[] { (second, "Grid"), (first, "JSON"), (third, "Text"), (null, null), (first, "JSON"), ((Model?)null, (string?)null), (second, "Grid") })
            {
                window.DataContext = model;
                Dispatcher.UIThread.RunJobs();
                Chosen(strip).Should().Be(chosen);
            }

            new[] { first, second, third }.Should().OnlyContain(model => model.Writes.Count == 0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Hiding_detaching_and_attaching_it_changes_nothing()
    {
        var model = new Model(ResultView.Json);
        var (window, strip) = Show(model);
        var panel = (Panel)window.Content!;
        try
        {
            strip.IsVisible = false;
            Dispatcher.UIThread.RunJobs();
            strip.IsVisible = true;
            Dispatcher.UIThread.RunJobs();
            Chosen(strip).Should().Be("JSON");

            panel.Children.Remove(strip);
            Dispatcher.UIThread.RunJobs();
            model.Writes.Should().BeEmpty();
            panel.Children.Insert(1, strip);
            Dispatcher.UIThread.RunJobs();
            Chosen(strip).Should().Be("JSON");
        }
        finally
        {
            window.Close();
        }

        model.Writes.Should().BeEmpty("closing the window chooses nothing either");
    }

    [AvaloniaFact]
    public void It_shows_what_the_view_model_made_of_the_choice()
    {
        var model = new Model(ResultView.Json) { Coerce = _ => ResultView.Json };
        var (window, strip) = Show(model);
        try
        {
            Option(strip, "Grid").Click();
            model.Writes.Should().Equal(ResultView.Grid);
            Chosen(strip).Should().Be("JSON", "the view model refused");

            Option(strip, "Grid").Click();
            Chosen(strip).Should().Be("JSON", "and refuses again");

            model.Coerce = view => view == ResultView.Grid ? ResultView.Text : view;
            Option(strip, "Grid").Click();
            model.View.Should().Be(ResultView.Text);
            Chosen(strip).Should().Be("Text", "the view model chose another");

            Option(strip, "JSON").Click();
            Chosen(strip).Should().Be("JSON");
        }
        finally
        {
            window.Close();
        }
    }

    // Ctrl and a click on the selected item deselects it in Avalonia.
    [AvaloniaFact]
    public void A_click_on_the_chosen_option_keeps_it()
    {
        var model = new Model(ResultView.Json);
        var (window, strip) = Show(model);
        try
        {
            Option(strip, "JSON").Click();
            Option(strip, "JSON").Click(RawInputModifiers.Control);
            Chosen(strip).Should().Be("JSON");
            model.Writes.Should().BeEmpty();
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void It_is_one_tab_stop_and_the_arrow_keys_move_the_choice()
    {
        var model = new Model(ResultView.Json);
        var (window, strip) = Show(model);
        var panel = (Panel)window.Content!;
        try
        {
            panel.Children[0].Focus();
            Press(window, Key.Tab);
            Focused(window).Should().BeSameAs(Option(strip, "JSON"), "the stop is the chosen option");

            Press(window, Key.Left);
            Focused(window).Should().BeSameAs(Option(strip, "Grid"));
            model.View.Should().Be(ResultView.Grid);
            Press(window, Key.Left);
            model.View.Should().Be(ResultView.Grid, "the first option is the end");

            Option(strip, "JSON").IsVisible = false;
            Press(window, Key.Right);
            Focused(window).Should().BeSameAs(Option(strip, "Text"), "a hidden option is passed");
            model.View.Should().Be(ResultView.Text);

            Press(window, Key.Tab);
            Focused(window).Should().BeSameAs(panel.Children[2]);
            Press(window, Key.Tab, RawInputModifiers.Shift);
            Focused(window).Should().BeSameAs(Option(strip, "Text"));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void With_none_chosen_tab_reaches_it_without_choosing()
    {
        var model = new Model(ResultView.Plan);
        var (window, strip) = Show(model);
        try
        {
            ((Panel)window.Content!).Children[0].Focus();
            Press(window, Key.Tab);
            Focused(window).Should().BeSameAs(Option(strip, "Grid"));
            model.Writes.Should().BeEmpty();

            Press(window, Key.Space);
            model.View.Should().Be(ResultView.Grid);
            Chosen(strip).Should().Be("Grid");
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Disabled_it_shows_the_choice_and_takes_none()
    {
        var model = new Model(ResultView.Json);
        var (window, strip) = Show(model);
        try
        {
            strip.IsEnabled = false;
            Dispatcher.UIThread.RunJobs();
            var at = Option(strip, "Grid").TranslatePoint(new(5, 5), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
            ((Panel)window.Content!).Children[0].Focus();
            Press(window, Key.Tab);

            Focused(window).Should().BeSameAs(((Panel)window.Content!).Children[2], "it is no stop");
            model.Writes.Should().BeEmpty();
            Chosen(strip).Should().Be("JSON");
        }
        finally
        {
            window.Close();
        }
    }

    private static (Window Window, SegmentedSwitch Strip) Show(Model model)
    {
        var strip = new SegmentedSwitch
        {
            [AutomationProperties.NameProperty] = "View",
            [!SegmentedSwitch.ValueProperty] = new ReflectionBinding(nameof(Model.View)),
            Items =
            {
                new TabStripItem { Content = "Grid", Tag = ResultView.Grid },
                new TabStripItem { Content = "JSON", Tag = ResultView.Json },
                new TabStripItem { Content = "Text", Tag = ResultView.Text },
            },
        };
        var window = new Window
        {
            Width = 400,
            Height = 200,
            DataContext = model,
            Content = new StackPanel { Children = { new Button { Content = "Before" }, strip, new Button { Content = "After" } } },
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, strip);
    }

    private static TabStripItem Option(SegmentedSwitch strip, string name) =>
        strip.Items.OfType<TabStripItem>().Single(item => Equals(item.Content, name));

    // What the options show, which must agree with the strip's own selection.
    private static string? Chosen(SegmentedSwitch strip)
    {
        var chosen = strip.Items.OfType<TabStripItem>().Where(item => item.IsSelected).ToList();
        chosen.Should().HaveCountLessThanOrEqualTo(1);
        strip.SelectedItem.Should().BeSameAs(chosen.SingleOrDefault());
        return chosen.SingleOrDefault()?.Content as string;
    }

    private static object? Focused(Window window) => window.FocusManager!.GetFocusedElement();

    private static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Records every write, of null too, and can refuse or change one without saying so.
    /// </summary>
    private sealed class Model(ResultView? view) : ObservableObject
    {
        private ResultView? _view = view;

        public List<ResultView?> Writes { get; } = [];

        public Func<ResultView?, ResultView?> Coerce { get; set; } = view => view;

        public ResultView? View
        {
            get => _view;
            set
            {
                Writes.Add(value);
                SetProperty(ref _view, Coerce(value));
            }
        }
    }
}
