using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DirtTown.Materials;
namespace DirtTown.Materials.Wpf;
internal sealed class ModExportWindow : Window
{
    public ModMetadata Metadata {get;private set;}=new("custom_materials","Custom Materials","1.0.0","","");
    public bool Zip {get;private set;}=true;
    public ModExportWindow(){Title="Export material mod";Width=460;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;SetResourceReference(BackgroundProperty,"Canvas");Foreground=Brushes.White;
        var panel=new StackPanel{Margin=new Thickness(16)};Content=panel;
        TextBox Field(string label,string initial,string tooltip){panel.Children.Add(new TextBlock{Text=label});var box=new TextBox{Text=initial,ToolTip=tooltip};panel.Children.Add(box);return box;}
        var id=Field("Mod ID",Metadata.Id,"Stable lowercase folder ID. Must be unique.");var name=Field("Name",Metadata.Name,"Display name in Mod Loader.");var version=Field("Version",Metadata.Version,"Mod version.");var author=Field("Author","","Optional author name.");var description=Field("Description","","Optional short description.");
        var format=new ComboBox{ItemsSource=new[]{"ZIP package","Mod folder"},SelectedIndex=0,Margin=new Thickness(0,6,0,8)};panel.Children.Add(format);
        panel.Children.Add(new TextBlock{Text="Exports only custom entries via site_edit append. Requires Dirt Town Mod Loader. Test in-game before sharing.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,10)});
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};var cancel=new Button{Content="Cancel",IsCancel=true};var ok=new Button{Content="Export…",IsDefault=true};ok.SetResourceReference(StyleProperty,"Primary");row.Children.Add(cancel);row.Children.Add(ok);panel.Children.Add(row);
        ok.Click+=(_,_)=>{try{var value=new ModMetadata(id.Text.Trim(),name.Text.Trim(),version.Text.Trim(),author.Text.Trim(),description.Text.Trim());MaterialModExporter.ValidateMetadata(value);Metadata=value;Zip=format.SelectedIndex==0;DialogResult=true;}catch(Exception ex){MessageBox.Show(this,ex.Message,"Mod metadata",MessageBoxButton.OK,MessageBoxImage.Warning);}};
    }
}
