using DirtTown.Core;
static void Check(bool test,string message){if(!test)throw new Exception(message);}
var style=new PaintStyle("sand",3,1);
var rows=Enumerable.Range(0,10).Select(x=>new PaintBatch(style,new[]{new StrokePoint(x,2)})).ToArray();
var batches=StrokeBatcher.Batch(rows,4).ToArray();
Check(batches.Select(b=>b.Points.Count).SequenceEqual(new[]{4,4,2}),"batch sizes");
Check(batches.SelectMany(b=>b.Points).SequenceEqual(rows.SelectMany(b=>b.Points)),"point order");
Check(StrokeBatcher.Batch(new[]{rows[0],new PaintBatch(style with{Material="rock"},rows[1].Points),rows[2]}).Count()==3,"material barrier");
Check(batches[0].ToToml().Contains("points = [[0, 2, 0], [1, 2, 0]"),"serialization");
var mask=new bool[80*80];for(int z=4;z<76;z++)for(int x=4;x<76;x++)mask[z*80+x]=true;
var distance=DistanceField.ToOutside(mask,80,80);Check(distance[4*80+4]==1&&distance[40*80+40]==1296,"distance field");
var discs=DiscEngine.Generate(mask,80,80,.5,.5,10);Check(!discs.Covered.Where((v,i)=>v&&!mask[i]).Any(),"spill");Check(discs.Covered.Count(v=>v)/(double)mask.Count(v=>v)>.98,"coverage");
var depth=mask.Select(v=>v?1f:0f).ToArray();for(int z=20;z<60;z++)for(int x=20;x<60;x++)depth[z*80+x]=2;
var geo=Geology.Optimize(depth,80,80,.5,.5,10);Check(!geo.Achieved.Where((v,i)=>v>depth[i]+1e-5).Any(),"depth spill");Check(geo.Achieved.Sum()/depth.Sum()>.98,"depth coverage");
var layers=Geology.Depths(new float[]{30,30},new[]{new GeoLayer("sand",DepthMode.Constant,1),new GeoLayer("rock",DepthMode.ThicknessMap,Values:new float[]{0,2})});Check(layers[1].Target.SequenceEqual(new float[]{0,3}),"cumulative depths");
Console.WriteLine($"Checks passed. Disc stamps: {discs.Stamps.Count}; geology stamps: {geo.Stamps.Count}");

// Asymmetric measured footprint: FFT correlation must preserve orientation.
var shape=new bool[9*9];for(int z=2;z<=6;z++)for(int x=2;x<=6;x++)if(x<=3||z>=4)shape[z*9+x]=true;
var engine=new HybridEngine(new[]{new MeasuredBrush("measured_test",shape,9,4,1,0)});
var hybrid=engine.Generate(mask,80,80,.5,.5,10,budget:100_000);
Check(hybrid.Stamps.Any(d=>d.Brush=="measured_test"),"hybrid emits measured brush");
Check(!hybrid.Covered.Where((v,i)=>v&&!mask[i]).Any(),"hybrid spill");
Check(hybrid.Covered.Count(v=>v)/(double)mask.Count(v=>v)>.98,"hybrid coverage");
var rf=Geology.Optimize(depth,80,80,.5,.5,10,radiusFirst:true);
Check(!rf.Achieved.Where((v,i)=>v>depth[i]+1e-5).Any(),"radius first depth spill");
Check(rf.Achieved.Sum()/depth.Sum()>.98,"radius first depth coverage");
var hg=Geology.Optimize(depth,80,80,.5,.5,10,hybrid:engine,radiusFirst:true);
Check(!hg.Achieved.Where((v,i)=>v>depth[i]+1e-5).Any(),"hybrid geology depth spill");
Check(hg.Achieved.Sum()/depth.Sum()>.98,"hybrid geology depth coverage");
Console.WriteLine($"Advanced checks passed. Hybrid stamps: {hybrid.Stamps.Count}; radius first: {rf.Stamps.Count}; hybrid geology: {hg.Stamps.Count}");

var profile = new TextureBrushProfile("test_texture", new float[]{0, .25f, .5f, 1}, 2);
Check(Math.Abs(profile.Sample(0,0)-.4375)<1e-6,"bilinear original texture");
Check(profile.Sample(-1,-1)==0 && profile.Sample(1,1)==1 && profile.Sample(1.1,0)==0,"texture bounds and axis");
Check(TextureBrushProfile.DepthFraction(.5,true,1,.5)==.5 && TextureBrushProfile.DepthFraction(.5,true,2,.5)==.25,"linear/quadratic texture response");
Check(TextureBrushProfile.DepthFraction(.49,false,2,.5)==0 && TextureBrushProfile.DepthFraction(.5,false,2,.5)==1,"fixed thickness threshold");
var reduced=DiscEngine.Generate(mask,80,80,.5,.5,10,coverageFactor:.75);
Check(reduced.Stamps.Count>0 && !reduced.Covered.Where((v,i)=>v&&!mask[i]).Any(),"effective disk coverage");
var original = new TextureBrushProfile("texture_test", Enumerable.Range(0,81).Select(i=>i%9>=2 && i%9<=6 && i/9>=2 && i/9<=6 ? (i%9>=3 && i%9<=5 && i/9>=3 && i/9<=5 ? 1f : .25f) : 0f).ToArray(),9);
var textureEngine=new HybridEngine(new[]{new MeasuredBrush(original.Name,[],9,4,1,0,original,true,2,.5,.8)},.75);
var textureResult=textureEngine.Generate(mask,80,80,.5,.5,10,100_000);
Check(textureResult.Stamps.Any(d=>d.Brush==original.Name),"original texture used in hybrid");
Check(!textureResult.Covered.Where((v,i)=>v&&!mask[i]).Any(),"original texture no modeled spill");
var textureGeo=new HybridEngine(new[]{new MeasuredBrush(original.Name,[],9,4,1,0,original,false,2,.5,.8)},.75);
var tg=Geology.Optimize(depth,80,80,.5,.5,10,hybrid:textureGeo,radiusFirst:true,diskCoverageFactor:.75);
Check(tg.Achieved.All(float.IsFinite) && !tg.Achieved.Where((v,i)=>v>depth[i]+1e-5).Any(),"texture geology depth cap");
Console.WriteLine("Texture brush checks passed.");

var trace=new List<string>();var withTrace=Geology.Optimize(depth,80,80,.5,.5,10,diagnostic:trace.Add);
Check(withTrace.Stamps.SequenceEqual(geo.Stamps)&&withTrace.Achieved.SequenceEqual(geo.Achieved),"diagnostics preserve geology result");
Check(trace.Any(x=>x.Contains("depth levels="))&&trace.Any(x=>x.Contains("Depth pass")),"geology progress diagnostics");
try{Geology.Optimize(depth,80,80,.5,.5,10,budget:0,hybrid:engine,diagnostic:trace.Add);throw new Exception("budget failure missing");}catch(InvalidOperationException ex){Check(ex.Message.Contains("depth pass=")&&ex.Message.Contains("target cells=")&&ex.Message.Contains("budget exceeded"),"budget error context");}
Console.WriteLine("Geology diagnostics checks passed.");


// Adaptive options are opt-in. Strict reported achieved depths must not be invented
// when a cell was accepted with a nonzero depth deficit.
var adaptiveTrace=new List<string>();
var tolerant=Geology.Optimize(depth,80,80,.5,.5,10,hybrid:null,radiusFirst:true,diskCoverageFactor:.75,diagnostic:adaptiveTrace.Add,radiusFirstMin:2,radiusFirstGain:.25,depthTolerance:1);
var replayDepth=new float[depth.Length];
foreach(var d in tolerant.Stamps){int k=(int)Math.Ceiling(d.Radius*.75/.5);for(int z=Math.Max(0,d.Z-k);z<=Math.Min(79,d.Z+k);z++)for(int x=Math.Max(0,d.X-k);x<=Math.Min(79,d.X+k);x++){double dx=x-d.X,dz=z-d.Z;if((dx*dx+dz*dz)*.25<=d.Radius*d.Radius*.75*.75+1e-9)replayDepth[z*80+x]=Math.Max(replayDepth[z*80+x],(float)d.Depth);}}
Check(tolerant.Stamps.Count>0&&tolerant.Achieved.All(float.IsFinite),"adaptive geology runs");
Check(tolerant.Achieved.Select((d,i)=>d<=replayDepth[i]+1e-5&&d<=depth[i]+1e-5).All(v=>v),"tolerated depth not falsely credited");
Check(adaptiveTrace.Count(x=>x.StartsWith("Radius First start:"))==3,"radius first minimum cutoff");
Check(adaptiveTrace.Any(x=>x.Contains("within tolerance="))&&adaptiveTrace.Any(x=>x.Contains("changing depth/support edges=")),"adaptive geology diagnostics");
var rawDepths=Geology.Depths(new float[]{30,30},new[]{new GeoLayer("sand",DepthMode.ThicknessMap,Values:new float[]{.12f,.37f})},.25,quantize:false);
Check(Math.Abs(rawDepths[0].Target[0]-.12)<1e-6&&Math.Abs(rawDepths[0].Target[1]-.37)<1e-6,"unquantized preview depths");
Console.WriteLine("Adaptive geology core checks passed.");
