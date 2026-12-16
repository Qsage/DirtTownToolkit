using DirtTown.Core;
using DirtTown.Imaging;
using Tomlyn;
using Tomlyn.Model;
namespace DirtTown.Generation;
public static class OriginalBrushCatalog
{
    public static IReadOnlyList<TextureBrushProfile> Load(string path,CancellationToken ct=default)
    {
        path=Path.GetFullPath(path);string root=Path.GetDirectoryName(path)!;
        var model=Toml.ToModel(File.ReadAllText(path));
        if(!model.TryGetValue("brush",out var entries)||entries is not TomlTableArray rows)throw new InvalidDataException("Expected [[brush]] in brushes.toml");
        var result=new List<TextureBrushProfile>();var names=new HashSet<string>(StringComparer.Ordinal);
        foreach(var row in rows){ct.ThrowIfCancellationRequested();
            if(!row.TryGetValue("name",out var name)||name is not string n||string.IsNullOrWhiteSpace(n)||!names.Add(n)||!row.TryGetValue("file",out var file)||file is not string f)throw new InvalidDataException("Invalid or duplicate brush definition");
            string full=Path.GetFullPath(Path.Combine(root,f));string rel=Path.GetRelativePath(root,full);
            if(Path.IsPathRooted(rel)||rel==".."||rel.StartsWith(".."+Path.DirectorySeparatorChar))throw new InvalidDataException("Brush path outside catalog");
            var image=PngDecoder.Load(full,ct);if(image.Width!=image.Height||image.Channels!=1)throw new InvalidDataException("Expected square grayscale brush: "+n);
            result.Add(new(n,image.Extract(ct:ct),image.Width));
        }
        if(result.Count==0)throw new InvalidDataException("Empty brush catalog");return result;
    }
    public static HybridEngine Create(IReadOnlyList<TextureBrushProfile> profiles,double radius,bool taper,int falloff,double offThreshold,double effectiveThreshold,double diskFactor)
    {
        return new(profiles.Select(p=>new MeasuredBrush(p.Name,[],p.Size,radius,1,0,p,taper,falloff,offThreshold,effectiveThreshold)).ToArray(),diskFactor);
    }
}
