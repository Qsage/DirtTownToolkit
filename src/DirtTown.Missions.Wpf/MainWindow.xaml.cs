using System.Windows;

namespace Editor.App;

public partial class MainWindow : System.Windows.Controls.UserControl
{
    public event Action? ExitRequested;
    private Window Host => Window.GetWindow(this) ?? Application.Current.MainWindow;
    private string Title { get; set; } = "DIRT TOWN — Mission Editor";
    public MainWindow()
    {
        InitializeComponent();
        MapCanvas.SizeChanged+=(_,_)=>MapCanvas.Clip=new System.Windows.Media.RectangleGeometry(new Rect(0,0,MapCanvas.ActualWidth,MapCanvas.ActualHeight),6,6);
        DirtTown.UI.NavigationButtons.Configure(UndoButton,"Undo","\uE7A7");
        DirtTown.UI.NavigationButtons.Configure(RedoButton,"Redo","\uE7A6");
        InitializeSettings();
        InitializeReleaseUi();
    }

    private void Exit_Click(
        object sender,
        RoutedEventArgs e)
    {
        ExitRequested?.Invoke();
    }
}