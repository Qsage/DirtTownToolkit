using System.Text.Json;
using DirtTown.Core;
using DirtTown.Imaging;
namespace DirtTown.Generation;
public static class BrushCatalog
{
 public static string Resolve(string? configured)
 {
    string path = string.IsNullOrWhiteSpace(configured)
        ? Path.Combine(AppContext.BaseDirectory, "BrushLibrary", "catalog.json")
        : configured;
    if (!File.Exists(path))
        throw new FileNotFoundException("Hybrid needs a local catalog.json and its masks. Select a calibrated catalog in Brush Settings or use Disc fallback. Missing file: " + path, path);
    return path;
 }
 public static IReadOnlyList<MeasuredBrush> Load(string path,CancellationToken ct=default){
    path=Path.GetFullPath(path);string root=Path.GetDirectoryName(path)!;using var doc=JsonDocument.Parse(File.ReadAllText(path));var data=doc.RootElement;if(data.GetProperty("schema_version").GetInt32()!=1)throw new InvalidDataException("Unsupported brush catalog");var brushes=new List<MeasuredBrush>();
    foreach(var b in data.GetProperty("brushes").EnumerateArray()){ct.ThrowIfCancellationRequested();if(b.TryGetProperty("enabled",out var enabled)&&!enabled.GetBoolean()||b.TryGetProperty("flags",out var flags)&&flags.GetArrayLength()>0)continue;var name=b.GetProperty("game_brush").GetString();if(string.IsNullOrEmpty(name))continue;var c=b.GetProperty("calibration");double r=c.GetProperty("radius").GetDouble(),e=c.GetProperty("half_extent").GetDouble(),yaw=c.GetProperty("yaw_deg").GetDouble();if(c.GetProperty("axis").GetString()!="x_right_z_down"||!(r>0&&r<=1000&&e>0&&e<=4&&double.IsFinite(yaw)))continue;
        string file=Path.GetFullPath(Path.Combine(root,b.GetProperty("mask").GetString()!));string rel=Path.GetRelativePath(root,file);if(Path.IsPathRooted(rel)||rel==".."||rel.StartsWith(".."+Path.DirectorySeparatorChar))throw new InvalidDataException("Brush path outside catalog");var img=PngDecoder.Load(file,ct);if(img.Width!=img.Height)continue;var mask=MaskProcessor.Threshold(img.Extract(ct:ct),.5f,ct);if(mask.Any(x=>x))brushes.Add(new(name,mask,img.Width,r,e,yaw));
    }if(brushes.Count==0)throw new InvalidDataException("No usable calibrated brushes. Check the catalog or use Disc fallback.");return brushes;
 }
}
