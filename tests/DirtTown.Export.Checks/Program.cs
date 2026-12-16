using DirtTown.Export;
using DirtTown.Generation;
using DirtTown.Imaging;
using DirtTown.Projects;
using System.Text.Json;
static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("PASS "+msg);}
string root=Path.Combine(Path.GetTempPath(),"dirttown-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 var image=new ImageBuffer(4,4,16,1,Enumerable.Range(0,16).Select(i=>(ushort)(i*4369)).ToArray());string h=Path.Combine(root,"input.png");using(var f=File.Create(h))PngEncoder.Write16(f,image);Check(PngDecoder.Load(h).Samples.SequenceEqual(image.Samples),"16-bit PNG round trip");
 string mask=Path.Combine(root,"mask.png");using(var f=File.Create(mask))PngEncoder.Write16(f,new ImageBuffer(8,8,8,1,Enumerable.Range(0,64).Select(i=>(ushort)(i%8>=2&&i%8<=5&&i/8>=2&&i/8<=5?255:0)).ToArray()));Check(PngDecoder.Load(mask).Samples.All(x=>x==0||x==65535),"8 to 16 bit conversion");
 var p=new MapProject{Name="test_site",Size=128,Image=h,Low=0,High=20,Rotation=90,Geology=new(){new(){Material="sand",High=1},new(){Material="gravel",High=2}},GeoMinRadius=2,GeoMaxRadius=20,Masks=new(){new(){Material="rock",Image=mask,MinRadius=2,MaxRadius=8}},Missions=new(){JsonDocument.Parse("{\"tool\":\"task_add\",\"id\":\"task:0\",\"kind\":\"reach\",\"x\":64,\"z\":64}").RootElement.Clone()}};
 var preflight=ProjectPreflight.Inspect(p);Check(!preflight.Any(x=>x.IsError),"valid project preflight");
 var bad=new MapProject{Name="preflight_bad",Size=128,Image=Path.Combine(root,"missing.png")};
 Check(ProjectPreflight.Inspect(bad).Any(x=>x.IsError&&x.Field=="image"),"preflight detects missing required heightmap");
 string broken=Path.Combine(root,"broken.png");File.WriteAllText(broken,"not a PNG");bad.Image=broken;
 Check(ProjectPreflight.Inspect(bad).Any(x=>x.IsError&&x.Field=="image"),"preflight rejects invalid PNG header");
 bad.Image=h;bad.Masks.Add(new(){Enabled=false,Image="does-not-exist.png"});bad.Layers[0].Material="external_ore";
 var external=ProjectPreflight.Inspect(bad);Check(!external.Any(x=>x.IsError)&&external.Any(x=>x.Field=="dependency: external_ore"),"external mod advisory, disabled masks ignored");
 bad.Masks[0].Enabled=true;Check(ProjectPreflight.Inspect(bad).Any(x=>x.IsError&&x.Field=="masks[0].image"),"enabled missing mask rejected");
 bad.Masks.Clear();bad.BrushEngine="texture";bad.GeoHybrid=true;bad.OriginalBrushCatalog=Path.Combine(root,"missing-brushes.toml");
 Check(ProjectPreflight.Inspect(bad).Any(x=>x.IsError&&x.Field=="brush_catalog"),"missing active brush catalog rejected");
 bad.OriginalBrushCatalog="";
 Check(!ProjectPreflight.Inspect(bad,discFallback:true).Any(x=>x.IsError),"disc fallback bypasses unused texture catalog");
 Check(MapGenerator.Generate(bad,new GenerationOptions(true)).Warnings.Any(x=>x.Contains("Disc fallback")),"generation honors disc fallback");
 bad.BrushEngine="legacy";bad.BrushCatalog=Path.Combine(root,"missing.json");
 Check(ProjectPreflight.Inspect(bad).Any(x=>x.IsError&&x.Message.Contains("Disc fallback")),"legacy hybrid explains missing catalog");
 Check(!ProjectPreflight.Inspect(bad,discFallback:true).Any(x=>x.IsError),"disc fallback bypasses unused local calibration");
 var customMap=new MapProject{Name="custom_preflight",Size=128,Image=h,SiteMaterials=SitePalette.Complete(new[]{"test_ore"})};
 customMap.Layers[0].Material="test_ore";
 var state=new DirtTown.Materials.MaterialState(null,new(){new(){["name"]="\"test_ore\"",["default"]="false",["fines"]="\"test_gravel\""}},customMap.SiteMaterials,true);
 var deps=ProjectPreflight.Inspect(customMap,state);Check(!deps.Any(x=>x.IsError)&&deps.Any(x=>x.Field=="dependency: test_ore")&&deps.Any(x=>x.Message.Contains("test_gravel")),"custom material and fines dependencies");
 customMap.SiteMaterials=SitePalette.Required.ToList();Check(ProjectPreflight.Inspect(customMap,state).Any(x=>x.IsError&&x.Field=="site_materials"),"missing used custom material in explicit palette");
 var r=SiteExporter.Export(p,root);string text=File.ReadAllText(r.TomlPath);Check(r.Stamps>0&&r.Batches>0&&r.Batches<=r.Stamps,"generation and batching");Check(text.Contains("cells = 512")&&text.Contains("cell_size = 0.25"),"world grid");Check(text.IndexOf("material = \"gravel\"")<text.IndexOf("material = \"sand\"")&&text.IndexOf("material = \"sand\"")<text.IndexOf("material = \"rock\""),"deep to shallow order");Check(text.Contains("task_add")&&text.Contains("[[large_loader]]"),"mission and spawns");Check(PngDecoder.Load(Path.Combine(r.Directory,"heightmap.png")).Samples.SequenceEqual(ImageTransforms.Orient(image,90).Samples),"export orientation");Check(r.Reports.All(x=>x.Covered<=x.Target),"coverage reports");try{SiteExporter.Export(p,root);throw new Exception("Overwrite allowed");}catch(IOException){Console.WriteLine("PASS overwrite protection");}using var cts=new CancellationTokenSource();cts.Cancel();try{SiteExporter.Export(p,root,ct:cts.Token);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){Console.WriteLine("PASS cancellation");}
 Check(r.Statistics is not null && r.Statistics.Stamps==r.Stamps && r.Statistics.Materials.Sum(x=>x.Stamps)==r.Stamps && r.Statistics.Radii.Sum(x=>x.Stamps)==r.Stamps,"export statistics count actual stamps");
 Check(r.Statistics!.RecipeOperations==4+r.Batches+p.Missions.Count && r.Statistics.ResourceBytes==new FileInfo(Path.Combine(r.Directory,"heightmap.png")).Length,"recipe and resource statistics");
 var previewTargets=MapGenerator.BuildGeologyTargets(p,new float[16],4);Check(previewTargets.Count==2&&previewTargets[0].Target.All(v=>v==1)&&previewTargets[1].Target.All(v=>v==3),"geology preview cumulative target order");
 var snapshots=new List<(string Material,int Target,int Hit)>();var diagnostic=MapGenerator.Generate(p,observe:s=>{int target=0,hit=0;for(int i=0;i<s.Size*s.Size;i++){bool t=s.TargetMask?[i]??(s.TargetDepth?[i]>0);if(!t)continue;target++;if(s.CoveredMask?[i]??(s.AchievedDepth is not null&&s.AchievedDepth[i]>=(s.TargetDepth?[i]??0)-1e-5))hit++;}snapshots.Add((s.Material,target,hit));});
 Check(snapshots.SequenceEqual(diagnostic.Reports.Select(x=>(x.Material,x.Target,x.Covered))),"preview observer matches coverage reports");
 Check(diagnostic.StampCount==r.Stamps&&diagnostic.Batches.Count==r.Batches,"preview observer preserves generation");
 // Test optional filters independently of brush placement.
 var unfiltered=GeologyPreprocessor.Process(new float[]{0,.25f,.5f,1},4,1,1,1,5,0,0,0,0);
 Check(unfiltered.SequenceEqual(new float[]{1,2,3,5}),"disabled preprocessing preserves thickness mapping");
 var filtered=GeologyPreprocessor.Process(new float[]{0,.25f,.5f,1},4,1,1,1,5,.5,0,0,0);
 Check(filtered.SequenceEqual(new float[]{0,0,3,5}),"mask threshold removes local thickness including Low");
 var smoothed=GeologyPreprocessor.Process(new float[]{0,0,0,0,1,.5f,0,0,0},3,3,1,0,2,0,1,0,0);
 Check(smoothed[4]==1.5f&&smoothed[5]==1.5f&&smoothed.Count(v=>v>0)==2,"smoothing preserves support");
 var components=GeologyPreprocessor.Process(new float[]{1,1,0,0,0,0,0,0,1},3,3,1,0,1,0,0,2,0);
 Check(components[0]==1&&components[1]==1&&components[8]==0,"small disconnected feature removal");
 var thin=GeologyPreprocessor.Process(new float[]{.25f,.5f,1},3,1,1,0,1,0,0,0,.5);
 Check(thin.SequenceEqual(new float[]{0,.5f,1}),"minimum local thickness");
 var ds=GeologyPreprocessor.AdaptiveStep(new float[]{30,30},new[]{new DirtTown.Core.GeoLayer("sand",DirtTown.Core.DepthMode.Constant,1.5),new DirtTown.Core.GeoLayer("rock",DirtTown.Core.DepthMode.ThicknessMap,Values:new float[]{8,1})},.25,8);
 Check(ds==1.25,"adaptive quantization uses cumulative finite depth");
 var mp=new MapProject{Name="preprocess_test",Size=128,Image=h,Low=0,High=20,GeoStep=.25,Geology=new(){new(){Material="sand",Mode="thickness_map",Image=mask,Low=1,High=3,MaskThreshold=.5}}};
 var before=MapGenerator.BuildGeologyTargets(mp,new float[64],8,raw:true)[0].Target;
 var after=MapGenerator.BuildGeologyTargets(mp,new float[64],8)[0].Target;
 Check(before.Count(v=>v>0)==64&&after.Count(v=>v>0)==16&&after.All(v=>v==0||v==3),"raw and processed geology targets");
 mp.Geology[0].Mode="depth_map";Check(MapGenerator.BuildGeologyTargets(mp,new float[64],8)[0].Target.Count(v=>v>0)==64,"absolute depth maps not filtered");
 var adaptiveSizes=new List<(string Kind,int Size)>();p.GeoSampleStep=1;
 var coarse=MapGenerator.Generate(p,observe:s=>adaptiveSizes.Add((s.Kind,s.Size)));
 Check(adaptiveSizes.Where(x=>x.Kind=="geology").All(x=>x.Size==128)&&adaptiveSizes.Where(x=>x.Kind=="paint").All(x=>x.Size==256),"independent geology grid");
 Check(coarse.Batches.Where(b=>b.Style.Material=="sand"||b.Style.Material=="gravel").SelectMany(b=>b.Points).All(q=>Math.Abs(q.X%1-.5)<1e-6&&Math.Abs(q.Z%1-.5)<1e-6),"coarse geology world coordinates");
 var paintBefore=diagnostic.Batches.Where(b=>b.Style.Material=="rock").SelectMany(b=>b.Points);var paintAfter=coarse.Batches.Where(b=>b.Style.Material=="rock").SelectMany(b=>b.Points);
 Check(paintBefore.SequenceEqual(paintAfter)&&p.Cells==512&&p.CellSize==.25,"geology grid preserves paint and game grid");p.GeoSampleStep=0;
 string adaptiveProject=Path.Combine(root,"adaptive.json");mp.Geology[0].Mode="thickness_map";mp.GeoSampleStep=.5;mp.GeoDepthTolerance=.25;mp.GeoMaxDepthLevels=16;mp.GeoRadiusFirstMin=2;mp.Geology[0].SmoothRadius=1;mp.Geology[0].MinFeatureArea=4;
 ProjectStore.SaveNew(new ToolkitProject{Map=mp},adaptiveProject);var round=ProjectStore.Load(adaptiveProject).Project.Map;
 Check(round.GeoSampleStep==.5&&round.GeoDepthTolerance==.25&&round.GeoMaxDepthLevels==16&&round.GeoRadiusFirstMin==2&&round.Geology[0].MaskThreshold==.5&&round.Geology[0].SmoothRadius==1&&round.Geology[0].MinFeatureArea==4,"adaptive settings JSON round trip");
 // Synthetic calibration fixture. The public build does not ship game assets.
 p.BrushCatalog=Path.Combine(root,"catalog.json");
 File.WriteAllText(p.BrushCatalog,"""
 {"schema_version":1,"brushes":[{"game_brush":"test_disc","mask":"mask.png","calibration":{"radius":16,"half_extent":1.15,"yaw_deg":0,"axis":"x_right_z_down"}}]}
 """);
 var catalog=BrushCatalog.Load(p.BrushCatalog);
 Check(catalog.Count==1&&catalog[0].Size==8,"local calibrated catalog");
 p.Name="advanced_site";p.BrushStrategy="hybrid";p.GeoHybrid=true;p.RadiusFirst=true;p.Masks[0].MaxRadius=20;var advanced=SiteExporter.Export(p,root);Check(advanced.Stamps>0&&advanced.Reports.All(x=>x.Spill==0),"advanced export");Check(new DirtTown.Core.PaintBatch(new DirtTown.Core.PaintStyle("rock",16,1,Brush:"ring",YawDeg:0),new[]{new DirtTown.Core.StrokePoint(20,20)}).ToToml().Contains("brush = \"ring\""),"measured brush serialization");
 // A synthetic original-style catalog, no proprietary assets distributed.
 string originalCatalog=Path.Combine(root,"brushes.toml");File.WriteAllText(originalCatalog,"[[brush]]\nname = \"test_texture\"\nfile = \"mask.png\"\n");
 var sourceBrushes=OriginalBrushCatalog.Load(originalCatalog);Check(sourceBrushes.Count==1&&sourceBrushes[0].Size==8,"original grayscale catalog");
 p.BrushEngine="texture";p.OriginalBrushCatalog=originalCatalog;p.BrushTextureRadius=8;p.Name="texture_site";p.Masks[0].Taper=true;
 var tex=SiteExporter.Export(p,root);Check(tex.Stamps>0&&tex.Warnings.Any(x=>x.Contains("Experimental texture model")),"texture mode export");
 Check(File.ReadAllText(tex.TomlPath).Contains("taper = true")&&tex.Reports.All(x=>x.Covered<=x.Target),"texture taper export and coverage");
 p.BrushEngine="legacy";
 p.Name="unsupported";p.Masks[0].Mode="organic";try{SiteExporter.Export(p,root);throw new Exception("Unsupported accepted");}catch(InvalidDataException){Console.WriteLine("PASS unsupported settings rejected");}catch(NotSupportedException){Console.WriteLine("PASS unsupported settings rejected");}
 if(args.Length>0){var actual=OriginalBrushCatalog.Load(args[0]);Check(actual.Count==70&&actual.All(b=>b.Size==512),"Dirt Town original library (70 x 512)");}
 Console.WriteLine("Export checks passed.");
}finally{Directory.Delete(root,true);}
