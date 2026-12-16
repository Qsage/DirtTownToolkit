using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using DirtTown.Export;
using DirtTown.Generation;
using DirtTown.Optimization;
using DirtTown.Projects;
using Microsoft.Win32;

namespace DirtTown.Toolkit.App;
public partial class MainWindow : Window
{
    private bool generator;
    private bool materialActive;
    private DirtTown.Materials.Wpf.MaterialEditor? materialEditor;
    private Editor.App.MainWindow? missionEditor;
    private Editor.App.MainWindow? cachedProjectMission;
    private string? cachedMissionKey, cachedMissionFolder;
    private readonly System.Windows.Threading.DispatcherTimer autosave=new(){Interval=TimeSpan.FromMinutes(5)};
    private bool missionActive => missionEditor!=null;
    private ProjectEditorWindow? projectEditor;
    private MapPreviewWindow? preview;
    private string? previewKey;
    private CancellationTokenSource? active;
    private string? resultFolder;
    private readonly WorkspaceSettings settings = WorkspaceSettings.Load();
    public MainWindow() { InitializeComponent(); VersionLabel.Text="Version "+ReleaseVersion; ConfigureNavigation(); RestoreWorkspace(); autosave.Tick+=(_,_)=>AutosaveProject(); autosave.Start(); }
    private void ConfigureNavigation()
    {
        var entries = new (Button Button, string Label, string Glyph)[] {
            (GeneratorTab,"Map Generator","\uE7C1"),(MaterialTab,"Material Editor","\uE790"),(MissionTab,"Mission Editor","\uE9D5"),(OptimizerTab,"Map Optimizer","\uE9F9"),
            (OpenProjectButton,"Open project…","\uE838"),(NewProjectButton,"New project…","\uE8A5"),(SaveProjectButton,"Save project","\uE74E"),(SaveAsProjectButton,"Save as…","\uE792"),(OpenSiteButton,"Open site missions…","\uE81C")};
        foreach(var entry in entries) DirtTown.UI.NavigationButtons.Configure(entry.Button,entry.Label,entry.Glyph);
    }
    private void UpdateShell()
    {
        void Bind(FrameworkElement target, DependencyProperty property, object source, string path) => System.Windows.Data.BindingOperations.SetBinding(target,property,new System.Windows.Data.Binding(path){Source=source,Mode=System.Windows.Data.BindingMode.OneWay});
        foreach(var pair in new (DependencyObject Target,DependencyProperty Property)[]{(ShellSubtitle,TextBlock.TextProperty),(ShellSubtitle,TextBlock.ForegroundProperty),(Status,TextBlock.TextProperty),(Status,FrameworkElement.ToolTipProperty),(GlobalUndo,IsEnabledProperty),(GlobalRedo,IsEnabledProperty)}) System.Windows.Data.BindingOperations.ClearBinding(pair.Target,pair.Property);
        bool mission=missionEditor!=null;
        MissionSettingsMenu.Visibility=MissionAboutMenu.Visibility=mission?Visibility.Visible:Visibility.Collapsed;
        MissionRecentMenu.Visibility=missionEditor is {IsProjectSession:false}?Visibility.Visible:Visibility.Collapsed;
        GlobalUndo.IsEnabled=GlobalRedo.IsEnabled=false;
        ShellTitle.Text=materialActive?"DIRT TOWN — Material Editor":mission?"DIRT TOWN — Mission Editor":generator?"DIRT TOWN — Map Generator":"DIRT TOWN — Map Optimizer";
        ShellSubtitle.SetResourceReference(TextBlock.ForegroundProperty,"Muted");
        ShellSubtitle.Text=materialActive?(projectEditor?.HeaderDetails??"Custom materials"):generator?(projectEditor?.HeaderDetails??"No project loaded"):"Map optimization";
        Status.Text="Ready";Status.ToolTip=null;
        if(missionEditor is { } editor){
            Bind(ShellSubtitle,TextBlock.TextProperty,editor.ShellMapInfo,"Text"); Bind(ShellSubtitle,TextBlock.ForegroundProperty,editor.ShellMapInfo,"Foreground");
            Bind(Status,TextBlock.TextProperty,editor.ShellStatus,"Text"); Bind(Status,FrameworkElement.ToolTipProperty,editor.ShellStatus,"ToolTip");
            Bind(GlobalUndo,IsEnabledProperty,editor.ShellUndo,"IsEnabled"); Bind(GlobalRedo,IsEnabledProperty,editor.ShellRedo,"IsEnabled");
        }
        if(materialActive&&materialEditor!=null)Bind(Status,TextBlock.TextProperty,materialEditor.ShellStatus,"Text");
        bool standalone=missionEditor is {IsProjectSession:false};
        OpenProjectButton.Visibility=NewProjectButton.Visibility=standalone?Visibility.Collapsed:Visibility.Visible;
        ProjectPath.Visibility=standalone?Visibility.Collapsed:Visibility.Visible;
        DirtTown.UI.NavigationButtons.Configure(SaveProjectButton,standalone?"Save site":"Save project","\uE74E");
    }
    private void UndoMission_Click(object sender,RoutedEventArgs e)=>missionEditor?.Undo();
    private void RedoMission_Click(object sender,RoutedEventArgs e)=>missionEditor?.Redo();
    private void MissionSettings_Click(object sender,RoutedEventArgs e)=>missionEditor?.ShowEditorSettings();
    private void MissionAbout_Click(object sender,RoutedEventArgs e)=>missionEditor?.ShowEditorAbout();
    private void MissionRecent_Opened(object sender,RoutedEventArgs e){if(sender is MenuItem menu)missionEditor?.PopulateRecentSites(menu,e);}
    private void OpenAvailableCommand(object sender,System.Windows.Input.CanExecuteRoutedEventArgs e)=>e.CanExecute=active==null;
    private static double Clamp(double x,double min,double max,double fallback) => double.IsFinite(x) ? Math.Clamp(x,min,max) : fallback;
    private void RestoreWorkspace()
    {
        Width=Clamp(settings.Width,MinWidth,10000,1280); Height=Clamp(settings.Height,MinHeight,10000,800);
        var screen=new Rect(SystemParameters.VirtualScreenLeft,SystemParameters.VirtualScreenTop,SystemParameters.VirtualScreenWidth,SystemParameters.VirtualScreenHeight);
        if(settings.Left is double x && settings.Top is double y && double.IsFinite(x) && double.IsFinite(y) && screen.IntersectsWith(new Rect(x,y,Math.Min(Width,200),Math.Min(Height,80)))) { WindowStartupLocation=WindowStartupLocation.Manual; Left=x; Top=y; } else WindowStartupLocation=WindowStartupLocation.CenterScreen;
        NavWidth.Width=new GridLength(Clamp(settings.NavWidth,160,450,210)); RightWidth.Width=new GridLength(Clamp(settings.RightWidth,210,600,350));
        Batch.Text=Math.Clamp(settings.Batch,1,65536).ToString(); Sculpt.IsChecked=settings.Sculpt; Rename.IsChecked=settings.Rename;
        OutputFolder.Text=settings.OutputDirectory ?? ""; settings.RecentMaps ??= new(); settings.RecentProjects ??= new();
        SetScale(Clamp(settings.Scale,.75,1.5,1)); RefreshRecents(); Switch(true); GeneratorHeight.Height=new GridLength(Clamp(settings.GeneratorHeight,65,400,140)); PreviewHeight.Height=new GridLength(Clamp(settings.PreviewFraction,.2,.8,.6),GridUnitType.Star); ActivityHeight.Height=new GridLength(1-Clamp(settings.PreviewFraction,.2,.8,.6),GridUnitType.Star);
        if(settings.Maximized) WindowState=WindowState.Maximized;
    }
    private void SetScale(double scale)
    {
        settings.Scale=scale; UiScale.ScaleX=UiScale.ScaleY=scale;
        ScaleMenu.Items.Clear();
        foreach(double v in new[]{.75,.85,1.0,1.1,1.25,1.5}) { var item=new MenuItem{Header=$"{v:P0}",IsCheckable=true,IsChecked=Math.Abs(v-scale)<.001}; item.Click+=(_,_)=>SetScale(v); ScaleMenu.Items.Add(item); }
    }
    private static string ExistingDirectory(string? path) => Directory.Exists(path) ? path! : "";
    private void Remember(List<string> list,string path) { list.RemoveAll(x=>string.Equals(x,path,StringComparison.OrdinalIgnoreCase)); list.Insert(0,path); if(list.Count>10) list.RemoveRange(10,list.Count-10); RefreshRecents(); }
    private void RefreshRecents()
    {
        FillRecent(RecentMapsMenu,settings.RecentMaps,false); FillRecent(RecentProjectsMenu,settings.RecentProjects,true);
    }
    private void FillRecent(MenuItem menu,List<string> list,bool project)
    {
        menu.Items.Clear(); foreach(var path in list.ToArray()) { var item=new MenuItem{Header=Path.GetFileName(path).Replace("_","__"),ToolTip=path,IsEnabled=File.Exists(path)}; item.Click+=(_,_)=>{if(active!=null)return; Switch(project); if(missionActive)return; if(project) SelectProject(path); else SelectSource(path);}; menu.Items.Add(item); }
        if(list.Count==0) menu.Items.Add(new MenuItem{Header="No recent files",IsEnabled=false}); else { menu.Items.Add(new Separator()); var clear=new MenuItem{Header="Clear history"}; clear.Click+=(_,_)=>{list.Clear();RefreshRecents();}; menu.Items.Add(clear); }
    }
    private void SaveWorkspace()
    {
        var b=RestoreBounds; settings.Width=b.Width; settings.Height=b.Height; settings.Left=b.Left; settings.Top=b.Top; settings.Maximized=WindowState==WindowState.Maximized;
        if(generator&&GeneratorHeight.ActualHeight>0)settings.GeneratorHeight=GeneratorHeight.ActualHeight; if(PreviewHeight.ActualHeight>0&&ActivityHeight.ActualHeight>0)settings.PreviewFraction=PreviewHeight.ActualHeight/Math.Max(1,PreviewHeight.ActualHeight+ActivityHeight.ActualHeight); settings.NavWidth=NavWidth.ActualWidth; if(RightPanel.Visibility==Visibility.Visible&&RightWidth.ActualWidth>0)settings.RightWidth=RightWidth.ActualWidth; settings.Generator=generator; settings.OutputDirectory=OutputFolder.Text;
        if(int.TryParse(Batch.Text,out int batch)) settings.Batch=Math.Clamp(batch,1,65536); settings.Sculpt=Sculpt.IsChecked==true; settings.Rename=Rename.IsChecked==true;
        try { settings.Save(); } catch(Exception ex) { MessageBox.Show(this,"Could not save workspace: "+ex.Message,"DirtTown Toolkit"); }
    }
    private void OpenCurrent_Click(object sender,RoutedEventArgs e) { if(active!=null)return; if(materialActive)Project_Click(sender,e);else if(missionEditor is {IsProjectSession:true})Project_Click(sender,e);else if(missionActive)missionEditor?.OpenSite();else if(generator) Project_Click(sender,e); else Source_Click(sender,e); }
    private void OpenCommand(object sender,System.Windows.Input.ExecutedRoutedEventArgs e)=>OpenCurrent_Click(sender,e);
    private void RunCommand(object sender,System.Windows.Input.ExecutedRoutedEventArgs e)=>Run_Click(sender,e);
    private void StopCommand(object sender,System.Windows.Input.ExecutedRoutedEventArgs e)=>Cancel_Click(sender,e);
    private void IdleCommand(object sender,System.Windows.Input.CanExecuteRoutedEventArgs e)=>e.CanExecute=active==null&&!missionActive&&!materialActive;
    private void BusyCommand(object sender,System.Windows.Input.CanExecuteRoutedEventArgs e)=>e.CanExecute=active!=null;
    private void CopyLog_Click(object sender,RoutedEventArgs e) { try { if(Log.Text.Length>0) Clipboard.SetText(Log.Text); Status.Text="Log copied"; } catch(Exception ex) { Status.Text=ex.Message; } }

    private static void DeleteSession(string? folder){if(folder!=null)try{Directory.Delete(folder,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    private void InvalidateMissionCache()
    {
        if(cachedProjectMission!=null && ReferenceEquals(MissionHost.Content,cachedProjectMission))MissionHost.Content=null;
        cachedProjectMission=null;cachedMissionKey=null;DeleteSession(cachedMissionFolder);cachedMissionFolder=null;
    }
    private bool LeaveMissions()
    {
        if(missionEditor==null)return true;
        if(missionEditor.IsProjectSession){if(!missionEditor.ApplyProjectChanges())return false;}
        else if(!missionEditor.CanLeave())return false;
        missionEditor.PersistEmbeddedLayout();if(!missionEditor.IsProjectSession)MissionHost.Content=null;missionEditor=null;
        MissionHost.Visibility=Visibility.Collapsed;GeneratorWorkspace.Visibility=RightPanel.Visibility=RightSplitter.Visibility=Visibility.Visible;
        MissionTab.SetResourceReference(StyleProperty,typeof(Button));UpdateShell();return true;
    }
    private async void ShowMissions(bool site)
    {
        if(active!=null)return;
        LeaveMaterials();
        if(missionActive&&!LeaveMissions())return;
        using var cts=new CancellationTokenSource();active=cts;Busy(true);
        try{
            if(site||projectEditor==null){missionEditor=new Editor.App.MainWindow();missionEditor.ExitRequested+=()=>Switch(true);}
            else {
                var map=projectEditor.CommitSnapshot();if(map==null)return;
                string key=PreviewKey(map);
                if(cachedProjectMission==null||cachedMissionKey!=key){
                    Status.Text="Preparing mission preview…";
                    var session=await projectEditor.CreateMissionSessionAsync(map,cts.Token);
                    InvalidateMissionCache();cachedProjectMission=session.Editor;cachedMissionFolder=session.Folder;cachedMissionKey=key;
                    cachedProjectMission.ExitRequested+=()=>Switch(true);
                }
                missionEditor=cachedProjectMission;
            }
            if(!ReferenceEquals(MissionHost.Content,missionEditor))MissionHost.Content=missionEditor;MissionHost.Visibility=Visibility.Visible;
            GeneratorWorkspace.Visibility=RightPanel.Visibility=RightSplitter.Visibility=Visibility.Collapsed;
            ProjectActions.Visibility=Visibility.Visible;
            MissionTab.SetResourceReference(StyleProperty,"Primary");GeneratorTab.SetResourceReference(StyleProperty,typeof(Button));OptimizerTab.SetResourceReference(StyleProperty,typeof(Button));
            UpdateShell();
            if(site)missionEditor.OpenSite();
        }catch(OperationCanceledException){Status.Text="Mission preparation cancelled";}
        catch(Exception ex){missionEditor=null;MissionHost.Content=null;MissionHost.Visibility=Visibility.Collapsed;GeneratorWorkspace.Visibility=RightPanel.Visibility=RightSplitter.Visibility=Visibility.Visible;MessageBox.Show(this,ex.Message,"Mission Editor",MessageBoxButton.OK,MessageBoxImage.Warning);}
        finally{active=null;Busy(false);System.Windows.Input.CommandManager.InvalidateRequerySuggested();}
    }
    private void OpenRecovery_Click(object sender,RoutedEventArgs e)
    {
        try{var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DirtTownToolkit","Recovery");Directory.CreateDirectory(dir);Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"Recovery folder",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    private void AutosaveProject()
    {
        if(active!=null||projectEditor==null)return;
        try{
            if(missionEditor is {IsProjectSession:true}&&!missionEditor.TryAutosaveProjectChanges())return;
            if(projectEditor.AutosaveRecovery()&&!missionActive&&!materialActive){Status.Text="Recovery saved: "+DateTime.Now.ToString("HH:mm");Status.ToolTip=projectEditor.RecoveryPath;}
        }catch(Exception ex){if(!missionActive&&!materialActive)Status.Text="Recovery save failed: "+ex.Message;}
    }
    private void ImportProjectMissions_Click(object sender,RoutedEventArgs e){if(active!=null||projectEditor==null||!LeaveMissions())return;Switch(true);try{projectEditor.ImportMissions();InvalidateMissionCache();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Import missions");}}
    private void MissionEditor_Click(object sender,RoutedEventArgs e){if(!missionActive)ShowMissions(false);}
    private void SiteMissions_Click(object sender,RoutedEventArgs e)=>ShowMissions(true);
    private void Optimizer_Click(object sender,RoutedEventArgs e){if(generator||missionActive||materialActive)Switch(false);}
    private void Generator_Click(object sender,RoutedEventArgs e){if(!generator||missionActive||materialActive)Switch(true);}
    private void Switch(bool value)
    {
        if (active != null || !LeaveMissions() || (projectEditor!=null&&!projectEditor.CommitFields())) return;
        LeaveMaterials();
        bool changedTool=generator!=value;
        if(generator && !value && GeneratorHeight.ActualHeight>0)settings.GeneratorHeight=GeneratorHeight.ActualHeight;
        generator = value;
        OptimizerPanel.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
        PreviewPanel.Visibility=value?Visibility.Visible:Visibility.Collapsed;
        ProjectActions.Visibility=Visibility.Visible;
        ProjectTab.Visibility=value?Visibility.Visible:Visibility.Collapsed;
        RightTabs.SelectedItem=value?ProjectTab:ResultsTab;
        GeneratorSplitter.Visibility=value?Visibility.Visible:Visibility.Collapsed;
        GeneratorGap.Height=new GridLength(value?6:0);
        GeneratorHeight.Height=value?new GridLength(Clamp(settings.GeneratorHeight,65,400,140)):new GridLength(0);

        GeneratorForm.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        OptimizerTab.Style = (Style)FindResource(value ? (object)typeof(Button) : "Primary");
        GeneratorTab.Style = (Style)FindResource(value ? (object)"Primary" : typeof(Button));
        RunButton.Content = value ? "Generate" : "Optimize";
        if(changedTool)ResetResult();UpdateShell();if(value&&projectEditor!=null&&previewKey==null)RefreshPreview();
    }
    private void LeaveMaterials(){if(!materialActive)return;materialActive=false;MaterialHost.Visibility=Visibility.Collapsed;GeneratorWorkspace.Visibility=RightPanel.Visibility=RightSplitter.Visibility=Visibility.Visible;MaterialTab.SetResourceReference(StyleProperty,typeof(Button));GeneratorTab.SetResourceReference(StyleProperty,generator?(object)"Primary":typeof(Button));OptimizerTab.SetResourceReference(StyleProperty,generator?(object)typeof(Button):"Primary");UpdateShell();}
    private void Material_Click(object sender,RoutedEventArgs e){
        if(active!=null||materialActive||!LeaveMissions())return;
        if(projectEditor==null){EditProject(null);if(projectEditor==null)return;}
        if(!projectEditor.CommitFields())return;
        if(materialEditor==null){
            try{
                var session=projectEditor;
                var editor=new DirtTown.Materials.Wpf.MaterialEditor();editor.Restore(session.MaterialState);
                editor.Changed+=()=>{if(!ReferenceEquals(projectEditor,session))return;var next=editor.Capture();var previous=session.MaterialState;var oldColors=System.Text.Json.JsonSerializer.Serialize(previous?.Colors());var newColors=System.Text.Json.JsonSerializer.Serialize(next.Colors());session.ApplyMaterialState(next);if(oldColors!=newColors)previewKey=null;};
                materialEditor=editor;MaterialHost.Content=editor;
            }catch(Exception ex){MessageBox.Show(this,ex.Message,"Material Editor",MessageBoxButton.OK,MessageBoxImage.Warning);return;}
        }
        materialActive=true;MaterialHost.Visibility=Visibility.Visible;GeneratorWorkspace.Visibility=RightPanel.Visibility=RightSplitter.Visibility=Visibility.Collapsed;
        MaterialTab.SetResourceReference(StyleProperty,"Primary");GeneratorTab.SetResourceReference(StyleProperty,typeof(Button));OptimizerTab.SetResourceReference(StyleProperty,typeof(Button));MissionTab.SetResourceReference(StyleProperty,typeof(Button));UpdateShell();System.Windows.Input.CommandManager.InvalidateRequerySuggested();
    }
    private void ResetResult() { resultFolder = null; OpenResult.IsEnabled = false; Headline.Text = "No results yet"; Details.Text = "Run a tool to view statistics."; Log.Clear(); Progress.Value = 0; Stage.Text = Status.Text = "Ready"; }
    private void Source_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "Dirt Town map (*.toml)|*.toml", InitialDirectory=ExistingDirectory(settings.MapDirectory) };
        if (d.ShowDialog(this) != true) return;
        SelectSource(d.FileName);
    }
    private void SelectSource(string path) {
        Source.Text=path; settings.MapDirectory=Path.GetDirectoryName(path)!; Remember(settings.RecentMaps,path);
        Destination.Text=Path.Combine(settings.MapDirectory,Path.GetFileNameWithoutExtension(path)+"_optimized.toml");
    }
    private void Destination_Click(object sender, RoutedEventArgs e)
    {
        var d = new SaveFileDialog { Filter = "Dirt Town map (*.toml)|*.toml", DefaultExt = ".toml", AddExtension = true, OverwritePrompt = false, FileName = Path.GetFileName(Destination.Text) };
        if (d.ShowDialog(this) == true) Destination.Text = d.FileName;
    }
    private void Project_Click(object sender, RoutedEventArgs e)
    {
        if(active!=null)return;
        var d = new OpenFileDialog { Filter = "Map project (*.json)|*.json", InitialDirectory=ExistingDirectory(settings.ProjectDirectory) };
        if (d.ShowDialog(this) != true) return;
        SelectProject(d.FileName);
    }
    private void SelectProject(string path) => EditProject(path);
    private void NewProject_Click(object sender,RoutedEventArgs e) => EditProject(null);
    private void ProjectCommand(object sender,System.Windows.Input.CanExecuteRoutedEventArgs e)=>e.CanExecute=active==null&&(missionActive||projectEditor!=null);
    private void SaveCommand(object sender,System.Windows.Input.ExecutedRoutedEventArgs e){SaveProject_Click(sender,e);}
    private void SaveAsCommand(object sender,System.Windows.Input.ExecutedRoutedEventArgs e){SaveAsProject_Click(sender,e);}
    private void SaveProject_Click(object sender,RoutedEventArgs e) {if(missionEditor is {IsProjectSession:false}){missionEditor.SaveCurrent();return;}if(missionEditor?.IsProjectSession==true&&!missionEditor.ApplyProjectChanges())return;projectEditor?.Save(false); }
    private void SaveAsProject_Click(object sender,RoutedEventArgs e) {if(missionEditor is {IsProjectSession:false}){missionEditor.SaveCurrent(true);return;}if(missionEditor?.IsProjectSession==true&&!missionEditor.ApplyProjectChanges())return;projectEditor?.Save(true); }
    private void RefreshPreview_Click(object sender,RoutedEventArgs e) => RefreshPreview();
    private void EditProject(string? source)
    {
        if(active!=null || !LeaveMissions() || (projectEditor!=null&&(!projectEditor.CommitFields()||!projectEditor.CanLeave())))return;
        LeaveMaterials();
        try {
            var editor=new ProjectEditorWindow(source,settings.Scale);
            InvalidateMissionCache();materialEditor=null;MaterialHost.Content=null;projectEditor=editor; ProjectHost.Content=editor;
            editor.HeaderChanged+=()=>{if(!missionActive&&(generator||materialActive))ShellSubtitle.Text=editor.HeaderDetails;};
            editor.Saved+=()=>{if(editor.SavedPath is string saved){ProjectPath.Text=saved;if(string.IsNullOrWhiteSpace(OutputFolder.Text))OutputFolder.Text=Path.Combine(Path.GetDirectoryName(saved)!,"export");settings.ProjectDirectory=Path.GetDirectoryName(saved)!;Remember(settings.RecentProjects,saved);}};
            editor.UseDiscFallback=()=>Fallback.IsChecked==true;
            editor.PreviewProvider=map=>File.Exists(map.Image)&&previewKey==PreviewKey(map)?preview?.MissionPreview:null;
            ProjectPath.Text=source??"Unsaved project";
            if(source!=null){settings.ProjectDirectory=Path.GetDirectoryName(source)!;Remember(settings.RecentProjects,source);if(string.IsNullOrWhiteSpace(OutputFolder.Text))OutputFolder.Text=Path.Combine(settings.ProjectDirectory,"export");}
            Switch(true);RightTabs.SelectedItem=ProjectTab;RefreshPreview();
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"Project Editor",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    private static string PreviewKey(MapProject map)
    {
        var data=System.Text.Json.JsonSerializer.SerializeToNode(map)!.AsObject();
        data.Remove("Missions"); data.Remove("missions");
        DateTime Stamp(string p)=>File.Exists(p)?File.GetLastWriteTimeUtc(p):DateTime.MinValue;
        return System.Text.Json.JsonSerializer.Serialize(new {Map=data,Modified=Stamp(map.Image),Masks=map.Masks.Select(m=>Stamp(m.Image)),Geology=map.Geology.Select(g=>Stamp(g.Image))});
    }
    private void RefreshPreview()
    {
        if(active!=null||projectEditor==null)return;
        var map=projectEditor.CommitSnapshot();if(map==null)return;
        preview?.Cancel();preview=null;previewKey=null;
        ProjectSummary.Text=$"{map.Name} · {map.Size} m · {map.Geology.Count} geology layers · {map.Masks.Count} masks";
        if(!File.Exists(map.Image)){PreviewHost.Content=new TextBlock{Text="Select a heightmap PNG, then refresh preview.",Margin=new Thickness(12),TextWrapping=TextWrapping.Wrap};return;}
        preview=new MapPreviewWindow(map){UseDiscFallback=()=>Fallback.IsChecked==true};previewKey=PreviewKey(map);PreviewHost.Content=preview;
    }
    private void Folder_Click(object sender, RoutedEventArgs e) { var d = new OpenFolderDialog { Title = "Select output parent directory", InitialDirectory=ExistingDirectory(OutputFolder.Text) }; if (d.ShowDialog(this) == true) OutputFolder.Text = d.FolderName; }
    private void UpdateProgress(int percent, string stage)
    {
        if (active == null) return;
        Progress.Value = Math.Clamp(percent, 0, 100); Stage.Text = Status.Text = stage;
        Log.AppendText($"[{percent}%] {stage}\n"); Log.ScrollToEnd();
    }
    private void Busy(bool busy) { Nav.IsEnabled = !busy; OptimizerForm.IsEnabled = !busy; GeneratorForm.IsEnabled = !busy; ProjectHost.IsEnabled=!busy; PreviewPanel.IsEnabled=!busy; RunButton.IsEnabled = !busy; CancelButton.IsEnabled = busy; System.Windows.Input.CommandManager.InvalidateRequerySuggested(); }
    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        if (active != null || missionActive || materialActive) return;
        ResetResult();
        using var cts = new CancellationTokenSource(); active = cts; Busy(true);
        try
        {
            if (!generator)
            {
                string source = Source.Text.Trim(), dest = Destination.Text.Trim();
                if (!File.Exists(source)) throw new IOException("Select an existing source TOML.");
                if (string.IsNullOrWhiteSpace(dest)) throw new IOException("Select a destination TOML.");
                dest = Path.GetFullPath(dest);
                if (File.Exists(dest)) throw new IOException("Destination exists. Select a new filename.");
                if (!int.TryParse(Batch.Text, out int batch) || batch < 1 || batch > 65536) throw new ArgumentException("Batch size must be 1–65536.");
                var options = new OptimizeOptions(batch, Sculpt.IsChecked == true, Rename.IsChecked == true ? Path.GetFileNameWithoutExtension(dest) : null);
                var progress = new Progress<OptimizeProgress>(p => UpdateProgress(p.Percent, p.Stage));
                var r = await Task.Run(() => MapOptimizer.Run(source, dest, options, progress, cts.Token));
                Headline.Text = $"{r.SavedPercent:F2}% smaller";
                Details.Text = $"Original: {r.OldBytes:N0} bytes\nOutput: {r.NewBytes:N0} bytes\nPaint: {r.OldPaint:N0} → {r.NewPaint:N0}\nPoints: {r.Points:N0}\nSculpt: {r.OldSculpt:N0} → {r.NewSculpt:N0}\nSculpt points: {r.SculptPoints:N0}\n\nRecipe equivalence verified.\n\n{dest}";
                resultFolder = Path.GetDirectoryName(dest);
            }
            else
            {
                string output = OutputFolder.Text.Trim();
                var map=projectEditor?.CommitSnapshot();
                if(map==null || string.IsNullOrWhiteSpace(output)) throw new IOException("Open a valid project and select an output directory.");
                preview?.Cancel();
                var options = new GenerationOptions(Fallback.IsChecked == true);
                var progress = new Progress<GenerationProgress>(p => UpdateProgress(p.Total == 0 ? 0 : Math.Min(95, 95 * p.Completed / p.Total), p.Stage));
                var materialState=projectEditor?.MaterialState;
                var issues=await Task.Run(()=>ProjectPreflight.Inspect(map,materialState,options.DiscFallback,cts.Token),cts.Token);
                Log.AppendText(ProjectPreflight.Format(issues)+"\n");
                if(issues.Any(i=>i.IsError))throw new InvalidDataException(ProjectPreflight.Format(issues.Where(i=>i.IsError)));
                var dependencyWarnings=issues.Where(i=>!i.IsError).Select(i=>i.Field+": "+i.Message).ToArray();
                var r = await Task.Run(() => SiteExporter.Export(map, output, options, progress, cts.Token));
                Headline.Text = "Map generated";
                Details.Text = (r.Statistics?.Format()??"")+"\n\n"+$"Stamps: {r.Stamps:N0}\nBatches: {r.Batches:N0}\nTOML: {r.TomlBytes:N0} bytes\nElapsed: {r.Elapsed.TotalSeconds:F2} s\n\n" + string.Join("\n", r.Reports.Select(x => $"{x.Material} ({x.Kind}): {(x.Target == 0 ? "empty" : $"{100.0*x.Covered/x.Target:F3}%")} · spill {x.Spill:N0}")) + "\n\n" + string.Join("\n", r.Warnings.Concat(dependencyWarnings)) + "\n\n" + r.TomlPath;
                resultFolder = r.Directory;
            }
            RightTabs.SelectedItem=ResultsTab; UpdateProgress(100, "Complete"); OpenResult.IsEnabled = resultFolder != null;
        }
        catch (OperationCanceledException) { Stage.Text = Status.Text = "Cancelled"; Log.AppendText("Cancelled.\n"); }
        catch (Exception ex) { Stage.Text = Status.Text = "Failed"; Headline.Text = "Operation failed"; Details.Text = ex.Message; RightTabs.SelectedItem=ResultsTab; Log.AppendText(ex.ToString()+"\n"); }
        finally { active = null; Busy(false); }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) { active?.Cancel(); CancelButton.IsEnabled = false; Status.Text = "Cancelling…"; }
    private void OpenResult_Click(object sender, RoutedEventArgs e) { if (resultFolder == null) return; try { Process.Start(new ProcessStartInfo(resultFolder) { UseShellExecute = true }); } catch (Exception ex) { Status.Text = ex.Message; } }
    private void Reset_Click(object sender, RoutedEventArgs e) { NavWidth.Width = new GridLength(210); RightWidth.Width = new GridLength(350); if(generator)GeneratorHeight.Height=new GridLength(140);settings.GeneratorHeight=140; PreviewHeight.Height=new GridLength(3,GridUnitType.Star);ActivityHeight.Height=new GridLength(2,GridUnitType.Star); }
    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
    private static string ReleaseVersion => typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "dev";
    private void Guide_Click(object sender, RoutedEventArgs e)
    {
        var path=Path.Combine(AppContext.BaseDirectory,"Guide.html");
        try
        {
            if(!File.Exists(path))throw new FileNotFoundException("Guide.html is missing. Extract the full Toolkit archive.");
            Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
        }
        catch(Exception ex){ MessageBox.Show(this,ex.Message,"User guide",MessageBoxButton.OK,MessageBoxImage.Warning); }
    }
    private void About_Click(object sender, RoutedEventArgs e) => MessageBox.Show(this, "DirtTown Toolkit "+ReleaseVersion+"\nQsage · MIT License\nUnofficial Dirt Town map tools\n\nOptimizer: " + MapOptimizer.BuildId + "\n.NET 10 / WPF", "About");
    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if(active!=null){e.Cancel=true;active.Cancel();Status.Text="Cancelling — close again when finished.";return;}
        autosave.Stop();
        bool close=false;
        try{
            var mission=missionEditor;
            if(mission is {IsProjectSession:false}&&!mission.CanLeave())return;
            // Prompt before applying pending mission edits: even invalid or incomplete inputs can be discarded.
            if(projectEditor!=null&&!projectEditor.SaveOnExit(mission is {IsProjectSession:true,HasPendingProjectChanges:true},mission is {IsProjectSession:true}?()=>mission.ApplyProjectChanges():null))return;
            mission?.PersistEmbeddedLayout();InvalidateMissionCache();preview?.Cancel();SaveWorkspace();close=true;
        }finally{e.Cancel=!close;if(!close)autosave.Start();}
    }
}
