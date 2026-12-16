using System.Buffers.Binary;
using System.Text.Json;
using DirtTown.Projects;
using DirtTown.Materials;
using Tomlyn;
using Tomlyn.Model;

namespace DirtTown.Export;

// Read-only export preflight. No raster decompression or generation here.
public static class ProjectPreflight
{
    public static IReadOnlyList<ProjectIssue> Inspect(MapProject map, MaterialState? state = null, bool discFallback = false, CancellationToken ct = default)
    {
        var issues = ProjectValidator.Validate(map,discFallback).ToList();
        void Add(string field,string message,bool error=true) => issues.Add(new(field,message,error));
        void Asset(string field,string path,bool grayscale=false,bool workshop=false,bool square=false)
        {
            ct.ThrowIfCancellationRequested();
            if(string.IsNullOrWhiteSpace(path)){Add(field,"Select a PNG file.");return;}
            try {
                using var stream=File.OpenRead(path); Span<byte> h=stackalloc byte[29];stream.ReadExactly(h);
                if(!h[..8].SequenceEqual(new byte[]{137,80,78,71,13,10,26,10})||BinaryPrimitives.ReadUInt32BigEndian(h[8..12])!=13||!h[12..16].SequenceEqual("IHDR"u8))throw new InvalidDataException("Invalid PNG header.");
                int w=BinaryPrimitives.ReadInt32BigEndian(h[16..20]),height=BinaryPrimitives.ReadInt32BigEndian(h[20..24]);
                int channels=h[25] switch{0=>1,2=>3,4=>2,6=>4,_=>0};
                if(w<1||height<1||w>16384||height>16384||channels==0||(long)w*height*channels>134217728||h[24] is not (8 or 16)||h[26]!=0||h[27]!=0||h[28]!=0)throw new InvalidDataException("Unsupported PNG dimensions, color type, bit depth or interlace.");
                if(grayscale&&(channels!=1||w<2||height<2))throw new InvalidDataException("Heightmap must be grayscale and at least 2 × 2 pixels.");
                if(square&&(w!=height||channels!=1))throw new InvalidDataException("Original brush must be square and grayscale.");
                if(workshop&&(w>4097||height>4097))Add(field,"Exported heightmap may exceed community Workshop dimension limit (4097 px).",false);
            } catch(Exception ex) when(ex is not OperationCanceledException){Add(field,ex.Message);}
        }
        Asset("image",map.Image,true,true);
        for(int i=0;i<map.Masks.Count;i++){
            var m=map.Masks[i];if(!m.Enabled)continue;Asset($"masks[{i}].image",m.Image);
            if(m.Kind!="paint"||m.SourceMode!="gray"||m.Mode!="precise"||m.Curve!="any")Add($"masks[{i}]","Unsupported active mask (kind/source/mode/curve).");
        }
        for(int i=0;i<map.Geology.Count;i++){var g=map.Geology[i];if(g.Enabled&&(g.Mode is "thickness_map" or "depth_map" or "boundary"))Asset($"geology[{i}].image",g.Image);}
        if(!discFallback&&(map.BrushStrategy=="hybrid"||map.GeoHybrid)){
            bool texture=map.BrushEngine=="texture";
            try{
                string path=texture?map.OriginalBrushCatalog:DirtTown.Generation.BrushCatalog.Resolve(map.BrushCatalog);
                if(texture && !File.Exists(path))throw new FileNotFoundException("Select local brushes.toml in Brush Settings or use Disc fallback.");
                string root=Path.GetDirectoryName(Path.GetFullPath(path))!;
                void Brush(string file){string full=Path.GetFullPath(Path.Combine(root,file));string rel=Path.GetRelativePath(root,full);if(Path.IsPathRooted(rel)||rel==".."||rel.StartsWith(".."+Path.DirectorySeparatorChar))throw new InvalidDataException("Brush path outside catalog.");Asset("brush: "+file,full,square:texture);}
                if(texture){var model=Toml.ToModel(File.ReadAllText(path));if(!model.TryGetValue("brush",out var entries)||entries is not TomlTableArray rows||rows.Count==0)throw new InvalidDataException("Expected nonempty [[brush]] catalog.");var names=new HashSet<string>(StringComparer.Ordinal);foreach(var row in rows){if(!row.TryGetValue("name",out var n)||n is not string name||string.IsNullOrWhiteSpace(name)||!names.Add(name)||!row.TryGetValue("file",out var f)||f is not string file)throw new InvalidDataException("Invalid or duplicate brush entry.");Brush(file);}}
                else{using var doc=JsonDocument.Parse(File.ReadAllText(path));if(doc.RootElement.GetProperty("schema_version").GetInt32()!=1)throw new InvalidDataException("Unsupported brush catalog schema.");int active=0;foreach(var b in doc.RootElement.GetProperty("brushes").EnumerateArray()){if(b.TryGetProperty("enabled",out var enabled)&&!enabled.GetBoolean()||b.TryGetProperty("flags",out var flags)&&flags.GetArrayLength()>0)continue;if(string.IsNullOrEmpty(b.GetProperty("game_brush").GetString()))continue;active++;Brush(b.GetProperty("mask").GetString()!);}if(active==0)throw new InvalidDataException("No active calibrated brushes. Check the catalog or use Disc fallback.");}
            }catch(OperationCanceledException){throw;}catch(Exception ex){Add("brush_catalog",ex.Message);}
        }
        var known=new HashSet<string>(GameDataRegistry.StandardMaterials,StringComparer.Ordinal);
        var custom=new HashSet<string>(StringComparer.Ordinal);
        var definitions=new List<Material>();
        var customIssues=new List<(string Name,string Message)>();
        if(!string.IsNullOrWhiteSpace(state?.BasePath))try{definitions.AddRange(MaterialCodec.Parse(File.ReadAllText(state.BasePath),false));}catch(Exception ex){Add("material_registry",ex.Message,false);}
        foreach(var m in definitions)known.Add(m.Name);
        foreach(var row in state?.Custom??[]){if(row==null){Add("material_editor","Null material definition.");continue;}var m=new Material{Custom=true};foreach(var kv in row)m.Values[kv.Key]=kv.Value;foreach(var e in MaterialCodec.Validate(m,true))customIssues.Add((m.Name,e));if(!custom.Add(m.Name)||known.Contains(m.Name))customIssues.Add((m.Name,"Duplicate material ID."));definitions.Add(m);}
        var used=map.Layers.Select(x=>x.Material).Concat(map.Geology.Where(x=>x.Enabled).Select(x=>x.Material)).Concat(map.Masks.Where(x=>x.Enabled&&x.Kind=="paint").Select(x=>x.Material)).ToList();
        foreach(var row in map.Missions){if(!MissionRows.IsSupported(row)){Add("missions","Unsupported mission row; cannot export.");continue;}if(row.TryGetProperty("material",out var mat)&&mat.ValueKind==JsonValueKind.String){var name=mat.GetString();if(!string.IsNullOrWhiteSpace(name)&&name!="any")used.Add(name);}}
        var palette=map.SiteMaterials is { } p?SitePalette.Complete(p):null;
        foreach(var issue in customIssues)Add("material: "+issue.Name,issue.Message,used.Contains(issue.Name)||palette?.Contains(issue.Name)==true);
        foreach(var name in used.Concat(palette??[]).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal)){
            if(custom.Contains(name)){Add("dependency: "+name,"Custom material requires its exported mod and Dirt Town Mod Loader in game.",false);if(palette==null)Add("site_materials","Custom material "+name+" is used without an explicit palette; verify the in-game palette.",false); }
            else if(!known.Contains(name))Add("dependency: "+name,"Not in available registry; verify external material mod.",false);
            if(palette!=null&&used.Contains(name)&&!palette.Contains(name,StringComparer.Ordinal))Add("site_materials","Referenced material missing from explicit palette: "+name,false);
        }
        if(palette!=null)foreach(var d in MaterialDependencies.MissingFines(definitions,palette))Add("site_materials",$"{d.Material} requires verification of fines '{d.Fines}' missing from palette.",false);
        return issues.Distinct().ToArray();
    }
    public static string Format(IEnumerable<ProjectIssue> issues)=>!issues.Any()?"No validation issues.":string.Join("\n",issues.Select(i=>$"{(i.IsError?"ERROR":"WARNING")} · {i.Field}: {i.Message}"));
}
