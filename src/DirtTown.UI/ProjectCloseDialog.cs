using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DirtTown.UI;

public static class ProjectCloseDialog
{
    public static MessageBoxResult Show(Window owner,string projectName,bool isNew)
    {
        var result=MessageBoxResult.Cancel;
        var dialog=new Window {Owner=owner,Title="Unsaved project",Width=510,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,FontFamily=new FontFamily("Segoe UI"),FontSize=13};
        var root=new Border{CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),BorderBrush=new SolidColorBrush(Color.FromRgb(65,75,85)),Padding=new Thickness(20)};
        root.SetResourceReference(Border.BackgroundProperty,"Panel");dialog.Content=root;
        var body=new StackPanel();root.Child=body;
        var title=new TextBlock{Text="Unsaved project",FontSize=19,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,14)};body.Children.Add(title);
        var text=new TextBlock{Text=isNew?$"The project '{projectName}' has not been saved yet. Save it before continuing?":$"Save changes to '{projectName}' before continuing?",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)};body.Children.Add(text);
        var note=new TextBlock{Text="Choosing Don't save discards unsaved changes.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,22)};note.SetResourceReference(TextBlock.ForegroundProperty,"Muted");body.Children.Add(note);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};body.Children.Add(buttons);
        void Add(string label,MessageBoxResult value,bool primary=false,bool cancel=false){var button=new Button{Content=label,MinWidth=110,IsDefault=primary,IsCancel=cancel,Margin=new Thickness(6,0,0,0)};if(primary)button.SetResourceReference(FrameworkElement.StyleProperty,"Primary");button.Click+=(_,_)=>{result=value;dialog.DialogResult=true;};buttons.Children.Add(button);}
        Add("Save",MessageBoxResult.Yes,true);Add("Don't save",MessageBoxResult.No);Add("Cancel",MessageBoxResult.Cancel,cancel:true);
        dialog.ShowDialog();return result;
    }
}
