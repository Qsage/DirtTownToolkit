using System.Globalization;
using System.Text.Json;
namespace DirtTown.Core;

public readonly record struct StrokePoint(double X, double Z, double Weight = 0);
public sealed record PaintStyle(string Material, double Radius, double Thickness, bool? Taper = null,
    double? Density = null, double? Front = null, double? Hardness = null, string? Brush = null, double? YawDeg = null);
public sealed record PaintBatch(PaintStyle Style, IReadOnlyList<StrokePoint> Points)
{
    public string ToToml() {
        if (Points.Count == 0) throw new InvalidOperationException("Empty batch");
        var p = Points[0]; var s = Style;
        var fields = new List<string> { "tool = \"paint\"", $"material = {Quote(s.Material)}", $"x = {Num(p.X)}", $"z = {Num(p.Z)}", $"radius = {Num(s.Radius)}", $"thickness = {Num(s.Thickness)}" };
        if (s.Taper is bool t) fields.Add("taper = " + (t ? "true" : "false"));
        void Optional(string key, double? v) { if(v is double a) fields.Add($"{key} = {Num(a)}"); }
        Optional("density",s.Density); Optional("front",s.Front); Optional("hardness",s.Hardness);
        if(s.Brush is not null) fields.Add("brush = " + Quote(s.Brush));
        Optional("yaw_deg",s.YawDeg);
        fields.Add("points = [" + string.Join(", ", Points.Select(a=>$"[{Num(a.X)}, {Num(a.Z)}, {Num(a.Weight)}]")) + "]");
        return "  { " + string.Join(", ",fields) + " },";
    }
    private static string Num(double n) => double.IsFinite(n) ? n.ToString("R",CultureInfo.InvariantCulture) : throw new ArgumentException("Non-finite number");
    private static string Quote(string s) => JsonSerializer.Serialize(s);
}
public static class StrokeBatcher
{
    // Typed generated paint only. Other operations must be handled as barriers by caller.
    public static IEnumerable<PaintBatch> Batch(IEnumerable<PaintBatch> rows, int limit=1024)
    {
        if(limit is <1 or >65536) throw new ArgumentOutOfRangeException(nameof(limit));
        PaintStyle? style=null; var points=new List<StrokePoint>();
        foreach(var row in rows) {
            if(row.Points.Count==0 || row.Points.Any(p=>p.Weight!=0 || !double.IsFinite(p.X)||!double.IsFinite(p.Z))) throw new ArgumentException("Invalid generated paint points");
            if(limit==1 || row.Points.Count>limit) {
                if(points.Count>0) { yield return new(style!,points.ToArray()); points.Clear(); }
                style=null; yield return row; continue;
            }
            if(style!=row.Style || points.Count+row.Points.Count>limit) {
                if(points.Count>0) yield return new(style!,points.ToArray());
                points.Clear(); style=row.Style;
            }
            points.AddRange(row.Points);
        }
        if(points.Count>0) yield return new(style!,points.ToArray());
    }
}
