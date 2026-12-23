using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AwesomeAssertions;
using PlainBytes.LiteDB.Studio.Features.OpenDatabase;
using PlainBytes.LiteDB.Studio.Services;
using PlainBytes.LiteDB.Studio.Tests.Services;
using Xunit;

namespace PlainBytes.LiteDB.Studio.Tests.Features.OpenDatabase;

public sealed class OpenDatabaseDialogTests : IDisposable
{
    private static readonly string[] SharedControls =
    [
        "OpenModeOption", "CreateModeOption", "FilenameBox", "BrowseButton", "PasswordBox",
        "DirectOption", "SharedOption", "UpgradeCheck", "AutoRebuildCheck", "RecentList",
        "OpenButton", "CancelButton",
    ];

    private static readonly string[] NewFileControls =
    [
        "CollationCultureBox", "IgnoreCaseCheck", "OrdinalCheck", "IgnoreNonSpaceCheck", "IgnoreSymbolsCheck",
        "IgnoreKanaTypeCheck", "IgnoreWidthCheck", "StringSortCheck", "InitialSizeBox", "InitialSizeUnitBox",
    ];

    private readonly TempFolder _folder = new();
    private readonly FakeOpener _opener = new();
    private readonly RecentFilesStore _recentFiles;

    public OpenDatabaseDialogTests()
    {
        _recentFiles = new RecentFilesStore(_folder.File("recent-files.json"));
    }

    public void Dispose() => _folder.Dispose();

    [AvaloniaFact]
    public void Open_mode_shows_every_open_option_and_explains_the_new_file_options()
    {
        var (dialog, _) = Show(OpenDatabaseMode.OpenExisting);
        try
        {
            dialog.Title.Should().Be("Open database");
            foreach (var name in SharedControls.Append("ReadOnlyCheck").Append("NewFileOnlyHint"))
            {
                Find<Control>(dialog, name).IsEffectivelyVisible.Should().BeTrue(name);
            }

            Find<Control>(dialog, "NewFileOptions").IsVisible.Should().BeFalse();
            Find<Button>(dialog, "OpenButton").Content.Should().Be("Open");
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void Create_mode_shows_every_new_file_option()
    {
        var (dialog, viewModel) = Show(OpenDatabaseMode.CreateNew);
        try
        {
            viewModel.CollationCulture = "en-US";
            dialog.UpdateLayout();

            dialog.Title.Should().Be("New database");
            foreach (var name in SharedControls.Concat(NewFileControls))
            {
                Find<Control>(dialog, name).IsEffectivelyVisible.Should().BeTrue(name);
            }

            Find<Control>(dialog, "ReadOnlyCheck").IsVisible.Should().BeFalse();
            Find<Control>(dialog, "NewFileOnlyHint").IsVisible.Should().BeFalse();
            Find<ComboBox>(dialog, "InitialSizeUnitBox").ItemCount.Should().Be(3);
            Find<Button>(dialog, "OpenButton").Content.Should().Be("Create");
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void The_controls_write_through_to_the_view_model()
    {
        var (dialog, viewModel) = Show(OpenDatabaseMode.CreateNew);
        try
        {
            Find<TextBox>(dialog, "FilenameBox").Text = _folder.File("new.db");
            Find<TextBox>(dialog, "PasswordBox").Text = "s3cret";
            Find<TabStripItem>(dialog, "SharedOption").Click();
            Find<CheckBox>(dialog, "UpgradeCheck").IsChecked = true;
            Find<CheckBox>(dialog, "AutoRebuildCheck").IsChecked = true;
            Find<AutoCompleteBox>(dialog, "CollationCultureBox").Text = "en-US";
            Find<CheckBox>(dialog, "IgnoreSymbolsCheck").IsChecked = true;
            Find<ComboBox>(dialog, "InitialSizeUnitBox").SelectedItem = SizeUnit.KB;

            viewModel.Filename.Should().Be(_folder.File("new.db"));
            viewModel.Password.Should().Be("s3cret");
            viewModel.Connection.Should().Be(ConnectionType.Shared);
            viewModel.Upgrade.Should().BeTrue();
            viewModel.AutoRebuild.Should().BeTrue();
            viewModel.CollationCulture.Should().Be("en-US");
            viewModel.IgnoreSymbols.Should().BeTrue();
            viewModel.InitialSizeUnit.Should().Be(SizeUnit.KB);
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void A_bad_initial_size_shows_a_worded_error_and_disables_create()
    {
        var (dialog, viewModel) = Show(OpenDatabaseMode.CreateNew);
        try
        {
            viewModel.Filename = _folder.File("new.db");
            Find<TextBox>(dialog, "InitialSizeBox").Text = "lots";
            dialog.UpdateLayout();

            var error = Find<TextBlock>(dialog, "InitialSizeErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Text.Should().Contain("whole number");
            Find<Button>(dialog, "OpenButton").IsEffectivelyEnabled.Should().BeFalse();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task An_open_error_shows_inline_in_signal_fail_and_the_dialog_stays_open()
    {
        var filename = _folder.CreateDatabase("secret.db", "right");
        _opener.Error = new DatabaseOpenException(filename, DatabaseOpenError.WrongPassword, "The password is wrong.");
        var (dialog, viewModel) = Show(OpenDatabaseMode.OpenExisting);
        try
        {
            viewModel.Filename = filename;
            viewModel.Password = "wrong";

            await viewModel.OpenCommand.ExecuteAsync(null);
            dialog.UpdateLayout();

            dialog.IsVisible.Should().BeTrue();
            var error = Find<TextBlock>(dialog, "PasswordErrorText");
            error.IsEffectivelyVisible.Should().BeTrue();
            error.Text.Should().Be("The password is wrong.");
            error.Foreground.Should().BeAssignableTo<ISolidColorBrush>()
                .Which.Color.Should().Be(((ISolidColorBrush)Resource("SignalFailBrush")).Color);
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task A_successful_open_closes_the_dialog()
    {
        var (dialog, viewModel) = Show(OpenDatabaseMode.OpenExisting);
        try
        {
            viewModel.Filename = _folder.CreateDatabase("app.db");

            await viewModel.OpenCommand.ExecuteAsync(null);

            dialog.IsVisible.Should().BeFalse();
            viewModel.Result.Should().NotBeNull();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void Closing_the_window_forgets_the_password()
    {
        var (dialog, viewModel) = Show(OpenDatabaseMode.OpenExisting);
        try
        {
            Find<TextBox>(dialog, "PasswordBox").Text = "s3cret";
            viewModel.Password.Should().Be("s3cret");
        }
        finally
        {
            // As the title bar's close button does: no Cancel command runs.
            dialog.Close();
        }

        viewModel.Password.Should().BeNull();
        viewModel.Result.Should().BeNull();
    }

    [AvaloniaFact]
    public void Read_only_disables_upgrade_and_auto_rebuild()
    {
        var (dialog, viewModel) = Show(OpenDatabaseMode.OpenExisting);
        try
        {
            Find<CheckBox>(dialog, "ReadOnlyCheck").IsChecked = true;

            Find<CheckBox>(dialog, "UpgradeCheck").IsEffectivelyEnabled.Should().BeFalse();
            Find<CheckBox>(dialog, "AutoRebuildCheck").IsEffectivelyEnabled.Should().BeFalse();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void Choices_are_segments_without_circles()
    {
        var (dialog, viewModel) = Show(OpenDatabaseMode.OpenExisting);
        try
        {
            foreach (var name in new[] { "OpenModeOption", "CreateModeOption", "DirectOption", "SharedOption" })
            {
                var option = Find<TabStripItem>(dialog, name);
                option.FindAncestorOfType<TabStrip>()!.Classes.Should().Contain("segmented", name);
                option.CornerRadius.Should().Be((Avalonia.CornerRadius)Resource("RadiusS"), name);
                option.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().Should().BeEmpty(name);
            }

            viewModel.Connection = ConnectionType.Shared;
            var shared = Find<TabStripItem>(dialog, "SharedOption");
            shared.IsSelected.Should().BeTrue();
            ((ISolidColorBrush)shared.Background!).Color.Should().Be(((ISolidColorBrush)Resource("SurfaceRaisedBrush")).Color, "a selected segment stands raised on its track");

            Find<TabStripItem>(dialog, "CreateModeOption").Click();
            viewModel.Mode.Should().Be(OpenDatabaseMode.CreateNew);
            viewModel.Mode = OpenDatabaseMode.OpenExisting;
            Find<TabStripItem>(dialog, "OpenModeOption").IsSelected.Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void The_recent_files_list_shows_the_recent_files()
    {
        _recentFiles.Add(new ConnectionOptions(_folder.File("a.db")));
        _recentFiles.Add(new ConnectionOptions(_folder.File("b.db")));
        var (dialog, _) = Show(OpenDatabaseMode.OpenExisting);
        try
        {
            Find<ListBox>(dialog, "RecentList").ItemCount.Should().Be(2);
            Find<Control>(dialog, "NoRecentFiles").IsVisible.Should().BeFalse();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void No_recent_files_says_so()
    {
        var (dialog, _) = Show(OpenDatabaseMode.OpenExisting);
        try
        {
            Find<Control>(dialog, "NoRecentFiles").IsEffectivelyVisible.Should().BeTrue();
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public void The_dialog_is_a_surface_panel_with_a_line_edge_and_field_inputs()
    {
        var (dialog, _) = Show(OpenDatabaseMode.CreateNew);
        try
        {
            var panel = dialog.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("dialog"));
            panel.BorderThickness.Should().Be(new Avalonia.Thickness(1));
            ((ISolidColorBrush)panel.BorderBrush!).Color.Should().Be(((ISolidColorBrush)Resource("LineBrush")).Color);
            ((ISolidColorBrush)panel.Background!).Color.Should().Be(((ISolidColorBrush)Resource("SurfaceBrush")).Color);

            var unit = Find<ComboBox>(dialog, "InitialSizeUnitBox");
            unit.CornerRadius.Should().Be((Avalonia.CornerRadius)Resource("RadiusS"));
            unit.BorderThickness.Should().Be(new Avalonia.Thickness(1));
            ((ISolidColorBrush)unit.BorderBrush!).Color.Should().Be(((ISolidColorBrush)Resource("LineStrongBrush")).Color);
            unit.FontSize.Should().Be((double)Resource("TypeAppBodySize"));
            Find<TextBox>(dialog, "FilenameBox").FontSize.Should().Be((double)Resource("TypeAppBodySize"));
        }
        finally
        {
            dialog.Close();
        }
    }

    private (OpenDatabaseDialog Dialog, OpenDatabaseViewModel ViewModel) Show(OpenDatabaseMode mode)
    {
        var viewModel = new OpenDatabaseViewModel(_opener, _recentFiles, mode);
        var dialog = new OpenDatabaseDialog { DataContext = viewModel, RequestedThemeVariant = ThemeVariant.Light };
        dialog.Show();
        return (dialog, viewModel);
    }

    private static T Find<T>(Window window, string name)
        where T : Control =>
        window.FindControl<T>(name) ?? throw new InvalidOperationException($"The dialog has no {typeof(T).Name} named {name}.");

    private static object Resource(string key)
    {
        Avalonia.Application.Current!.TryGetResource(key, ThemeVariant.Light, out var value).Should().BeTrue();
        return value!;
    }
}
