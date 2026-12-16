using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DirtTown.Projects;
using Microsoft.Win32;

namespace DirtTown.Toolkit.App;

// Shared project editing session. Field commits update the in-memory model; global save persists it.
public sealed class ProjectEditorWindow : UserControl
{
    private ToolkitProject project;
    private string? path;
    private bool legacy, dirty, rebuilding;
    private readonly StackPanel form = new();
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock heading = new() { FontSize = 17, FontWeight = FontWeights.SemiBold };
    private readonly System.Windows.Controls.Primitives.UniformGrid navigation = new() { Columns=2, Margin=new Thickness(4) };
    public event Action? HeaderChanged;
    public string HeaderDetails => $"{Map.Name}{(dirty ? " *" : "")} | {Map.Size:G} × {Map.Size:G} m";
    private readonly List<Func<Action>> edits = new();
    private readonly double toolkitScale;
    private int section, selected;
    public event Action? Saved;
    public Func<MapProject,System.Windows.Media.Imaging.BitmapSource?>? PreviewProvider;
    public bool IsDirty => dirty;
    public bool CommitFields(bool showError=true) => Commit(showError);
    private readonly string recoveryId=Guid.NewGuid().ToString("N");
    public string? RecoveryPath { get; private set; }
    private Window Host => Window.GetWindow(this) ?? Application.Current.MainWindow;
    public string? SavedPath { get; private set; }
    private MapProject Map => project.Map;
    private static readonly string[] Sections = ["General", "Heightmap", "Base Layers", "Geology", "Material Masks", "Brush Settings"];
    private static readonly string[] BaseMaterials = GameDataRegistry.StandardMaterials.ToArray();
    public DirtTown.Materials.MaterialState? MaterialState => project.MaterialEditor is JsonElement data && data.ValueKind==JsonValueKind.Object ? data.Deserialize<DirtTown.Materials.MaterialState>() : null;
    public void ApplyMaterialState(DirtTown.Materials.MaterialState state){var value=JsonSerializer.SerializeToElement(state);if(project.MaterialEditor is JsonElement old&&old.GetRawText()==value.GetRawText())return;var oldNames=MaterialState?.Names()??[];project.MaterialEditor=value;Map.SiteMaterials=state.UseSitePalette?SitePalette.Complete(state.Palette):null;Changed();if(!oldNames.SequenceEqual(state.Names()))Render();}
    private string[] Materials => BaseMaterials.Concat(MaterialState?.Names()??[]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public ProjectEditorWindow(string? source, double scale)
    {
        toolkitScale=scale;
        if (source is not null) { var loaded = ProjectStore.Load(source); project = loaded.Project; path = loaded.SourcePath; legacy = loaded.IsLegacy; }
        else { project = new() { Map = new() { Size = 1024 } }; dirty = true; }

        FontFamily = new FontFamily("Segoe UI"); FontSize = 13; Foreground = Brushes.White;
        SetResourceReference(BackgroundProperty, "Canvas");
        var root = new DockPanel { LastChildFill = true };
        Content = root;
        var header = new StackPanel { Margin = new Thickness(12) }; DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
        var buttons = new WrapPanel();  header.Children.Add(buttons);
        buttons.Children.Add(Button("Validate", ValidateProject)); header.Children.Add(heading);
        var footer = new Border { CornerRadius=new CornerRadius(6), Padding = new Thickness(12), Child = status }; footer.SetResourceReference(Border.BackgroundProperty,"Panel"); DockPanel.SetDock(footer,Dock.Bottom); root.Children.Add(footer);
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = form };
        var panel = new Border { Margin = new Thickness(4), Padding = new Thickness(8), CornerRadius = new CornerRadius(6), Child = scroll }; panel.SetResourceReference(Border.BackgroundProperty,"Panel");
        DockPanel.SetDock(navigation,Dock.Top); root.Children.Add(navigation);root.Children.Add(panel);
        navigation.SizeChanged += (_,e)=>navigation.Columns=e.NewSize.Width<300?1:2;
        string[] glyphs=["\uE713","\uE7C1","\uE81E","\uE81E","\uEB9F","\uE790"];
        for(int i=0;i<Sections.Length;i++){
            int next=i;var button=Button(Sections[i],()=>{if(next==section||!Commit())return;section=next;selected=0;Render();scroll.ScrollToTop();UpdateNavigation();});
            DirtTown.UI.NavigationButtons.Configure(button,Sections[i],glyphs[i]); button.Margin=new Thickness(3);navigation.Children.Add(button);
        }
        UpdateNavigation();
        Render(); UpdateTitle();
        status.Text = legacy ? "Legacy project: Save creates a new Toolkit JSON. Original is protected." : "Ready";
    }
    private void UpdateNavigation(){for(int i=0;i<navigation.Children.Count;i++)if(navigation.Children[i] is Button b)b.SetResourceReference(StyleProperty,i==section?(object)"Primary":typeof(Button));}
    private Button Button(string text, Action action, bool primary=false)
    {
        var b = new Button { ToolTip=ProjectHints.Action(text), Content = text, Margin = new Thickness(0,0,6,6) }; if(primary) b.SetResourceReference(StyleProperty,"Primary"); b.Click += (_,_) => { try { action(); } catch(Exception ex) { status.Text=ex.Message; MessageBox.Show(Host,ex.Message,"Project Editor",MessageBoxButton.OK,MessageBoxImage.Warning); } }; return b;
    }
    private void UpdateTitle() { heading.Text = Map.Name + (dirty ? " *" : ""); HeaderChanged?.Invoke(); }
    private void Changed() { dirty=true; UpdateTitle(); }
    private void Note(string text) { var t=new TextBlock { Text=text, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,4,0,12) }; t.SetResourceReference(TextBlock.ForegroundProperty,"Muted"); form.Children.Add(t); }
    private void Label(string text) => form.Children.Add(new TextBlock { Text=text, Margin=new Thickness(0,4,0,2) });
    // All values are parsed before any are applied, so a failed edit cannot partially commit a form.
    private bool Commit(bool showError=true)
    {
        try { var actions=edits.Select(e=>e()).ToArray(); foreach(var action in actions) action(); UpdateTitle(); return true; }
        catch(Exception ex) { status.Text=ex.Message; if(showError) MessageBox.Show(Host,ex.Message,"Invalid field",MessageBoxButton.OK,MessageBoxImage.Warning); return false; }
    }
    private void Field(object model,string property,string label,string[]? choices=null,bool file=false)
    {
        var p=model.GetType().GetProperty(property)!; var type=Nullable.GetUnderlyingType(p.PropertyType)??p.PropertyType; var old=p.GetValue(model);
        if(type==typeof(bool)) { var c=new CheckBox { ToolTip=ProjectHints.Field(property,label), Content=label, IsChecked=(bool?)old??false }; form.Children.Add(c); c.Checked+=(_,_)=>Changed(); c.Unchecked+=(_,_)=>Changed(); edits.Add(()=>()=>p.SetValue(model,c.IsChecked==true)); return; }
        Label(label);
        string initial=old is IFormattable f?f.ToString(null,CultureInfo.InvariantCulture):old?.ToString()??"";
        Func<string> read;
        if(choices is not null) {
            var values=choices.Contains(initial)?choices:choices.Append(initial).ToArray(); var c=new ComboBox { ToolTip=ProjectHints.Field(property,label), ItemsSource=values, SelectedItem=initial, Margin=new Thickness(0,4,0,8) }; form.Children.Add(c); c.SelectionChanged+=(_,_)=>Changed(); read=()=>c.SelectedItem?.ToString()??"";
        } else {
            var t=new TextBox { Text=initial, ToolTip=ProjectHints.Field(property,label) }; if(type==typeof(double)) DirtTown.UI.NumericInput.NormalizeOnBlur(t); t.TextChanged+=(_,_)=>Changed(); read=()=>t.Text;
            if(file) { var row=new DockPanel(); var b=Button("Browse…",()=>{var d=new OpenFileDialog{Filter=property=="OriginalBrushCatalog"?"Original brush catalog (*.toml)|*.toml":property=="BrushCatalog"?"Brush catalog (*.json)|*.json":"PNG image (*.png)|*.png",CheckFileExists=true};if(d.ShowDialog(Host)==true)t.Text=d.FileName;});DockPanel.SetDock(b,Dock.Right);row.Children.Add(b);row.Children.Add(t);form.Children.Add(row); } else form.Children.Add(t);
        }
        edits.Add(()=> { string s=read(); object? v;
            if(type==typeof(string)) { v=file && !string.IsNullOrWhiteSpace(s)?ProjectStore.ResolvePath(s.Trim(),path is null?Environment.CurrentDirectory:Path.GetDirectoryName(path)!):s.Trim(); }
            else if(string.IsNullOrWhiteSpace(s)&&Nullable.GetUnderlyingType(p.PropertyType)!=null) v=null;
            else if(type==typeof(int)&&int.TryParse(s,NumberStyles.Integer,CultureInfo.InvariantCulture,out int i)) v=i;
            else if(type==typeof(double)&&DirtTown.UI.NumericInput.TryParse(s,out double d)) v=d;
            else throw new FormatException(label+": enter a valid number (decimal point: .).");
            return ()=>p.SetValue(model,v);
        });
    }
    private void ListSection<T>(List<T> items, Func<T> create, Func<T,string> title, Action<T> fields) where T:class
    {
        selected=Math.Clamp(selected,0,Math.Max(0,items.Count-1)); var bar=new WrapPanel(); form.Children.Add(bar);
        void Change(Action a) { if(!Commit())return; a(); Changed(); Render(); }
        bar.Children.Add(Button("+ Add",()=>Change(()=>{items.Add(create());selected=items.Count-1;}),true));
        var dup=Button("Duplicate",()=>Change(()=>{items.Insert(selected+1,JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(items[selected]))!);selected++;}));dup.IsEnabled=items.Count>0;bar.Children.Add(dup);
        var del=Button("Delete",()=>Change(()=>items.RemoveAt(selected)));del.IsEnabled=items.Count>0;bar.Children.Add(del);
        var up=Button("↑",()=>Change(()=>{(items[selected-1],items[selected])=(items[selected],items[selected-1]);selected--;}));up.IsEnabled=selected>0;bar.Children.Add(up);
        var down=Button("↓",()=>Change(()=>{(items[selected+1],items[selected])=(items[selected],items[selected+1]);selected++;}));down.IsEnabled=selected+1<items.Count;bar.Children.Add(down);
        if(items.Count==0) { Note("No entries. Add a layer to begin."); return; }
        var list=new ComboBox { ToolTip="Select the layer or mask to edit.", ItemsSource=items.Select((x,i)=>$"{i+1}. {title(x)}").ToArray(), SelectedIndex=selected, Margin=new Thickness(0,4,0,12) }; form.Children.Add(list);
        list.SelectionChanged+=(_,_)=>{ if(rebuilding||list.SelectedIndex<0)return; int next=list.SelectedIndex; if(!Commit()){rebuilding=true;list.SelectedIndex=selected;rebuilding=false;return;}selected=next;Render(); };
        fields(items[selected]);
    }
    // Explicit apply only; selecting a preset never changes the project.
    private void MaskPresetControls(GeologyLayer layer)
    {
        Label("Mask preprocessing preset");
        var choices = new ComboBox { ItemsSource=GeologyPresets.Masks.Keys.ToArray(), SelectedItem="Balanced", ToolTip="Select a preset; click Apply to change the current settings.", Margin=new Thickness(0,4,0,8) };
        form.Children.Add(choices);
        var bar=new WrapPanel(); form.Children.Add(bar);
        void Apply(GeologyMaskPreset preset, bool all)
        {
            preset.Validate();
            if(!Commit())return;
            var targets=all?Map.Geology.Where(g=>g.Enabled && g.Mode=="thickness_map").ToArray():new[]{layer};
            if(!all && layer.Mode!="thickness_map")throw new InvalidOperationException("Select thickness_map mode first.");
            if(targets.Length==0){status.Text="No enabled thickness_map layers.";return;}
            if(all && MessageBox.Show(Host,$"Apply these four mask settings to {targets.Length} enabled thickness_map layers? Existing values will be replaced.","Apply mask preset",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            foreach(var target in targets)preset.Apply(target);
            Changed();Render();status.Text=$"Mask preset applied to {targets.Length} layer(s). Inspect raw and processed thickness in Preview.";
        }
        GeologyMaskPreset Pick()=>GeologyPresets.Masks[(string)choices.SelectedItem];
        bar.Children.Add(Button("Apply to layer",()=>Apply(Pick(),false),true));
        bar.Children.Add(Button("Apply to all enabled",()=>Apply(Pick(),true)));
        bar.Children.Add(Button("Save custom…",()=>{if(!Commit())return;if(layer.Mode!="thickness_map")throw new InvalidOperationException("Select thickness_map mode first.");var preset=GeologyMaskPreset.Capture(layer);preset.Validate();SavePreset(preset,"mask");}));
        bar.Children.Add(Button("Load custom…",()=>{var preset=LoadPreset<GeologyMaskPreset>("mask");if(preset is not null)Apply(preset,false);}));
        Note("Only the four preprocessing fields are changed. Low/High, material, image and layer order are preserved. Strong filters can remove small deposits.");
    }
    private void GenerationPresetControls()
    {
        Label("Geology generation preset");
        var choices=new ComboBox { ItemsSource=GeologyPresets.Generation.Keys.ToArray(), SelectedItem="Balanced", ToolTip="Select a preset; click Apply to change the current settings.", Margin=new Thickness(0,4,0,8) };form.Children.Add(choices);
        var bar=new WrapPanel();form.Children.Add(bar);
        void Apply(GeologyGenerationPreset preset)
        {
            preset.Validate();if(!Commit())return;
            if(preset.Hybrid && !File.Exists(Map.BrushEngine=="texture" ? Map.OriginalBrushCatalog :
                string.IsNullOrWhiteSpace(Map.BrushCatalog) ? Path.Combine(AppContext.BaseDirectory,"BrushLibrary","catalog.json") : Map.BrushCatalog))
            {
                if(MessageBox.Show(Host,"This preset uses Hybrid geology. No local brush catalog was found. Apply the other settings with Hybrid geology off?", "Geology preset", MessageBoxButton.YesNo, MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                preset=preset with { Hybrid=false };
            }
            preset.Apply(Map);Changed();Render();status.Text="Geology generation preset applied. Check Preview and export diagnostics.";
        }
        bar.Children.Add(Button("Apply preset",()=>Apply(GeologyPresets.Generation[(string)choices.SelectedItem]),true));
        bar.Children.Add(Button("Save custom…",()=>{if(!Commit())return;var preset=GeologyGenerationPreset.Capture(Map);preset.Validate();SavePreset(preset,"generation");}));
        bar.Children.Add(Button("Load custom…",()=>{var preset=LoadPreset<GeologyGenerationPreset>("generation");if(preset is not null)Apply(preset);}));
        Note("Applies geology sampling, depth quantization, radius limits, Radius First, Hybrid geology and underfill. Does not change the game grid, engine, catalog, surface settings or stamp budget.");
    }
    private sealed record PresetFile<T>(int Version,string Kind,T Settings) where T:class;
    private void SavePreset<T>(T preset,string kind) where T:class
    {
        var d=new SaveFileDialog { Filter="Geology preset (*.json)|*.json",DefaultExt=".json",AddExtension=true,OverwritePrompt=true,FileName=kind+"_preset.json" };
        if(d.ShowDialog(Host)!=true)return;
        File.WriteAllText(d.FileName,JsonSerializer.Serialize(new PresetFile<T>(1,kind,preset),new JsonSerializerOptions { WriteIndented=true }));status.Text="Preset saved: "+d.FileName;
    }
    private T? LoadPreset<T>(string kind) where T:class
    {
        var d=new OpenFileDialog { Filter="Geology preset (*.json)|*.json",CheckFileExists=true };
        if(d.ShowDialog(Host)!=true)return null;
        var data=JsonSerializer.Deserialize<PresetFile<T>>(File.ReadAllText(d.FileName),new JsonSerializerOptions { RespectRequiredConstructorParameters=true });
        if(data is null || data.Version!=1 || data.Kind!=kind || data.Settings is null)throw new InvalidDataException("Invalid or incompatible geology preset.");
        return data.Settings;
    }
    private void Render()
    {
        edits.Clear(); form.Children.Clear(); var h=new TextBlock { Text=Sections[section].ToUpperInvariant(), FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,12) }; h.SetResourceReference(TextBlock.ForegroundProperty,"Accent"); form.Children.Add(h);
        switch(section)
        {
            case 0: Field(Map,"Name","Map name"); Field(Map,"Size","World size (m)",["128","256","512","1024"]); Note("1024 m preset: 4096 cells × 0.25 m. All sizes use 0.25 m cells."); Field(Map,"Settle","Enable settling"); Note("Spawn points: normalized X/Z (0–1), yaw in degrees."); foreach(string key in new[]{"avatar","large_loader","dozer"}) Spawn(key); break;
            case 1: Field(Map,"Image","Heightmap PNG",file:true); Field(Map,"Low","Minimum height (m)"); Field(Map,"High","Maximum height (m)"); Field(Map,"Rotation","Rotation (degrees)",["0","90","180","270"]); Field(Map,"FlipX","Flip X"); Field(Map,"FlipZ","Flip Z"); Note("Use grayscale 8/16-bit PNG. Use Preview to inspect the heightmap and geological targets."); break;
            case 2: Note("Base layers: bottom to top."); ListSection(Map.Layers,()=>new BaseLayer(),x=>x.Material,x=>{Field(x,"Material","Material",Materials);Field(x,"Thickness","Thickness (m)");Field(x,"Density","Density");Field(x,"Moisture","Moisture (0–1)");}); break;
            case 3: Note("Geology: shallow to deep. Bedrock must be the deepest enabled layer."); ListSection(Map.Geology,()=>new GeologyLayer(),x=>x.Material+" · "+x.Mode,x=>{Field(x,"Enabled","Enabled");Field(x,"Material","Material",Materials);Field(x,"Mode","Depth mode",["constant","thickness_map","depth_map","boundary","bedrock"]);Field(x,"Image","Depth image (map modes)",file:true);Field(x,"Low","Low (m)");Field(x,"High","High / constant thickness (m)");Note("Optional preprocessing for thickness_map only. Zero disables each filter. Threshold is normalized PNG intensity; smoothing preserves the existing support; minimum feature area removes disconnected small components.");MaskPresetControls(x);Field(x,"MaskThreshold","Mask intensity threshold (0–1)");Field(x,"SmoothRadius","Depth smoothing radius (m)");Field(x,"MinFeatureArea","Minimum connected feature area (m²)");Field(x,"MinThickness","Minimum layer thickness (m)");}); break;
            case 4: Note("Later enabled masks take priority in overlapping areas. Only grayscale precise paint is currently supported."); ListSection(Map.Masks,()=>new MaterialMask(),x=>x.Material+(x.Enabled?"":" (disabled)"),x=>{Field(x,"Enabled","Enabled");Field(x,"Material","Material",Materials);Field(x,"Image","Mask PNG",file:true);Field(x,"Kind","Kind",["paint"]);Field(x,"SourceMode","Source mode",["gray"]);Field(x,"Mode","Distribution",["precise"]);Field(x,"Curve","Terrain curve",["any"]);Field(x,"Threshold","Threshold (0–1)");Field(x,"Thickness","Thickness (m)");Field(x,"Bedrock","Paint to bedrock");Field(x,"Taper","Taper");Field(x,"MinRadius","Minimum radius (m)");Field(x,"MaxRadius","Maximum radius (m)");Field(x,"Density","Density (blank = default)");Field(x,"Hardness","Hardness (blank = default)");Field(x,"Front","Front (blank = default)");Field(x,"HeightMin","Minimum height (optional)");Field(x,"HeightMax","Maximum height (optional)");Field(x,"SlopeMin","Minimum slope (degrees)");Field(x,"SlopeMax","Maximum slope (degrees)");}); break;
            case 5: GenerationPresetControls(); Field(Map,"BrushEngine","Brush engine",["legacy","texture"]);Field(Map,"OriginalBrushCatalog","Original brushes.toml",file:true);Field(Map,"BrushFalloff","Texture falloff",["1","2"]);Field(Map,"BrushOffThreshold","Taper OFF intensity threshold");Field(Map,"BrushEffectiveThreshold","Effective depth fraction");Field(Map,"DiskCoverageFactor","Disk effective radius factor");Field(Map,"BrushTextureRadius","Texture radius (m)");Note("Texture engine is experimental. Original PNGs are loaded locally.");Field(Map,"BrushStrategy","Surface strategy",["disc","hybrid"]);Field(Map,"BrushCatalog","Calibrated catalog.json (legacy Hybrid)",file:true);Field(Map,"GeoHybrid","Hybrid geology");Field(Map,"RadiusFirst","Radius First");Field(Map,"GeoStep","Geology depth step (m)");Field(Map,"GeoSampleStep","Geology sample step (m; 0 = auto)",["0","0.25","0.5","1","2"]);Field(Map,"GeoMaxDepthLevels","Maximum finite depth levels (0 = off)");Field(Map,"GeoDepthTolerance","Allowed underfill (m; 0 = exact)");Field(Map,"GeoRadiusFirstMin","Radius First minimum radius (m; 0 = auto)");Field(Map,"GeoRadiusFirstGain","Radius First minimum new coverage (0–1)");Note("These settings change the approximation, not the game grid. Underfill applies only to already-painted finite-depth cells. Final coverage remains strict.");Field(Map,"GeoMinRadius","Geology minimum radius (m)");Field(Map,"GeoMaxRadius","Geology maximum radius (m)");Field(Map,"GeoStampBudget","Global stamp budget");Field(Map,"BatchSize","Maximum points per batch");Note("Gap Fill is part of the existing engine; experimental transformations remain unsupported."); break;

        }
    }
    private void Spawn(string key)
    {
        Label(key); var old=Map.Spawns.TryGetValue(key,out var a)&&a is {Length:3}?a:new[]{.5,.5,0d}; var boxes=new TextBox[3];
        for(int i=0;i<3;i++){Label(new[]{"X","Z","Yaw"}[i]);var t=new TextBox{Text=old[i].ToString("R",CultureInfo.InvariantCulture)};t.ToolTip=i==2?"Yaw in degrees.":"Normalized position from 0 to 1 across the map."; DirtTown.UI.NumericInput.NormalizeOnBlur(t);boxes[i]=t;t.TextChanged+=(_,_)=>Changed();form.Children.Add(t);}
        edits.Add(()=>{var values=boxes.Select(b=>DirtTown.UI.NumericInput.TryParse(b.Text,out double n)?n:throw new FormatException("Invalid spawn: "+key)).ToArray();return ()=>Map.Spawns[key]=values;});
    }
    public async Task<(Editor.App.MainWindow Editor,string Folder)> CreateMissionSessionAsync(MapProject map,CancellationToken ct)
    {
        var folder=Path.Combine(Path.GetTempPath(),"dirttown-missions-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        string snapshot=Path.Combine(folder,"mission-session.toml");
        try {
            var cached=PreviewProvider?.Invoke(map);
            var data=await Task.Run(()=>{
                ct.ThrowIfCancellationRequested();
                using(var writer=new StreamWriter(snapshot,false,new System.Text.UTF8Encoding(false))) DirtTown.Export.TomlWriter.WriteMissionSnapshot(writer,map);
                var bitmap=cached??MissionProjectBridge.Preview(map,ct);
                ct.ThrowIfCancellationRequested();
                return (Document:Editor.Core.Serialization.TomlDocumentLoader.Load(snapshot),Bitmap:bitmap);
            },ct);
            ct.ThrowIfCancellationRequested();
            var editor=new Editor.App.MainWindow();editor.ProjectMaterialIds=MaterialState?.Names()??[];editor.LoadProjectSession(data.Document,data.Bitmap);
            editor.ProjectApplied+=()=>{var rows=DirtTown.Export.MissionRecipeIO.ReadRows(snapshot);if(!rows.Select(m=>m.GetRawText()).SequenceEqual(Map.Missions.Select(m=>m.GetRawText()))){Map.Missions=rows;Changed();}status.Text=$"Applied {rows.Count} mission rows to project memory.";};
            return (editor,folder);
        }catch{try{Directory.Delete(folder,true);}catch{}throw;}
    }
    public bool AutosaveRecovery()
    {
        if(!dirty||!Commit(false))return false;
        var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DirtTownToolkit","Recovery");
        Directory.CreateDirectory(dir);
        var target=Path.Combine(dir,recoveryId+".toolkit.json");
        var tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try { ProjectStore.SaveNew(project,tmp,relativePaths:false); File.Move(tmp,target,true); RecoveryPath=target; return true; }
        finally { if(File.Exists(tmp))File.Delete(tmp); }
    }
    private void ClearRecovery(){if(RecoveryPath is string file){try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}RecoveryPath=null;}}
    public void ImportMissions()
    {
        if(!Commit())return;
        var d=new OpenFileDialog{Filter="Dirt Town map (*.toml)|*.toml"};if(d.ShowDialog(Host)!=true)return;
        var rows=DirtTown.Export.MissionRecipeIO.ReadRows(d.FileName);
        if(rows.Count==0){status.Text="No supported mission rows found.";return;}
        if(MessageBox.Show(Host,$"Replace the current {Map.Missions.Count} rows with {rows.Count} mission rows? Terrain and external map dependencies are not imported.","Import missions",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        Map.Missions=rows;Changed();Render();status.Text=$"Imported {rows.Count} mission rows.";
    }
    public Func<bool>? UseDiscFallback { get; set; }
    private void ValidateProject()
    {
        if(!Commit())return;var issues=DirtTown.Export.ProjectPreflight.Inspect(Map,MaterialState,UseDiscFallback?.Invoke() == true);
        string report=issues.Count==0?"No validation issues.":string.Join("\n",issues.Select(i=>$"{(i.IsError?"ERROR":"WARNING")} · {i.Field}: {i.Message}"));status.Text=$"Validation: {issues.Count(i=>i.IsError)} errors, {issues.Count(i=>!i.IsError)} warnings";MessageBox.Show(Host,report,"Project validation");
    }
    public bool Save(bool saveAs)
    {
        if(!Commit())return false;
        try {
            string? target=path; if(saveAs||legacy||target is null){var d=new SaveFileDialog{Filter="Toolkit project (*.json)|*.json",DefaultExt=".json",AddExtension=true,OverwritePrompt=false,FileName=Map.Name+".toolkit.json"};if(d.ShowDialog(Host)!=true)return false;target=d.FileName;ProjectStore.SaveNew(project,target);}
            else { // Existing native project only. Stage in the same folder and atomically replace, retaining a backup.
                if(!File.Exists(target)||ProjectStore.Load(target).IsLegacy)throw new IOException("Original native project is unavailable. Use Save As.");
                string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";try{ProjectStore.SaveNew(project,tmp);File.Replace(tmp,target,target+".bak");}finally{if(File.Exists(tmp))File.Delete(tmp);}
            }
            path=target;legacy=false;dirty=false;ClearRecovery();SavedPath=target;UpdateTitle();status.Text="Saved: "+target;Saved?.Invoke();return true;
        }catch(Exception ex){status.Text=ex.Message;MessageBox.Show(Host,ex.Message,"Save project",MessageBoxButton.OK,MessageBoxImage.Warning);return false;}
    }
    private MapProject Snapshot(){var copy=JsonSerializer.Deserialize<MapProject>(JsonSerializer.Serialize(Map))!;if(MaterialState is { } state)copy.Extra["toolkit_material_colors"]=JsonSerializer.SerializeToElement(state.Colors());return copy;}
    public MapProject? CommitSnapshot() => Commit() ? Snapshot() : null;
    public bool SaveOnExit(bool pendingMissionChanges=false,Func<bool>? applyMissions=null) => ConfirmClose(pendingMissionChanges,applyMissions);
    public bool CanLeave() => ConfirmClose(false,null);
    private bool ConfirmClose(bool pending,Func<bool>? prepare)
    {
        if(!dirty&&!pending&&path is not null)return true;
        var choice=DirtTown.UI.ProjectCloseDialog.Show(Host,Map.Name,path is null);
        if(choice==MessageBoxResult.No){ClearRecovery();return true;}
        return choice==MessageBoxResult.Yes && (prepare?.Invoke()??true) && Save(false);
    }
}
