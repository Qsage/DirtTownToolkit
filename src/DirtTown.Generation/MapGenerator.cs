using DirtTown.Core;
using DirtTown.Imaging;
using DirtTown.Projects;
namespace DirtTown.Generation;
public sealed record GenerationOptions(bool DiscFallback=false);
public sealed record GenerationProgress(string Stage,int Completed,int Total);
public sealed record CoverageReport(string Material,string Kind,int Stamps,int Target,int Covered,int Spill=0);
public sealed record GenerationResult(ImageBuffer Heightmap,IReadOnlyList<PaintBatch> Batches,IReadOnlyList<CoverageReport> Reports,IReadOnlyList<string> Warnings,int StampCount);
// Arrays are borrowed for the synchronous observer; do not mutate them.
public sealed record CoverageSnapshot(string Material,string Kind,int Size,bool[]? TargetMask,bool[]? CoveredMask,float[]? TargetDepth,float[]? AchievedDepth);
public static class MapGenerator
{
 public static int GetSurfaceGridSize(MapProject p)=>checked((int)Math.Round(p.Size/(p.Masks.Any(m=>m.Enabled&&m.MinRadius<1)||(p.Geology.Any(g=>g.Enabled)&&p.GeoMinRadius<1) ? .25 : .5)));
 public static int GetGeologyGridSize(MapProject p)=>p.GeoSampleStep==0?GetSurfaceGridSize(p):checked((int)Math.Round(p.Size/p.GeoSampleStep));
 public static IReadOnlyList<DepthLayer> BuildGeologyTargets(MapProject p,float[] surface,int n,CancellationToken ct=default,Action<string>? diagnostic=null,bool raw=false){
  var layers=p.Geology.Where(g=>g.Enabled).ToArray();
  if(n<=0||surface.Length!=checked(n*n))throw new ArgumentException("Invalid geology grid");
  float[] Sample(string file)=>MaskProcessor.Sample(PngDecoder.Load(file,ct),n,n,rotation:p.Rotation,flipX:p.FlipX,flipZ:p.FlipZ,ct:ct);
  var gl=new List<GeoLayer>();
  foreach(var g in layers){ct.ThrowIfCancellationRequested();var mode=g.Mode switch{"constant"=>DepthMode.Constant,"thickness_map"=>DepthMode.ThicknessMap,"depth_map"=>DepthMode.DepthMap,"boundary"=>DepthMode.Boundary,"bedrock"=>DepthMode.Bedrock,_=>throw new InvalidDataException("Unknown depth mode")};float[]? values=null;
   if(mode is DepthMode.ThicknessMap or DepthMode.DepthMap or DepthMode.Boundary){values=Sample(g.Image);
    if(mode==DepthMode.ThicknessMap&&!raw){values=GeologyPreprocessor.Process(values,n,n,(double)p.Size/n,g.Low,g.High,g.MaskThreshold,g.SmoothRadius,g.MinFeatureArea,g.MinThickness,ct,diagnostic is null?null:m=>diagnostic(g.Material+": "+m));}
    else for(int i=0;i<values.Length;i++){if((i&65535)==0)ct.ThrowIfCancellationRequested();values[i]=(float)(g.Low+values[i]*(g.High-g.Low));}
   }gl.Add(new(g.Material,mode,g.High,values));
  }
  double increment=p.GeoStep;
  if(!raw&&p.GeoMaxDepthLevels>0)increment=GeologyPreprocessor.AdaptiveStep(surface,gl,p.GeoStep,p.GeoMaxDepthLevels,ct);
  if(!raw)diagnostic?.Invoke($"Geology target quantization: requested step={p.GeoStep:G6} m; actual step={increment:G6} m; max finite levels setting={p.GeoMaxDepthLevels}; grid={n}x{n}; sample step={(double)p.Size/n:G6} m");
  return Geology.Depths(surface,gl,increment,quantize:!raw,ct:ct);
 }
 public static GenerationResult Generate(MapProject p,GenerationOptions? options=null, IProgress<GenerationProgress>? progress=null,CancellationToken ct=default, Action<CoverageSnapshot>? observe=null)
 {
  options??=new(); var errors=ProjectValidator.Validate(p,options.DiscFallback).Where(x=>x.IsError).ToArray();
  if(errors.Length>0)throw new InvalidDataException(string.Join("\n",errors.Select(x=>$"{x.Field}: {x.Message}")));
  var warnings=new List<string>(); var masks=p.Masks.Where(m=>m.Enabled).ToArray();var layers=p.Geology.Where(g=>g.Enabled).ToArray();
  HybridEngine? hybrid=null;
  bool texture=p.BrushEngine=="texture"&&!options.DiscFallback;
  IReadOnlyList<TextureBrushProfile> originals=Array.Empty<TextureBrushProfile>();
  var textureEngines=new Dictionary<(double,bool,bool),HybridEngine>();
  if(texture){
    if(p.BrushStrategy=="hybrid"||p.GeoHybrid) originals=OriginalBrushCatalog.Load(p.OriginalBrushCatalog,ct);
    warnings.Add("Experimental texture model: off = threshold, on = intensity^falloff; orientation and depth response are approximate. Coverage is estimated, not measured in game.");
    if(p.RadiusFirst)warnings.Add("Radius First uses full disk support for depth limits and reduced support for achieved depth.");
    if(p.Masks.Any(m=>m.Enabled&&m.Hardness.HasValue))warnings.Add("Texture model does not model disk hardness; exported hardness applies to disk only.");
  }
  HybridEngine TextureEngine(double min,double max,bool taper,bool useTextures){
    double radius=Math.Clamp(p.BrushTextureRadius,min,max);var key=(radius,taper,useTextures);
    if(!textureEngines.TryGetValue(key,out var engine)){engine=OriginalBrushCatalog.Create(useTextures?originals:Array.Empty<TextureBrushProfile>(),radius,taper,p.BrushFalloff,p.BrushOffThreshold,p.BrushEffectiveThreshold,p.DiskCoverageFactor);textureEngines.Add(key,engine);}return engine;
  }
  if(p.ExperimentalTransforms)warnings.Add("Experimental brush transformations disabled; calibrated radii and yaw only.");
  if(options.DiscFallback)warnings.Add("Disc fallback explicitly selected; hybrid and radius-first disabled.");
  else if(!texture&&(p.BrushStrategy=="hybrid"||p.GeoHybrid)){string catalog=BrushCatalog.Resolve(p.BrushCatalog);hybrid=new(BrushCatalog.Load(catalog,ct));}
  foreach(var m in masks)if(m.Kind!="paint"||m.SourceMode!="gray"||m.Mode!="precise"||m.Curve!="any")throw new NotSupportedException($"Unsupported active mask: {m.Image} (kind/source/mode/curve). Disable or convert it before export.");
  var height=PngDecoder.Load(p.Image,ct);if(height.Channels!=1||height.Width<2||height.Height<2)throw new InvalidDataException("Heightmap must be grayscale.");
  var oriented=ImageTransforms.Orient(height,p.Rotation,p.FlipX,p.FlipZ,ct);
  int n=layers.Length>0&&masks.Length==0?GetGeologyGridSize(p):GetSurfaceGridSize(p);double step=(double)p.Size/n;int count=checked(n*n);
  var surface=Heightmap.Sample(oriented,n,n,p.Low,p.High,ct:ct);var labels=new int[count];var reports=new List<CoverageReport>();var batches=new List<PaintBatch>();int stamps=0,budget=p.GeoStampBudget,done=0,total=masks.Length+layers.Length;
  float[] Sample(string file){var img=PngDecoder.Load(file,ct);return MaskProcessor.Sample(img,n,n,rotation:p.Rotation,flipX:p.FlipX,flipZ:p.FlipZ,ct:ct);}
  for(int j=0;j<masks.Length;j++){ct.ThrowIfCancellationRequested();var m=masks[j];var a=Sample(m.Image);for(int z=0;z<n;z++){ct.ThrowIfCancellationRequested();for(int x=0;x<n;x++){int i=z*n+x;if(a[i]<m.Threshold)continue;if(m.HeightMin is double lo&&(surface[i]<lo||surface[i]>m.HeightMax!.Value))continue;if(m.SlopeMin>0||m.SlopeMax<90){int x0=Math.Max(0,x-1),x1=Math.Min(n-1,x+1),z0=Math.Max(0,z-1),z1=Math.Min(n-1,z+1);double dx=(surface[z*n+x1]-surface[z*n+x0])/((x1-x0)*step),dz=(surface[z1*n+x]-surface[z0*n+x])/((z1-z0)*step);double slope=Math.Atan(Math.Sqrt(dx*dx+dz*dz))*180/Math.PI;if(slope<m.SlopeMin||slope>m.SlopeMax)continue;}labels[i]=j+1;}}}
  void Emit(IEnumerable<Disc> ds,Func<Disc,PaintStyle> style,double? sampleStep=null){double s=sampleStep??step;var rows=ds.Select(d=>new PaintBatch(style(d),new[]{new StrokePoint((d.X+.5)*s,(d.Z+.5)*s)}));foreach(var b in StrokeBatcher.Batch(rows,p.BatchSize)){ct.ThrowIfCancellationRequested();stamps+=b.Points.Count;if(stamps>budget)throw new InvalidOperationException("Stamp budget exceeded");batches.Add(b);}}
  if(layers.Length>0){
   int gn=GetGeologyGridSize(p),gcount=checked(gn*gn);double gs=(double)p.Size/gn;
   var geoSurface=gn==n?surface:Heightmap.Sample(oriented,gn,gn,p.Low,p.High,ct:ct);
   if(texture&&p.GeoMinRadius*p.DiskCoverageFactor<gs/Math.Sqrt(2))warnings.Add("Geology sample cell is larger than the smallest effective brush footprint; coverage on the coarse grid may overestimate in-game coverage.");
   if(p.GeoDepthTolerance>0)warnings.Add("Geology depth tolerance enabled. Full-depth coverage reports remain strict; tolerated deficits are not credited as exact coverage.");
   foreach(var layer in BuildGeologyTargets(p,geoSurface,gn,ct,progress is null?null:message=>progress.Report(new(message,done,total))).Reverse()){progress?.Report(new("Geology: "+layer.Material,done,total));(IReadOnlyList<Disc> Stamps,float[] Achieved) r;try{r=Geology.Optimize(layer.Target,gn,gn,gs,p.GeoMinRadius,p.GeoMaxRadius,budget-stamps,ct,texture?TextureEngine(p.GeoMinRadius,p.GeoMaxRadius,false,p.GeoHybrid):p.GeoHybrid?hybrid:null,p.RadiusFirst&&!options.DiscFallback,texture?p.DiskCoverageFactor:1,diagnostic:progress is null?null:message=>progress.Report(new(layer.Material+": "+message,done,total)),radiusFirstMin:p.GeoRadiusFirstMin,radiusFirstGain:p.GeoRadiusFirstGain,depthTolerance:p.GeoDepthTolerance);}catch(InvalidOperationException ex){throw new InvalidOperationException($"Material: {layer.Material} | engine={p.BrushEngine}; global stamps before layer={stamps}/{budget}; requested depth step={p.GeoStep:G6} m | {ex.Message}",ex);}Emit(r.Stamps,d=>new PaintStyle(layer.Material,d.Radius,d.Depth,false,Brush:d.Brush,YawDeg:d.Yaw),gs);int target=0,hit=0;for(int i=0;i<gcount;i++)if(layer.Target[i]>0){target++;if(r.Achieved[i]>=layer.Target[i]-1e-5)hit++;}observe?.Invoke(new(layer.Material,"geology",gn,null,null,layer.Target,r.Achieved));reports.Add(new(layer.Material,"geology",r.Stamps.Count,target,hit));done++;}}
  for(int j=0;j<masks.Length;j++){var m=masks[j];progress?.Report(new("Paint: "+m.Material,done,total));var mask=new bool[count];int target=0;for(int i=0;i<count;i++)if(labels[i]==j+1){mask[i]=true;target++;}if(target>0){var r=texture?TextureEngine(m.MinRadius,m.MaxRadius,m.Taper,p.BrushStrategy=="hybrid").Generate(mask,n,n,step,m.MinRadius,m.MaxRadius,budget-stamps,ct):hybrid is not null&&p.BrushStrategy=="hybrid"?hybrid.Generate(mask,n,n,step,m.MinRadius,m.MaxRadius,budget-stamps,ct):DiscEngine.Generate(mask,n,n,step,m.MinRadius,m.MaxRadius,budget-stamps,ct);Emit(r.Stamps,d=>new PaintStyle(m.Material,d.Radius,m.Bedrock?1e6:m.Thickness,texture?(bool?)m.Taper:(m.Taper?(bool?)true:null),m.Density,m.Front,texture&&d.Brush is not null?null:m.Hardness,d.Brush,d.Yaw));int hit=0;int spill=0;for(int i=0;i<count;i++)if(r.Covered[i]){if(mask[i])hit++;else spill++;}observe?.Invoke(new(m.Material,"paint",n,mask,r.Covered,null,null));reports.Add(new(m.Material,"paint",r.Stamps.Count,target,hit,spill));}else {observe?.Invoke(new(m.Material,"paint",n,mask,null,null,null));reports.Add(new(m.Material,"paint",0,0,0));}done++;}
  progress?.Report(new("Generated",done,total));return new(oriented,batches,reports,warnings,stamps);
 }
}
