using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using DirtTown.Materials;
using DirtTown.Projects;

namespace DirtTown.Materials.Wpf;
public partial class MaterialEditor : UserControl
{
    readonly List<Material> materials=[];
    readonly List<Material> palette=[];
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(180)};
    Material? current;
    bool ready, refreshing;
    public MaterialEditor(){InitializeComponent();Preview.SizeChanged+=(_,_)=>Preview.Clip=new RectangleGeometry(new Rect(0,0,Preview.ActualWidth,Preview.ActualHeight),6,6);ready=true;timer.Tick+=(_,_)=>{timer.Stop();Render();};RefreshPalette();RefreshLibrary();}
    void Say(string s)=>Status.Text=s;
    void Guard(Action a){try{a();}catch(Exception ex){Say(ex.Message);MessageBox.Show(Host,ex.Message,"Material Editor",MessageBoxButton.OK,MessageBoxImage.Warning);}}
    void LoadBase(object s,RoutedEventArgs e)=>Load(false);
    void ImportCustom(object s,RoutedEventArgs e)=>Load(true);
    void Load(bool custom)=>Guard(()=>{
        var d=new OpenFileDialog{Filter=custom?"Custom materials or mod|*.toml;*.patch;*.zip|All files|*.*":"Material TOML|*.toml|All files|*.*"};if(d.ShowDialog(Host)!=true)return;
        var incoming=custom?MaterialModExporter.ReadCustom(d.FileName):MaterialCodec.Parse(File.ReadAllText(d.FileName),false);
        var retained=materials.Where(m=>custom||m.Custom).ToList();
        var names=new HashSet<string>(retained.Select(m=>m.Name),StringComparer.OrdinalIgnoreCase);
        foreach(var m in incoming){if(!names.Add(m.Name))throw new InvalidOperationException($"Duplicate material: {m.Name}");if(custom)m.Values["default"]="false";}
        var previousPalette=palette.Select(m=>m.Name).ToArray();if(!custom){basePath=d.FileName;materials.RemoveAll(m=>!m.Custom);palette.Clear();}
        materials.AddRange(incoming);if(!custom){foreach(var name in previousPalette){var existing=materials.FirstOrDefault(m=>m.Name==name);if(existing!=null)palette.Add(existing);else{var missing=new Material();missing.Values["name"]=MaterialCodec.Quote(name);palette.Add(missing);}}}RefreshLibrary(incoming[0]);RefreshPalette();Notify();Say($"Loaded {incoming.Count} {(custom?"custom":"base")} materials.");
    });
    void FilterChanged(object s,TextChangedEventArgs e){if(ready)RefreshLibrary(current);}
    void FieldFilterChanged(object s,TextChangedEventArgs e){if(ready)BuildProperties();}
    void RefreshLibrary(Material? selected=null){refreshing=true;Library.Items.Clear();foreach(var m in materials.Where(m=>m.Name.Contains(Search.Text,StringComparison.OrdinalIgnoreCase))){var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(new Border{Width=12,Height=12,CornerRadius=new CornerRadius(6),Background=new SolidColorBrush(ToColor(GetRgb(m,"color",[.5,.5,.5]))),Margin=new Thickness(0,0,9,0)});row.Children.Add(new TextBlock{Text=m.Name,VerticalAlignment=VerticalAlignment.Center});Library.Items.Add(new ListBoxItem{Content=row,Tag=m});} foreach(ListBoxItem item in Library.Items)if(ReferenceEquals(item.Tag,selected)){Library.SelectedItem=item;break;} if(Library.SelectedItem==null&&Library.Items.Count>0)Library.SelectedIndex=0;refreshing=false;current=(Library.SelectedItem as ListBoxItem)?.Tag as Material;LibraryCount.Text=$"{materials.Count} definitions / {materials.Count(x=>x.Custom)} custom";UpdateSelection();}
    void SelectMaterial(object s,SelectionChangedEventArgs e){if(!ready||refreshing)return;current=(Library.SelectedItem as ListBoxItem)?.Tag as Material;UpdateSelection();}
    void UpdateSelection(){MaterialTitle.Text=current?.Name??"No material selected";MaterialSubtitle.Text=current==null?"Load or create a material":current.Custom?"Custom definition · editable":"Base definition · duplicate to edit";BuildProperties();Render();}
    string Unique(string seed){string n=seed;int i=2;while(materials.Any(m=>string.Equals(m.Name,n,StringComparison.OrdinalIgnoreCase)))n=seed+"_"+i++;return n;}
    void Duplicate(object s,RoutedEventArgs e){if(current==null)return;var m=current.Clone();m.Values["name"]=MaterialCodec.Quote(Unique(current.Name+"_custom"));m.Values["default"]="false";materials.Add(m);Search.Text="";RefreshLibrary(m);Notify();Say("Custom copy created.");}
    void NewMaterial(object s,RoutedEventArgs e){var m=new Material{Custom=true};m.Values["name"]=MaterialCodec.Quote(Unique("custom_material"));m.Values["default"]="false";m.Values["color"]="[0.65, 0.1, 0.85]";m.Values["shade"]="[0.3, 0.02, 0.45]";m.Values["light"]="[0.85, 0.4, 1.0]";materials.Add(m);Search.Text="";RefreshLibrary(m);Notify();Say("New minimal definition. Duplicate a base material for known physics values.");}
    void DeleteMaterial(object s,RoutedEventArgs e){if(current is not {Custom:true} m)return;if(MessageBox.Show(Host,$"Delete {m.Name}?","Delete",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;materials.Remove(m);palette.Remove(m);RefreshLibrary();RefreshPalette();Notify();}
    void BuildProperties(){PropertyRows.Children.Clear();if(current==null)return;var m=current;var fields=MaterialCodec.Fields.Concat(m.Values.Keys.Where(k=>!MaterialCodec.Fields.Any(f=>f.Key==k)).Select(k=>new Field(k,"Other fields","raw")));foreach(var group in fields.Where(f=>f.Key.Contains(FieldSearch.Text,StringComparison.OrdinalIgnoreCase)).GroupBy(f=>f.Group)){
        var panel=new StackPanel();var exp=new Expander{Header=group.Key,Foreground=new SolidColorBrush(Color.FromRgb(168,183,200)),IsExpanded=true,Content=panel,Margin=new Thickness(0,4,0,8)};PropertyRows.Children.Add(exp);
        foreach(var f in group){var row=new Grid{Margin=new Thickness(0,3,0,3)};row.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});row.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});row.Children.Add(new TextBlock{Text=f.Key,VerticalAlignment=VerticalAlignment.Center,ToolTip=PropertyHelp.For(f.Key)});m.Values.TryGetValue(f.Key,out var raw);bool canEdit=m.Custom&&f.Key!="default"; row.ToolTip=PropertyHelp.For(f.Key); ToolTipService.SetShowDuration(row,25000); ToolTipService.SetShowOnDisabled(row,true);
            if(f.Kind=="bool"){var cb=new ComboBox{ItemsSource=new[]{"(unset)","true","false"},SelectedItem=raw??"(unset)",IsEnabled=canEdit,Margin=new Thickness(0,1,0,1)};Grid.SetRow(cb,1);row.Children.Add(cb);cb.SelectionChanged+=(_,_)=>{if(!canEdit)return;SetValue(m,f.Key,cb.SelectedItem as string=="(unset)"?null:cb.SelectedItem as string);};}
            else if(f.Kind=="rgb"){ var picker=new Button{IsEnabled=canEdit,Margin=new Thickness(0,2,0,2),HorizontalContentAlignment=HorizontalAlignment.Stretch,ToolTip=PropertyHelp.For(f.Key)}; var clear=new Button{Content="×",IsEnabled=canEdit,ToolTip="Unset this optional color"}; var bar=new DockPanel(); DockPanel.SetDock(clear,Dock.Right);bar.Children.Add(clear);bar.Children.Add(picker);Grid.SetRow(bar,1);row.Children.Add(bar); void UpdateChip(){var exists=m.Values.ContainsKey(f.Key); var c=ToColor(GetRgb(m,f.Key,[.5,.5,.5]));var chip=new StackPanel{Orientation=Orientation.Horizontal};chip.Children.Add(new Border{Width=28,Height=20,CornerRadius=new CornerRadius(5),Background=new SolidColorBrush(c),Margin=new Thickness(0,0,8,0)});chip.Children.Add(new TextBlock{Text=exists?$"#{c.R:X2}{c.G:X2}{c.B:X2}":"(unset)",VerticalAlignment=VerticalAlignment.Center});picker.Content=chip;} UpdateChip();picker.Click+=(_,_)=>{var dialog=new ColorPickerWindow(GetRgb(m,f.Key,[.5,.5,.5])){Owner=Host};if(dialog.ShowDialog()==true){SetValue(m,f.Key,"["+string.Join(", ",dialog.Selected.Select(x=>x.ToString("0.000000",CultureInfo.InvariantCulture)))+"]");UpdateChip();}};clear.Click+=(_,_)=>{SetValue(m,f.Key,null);UpdateChip();}; }
            else {var input=new TextBox{Text=raw==null?"":f.Kind=="string"?MaterialCodec.Unquote(raw):raw,IsReadOnly=!canEdit,ToolTip=PropertyHelp.For(f.Key)};Grid.SetRow(input,1);row.Children.Add(input);if(f.Kind=="number"&&canEdit)input.LostKeyboardFocus+=(_,_)=>{var normalized=MaterialCodec.NormalizeNumber(input.Text);if(input.Text!=normalized)input.Text=normalized;};input.TextChanged+=(_,_)=>{if(!canEdit)return;var v=input.Text.Trim();if(f.Kind=="number")v=MaterialCodec.NormalizeNumber(v);SetValue(m,f.Key,v.Length==0?null:f.Kind=="string"?MaterialCodec.Quote(v):v);}; }
            panel.Children.Add(row);

        }
    }}
    void SetValue(Material m,string key,string? value){if(value==null)m.Values.Remove(key);else m.Values[key]=value;MaterialTitle.Text=m.Name;var err=MaterialCodec.Validate(m,true);Say(err.Count==0?"Custom material modified.":string.Join("  •  ",err));if(key=="name"){if(Library.SelectedItem is ListBoxItem item && item.Content is StackPanel sp && sp.Children[1] is TextBlock tb)tb.Text=m.Name;RefreshPalette();}if(key=="color"){if(Library.SelectedItem is ListBoxItem li && li.Content is StackPanel lp && lp.Children[0] is Border sw)sw.Background=new SolidColorBrush(ToColor(GetRgb(m,"color",[.5,.5,.5])));RefreshPalette();}if(key=="fines")RefreshPalette();timer.Stop();timer.Start();Notify();}
    int previewMode=1; double yaw=0.6, pitch=0.48; System.Windows.Point dragPoint; bool dragging;
    void SurfaceMode(object s,RoutedEventArgs e){previewMode=0;Render();}
    void PileMode(object s,RoutedEventArgs e){previewMode=1;Render();}
    void SphereMode(object s,RoutedEventArgs e){previewMode=2;Render();}
    void PreviewSetting(object s,RoutedPropertyChangedEventArgs<double> e){if(ready){timer.Stop();timer.Start();}}
    void PreviewDown(object s,System.Windows.Input.MouseButtonEventArgs e){
        if(current==null)return;
        dragPoint=e.GetPosition(Preview);dragging=Preview.CaptureMouse();
        if(!dragging)return;
        timer.Stop();RenderOptions.SetBitmapScalingMode(Preview,BitmapScalingMode.LowQuality);
        RequestFrame();
        // A full-quality frame already in progress must not delay the first interactive frame.
        if(!renderingInteractive)frameCancellation?.Cancel();
    }
    void FinishOrbit(){
        if(!dragging)return;
        dragging=false;timer.Stop();RenderOptions.SetBitmapScalingMode(Preview,BitmapScalingMode.HighQuality);
        RequestFrame();
    }
    void PreviewUp(object s,System.Windows.Input.MouseButtonEventArgs e){
        FinishOrbit();if(Preview.IsMouseCaptured)Preview.ReleaseMouseCapture();
    }
    void PreviewLost(object s,System.Windows.Input.MouseEventArgs e)=>FinishOrbit();
    void PreviewMove(object s,System.Windows.Input.MouseEventArgs e){
        if(!dragging)return;
        if(e.LeftButton!=System.Windows.Input.MouseButtonState.Pressed){FinishOrbit();if(Preview.IsMouseCaptured)Preview.ReleaseMouseCapture();return;}
        var p=e.GetPosition(Preview);if(p==dragPoint)return;
        yaw+=(p.X-dragPoint.X)*0.012;pitch=Math.Clamp(pitch+(p.Y-dragPoint.Y)*0.008,0.12,1.35);dragPoint=p;
        RequestFrame();
    }
    void ResetPreview(object s,RoutedEventArgs e){yaw=0.6;pitch=0.48;LightAngle.Value=135;LightPower.Value=1;DetailScale.Value=1;Render();}
    static double[] GetRgb(Material m,string k,double[] fallback)=>m.Values.TryGetValue(k,out var v)&&MaterialCodec.RGB(v,out var rgb)?rgb:fallback;
    static double GetNum(Material m,string k,double fallback)=>m.Values.TryGetValue(k,out var v)&&MaterialCodec.Number(v,out var n)?n:fallback;
    static Color ToColor(double[] a)=>Color.FromRgb((byte)(Math.Clamp(a[0],0,1)*255),(byte)(Math.Clamp(a[1],0,1)*255),(byte)(Math.Clamp(a[2],0,1)*255));
    private bool renderRunning, renderingInteractive;
    private long renderVersion;
    private long contentVersion;
    private System.Threading.CancellationTokenSource? frameCancellation;
    void Render(){
        var active=new SolidColorBrush(Color.FromRgb(233,183,71));var inactive=new SolidColorBrush(Color.FromRgb(48,56,66));
        SurfaceButton.Background=previewMode==0?active:inactive;PileButton.Background=previewMode==1?active:inactive;SphereButton.Background=previewMode==2?active:inactive;SurfaceButton.Foreground=previewMode==0?Brushes.Black:Brushes.White;PileButton.Foreground=previewMode==1?Brushes.Black:Brushes.White;SphereButton.Foreground=previewMode==2?Brushes.Black:Brushes.White;
        contentVersion++;
        RequestFrame();
    }
    void RequestFrame(){
        renderVersion++;
        if(current==null){Preview.Source=null;frameCancellation?.Cancel();return;}
        if(!renderRunning)RenderLoop();
    }
    private async void RenderLoop(){
        renderRunning=true;
        try{
            while(current!=null){
                long version=renderVersion, content=contentVersion;
                var source=current;var snapshot=source.Clone();int mode=previewMode;
                double y=yaw,p=pitch,a=LightAngle.Value,l=LightPower.Value,d=DetailScale.Value;
                bool interactive=dragging;renderingInteractive=interactive;
                using var cancellation=new System.Threading.CancellationTokenSource();
                frameCancellation=cancellation;
                BitmapSource bitmap;
                try{
                    bitmap=await Task.Run(()=>{var b=MaterialPreview.Render(snapshot,mode,y,p,a,l,d,interactive,cancellation.Token);b.Freeze();return b;},cancellation.Token);
                }catch(OperationCanceledException) when(cancellation.IsCancellationRequested){continue;}
                finally{frameCancellation=null;}
                // Publish completed interactive frames even while the next camera pose is pending.
                // Otherwise continuous MouseMove events starve the display until mouse-up.
                if(ReferenceEquals(source,current)&&content==contentVersion&&
                    (version==renderVersion||(interactive&&dragging)))Preview.Source=bitmap;
                if(version==renderVersion)break;
            }
        }catch(Exception ex){Say("Material preview failed: "+ex.Message);}
        finally{renderRunning=false;renderingInteractive=false;frameCancellation=null;}
    }
    Material ResolvePalette(string name){var existing=materials.FirstOrDefault(m=>m.Name==name);if(existing!=null)return existing;var missing=new Material();missing.Values["name"]=MaterialCodec.Quote(name);return missing;}
    void NormalizePalette(){var names=SitePalette.Complete(palette.Select(m=>m.Name));palette.Clear();palette.AddRange(names.Select(ResolvePalette));}
    void FillDefault(){palette.Clear();palette.AddRange(materials.Where(m=>!m.Custom&&(!m.Values.TryGetValue("default",out var v)||v!="false")));NormalizePalette();}
    void DefaultPalette(object s,RoutedEventArgs e){FillDefault();RefreshPalette();}
    void ClearPalette(object s,RoutedEventArgs e){palette.RemoveAll(m=>!SitePalette.IsRequired(m.Name));RefreshPalette();}
    void RemoveLast(object s,RoutedEventArgs e){var last=palette.FindLastIndex(m=>!SitePalette.IsRequired(m.Name));if(last>=0)palette.RemoveAt(last);RefreshPalette();}
    void TogglePalette(object s,RoutedEventArgs e){if(current==null)return;var entry=palette.FirstOrDefault(m=>m.Name==current.Name);if(entry!=null){if(SitePalette.IsRequired(entry.Name)){Say("Required material cannot be removed: "+entry.Name);return;}palette.Remove(entry);}else if(palette.Count<SitePalette.Limit)palette.Add(current);else {Say("16 slots occupied. Remove an optional material first.");return;}RefreshPalette();}
    static Color PaletteColor(Material mat){
        if(mat.Values.TryGetValue("color",out var raw)&&MaterialCodec.RGB(raw,out var rgb)&&rgb.All(double.IsFinite))return ToColor(rgb);
        var fallback=MaterialPreviewColors.Get(mat.Name);return Color.FromRgb(fallback.R,fallback.G,fallback.B);
    }
    static FrameworkElement LockGlyph(){
        // Small contrasting badge leaves the underlying material color visible.
        var lockText=new TextBlock{Text="\uE72E",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=11,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center};
        return new Border{Background=new SolidColorBrush(Color.FromArgb(178,17,20,26)),CornerRadius=new CornerRadius(4),Padding=new Thickness(4,2,4,2),Child=lockText,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    }
    void RefreshPalette(){
        NormalizePalette();PaletteCount.Text=$"{palette.Count} / {SitePalette.Limit}";PaletteCount.Foreground=palette.Count>SitePalette.Limit?Brushes.IndianRed:Brushes.White;
        PaletteSwatches.Children.Clear();PaletteSwatches.Rows=(Math.Max(SitePalette.Limit,palette.Count)+7)/8;
        for(int i=0;i<Math.Max(SitePalette.Limit,palette.Count);i++){
            var mat=i<palette.Count?palette[i]:null;bool locked=mat!=null&&SitePalette.IsRequired(mat.Name);
            var chip=new Button{Height=24,Margin=new Thickness(2),Padding=new Thickness(0),Background=new SolidColorBrush(mat==null?Color.FromRgb(38,45,54):PaletteColor(mat)),ToolTip=mat==null?"Empty slot — click to add selected material":mat.Name+(locked?" — protected, locked":" — click to remove")+(mat.Values.ContainsKey("color")?"":" — approximate preview color"),Content=mat==null?"+":locked?LockGlyph():null};
            chip.Click+=(_,_)=>{if(locked){Say("Required material cannot be removed: "+mat!.Name);return;}if(mat!=null){palette.Remove(mat);RefreshPalette();}else if(current!=null&&!palette.Any(m=>m.Name==current.Name)&&palette.Count<SitePalette.Limit){palette.Add(current);RefreshPalette();}};PaletteSwatches.Children.Add(chip);
        }
        PaletteText.Text="materials = [\n    "+string.Join(",\n    ",palette.Select(m=>MaterialCodec.Quote(m.Name)))+"\n]";
        var missing=MaterialDependencies.MissingFines(materials,palette.Select(m=>m.Name));
        PaletteWarnings.Text=string.Join("\n",missing.Select(d=>$"{d.Material} → {d.Fines}: fine material is not in the site palette."));
        PaletteWarnings.Visibility=missing.Count==0?Visibility.Collapsed:Visibility.Visible;
        if(palette.Count>SitePalette.Limit)Say("Palette exceeds 16 slots. Remove optional materials before export or copying.");Notify();
    }
    void CopyPalette(object s,RoutedEventArgs e)=>Guard(()=>{SitePalette.ForExport(palette.Select(m=>m.Name));Clipboard.SetText(PaletteText.Text);Say("Site materials array copied. Insert into the existing [site] table.");});
    void CopySelected(object s,RoutedEventArgs e)=>Guard(()=>{if(current==null)return;Clipboard.SetText(MaterialCodec.Write([current]));Say("Selected definition copied.");});
    private Window Host => Window.GetWindow(this) ?? Application.Current.MainWindow;
    private string? basePath;
    private bool restoring;
    public event Action? Changed;
    public TextBlock ShellStatus => Status;
    public MaterialState Capture() => new(basePath, materials.Where(m=>m.Custom).Select(m=>new Dictionary<string,string>(m.Values,StringComparer.Ordinal)).ToList(),palette.Select(m=>m.Name).ToList(),UseSitePalette.IsChecked==true);
    private void PaletteOptionChanged(object sender,RoutedEventArgs e)=>Notify();
    private void Notify(){if(ready&&!restoring)Changed?.Invoke();}
    public void Restore(MaterialState? state){
        restoring=true;
        try{
            materials.Clear();palette.Clear();basePath=state?.BasePath;UseSitePalette.IsChecked=state?.UseSitePalette==true;
            string? warning=null;
            if(!string.IsNullOrWhiteSpace(basePath)){try{materials.AddRange(MaterialCodec.Parse(File.ReadAllText(basePath),false));}catch(Exception ex){warning="Base registry not loaded: "+ex.Message;}}
            if(state!=null){foreach(var values in state.Custom??[]){var m=new Material{Custom=true};foreach(var pair in values)m.Values[pair.Key]=pair.Value;materials.Add(m);}foreach(var name in state.Palette??[]){var mat=materials.FirstOrDefault(m=>m.Name==name);if(mat==null){mat=new Material();mat.Values["name"]=MaterialCodec.Quote(name);}palette.Add(mat);}}
            Search.Text="";RefreshLibrary();RefreshPalette();Say(warning??"Material project loaded.");
        }finally{restoring=false;}
    }
    void ExportMod(object s,RoutedEventArgs e)=>Guard(()=>{
        var list=materials.Where(m=>m.Custom).ToList();
        if(materials.GroupBy(m=>m.Name,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))throw new InvalidOperationException("Duplicate material names. Resolve duplicates before export.");
        var dialog=new ModExportWindow{Owner=Host};if(dialog.ShowDialog()!=true)return;
        var manifest=MaterialModExporter.BuildManifest(dialog.Metadata,list);
        if(dialog.Zip){var save=new SaveFileDialog{FileName=dialog.Metadata.Id+".zip",Filter="Mod ZIP (*.zip)|*.zip",DefaultExt=".zip",AddExtension=true,OverwritePrompt=false};if(save.ShowDialog(Host)!=true)return;MaterialModExporter.WriteZip(save.FileName,dialog.Metadata,manifest);Say($"Exported {list.Count} custom materials: {save.FileName}");}
        else{var folder=new OpenFolderDialog{Title="Choose the parent directory (e.g. Dirt Town/mods)"};if(folder.ShowDialog(Host)!=true)return;var output=MaterialModExporter.WriteFolder(folder.FolderName,dialog.Metadata,manifest);Say($"Exported {list.Count} custom materials: {output}");}
    });
}
