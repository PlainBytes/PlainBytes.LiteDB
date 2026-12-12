using CommunityToolkit.Mvvm.ComponentModel;

namespace PlainBytes.LiteDB.Studio.Shell;

/// <summary>The sidebar column: the open databases and their collections.</summary>
public sealed class SidebarViewModel : ObservableObject
{
    public string Header => "Databases";
}
