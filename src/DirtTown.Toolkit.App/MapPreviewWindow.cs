using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using DirtTown.Projects;
using DirtTown.Imaging;
using DirtTown.Generation;

namespace DirtTown.Toolkit.App;

public sealed class MapPreviewWindow : UserControl
{
    private const int N=MissionProjectBridge.Resolution;
    private readonly MapProject map;
    private readonly PerspectiveCamera camera=new(){FieldOfView=45,NearPlaneDistance=.01,FarPlaneDistance=10000};
    private readonly Viewport3D viewport=new();
    private readonly Image image=new(){Stretch=Stretch.Uniform};
    private readonly GeometryModel3D terrain=new();
    private readonly ComboBox layer=new(){MinWidth=180};
    private readonly ComboBox mode=new(){MinWidth=145,ItemsSource=new[]{"Heightmap","Target material","Calculated coverage","Errors","Geology thickness","Geology depth slice","Geology cross-section","Geology raw thickness","Geology depth error (m)"},SelectedIndex=0};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly Button analyze=new(){Content="Analyze brushes"};
    private readonly Button stop=new(){Content="Cancel",IsEnabled=false};
    private readonly List<LayerView> layers=new();
    private readonly List<GeoView> geology=new();
    private readonly List<GeoView> rawGeology=new();
    private readonly StackPanel stack=new();
    private readonly TextBlock inspector=new(){TextWrapping=TextWrapping.Wrap};
    private readonly CheckBox isolate=new(){Content="Isolate selected layer"};
    private readonly Slider angle=new(){Minimum=0,Maximum=180,Value=0,Width=125,TickFrequency=1};
    private readonly Slider inspectX=new(){Minimum=0,Maximum=1,Value=.5,TickFrequency=.01};
    private readonly Slider inspectZ=new(){Minimum=0,Maximum=1,Value=.5,TickFrequency=.01};
    private readonly TextBlock pointLabel=new(){TextWrapping=TextWrapping.Wrap};
    private readonly TextBlock geologyStats=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,4)};
    private sealed record GeoView(string Name,Color Color,float[] Top,float[] Bottom,double MaxThickness,string Summary,double FiniteVolume,int BedrockCells);
    private readonly ComboBox geoLayer=new(){MinWidth=155};
    private readonly Slider slice=new(){Minimum=0,Maximum=30,Value=1,Width=140,TickFrequency=.25,IsSnapToTickEnabled=false};
    private readonly Slider section=new(){Minimum=0,Maximum=N-1,Value=(N-1)/2.0,Width=140,TickFrequency=1,IsSnapToTickEnabled=true};
    private readonly TextBlock depthLabel=new(){VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
    private CancellationTokenSource? active;
    private float[]? heights;
    private double yaw=45,pitch=40,distance=1.8;
    private Point3D target=new(0,0,0);
    private Point last;
    private bool dragging,pan;
    private double zoom2d=1;
    private readonly TranslateTransform pan2d=new();
    private readonly ScaleTransform scale2d=new(1,1);
    private readonly CheckBox top=new(){Content="2D view"};
    private sealed record LayerView(string Name,Color Color,byte[] Target,byte[] Covered,byte[] Errors,byte[] Spill,float[]? DepthDeficit=null);
    public Func<bool>? UseDiscFallback { get; set; }
    public MapPreviewWindow(MapProject map)
    {
        this.map=map;
        mode.ToolTip="Select the heightmap, target material, solver coverage, error or geology view.";
        layer.ToolTip="Select a surface mask or show all target materials.";
        geoLayer.ToolTip="Select a geological layer for thickness or isolation views.";
        slice.ToolTip="Depth below the terrain surface in metres.";
        section.ToolTip="Move the vertical cross-section across the map.";
        angle.ToolTip="Rotate the vertical cross-section plane in degrees.";
        isolate.ToolTip="Only display the selected geological layer.";
        top.ToolTip="Switch between top-down 2D and orbiting 3D views.";
        analyze.ToolTip="Run the actual brush solver to calculate coverage and depth errors. May be expensive.";
        stop.ToolTip="Cancel the current preview calculation.";
        inspectX.ToolTip="Inspector X position (normalized 0–1).";inspectZ.ToolTip="Inspector Z position (normalized 0–1).";
        SetResourceReference(BackgroundProperty,"Canvas");
        var root=new DockPanel{Margin=new Thickness(8)};Content=root;
        var toolbar=new WrapPanel{Margin=new Thickness(0,0,0,8)};DockPanel.SetDock(toolbar,Dock.Top);root.Children.Add(toolbar);
        foreach(var c in new Control[]{mode,layer,geoLayer,slice,section,angle,isolate,top,analyze,stop}){c.Margin=new Thickness(0,0,8,4);toolbar.Children.Add(c);}
        toolbar.Children.Add(depthLabel);
        var reset=new Button{Content="Fit / reset camera",ToolTip="Reset the camera, zoom and pan to fit the terrain."};toolbar.Children.Add(reset);reset.Click+=(_,_)=>ResetCamera();
        DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);DockPanel.SetDock(geologyStats,Dock.Bottom);root.Children.Add(geologyStats);
        var sidebar=new StackPanel{Margin=new Thickness(10,0,0,0)};
        sidebar.Children.Add(new TextBlock{Text="GEOLOGY STACK · top to bottom",FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        sidebar.Children.Add(stack);sidebar.Children.Add(new Separator());
        sidebar.Children.Add(new TextBlock{Text="DEPTH INSPECTOR · target",FontWeight=FontWeights.SemiBold});
        sidebar.Children.Add(new TextBlock{Text="X position"});sidebar.Children.Add(inspectX);
        sidebar.Children.Add(new TextBlock{Text="Z position"});sidebar.Children.Add(inspectZ);
        sidebar.Children.Add(pointLabel);sidebar.Children.Add(inspector);
        var scroll=new ScrollViewer{Width=200,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=sidebar};var inspectorToggle=new CheckBox{Content="Geology inspector",ToolTip="Show the geological layer stack and point depth inspector."};toolbar.Children.Add(inspectorToggle);scroll.Visibility=Visibility.Collapsed;inspectorToggle.Checked+=(_,_)=>scroll.Visibility=Visibility.Visible;inspectorToggle.Unchecked+=(_,_)=>scroll.Visibility=Visibility.Collapsed;DockPanel.SetDock(scroll,Dock.Right);root.Children.Add(scroll);
        inspectX.ValueChanged+=(_,_)=>UpdateInspector();inspectZ.ValueChanged+=(_,_)=>UpdateInspector();
        angle.ValueChanged+=(_,_)=>RefreshTexture();isolate.Checked+=(_,_)=>RefreshTexture();isolate.Unchecked+=(_,_)=>RefreshTexture();
        var area=new Grid{Background=Brushes.Transparent,ClipToBounds=true};var viewportFrame=new Border{Background=new SolidColorBrush(Color.FromRgb(17,20,26)),CornerRadius=new CornerRadius(6),Child=area};root.Children.Add(viewportFrame);area.SizeChanged+=(_,_)=>area.Clip=new RectangleGeometry(new Rect(0,0,area.ActualWidth,area.ActualHeight),6,6);area.Children.Add(viewport);area.Children.Add(image);image.Visibility=Visibility.Collapsed;image.RenderTransformOrigin=new Point(.5,.5);var transform=new TransformGroup();transform.Children.Add(scale2d);transform.Children.Add(pan2d);image.RenderTransform=transform;
        viewport.Camera=camera;var lights=new Model3DGroup();lights.Children.Add(new AmbientLight(Color.FromRgb(170,170,170)));lights.Children.Add(new DirectionalLight(Colors.White,new Vector3D(-1,-2,-1)));lights.Children.Add(terrain);viewport.Children.Add(new ModelVisual3D{Content=lights});
        mode.SelectionChanged+=(_,_)=>{UpdateMode();SwitchView();RefreshTexture();};layer.SelectionChanged+=(_,_)=>RefreshTexture();geoLayer.SelectionChanged+=(_,_)=>RefreshTexture();slice.ValueChanged+=(_,_)=>{UpdateMode();RefreshTexture();};section.ValueChanged+=(_,_)=>{UpdateMode();RefreshTexture();};top.Checked+=(_,_)=>SwitchView();top.Unchecked+=(_,_)=>SwitchView();
        area.MouseDown+=(_,e)=>{if(e.ChangedButton!=MouseButton.Left&&e.ChangedButton!=MouseButton.Middle&&e.ChangedButton!=MouseButton.Right)return;last=e.GetPosition(area);dragging=true;pan=e.ChangedButton!=MouseButton.Left;area.CaptureMouse();e.Handled=true;};
        area.MouseMove+=(_,e)=>{if(!dragging)return;var p=e.GetPosition(area);var d=p-last;last=p;if(Is2D){pan2d.X+=d.X;pan2d.Y+=d.Y;return;}if(pan){double a=yaw*Math.PI/180;var right=new Vector3D(Math.Cos(a),0,-Math.Sin(a));var forward=new Vector3D(Math.Sin(a),0,Math.Cos(a));target+=right*(-d.X*distance/500)+forward*(d.Y*distance/500);}else{yaw=(yaw-d.X*.35)%360;pitch=Math.Clamp(pitch+d.Y*.35,-85,85);}UpdateCamera();};
        area.MouseUp+=(_,_)=>{dragging=false;area.ReleaseMouseCapture();};area.LostMouseCapture+=(_,_)=>dragging=false;
        area.MouseWheel+=(_,e)=>{if(Is2D){zoom2d=Math.Clamp(zoom2d*Math.Pow(1.15,e.Delta/120.0),.5,20);scale2d.ScaleX=scale2d.ScaleY=zoom2d;return;}distance=Math.Clamp(distance*Math.Pow(.85,e.Delta/120.0),.04,20);UpdateCamera();};
        stop.Click+=(_,_)=>active?.Cancel();analyze.Click+=async (_,_)=>await Load(true);
        Unloaded+=(_,_)=>active?.Cancel();
        Loaded+=async (_,_)=>{if(heights==null)await Load(false);};ResetCamera();UpdateMode();
    }
    private bool Is2D=>top.IsChecked==true||mode.SelectedIndex==6;
    private void UpdateMode(){int m=mode.SelectedIndex;bool g=m>=4&&m<=7;layer.Visibility=g?Visibility.Collapsed:Visibility.Visible;geoLayer.Visibility=m is 4 or 5 or 6 or 7?Visibility.Visible:Visibility.Collapsed;slice.Visibility=m==5?Visibility.Visible:Visibility.Collapsed;section.Visibility=m==6?Visibility.Visible:Visibility.Collapsed;angle.Visibility=section.Visibility;isolate.Visibility=m is 5 or 6?Visibility.Visible:Visibility.Collapsed;top.IsEnabled=m!=6;depthLabel.Visibility=m>=4?Visibility.Visible:Visibility.Collapsed;geologyStats.Visibility=m is 4 or 7 or 8?Visibility.Visible:Visibility.Collapsed;depthLabel.Text=m==6?$"Z = {(section.Value+.5)*map.Size/N:F1} m":m==5?$"{slice.Value:F2} m below surface":"";}
    private void SwitchView(){image.Visibility=Is2D?Visibility.Visible:Visibility.Collapsed;viewport.Visibility=Is2D?Visibility.Collapsed:Visibility.Visible;}
    private void ResetCamera(){zoom2d=1;scale2d.ScaleX=scale2d.ScaleY=1;pan2d.X=pan2d.Y=0;yaw=45;pitch=40;distance=1.8;target=new Point3D(0,0,0);UpdateCamera();}
    private void UpdateCamera(){double a=yaw*Math.PI/180,b=pitch*Math.PI/180;var offset=new Vector3D(Math.Sin(a)*Math.Cos(b),Math.Sin(b),Math.Cos(a)*Math.Cos(b))*distance;camera.Position=target+offset;camera.LookDirection=-offset;camera.UpDirection=new Vector3D(0,1,0);}
    private async Task Load(bool full)
    {
        if(active!=null)return;using var cts=new CancellationTokenSource();active=cts;analyze.IsEnabled=false;stop.IsEnabled=true;status.Text=full?"Generating exact solver diagnostics…":"Loading heightmap…";
        try {
            var progress=new Progress<GenerationProgress>(p=>{if(active==cts)status.Text=$"{p.Completed}/{p.Total}: {p.Stage}";});
            var options=new GenerationOptions(UseDiscFallback?.Invoke()==true);
            var data=await Task.Run(()=>{
                var source=PngDecoder.Load(map.Image,cts.Token);
                var h=Heightmap.Sample(source,N,N,map.Low,map.High,map.Rotation,map.FlipX,map.FlipZ,cts.Token);
                var views=new List<LayerView>();var gv=new List<GeoView>();var rawViews=new List<GeoView>();string rawWarning="";
                if(map.Geology.Any(g=>g.Enabled)){
                    int gn=MapGenerator.GetGeologyGridSize(map);
                    var geoHeight=gn==N?h:Heightmap.Sample(source,gn,gn,map.Low,map.High,map.Rotation,map.FlipX,map.FlipZ,cts.Token);
                    gv=BuildGeoViews(MapGenerator.BuildGeologyTargets(map,geoHeight,gn,cts.Token),gn,map.Size,cts.Token,map);
                    try{rawViews=BuildGeoViews(MapGenerator.BuildGeologyTargets(map,geoHeight,gn,cts.Token,raw:true),gn,map.Size,cts.Token,map);}
                    catch(ArgumentException ex){rawWarning="Raw geology unavailable: "+ex.Message;}
                    if(!full)foreach(var g in gv){var bytes=g.Bottom.Zip(g.Top,(b,t)=>(byte)(b>t?255:0)).ToArray();views.Insert(0,new(g.Name+" (geology target)",g.Color,bytes,new byte[N*N],new byte[N*N],new byte[N*N]));}
                }
                if(full) MapGenerator.Generate(map,options,progress:progress,ct:cts.Token,observe:s=>views.Add(Downsample(s,cts.Token,map)));
                else foreach(var m in map.Masks.Where(x=>x.Enabled&&x.SourceMode=="gray"&&x.Kind=="paint")){
                    var a=MaskProcessor.Sample(PngDecoder.Load(m.Image,cts.Token),N,N,rotation:map.Rotation,flipX:map.FlipX,flipZ:map.FlipZ,ct:cts.Token);
                    views.Add(new(m.Material+" (raw mask)",MaterialColor(m.Material,map),a.Select(v=>(byte)(v>=m.Threshold?255:0)).ToArray(),new byte[N*N],new byte[N*N],new byte[N*N]));
                }
                return (h,views,gv,rawViews,rawWarning,mission:MissionProjectBridge.FromTargets(map,h,gv.Select(g=>(g.Name,g.Bottom.Zip(g.Top,(b,t)=>b>t?1f:0f).ToArray())),cts.Token));
            });
            MissionPreview=data.mission;analyzed=full;heights=data.h;geology.Clear();geology.AddRange(data.gv);rawGeology.Clear();rawGeology.AddRange(data.rawViews);geoLayer.ItemsSource=geology.Select((g,i)=>$"{i+1}. {g.Name}").ToArray();geoLayer.SelectedIndex=geology.Count>0?0:-1;
            slice.Maximum=Math.Max(30,geology.SelectMany(g=>g.Bottom).Where(v=>v< DirtTown.Core.Geology.ToBedrock).DefaultIfEmpty(0).Max());UpdateMode();layers.Clear();layers.AddRange(data.views);layer.ItemsSource=new[]{"All layers"}.Concat(layers.Select((v,i)=>$"{i+1}. {v.Name}")).ToArray();layer.SelectedIndex=0;BuildMesh();BuildStack();UpdateInspector();RefreshTexture();
            status.Text=full?"Calculated coverage, not measured in game. Red = missing depth/coverage; cyan = spill. 3D: LMB orbit · RMB/MMB pan · wheel zoom. 2D: drag / wheel.":"Raw surface masks (before priority/filters); geology sampled on the solver grid, displayed at 256². Analyze brushes for calculated coverage. 3D: LMB orbit · RMB/MMB pan · wheel zoom. 2D: drag / wheel.";if(data.rawWarning.Length>0)status.Text+=" | "+data.rawWarning;
            RefreshTexture();
        }catch(OperationCanceledException){status.Text="Cancelled";}catch(Exception ex){status.Text=ex.Message;}finally{active=null;analyze.IsEnabled=true;stop.IsEnabled=false;}
    }
    private bool analyzed;
    public void Cancel() => active?.Cancel();
    public BitmapSource? MissionPreview { get; private set; }

    private static List<GeoView> BuildGeoViews(IReadOnlyList<DirtTown.Core.DepthLayer> targets,int grid,double worldSize,CancellationToken ct,MapProject map){
        var result=new List<GeoView>();var prior=new float[checked(grid*grid)];
        foreach(var g in targets){ct.ThrowIfCancellationRequested();var top=ImageTransforms.Resize(prior,grid,grid,N,N,Interpolation.Nearest,ct);int count=0,finite=0,bedrock=0;double sum=0,max=0;
            for(int i=0;i<prior.Length;i++){if((i&65535)==0)ct.ThrowIfCancellationRequested();float lower=g.Target[i]>0?Math.Max(prior[i],g.Target[i]):prior[i];double d=lower-prior[i];if(d>0){count++;if(lower>=DirtTown.Core.Geology.ToBedrock)bedrock++;else{finite++;sum+=d;max=Math.Max(max,d);}}}
            var bins=new int[10];for(int i=0;i<prior.Length;i++){if((i&65535)==0)ct.ThrowIfCancellationRequested();float lower=g.Target[i]>0?Math.Max(prior[i],g.Target[i]):prior[i];double d=lower-prior[i];if(d>0&&lower<DirtTown.Core.Geology.ToBedrock)bins[Math.Min(9,(int)(10*d/Math.Max(max,1e-12))) ]++;prior[i]=lower;}
            var bottom=ImageTransforms.Resize(prior,grid,grid,N,N,Interpolation.Nearest,ct);
            string summary=$"{grid}×{grid}: active {count:N0}/{prior.Length:N0} ({100.0*count/prior.Length:F2}%); finite mean {(finite==0?0:sum/finite):F3} m; max {max:F3} m; bedrock {bedrock:N0} cells. Thickness histogram (positive finite cells, 10 equal bins 0–max): {string.Join(" | ",bins.Select(v=>v.ToString("N0")))}";
            result.Add(new(g.Material,MaterialColor(g.Material,map),top,bottom,max,summary,sum*Math.Pow(worldSize/grid,2),bedrock));
        }return result;
    }
    private static LayerView Downsample(CoverageSnapshot s,CancellationToken ct,MapProject map){var t=new int[N*N];var c=new int[N*N];var e=new int[N*N];var spill=new int[N*N];var count=new int[N*N];float[]? deficit=s.TargetDepth is null?null:new float[N*N];int grid=Math.Max(s.Size,N);for(int z=0;z<grid;z++){ct.ThrowIfCancellationRequested();for(int x=0;x<grid;x++){int i=(z*s.Size/grid)*s.Size+x*s.Size/grid,j=z*N/grid*N+x*N/grid;bool target=s.TargetMask?[i]??(s.TargetDepth?[i]>0);bool covered=s.CoveredMask?[i]??(s.AchievedDepth is not null&&s.AchievedDepth[i]>0&&s.AchievedDepth[i]>=(s.TargetDepth?[i]??0)-1e-5);count[j]++;if(target)t[j]++;if(covered)c[j]++;if(target&&!covered)e[j]++;if(!target&&covered)spill[j]++;if(deficit is not null&&s.TargetDepth![i]<DirtTown.Core.Geology.ToBedrock)deficit[j]=Math.Max(deficit[j],Math.Max(0,s.TargetDepth[i]-(s.AchievedDepth?[i]??0)));}}byte[] B(int[] a)=>a.Select((v,i)=>(byte)(count[i]==0?0:Math.Ceiling(255.0*v/count[i]))).ToArray();return new(s.Material+" ("+s.Kind+")",MaterialColor(s.Material,map),B(t),B(c),B(e),B(spill),deficit);}
    private void BuildMesh(){if(heights==null)return;

        var mesh=new MeshGeometry3D();double mid=(map.Low+map.High)/2,scale=Math.Max(1,map.Size);for(int z=0;z<N;z++)for(int x=0;x<N;x++){double u=(double)x/(N-1),v=(double)z/(N-1);mesh.Positions.Add(new Point3D(u-.5,(heights[z*N+x]-mid)/scale,.5-v));mesh.TextureCoordinates.Add(new Point(u,v));}for(int z=0;z<N-1;z++)for(int x=0;x<N-1;x++){int a=z*N+x,b=a+1,c=a+N,d=c+1;foreach(int i in new[]{a,b,c,b,d,c})mesh.TriangleIndices.Add(i);}mesh.Freeze();terrain.Geometry=mesh;}
    private void RefreshTexture(){
        if(heights==null)return;int m=mode.SelectedIndex;if(m==6){RenderSection();return;}
        var visibleGeology=VisibleGeology().ToArray();var pixels=new byte[N*N*4];double range=Math.Max(1e-9,map.High-map.Low);
        int gi=geoLayer.SelectedIndex;var gv=m==7?rawGeology:geology;GeoView? gView=gi>=0&&gi<gv.Count?gv[gi]:null;
        double thicknessMax=0;if(gi>=0&&gi<geology.Count)thicknessMax=geology[gi].MaxThickness;if(gi>=0&&gi<rawGeology.Count)thicknessMax=Math.Max(thicknessMax,rawGeology[gi].MaxThickness);
        var selected=layers.Where((_,j)=>layer.SelectedIndex<=0||layer.SelectedIndex==j+1).ToArray();
        var deficits=selected.Where(v=>v.DepthDeficit is not null).Select(v=>v.DepthDeficit!).ToArray();double maxError=m==8?deficits.SelectMany(a=>a).DefaultIfEmpty(0).Max():0;
        for(int i=0;i<N*N;i++){
            byte gray=(byte)Math.Clamp((heights[i]-map.Low)/range*255,0,255);Color color=Color.FromRgb(gray,gray,gray);
            if(m is 4 or 7){color=Color.FromRgb(45,48,53);if(gView is not null){double d=gView.Bottom[i]-gView.Top[i];if(d>0){double a=gView.Bottom[i]>=DirtTown.Core.Geology.ToBedrock?1:Math.Clamp(d/Math.Max(.001,thicknessMax),0,1);color=Color.FromRgb((byte)(gView.Color.R*a),(byte)(gView.Color.G*a),(byte)(gView.Color.B*a));}}}
            else if(m==5){color=isolate.IsChecked==true?Color.FromRgb(45,48,53):Color.FromRgb(95,83,70);foreach(var g in visibleGeology){if(slice.Value>=g.Top[i]&&slice.Value<g.Bottom[i]){color=g.Color;break;}}}
            else if(m==8){color=Color.FromRgb(45,48,53);if(analyzed&&maxError>0){float d=0;foreach(var a in deficits)d=Math.Max(d,a[i]);if(d>0){double a=Math.Clamp(d/maxError,.08,1);color=Color.FromRgb((byte)(45+210*a),(byte)(48+55*a),(byte)(53-30*a));}}}
            else if(m>0){color=Color.FromRgb(95,83,70);if(m==1||analyzed){foreach(var v in selected){byte w=m==1?v.Target[i]:m==2?v.Covered[i]:v.Errors[i];var col=m==3?Colors.OrangeRed:v.Color;if(m==3&&w==0&&v.Spill[i]>0){w=v.Spill[i];col=Colors.Cyan;}if(w==0)continue;double a=m==3?Math.Max(.5,w/255.0):w/255.0;color=Color.FromRgb((byte)(color.R*(1-a)+col.R*a),(byte)(color.G*(1-a)+col.G*a),(byte)(color.B*(1-a)+col.B*a));}}}
            pixels[i*4]=color.B;pixels[i*4+1]=color.G;pixels[i*4+2]=color.R;pixels[i*4+3]=255;
        }
        if(m is 4 or 7){depthLabel.Text=$"Shared thickness scale: 0–{thicknessMax:F2} m; bedrock = full color";geologyStats.Text=gView?.Summary??"No valid geology layer in this view.";}
        else if(m==8){depthLabel.Text=$"Finite cumulative-depth deficit: 0–{maxError:F3} m";geologyStats.Text=!analyzed?"Run Analyze brushes first. Target geology modes work without generating stamps.":deficits.Length==0?"Select a geology layer (or All layers).":"Maximum estimated deficit per preview pixel. Bedrock is excluded; see Errors for uncovered bedrock. Not a game simulation.";}
        var bitmap=BitmapSource.Create(N,N,96,96,PixelFormats.Bgra32,null,pixels,N*4);bitmap.Freeze();if(m==1&&layer.SelectedIndex<=0&&MissionPreview!=null)bitmap=MissionPreview;image.Source=m==0?MissionProjectBridge.FromHeights(heights,map):bitmap;var material=new DiffuseMaterial(new ImageBrush(bitmap){Stretch=Stretch.Fill});terrain.Material=material;terrain.BackMaterial=material;
    }
    private IEnumerable<GeoView> VisibleGeology()=>isolate.IsChecked==true?geology.Where((_,i)=>i==geoLayer.SelectedIndex):geology;
    private void BuildStack(){
        stack.Children.Clear();
        for(int i=0;i<geology.Count;i++){
            int index=i;var g=geology[i];var swatch=new Border{CornerRadius=new CornerRadius(4),Width=14,Height=14,Background=new SolidColorBrush(g.Color),Margin=new Thickness(0,0,6,0),VerticalAlignment=VerticalAlignment.Top};
            var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(swatch);
            row.Children.Add(new TextBlock{Text=$"{i+1}. {g.Name}\n{g.FiniteVolume:N1} m³ finite"+(g.BedrockCells>0?$"\nBedrock: {g.BedrockCells:N0} cells":""),TextWrapping=TextWrapping.Wrap,MaxWidth=220});
            var b=new Button{Content=row,HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,3,0,0)};
            b.Click+=(_,_)=>{geoLayer.SelectedIndex=index;if(mode.SelectedIndex is not (4 or 5 or 6 or 7))mode.SelectedIndex=4;RefreshTexture();};stack.Children.Add(b);
        }
        if(geology.Count==0)stack.Children.Add(new TextBlock{Text="No enabled geology layers"});
        stack.Children.Add(new TextBlock{Text="Finite target volumes on solver grid; bedrock and base layers excluded.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,0)});
    }
    private void UpdateInspector(){
        if(heights is null)return;
        int x=Math.Clamp((int)(inspectX.Value*N),0,N-1),z=Math.Clamp((int)(inspectZ.Value*N),0,N-1),i=z*N+x;
        pointLabel.Text=$"X {(x+.5)*map.Size/N:F2} m · Z {(z+.5)*map.Size/N:F2} m\nSurface elevation {heights[i]:F2} m";
        var lines=new List<string>();double lastDepth=0;
        foreach(var g in geology){double a=g.Top[i],b=g.Bottom[i];if(b<=a)continue;lastDepth=b;lines.Add(b>=DirtTown.Core.Geology.ToBedrock?$"{g.Name}: {a:F2} m → bedrock":$"{g.Name}: {a:F2}–{b:F2} m ({b-a:F2} m thick)");}
        if(lastDepth<DirtTown.Core.Geology.ToBedrock)lines.Add($"Below {lastDepth:F2} m: underlying base (not resolved)");
        inspector.Text=string.Join("\n",lines)+"\n\nSampled target (256²); surface paint not included.";
    }
    private void RenderSection(){
        if(heights is null)return;
        double radians=angle.Value*Math.PI/180,dx=Math.Cos(radians),dz=Math.Sin(radians),nx=-dz,nz=dx;
        double offset=(2*section.Value/(N-1)-1)*.499*Math.Max(Math.Abs(nx),Math.Abs(nz));
        double cx=.5+nx*offset,cz=.5+nz*offset,lo=double.NegativeInfinity,hi=double.PositiveInfinity;
        void Clip(double c,double d){if(Math.Abs(d)<1e-10)return;double a=-c/d,b=(1-c)/d;lo=Math.Max(lo,Math.Min(a,b));hi=Math.Min(hi,Math.Max(a,b));}
        Clip(cx,dx);Clip(cz,dz);
        var indices=new int[N];const int rows=512;double shallow=double.NegativeInfinity,deep=double.PositiveInfinity;
        for(int x=0;x<N;x++){double t=lo+(hi-lo)*(x+.5)/N;int ix=Math.Clamp((int)((cx+dx*t)*N),0,N-1),iz=Math.Clamp((int)((cz+dz*t)*N),0,N-1);int i=indices[x]=iz*N+ix;shallow=Math.Max(shallow,heights[i]);deep=Math.Min(deep,heights[i]-slice.Maximum);}
        double heightRange=Math.Max(.01,shallow-deep),length=Math.Max(.01,(hi-lo)*map.Size);var pixels=new byte[N*rows*4];var visible=VisibleGeology().ToArray();
        for(int y=0;y<rows;y++)for(int x=0;x<N;x++){int i=indices[x];double elevation=shallow-(y+.5)*heightRange/rows;double d=heights[i]-elevation;Color c=Color.FromRgb(17,20,26);
            if(d>=0){c=isolate.IsChecked==true?Color.FromRgb(45,48,53):Color.FromRgb(95,83,70);foreach(var g in visible){if(d>=g.Top[i]&&d<g.Bottom[i]){c=g.Color;break;}}}
            int j=(y*N+x)*4;pixels[j]=c.B;pixels[j+1]=c.G;pixels[j+2]=c.R;pixels[j+3]=255;
        }
        var bitmap=BitmapSource.Create(N,rows,96,96*rows*length/(N*heightRange),PixelFormats.Bgra32,null,pixels,N*4);bitmap.Freeze();image.Source=bitmap;
        depthLabel.Text=$"Angle {angle.Value:F0}° | from ({(cx+dx*lo)*map.Size:F0}, {(cz+dz*lo)*map.Size:F0}) to ({(cx+dx*hi)*map.Size:F0}, {(cz+dz*hi)*map.Size:F0}) m | length {length:F1} m | target only";
    }
    internal static Color MaterialColor(string name,MapProject? map=null){if(map!=null&&map.Extra.TryGetValue("toolkit_material_colors",out var colors)&&colors.ValueKind==System.Text.Json.JsonValueKind.Object&&colors.TryGetProperty(name,out var rgb)&&rgb.ValueKind==System.Text.Json.JsonValueKind.Array&&rgb.GetArrayLength()==3&&rgb[0].TryGetDouble(out var red)&&rgb[1].TryGetDouble(out var green)&&rgb[2].TryGetDouble(out var blue)&&double.IsFinite(red)&&double.IsFinite(green)&&double.IsFinite(blue)){return Color.FromRgb((byte)Math.Clamp(red*255,0,255),(byte)Math.Clamp(green*255,0,255),(byte)Math.Clamp(blue*255,0,255));}var fallback=MaterialPreviewColors.Get(name);return Color.FromRgb(fallback.R,fallback.G,fallback.B);}
}
