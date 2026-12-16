using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using DirtTown.Generation;
using DirtTown.Projects;
namespace DirtTown.Export;
public sealed record ExportResult(string Directory,string TomlPath,int Stamps,int Batches,long TomlBytes,TimeSpan Elapsed,IReadOnlyList<CoverageReport> Reports,IReadOnlyList<string> Warnings)
{ public ExportStatistics? Statistics {get; init;} }
public static class TomlWriter
{
 static string Q(string s){var b=new StringBuilder("\"");foreach(char c in s){b.Append(c switch{'"'=>"\\\"",'\\'=>"\\\\",'\b'=>"\\b",'\t'=>"\\t",'\n'=>"\\n",'\f'=>"\\f",'\r'=>"\\r",_=>c<32||c==127?$"\\u{(int)c:X4}":c.ToString()});}return b.Append('"').ToString();}
 static string N(double n)=>double.IsFinite(n)?n.ToString("R",CultureInfo.InvariantCulture):throw new InvalidDataException("Nonfinite number");
 static string A(IEnumerable<string> a)=>"["+string.Join(", ",a)+"]";
 static string V(JsonElement e)=>e.ValueKind switch{JsonValueKind.String=>Q(e.GetString()!),JsonValueKind.Number=>e.TryGetInt64(out long i)?i.ToString(CultureInfo.InvariantCulture):N(e.GetDouble()),JsonValueKind.True=>"true",JsonValueKind.False=>"false",JsonValueKind.Array=>A(e.EnumerateArray().Select(V)),JsonValueKind.Object=>"{ "+string.Join(", ",e.EnumerateObject().Select(x=>Q(x.Name)+" = "+V(x.Value)))+" }",_=>throw new InvalidDataException("Unsupported mission JSON value")};
 public static void WriteMissionSnapshot(TextWriter w,MapProject p)
 {
     if(p.Size is not (128 or 256 or 512 or 1024))throw new InvalidDataException("Unsupported project world size.");
     w.WriteLine($"name = {Q(p.Name)}\n\nrecipe = [");
     foreach(var m in p.Missions){MissionRows.RequireSupported(m);w.WriteLine("  "+V(m)+",");}
     w.WriteLine($"]\n\n[site]\ncells = {p.Cells}\ncell_size = 0.25");
     if(p.SiteMaterials is { } palette)w.WriteLine("materials = "+A(SitePalette.ForExport(palette).Select(Q)));
     if(p.Spawns.TryGetValue("avatar",out var a)&&a is {Length:3}&&a.All(double.IsFinite))
         w.WriteLine($"\n[avatar]\nposition = [{N(a[0]*p.Size)}, {N(a[1]*p.Size)}]\nyaw = {N(a[2])}");
 }
 public static void Write(TextWriter w,MapProject p,GenerationResult r,CancellationToken ct=default){w.WriteLine($"name = {Q(p.Name)}\n\nrecipe = [");w.WriteLine("  { tool = \"site_set\", kind = \"weather\", season = \"summer\", wetness = 0 },");w.WriteLine("  { tool = \"site_set\", kind = \"settle\", text = "+Q(p.Settle?"on":"off")+", minutes = 3 },");w.WriteLine("  { tool = \"site_set\", kind = \"layers\", materials = "+A(p.Layers.Select(x=>Q(x.Material)))+", thicknesses = "+A(p.Layers.Select(x=>N(x.Thickness)))+", densities = "+A(p.Layers.Select(x=>N(x.Density)))+", moistures = "+A(p.Layers.Select(x=>N(x.Moisture)))+" },");w.WriteLine($"  {{ tool = \"heightmap\", id = \"row:0\", at = [{N(p.Size/2.0)}, {N(p.Size/2.0)}], sx = {p.Size}, sz = {p.Size}, file = \"heightmap.png\", low = {N(p.Low)}, high = {N(p.High)} }},");foreach(var b in r.Batches){ct.ThrowIfCancellationRequested();w.WriteLine(b.ToToml());}foreach(var m in p.Missions){ct.ThrowIfCancellationRequested();MissionRows.RequireSupported(m);w.WriteLine("  "+V(m)+",");}w.WriteLine($"]\n\n[site]\ncells = {p.Cells}\ncell_size = 0.25\nbase = 0.0{(p.SiteMaterials is { } palette?"\nmaterials = "+A(SitePalette.ForExport(palette).Select(Q)):"")}\nlayers = [");foreach(var l in p.Layers)w.WriteLine($"  {{ material = {Q(l.Material)}, thickness = {N(l.Thickness)}, density = {N(l.Density)} }},");w.WriteLine($"]\n\n[field]\nspacing = 10\nheight = {N(p.Layers.Sum(x=>x.Thickness))}");foreach(var key in new[]{"avatar","large_loader","dozer"}){var a=p.Spawns[key];w.WriteLine(key=="large_loader"?"\n[[large_loader]]":$"\n[{key}]");if(key=="avatar")w.WriteLine($"position = [{N(a[0]*p.Size)}, {N(a[1]*p.Size)}]\nyaw = {N(a[2])}");else w.WriteLine($"x = {N(a[0]*p.Size)}\nz = {N(a[1]*p.Size)}\nyaw_deg = {N(a[2])}");}}
}
public static class SiteExporter
{
 public static ExportResult Export(MapProject p,string outputRoot,GenerationOptions? options=null,IProgress<GenerationProgress>? progress=null,CancellationToken ct=default){var timer=Stopwatch.StartNew();var result=MapGenerator.Generate(p,options,progress,ct);outputRoot=Path.GetFullPath(outputRoot);Directory.CreateDirectory(outputRoot);string dest=Path.Combine(outputRoot,p.Name);if(Directory.Exists(dest)||File.Exists(dest))throw new IOException("Destination already exists: "+dest);string temp=Path.Combine(outputRoot,".dirttown-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);try{ct.ThrowIfCancellationRequested();using(var s=File.Create(Path.Combine(temp,"heightmap.png")))PngEncoder.Write16(s,result.Heightmap,ct);string name=p.Name+".toml";using(var w=new StreamWriter(Path.Combine(temp,name),false,new UTF8Encoding(false)))TomlWriter.Write(w,p,result,ct);long size=new FileInfo(Path.Combine(temp,name)).Length;var stats=ExportStatistics.Build(p,result,size,new FileInfo(Path.Combine(temp,"heightmap.png")).Length);ct.ThrowIfCancellationRequested();Directory.Move(temp,dest);return new(dest,Path.Combine(dest,name),result.StampCount,result.Batches.Count,size,timer.Elapsed,result.Reports,result.Warnings){Statistics=stats};}finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}}
}
