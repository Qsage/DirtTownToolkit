using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Editor.Core.Serialization;

namespace Editor.App;
public partial class MainWindow
{
    private bool _projectMode;
    private BitmapSource? _projectPreview;
    public event Action? ProjectApplied;
    public bool IsProjectSession => _projectMode;
    public bool ProjectSaved { get; private set; }
    public System.Windows.Controls.TextBlock ShellMapInfo => MapInfo;
    public System.Windows.Controls.TextBlock ShellStatus => StatusText;
    public System.Windows.Controls.Button ShellUndo => UndoButton;
    public System.Windows.Controls.Button ShellRedo => RedoButton;
    public void Undo() => ChangeHistory(false);
    public void Redo() => ChangeHistory(true);
    public void ShowEditorSettings() => Settings_Click(this, new RoutedEventArgs());
    public void ShowEditorAbout() => About_Click(this, new RoutedEventArgs());
    public void PopulateRecentSites(System.Windows.Controls.MenuItem menu, RoutedEventArgs e) => RecentFiles_Opened(menu,e);
    public void OpenSite() => OpenToml_Click(this, new RoutedEventArgs());
    public void SetToolkitScale(double scale)
    {
        if (Content is FrameworkElement root) root.LayoutTransform = new ScaleTransform(scale, scale);
    }
    private static void UseMissionTheme(Window target)
    {
        target.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/DirtTown.Missions.Wpf;component/Themes/DarkTheme.xaml", UriKind.Relative) });
    }
    // The host owns the temporary file. No other document may be opened in this session.
    public void LoadProjectSession(string snapshot, BitmapSource? preview)
    {
        LoadProjectSession(TomlDocumentLoader.Load(snapshot),preview);
    }
    public void LoadProjectSession(Editor.Core.Models.SiteDocument document, BitmapSource? preview)
    {
        if (_document != null) throw new InvalidOperationException("Editor already has a document.");
        _projectMode = true;
        _projectPreview = preview;
        Title = "DIRT TOWN — Project missions";
        _baseWindowTitle = Title;
        AttachDocument(document);
    }
}
