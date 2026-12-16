using System.IO.Compression;
using System.Text.Json;
using DirtTown.Materials;
using DirtTown.Projects;
using DirtTown.Export;
using DirtTown.Generation;
using DirtTown.Imaging;
using Tomlyn;
using Tomlyn.Model;

static void Check(bool success,string label){if(!success)throw new Exception(label);Console.WriteLine("PASS "+label);}
static void Reject(Action action,string label){try{action();}catch(Exception ex) when(ex is ArgumentException or IOException or InvalidOperationException){Console.WriteLine("PASS "+label);return;}throw new Exception("Expected rejection: "+label);}
string root=Path.Combine(Path.GetTempPath(),"dirttown-materials-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
    Check(MaterialCodec.Fields.Length>0,"embedded original field schema");
    const string baseText="[alias]\nsoil = \"dirt\"\n[[material]]\nname = \"dirt\"\ndefault = true\ncolor = [0.2, 0.3, 0.4]\n";
    var baseMaterial=MaterialCodec.Parse(baseText,false).Single();
    var custom=baseMaterial.Clone();custom.Values["name"]="\"test_gold\"";custom.Values["default"]="false";custom.Values["repose_deg"]="30.0";custom.Values["color"]="[0.8, 0.5, 0.1]";custom.Values["test_extra"]=MaterialCodec.Quote("quoted \"value\" and backslash \\");
    Check(!baseMaterial.Custom&&baseMaterial.Name=="dirt"&&custom.Custom,"base material remains read-only copy source");
    foreach(var (input,expected) in new[]{(".1","0.1"),("-.1","-0.1"),("+.1","+0.1"),("0,1","0.1"),("1.0","1.0")})Check(MaterialCodec.NormalizeNumber(input)==expected,"numeric spelling "+input);
    var metadata=new ModMetadata("test_gold_pack","Synthetic Gold Pack","1.0.0","Test","Quoted \"metadata\"");
    var manifest=MaterialModExporter.BuildManifest(metadata,[custom]);var model=Toml.ToModel(manifest);var edits=(TomlTableArray)model["site_edit"];var append=(string)edits[0]["append"];
    Check((string)edits[0]["file"]==MaterialModExporter.RegistryPath,"correct game resource path");
    Check(append==MaterialCodec.Write([custom]).Replace("\r\n","\n"),"manifest preserves all raw custom properties");
    var combined=Toml.ToModel(baseText+"\n"+append);var rows=(TomlTableArray)combined["material"];
    Check(rows.Count==2&&Equals(rows[0]["name"],"dirt")&&Equals(rows[1]["name"],"test_gold")&&combined.ContainsKey("alias"),"append preserves base materials and alias table");
    string zipPath=Path.Combine(root,"test_gold_pack.zip");MaterialModExporter.WriteZip(zipPath,metadata,manifest);
    using(var zip=ZipFile.OpenRead(zipPath))Check(zip.Entries.Select(e=>e.FullName).OrderBy(n=>n).SequenceEqual(new[]{"mods/test_gold_pack/README.txt","mods/test_gold_pack/mod.toml"}.OrderBy(n=>n)),"ZIP contains only manifest and README");
    var imported=MaterialModExporter.ReadCustom(zipPath).Single();Check(imported.Custom&&imported.Values.OrderBy(kv=>kv.Key).SequenceEqual(custom.Values.OrderBy(kv=>kv.Key)),"ZIP round-trip custom material");
    string folder=MaterialModExporter.WriteFolder(root,metadata,manifest);Check(File.ReadAllText(Path.Combine(folder,"mod.toml"))==manifest,"folder export");
    Reject(()=>MaterialModExporter.WriteZip(zipPath,metadata,manifest),"ZIP overwrite blocked");Reject(()=>MaterialModExporter.WriteFolder(root,metadata,manifest),"folder overwrite blocked");Reject(()=>MaterialModExporter.BuildManifest(metadata,[baseMaterial]),"base registry not exported");Reject(()=>MaterialModExporter.BuildManifest(metadata,[custom,custom]),"duplicate IDs rejected");Reject(()=>MaterialModExporter.BuildManifest(metadata with{Id="../escape"},[custom]),"unsafe package ID rejected");
    var state=new MaterialState("local_registry.toml",[new(custom.Values)], ["dirt","test_gold"],true);var project=new ToolkitProject{MaterialEditor=JsonSerializer.SerializeToElement(state)};project.Map.SiteMaterials=state.Palette.ToList();project.Map.Layers[0].Material="test_gold";
    string json=Path.Combine(root,"project.json");ProjectStore.SaveNew(project,json);var restored=ProjectStore.Load(json).Project;var restoredState=restored.MaterialEditor!.Value.Deserialize<MaterialState>()!;
    Check(restoredState.Names().SequenceEqual(new[]{"test_gold"})&&restoredState.Palette.SequenceEqual(state.Palette)&&restoredState.UseSitePalette&&restored.Map.SiteMaterials!.SequenceEqual(state.Palette),"project saves custom definitions and opt-in site palette");
    Check(restoredState.Colors()["test_gold"].SequenceEqual(new[]{.8,.5,.1}),"preview colors retained");
    using var writer=new StringWriter();TomlWriter.Write(writer,restored.Map,new GenerationResult(new ImageBuffer(1,1,16,1,new ushort[]{0}),[],[],[],0));var site=(TomlTable)Toml.ToModel(writer.ToString())["site"];
    Check(((TomlArray)site["materials"]).Cast<string>().SequenceEqual(SitePalette.Complete(state.Palette)),"export writes completed site palette");
    restored.Map.SiteMaterials=null;using var legacy=new StringWriter();TomlWriter.Write(legacy,restored.Map,new GenerationResult(new ImageBuffer(1,1,16,1,new ushort[]{0}),[],[],[],0));Check(!((TomlTable)Toml.ToModel(legacy.ToString())["site"]).ContainsKey("materials"),"legacy export remains unchanged without opt-in");
    restored.Map.SiteMaterials=["dirt"];Check(ProjectValidator.Validate(restored.Map).Any(i=>i.IsError&&i.Field=="site_materials"),"missing terrain material detected before export");
    string[] reference=["sand","gravel","asphalt","ice","snow","rock","roadmix","concrete","chlorite_schist_gravel","topsoil","chlorite_schist","dirt","quartz","quartz_gravel","gold_gravel","gold"];
    Check(SitePalette.ForExport(reference).SequenceEqual(reference),"known working palette preserves exact order");
    Check(SitePalette.ForExport([]).SequenceEqual(SitePalette.Required),"cleared palette keeps protected set");
    string[] minimum=["sand","gravel","asphalt","ice","snow","rock","roadmix","concrete","topsoil","dirt"];
    Check(SitePalette.Required.SequenceEqual(minimum)&&SitePalette.Limit-SitePalette.Required.Count==6,"preliminary protected ten and six optional slots");
    Check(!SitePalette.IsRequired("quartz")&&!SitePalette.IsRequired("quartz_gravel"),"quartz pair is optional");
    Check(SitePalette.ForExport(minimum.Concat(new[]{"ore1","ore2","ore3","ore4","ore5","ore6"})).Count==16,"six optional materials fit");
    Check(MaterialPreviewColors.Get("sand")!=MaterialPreviewColors.Get("rock"),"distinct protected preview colors without registry");
    var ore=new Material();ore.Values["name"]=MaterialCodec.Quote("ore");ore.Values["fines"]=MaterialCodec.Quote("ore_gravel");
    Check(MaterialDependencies.MissingFines([ore],minimum.Append("ore")).Single()==new MissingFineMaterial("ore","ore_gravel"),"missing declared fines detected");
    Check(MaterialDependencies.MissingFines([ore],minimum.Concat(new[]{"ore","ore_gravel"})).Count==0,"present fines accepted");
    Check(MaterialDependencies.MissingFines([ore],minimum).Count==0,"unused material dependency ignored");
    var incomplete=reference.Where(n=>n!="snow").ToArray();
    Check(SitePalette.ForExport(incomplete).SequenceEqual(reference),"missing snow reinserted at original position");
    Check(SitePalette.Complete(reference.Append("extra_ore")).Count==17,"overflow retains custom entries");
    Reject(()=>SitePalette.ForExport(reference.Append("extra_ore")),"overflow blocks map export instead of dropping entries");
    restored.Map.SiteMaterials=reference.ToList();using var referenceWriter=new StringWriter();TomlWriter.Write(referenceWriter,restored.Map,new GenerationResult(new ImageBuffer(1,1,16,1,new ushort[]{0}),[],[],[],0));
    Check(((TomlArray)((TomlTable)Toml.ToModel(referenceWriter.ToString())["site"])["materials"]).Cast<string>().SequenceEqual(reference),"exact reference palette in exported TOML");
    Console.WriteLine("Material checks passed.");
}finally{Directory.Delete(root,true);}
