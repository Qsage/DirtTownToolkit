using DirtTown.Projects;
using System.Text.Json;

void Check(bool ok,string name) { if(!ok) throw new Exception(name); Console.WriteLine("PASS "+name); }
var dir=Path.Combine(Path.GetTempPath(),"DirtTownProjects-"+Guid.NewGuid()); Directory.CreateDirectory(dir);
try
{
    var legacy=ProjectStore.Load(Path.Combine(AppContext.BaseDirectory,"Fixtures","quary.json"));
    Check(legacy.IsLegacy && legacy.Project.Map.Name=="quary","legacy quarry import");
    var p=legacy.Project.Map;
    Check(p.Cells==4096 && p.CellSize==0.25,"world grid");
    Check(p.Geology.Count==6 && p.Geology[0].Material=="sand" && p.Geology[5].Material=="rock","geology order");
    Check(p.BatchSize==1024 && p.GeoStampBudget==1000000,"legacy defaults");
    Check(p.Spawns["avatar"][1]==0.55 && p.Layers[0].Density==1,"spawn and layer");
    Check(p.Image.StartsWith("F:"),"Windows path retained");
    var input=Path.Combine(dir,"legacy.json");
    File.WriteAllText(input,"""
    {"name":"test_map","size":1024,"image":"assets/height.png","layers":[{"material":"rock","future_layer":7}],"masks":[{"image":"mask.png","source_mode":"nearest","colors":["#FF0000"],"future_mask":true}],"missions":[{"tool":"task_add","id":"task:0","nested":{"v":[1,2]}}],"future_root":{"x":1}}
    """);
    var l=ProjectStore.Load(input); var map=l.Project.Map;
    Check(map.Image==Path.Combine(dir,"assets","height.png"),"relative asset resolution");
    Check(l.Issues.Any(x=>x.Field.EndsWith("source_mode")&&!x.IsError),"RGB warning");
    Check(l.Issues.Any(x=>x.Message.StartsWith("File not found")),"missing asset warning");
    Check(map.Extra.ContainsKey("future_root") && map.Layers[0].Extra.ContainsKey("future_layer"),"unknown fields retained");
    string output=Path.Combine(dir,"native.json"); ProjectStore.SaveNew(l.Project,output);
    var n=ProjectStore.Load(output); Check(!n.IsLegacy && n.Project.Map.Image==map.Image,"native round trip");
    Check(n.Project.Map.Masks[0].Extra["future_mask"].GetBoolean() && n.Project.Map.Missions[0].GetProperty("nested").GetProperty("v")[1].GetInt32()==2,"nested data round trip");
    Check(map.Image==Path.Combine(dir,"assets","height.png"),"save does not mutate live paths");
    bool refused=false; try { ProjectStore.SaveNew(l.Project,input); } catch(IOException) { refused=true; } Check(refused,"overwrite protection");
    var bad=Path.Combine(dir,"bad.json"); File.WriteAllText(bad,"{\"format\":\"dirttown-toolkit\",\"schema_version\":99,\"map\":{}}"); refused=false; try { ProjectStore.Load(bad); } catch(InvalidDataException) { refused=true; } Check(refused,"future version rejection");
    Check(map.BrushEngine=="legacy","legacy brush engine default");
    map.BrushEngine="texture";map.OriginalBrushCatalog=Path.Combine(dir,"brushes.toml");map.BrushFalloff=1;map.DiskCoverageFactor=.65;
    string texturePath=Path.Combine(dir,"texture.json");ProjectStore.SaveNew(l.Project,texturePath);var texture=ProjectStore.Load(texturePath).Project.Map;
    Check(texture.BrushEngine=="texture"&&texture.OriginalBrushCatalog==map.OriginalBrushCatalog&&texture.BrushFalloff==1&&texture.DiskCoverageFactor==.65,"texture settings round trip");
    map.Size=1000; map.High=map.Low; Check(ProjectValidator.Validate(map).Count(x=>x.IsError)>=2,"validation errors");
    var layer=new GeologyLayer { Mode="thickness_map", Material="rusty_ore", Image="mask.png", Low=0, High=2 };
    foreach(var preset in GeologyPresets.Masks.Values){preset.Apply(layer);Check(GeologyMaskPreset.Capture(layer)==preset,"mask preset "+preset.Threshold);}
    Check(layer.Material=="rusty_ore" && layer.Image=="mask.png" && layer.High==2 && layer.Low==0,"mask preset preserves layer identity and thickness range");
    layer.Mode="boundary"; bool blocked=false;try{GeologyPresets.Masks["Balanced"].Apply(layer);}catch(InvalidOperationException){blocked=true;}Check(blocked,"mask preset rejects absolute boundary");
    var pg=new MapProject { Size=1024, GeoStampBudget=1234567, BrushEngine="legacy", BrushStrategy="disc" };pg.Geology.Add(layer);
    foreach(var preset in GeologyPresets.Generation.Values){preset.Apply(pg);Check(GeologyGenerationPreset.Capture(pg)==preset,"generation preset "+preset.SampleStep+"/"+preset.DepthStep);}
    Check(pg.Cells==4096 && pg.CellSize==.25 && pg.GeoStampBudget==1234567 && pg.BrushEngine=="legacy" && pg.BrushStrategy=="disc" && pg.Geology[0]==layer,"generation preset preserves world and unrelated settings");
    var saved=JsonSerializer.Serialize(GeologyPresets.Generation["Balanced"]);Check(JsonSerializer.Deserialize<GeologyGenerationPreset>(saved)==GeologyPresets.Generation["Balanced"],"custom preset JSON round trip");
    blocked=false;try{new GeologyMaskPreset(-1,0,0,0).Apply(new GeologyLayer{Mode="thickness_map"});}catch(ArgumentException){blocked=true;}Check(blocked,"invalid preset rejected");
    foreach(string text in new[]{"0.1",".1","0,1",",1","  .1  "})
        Check(DirtTown.UI.DecimalInput.TryParse(text,out double value)&&value==0.1,"decimal input "+text);
    Check(DirtTown.UI.DecimalInput.TryParse("-.1",out double negative)&&negative==-0.1,"negative leading decimal");
    foreach(string text in new[]{".","-.","NaN","Infinity","1.2.3","1,000.1"})
        Check(!DirtTown.UI.DecimalInput.TryParse(text,out _),"invalid decimal "+text);
    string recoveryDir=Path.Combine(dir,"Recovery");Directory.CreateDirectory(recoveryDir);
    string recovery=Path.Combine(recoveryDir,"session.toolkit.json");
    ProjectStore.SaveNew(l.Project,recovery,relativePaths:false);
    var recovered=ProjectStore.Load(recovery).Project;
    Check(recovered.Map.Image==map.Image && recovered.Map.Missions.Count==map.Missions.Count,"recovery preserves absolute assets and mission rows");
    Console.WriteLine("Project checks passed.");
}
finally { Directory.Delete(dir,true); }
