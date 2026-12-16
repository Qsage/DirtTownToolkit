using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DirtTown.Materials;
public record Field(string Key, string Group, string Kind);
public sealed class Material
{
    public Dictionary<string,string> Values { get; } = new(StringComparer.Ordinal);
    public bool Custom { get; set; }
    public string Name => Values.TryGetValue("name", out var s) ? MaterialCodec.Unquote(s) : "";
    public Material Clone() { var m = new Material { Custom = true }; foreach(var kv in Values) m.Values[kv.Key]=kv.Value; return m; }
    public override string ToString() => Name;
}
public static class MaterialCodec
{
    public static readonly Field[] Fields = LoadSchema();
    private static Field[] LoadSchema() { using var stream=typeof(MaterialCodec).Assembly.GetManifestResourceStream("DirtTown.Materials.Schema.json")!; return JsonSerializer.Deserialize<Field[]>(stream)!; }
    public static string Quote(string s) => JsonSerializer.Serialize(s, new JsonSerializerOptions { Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    public static string Unquote(string s) { try { return JsonSerializer.Deserialize<string>(s) ?? ""; } catch { return s; } }
    public static string StripComment(string s) { bool quoted=false, escaped=false; for(int i=0;i<s.Length;i++){ char c=s[i]; if(escaped){escaped=false;continue;} if(quoted && c=='\\'){escaped=true;continue;} if(c=='"')quoted=!quoted; else if(c=='#'&&!quoted)return s[..i].Trim(); } return s.Trim(); }
    public static List<Material> Parse(string text, bool custom)
    {
        var result=new List<Material>(); Material? m=null; int lineNo=0;
        foreach(var original in text.Split('\n')) { lineNo++; var line=StripComment(original.Trim().TrimStart('\uFEFF')); if(line.Length==0)continue;
            if(line=="[[material]]"){m=new Material{Custom=custom};result.Add(m);continue;}
            if(line.StartsWith('[')){m=null;continue;} if(m==null)continue;
            int eq=line.IndexOf('='); if(eq<1)throw new FormatException($"Unsupported material syntax at line {lineNo}.");
            string k=line[..eq].Trim(),v=line[(eq+1)..].Trim(); if(!Regex.IsMatch(k,@"^[A-Za-z0-9_-]+$")||v.Length==0||!m.Values.TryAdd(k,v))throw new FormatException($"Invalid or duplicate key at line {lineNo}.");
        }
        if(result.Count==0)throw new FormatException("No [[material]] entries found.");
        foreach(var item in result){var errors=Validate(item,false);if(errors.Count>0)throw new FormatException($"{item.Name}: {string.Join("; ",errors)}");} return result;
    }
    public static string NormalizeNumber(string s){
        var value=s.Trim().Replace(',','.');
        if(value.StartsWith('.'))value="0"+value;
        else if(value.StartsWith("-.")||value.StartsWith("+."))value=value[..1]+"0"+value[1..];
        return Number(value,out _)?value:s.Trim();
    }
    public static bool Number(string s,out double d) => double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out d)&&double.IsFinite(d)&&Regex.IsMatch(s,@"^[+-]?(?:\d+(?:\.\d+)?)(?:[eE][+-]?\d+)?$")&&!Regex.IsMatch(s,@"^[+-]?0\d");
    public static bool RGB(string s,out double[] rgb) { rgb=[]; if(!s.StartsWith('[')||!s.EndsWith(']'))return false; var parts=s[1..^1].Split(','); if(parts.Length!=3)return false; var vals=new double[3]; for(int i=0;i<3;i++)if(!Number(parts[i].Trim(),out vals[i])||vals[i]<0||vals[i]>1)return false; rgb=vals; return true; }
    public static List<string> Validate(Material m,bool export)
    {
        var errors=new List<string>(); if(string.IsNullOrWhiteSpace(m.Name)||!Regex.IsMatch(m.Name,@"^[A-Za-z0-9_][A-Za-z0-9_.-]*$"))errors.Add("Invalid material name (ASCII letters, digits, _, ., -).");
        foreach(var (k,v) in m.Values){ var field=Fields.FirstOrDefault(x=>x.Key==k); if(field==null){if(v.Contains('\n')||v.Contains('\r'))errors.Add($"Unsupported multiline value: {k}");continue;}
            bool ok=field.Kind switch { "number"=>Number(v,out _), "bool"=>v is "true" or "false", "rgb"=>RGB(v,out _), "string"=>IsString(v), _=>false }; if(!ok)errors.Add($"Invalid {k} ({field.Kind})."); }
        if(export && (!m.Values.TryGetValue("default",out var def)||def!="false"))errors.Add("Custom materials must use default = false.");
        foreach(var k in new[]{"repose_deg","slide_deg"})if(m.Values.TryGetValue(k,out var v)&&Number(v,out var n)&&(n<0||n>90))errors.Add($"{k} must be 0–90 for this editor.");
        return errors;
    }
    static bool IsString(string s){try{return JsonSerializer.Deserialize<string>(s)!=null;}catch{return false;}}
    public static string Write(IEnumerable<Material> materials) { var sb=new StringBuilder(); foreach(var m in materials){sb.AppendLine("[[material]]"); foreach(var field in Fields)if(m.Values.TryGetValue(field.Key,out var v))sb.AppendLine($"{field.Key} = {v}"); foreach(var (k,v) in m.Values)if(!Fields.Any(f=>f.Key==k))sb.AppendLine($"{k} = {v}"); sb.AppendLine();}return sb.ToString(); }
}
