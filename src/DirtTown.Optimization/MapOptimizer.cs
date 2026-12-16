using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Tomlyn;
using Tomlyn.Model;

namespace DirtTown.Optimization;

public sealed record OptimizeOptions(int BatchSize=1024, bool Sculpt=true, string? Rename=null);
public sealed record OptimizeProgress(int Percent,string Stage);
public sealed record OptimizeStats(long OldBytes,long NewBytes,int OldPaint,int NewPaint,long Points,int OldSculpt,int NewSculpt,long SculptPoints)
{
    public double SavedPercent => 100*(1-NewBytes/(double)Math.Max(1,OldBytes));
}
public sealed record OptimizeResult(string Text,OptimizeStats Stats);

/// <summary>Conservative, sequential batching; original text retained outside merged rows.</summary>
public static class MapOptimizer
{
    public static string BuildId => "0.1.5.1-group-parity-r2";
    private static readonly HashSet<string> PaintFields = new("tool material x z radius thickness points brush yaw_deg taper density layer hardness front height_min height_max curve group".Split(' '));
    private static readonly string[] Common = "tool x z radius hardness points".Split(' ');
    private static readonly Dictionary<string,(string? Strength,string[] Extra)> SculptFields = new()
    {
        ["raise"]=("thickness",["thickness"]), ["lower"]=("thickness",["thickness"]), ["lift"]=("thickness",["thickness"]),
        ["flatten"]=("weight",["height","weight"]), ["smooth"]=("weight",["weight"]), ["terrace"]=("weight",["height","step","weight"]), ["spread"]=(null,["thickness"])
    };
    private static readonly Regex Header = new(@"^\s*recipe\s*=\s*\[\s*(?:#.*)?$");
    private static readonly Regex End = new(@"^\s*\]\s*(?:#.*)?$");
    private static readonly Regex Row = new(@"^\s*\{.*\}\s*,?\s*$");
    private static readonly Regex BareKey = new(@"^[A-Za-z0-9_-]+$");
    private static readonly Regex Name = new("^(?<prefix>[ \\t]*name[ \\t]*=[ \\t]*)(?:\"(?:[^\"\\\\]|\\\\.)*\"|'[^']*')(?<suffix>[ \\t]*(?:#.*)?)(?<cr>\\r?)$",RegexOptions.Multiline);
    private static object? Get(TomlTable r,string key)=>r.TryGetValue(key,out var v)?v:null;
    private static string? Tool(TomlTable r)=>Get(r,"tool") as string;
    private static bool Finite(object? v)=>v is long or int || v is double d && double.IsFinite(d);
    private static double Num(object? v)=>Convert.ToDouble(v,CultureInfo.InvariantCulture);
    private static bool NumberEqual(object? a,object? b)=>Finite(a)&&Finite(b)&&Num(a)==Num(b);
    private static bool Supported(object? v)=>v is string or bool || Finite(v) || v is TomlArray a && a.All(Supported);
    private static bool Eligible(TomlTable r,bool sculpt)
    {
        var t=Tool(r); if(t=="paint") {
            if((r.ContainsKey("group") && Get(r,"group") is not string) || r.Keys.Any(k=>!PaintFields.Contains(k)) || Get(r,"material") is not string || !new[]{"x","z","radius","thickness"}.All(k=>Finite(Get(r,k))))return false;
        } else {
            if(!sculpt||t is null||!SculptFields.TryGetValue(t,out var spec))return false;
            if(!new HashSet<string>(Common.Concat(spec.Extra)).SetEquals(r.Keys)||r.Any(kv=>kv.Key is not ("tool" or "points")&&!Finite(kv.Value)))return false;
        }
        if(r.Any(kv=>!BareKey.IsMatch(kv.Key)||!Supported(kv.Value)))return false;
        if(Get(r,"points") is not TomlArray p||p.Count==0)return false;
        if(p.Any(v=>v is not TomlArray a||a.Count!=3||!a.All(Finite)))return false;
        var first=(TomlArray)p[0]!;
        if(!NumberEqual(first[0],Get(r,"x"))||!NumberEqual(first[1],Get(r,"z")))return false;
        string? field=t=="paint"?null:SculptFields[t!].Strength;
        return field is null?p.All(v=>Num(((TomlArray)v!)[2])==0):NumberEqual(first[2],Get(r,field));
    }
    private static string Quote(string s)
    {
        var b=new StringBuilder("\"");foreach(char c in s){switch(c){case '"':b.Append("\\\"");break;case '\\':b.Append("\\\\");break;case '\b':b.Append("\\b");break;case '\t':b.Append("\\t");break;case '\n':b.Append("\\n");break;case '\f':b.Append("\\f");break;case '\r':b.Append("\\r");break;default:if(c<32||c==127)b.Append("\\u").Append(((int)c).ToString("X4"));else b.Append(c);break;}}return b.Append('"').ToString();
    }
    private static string Value(object? v)=>v switch {
        string s=>Quote(s),bool b=>b?"true":"false",long l=>l.ToString(CultureInfo.InvariantCulture),int i=>i.ToString(CultureInfo.InvariantCulture),double d when double.IsFinite(d)=>Float(d),TomlArray a=>"["+string.Join(", ",a.Select(Value))+"]",_=>throw new InvalidDataException("Unsupported brush value")};
    private static string Float(double d){string s=d.ToString("R",CultureInfo.InvariantCulture);return s.Contains('.')||s.Contains('E')||s.Contains('e')?s:s+".0";}
    private static bool HeaderField(string s)=>s is "x" or "z" or "points";
    private static string Signature(TomlTable t)=>string.Join("\n",t.Where(kv=>!HeaderField(kv.Key)).OrderBy(kv=>kv.Key,StringComparer.Ordinal).Select(kv=>kv.Key+"="+Value(kv.Value)));
    private static object?[] Recipe(TomlTable t)=>Get(t,"recipe") switch { TomlArray a=>a.ToArray(), TomlTableArray a=>a.Cast<object?>().ToArray(), _=>throw new InvalidDataException("No recipe array found") };
    private static bool Equal(object? a,object? b)
    {
        if(ReferenceEquals(a,b))return true;if(a is null||b is null)return false;
        if(a is TomlTable x && b is TomlTable y)return x.Count==y.Count&&x.All(kv=>y.TryGetValue(kv.Key,out var v)&&Equal(kv.Value,v));
        if(a is string||b is string)return a.Equals(b);
        if(a is IEnumerable ea&&b is IEnumerable eb){var aa=ea.Cast<object?>().ToArray();var bb=eb.Cast<object?>().ToArray();return aa.Length==bb.Length&&aa.Zip(bb).All(p=>Equal(p.First,p.Second));}
        return a.Equals(b);
    }
    private static IEnumerable<object?> Expand(object?[] rows,bool sculpt,CancellationToken ct)
    {
        foreach(var row in rows){ct.ThrowIfCancellationRequested();if(row is TomlTable r&&Eligible(r,sculpt)){foreach(var point in (TomlArray)r["points"]!){var p=(TomlArray)point!;var single=new TomlTable();foreach(var kv in r)single[kv.Key]=kv.Value;single["x"]=p[0]!;single["z"]=p[1]!;single["points"]=new TomlArray{p};yield return single;}}else yield return row;}
    }
    private static void Verify(TomlTable a,TomlTable b,OptimizeOptions opt,CancellationToken ct)
    {
        if(a.Count!=b.Count||a.Any(kv=>kv.Key!="recipe"&&(!b.TryGetValue(kv.Key,out var v)||!Equal(kv.Key=="name"&&opt.Rename is not null?opt.Rename:kv.Value,v))))throw new InvalidDataException("Non-recipe data changed");
        using var x=Expand(Recipe(a),opt.Sculpt,ct).GetEnumerator();using var y=Expand(Recipe(b),opt.Sculpt,ct).GetEnumerator();
        while(true){ct.ThrowIfCancellationRequested();bool l=x.MoveNext(),r=y.MoveNext();if(l!=r||l&&!Equal(x.Current,y.Current))throw new InvalidDataException("Recipe verification failed: output discarded");if(!l)break;}
    }
    private static (int Rows,long Points) Count(object?[] rows,bool sculpt){var match=rows.OfType<TomlTable>().Where(r=>sculpt?Tool(r) is string t&&SculptFields.ContainsKey(t):Tool(r)=="paint").ToArray();return(match.Length,match.Sum(r=>(long)(Get(r,"points") is TomlArray a?a.Count:0)));}
    public static OptimizeResult Optimize(string text,OptimizeOptions? options=null,IProgress<OptimizeProgress>? progress=null,CancellationToken ct=default)
    {
        var opt=options??new();if(opt.BatchSize is <1 or >65536)throw new ArgumentOutOfRangeException(nameof(options),"Batch size must be 1..65536");
        ct.ThrowIfCancellationRequested();progress?.Report(new(5,"Parsing source TOML"));var original=Toml.ToModel(text);var before=Recipe(original);
        var output=new StringBuilder(text.Length);var pending=new List<(string Line,TomlTable Table)>();var points=new TomlArray();string? key=null;bool inside=false,seen=false;int processed=0,lastPercent=0;
        void Flush(){if(pending.Count==1)output.Append(pending[0].Line);else if(pending.Count>1){var (line,table)=pending[0];var last=pending[^1].Line;var p=(TomlArray)points[0]!;string indent=line[..(line.Length-line.TrimStart(' ','\t').Length)];string ending=last.EndsWith("\r\n")?"\r\n":last.EndsWith('\n')?"\n":"";output.Append(indent).Append("{ ").Append(string.Join(", ",table.Select(kv=>kv.Key+" = "+Value(kv.Key switch{"x"=>p[0],"z"=>p[1],"points"=>points,_=>kv.Value})))).Append(" }");if(last.TrimEnd().EndsWith(','))output.Append(',');output.Append(ending);}pending.Clear();points=new TomlArray();key=null;}
        for(int start=0;start<text.Length;){ct.ThrowIfCancellationRequested();int end=text.IndexOf('\n',start);end=end<0?text.Length:end+1;string line=text[start..end];start=end;processed+=line.Length;int percent=10+(int)(65L*processed/Math.Max(1,text.Length));if(percent>lastPercent){lastPercent=percent;progress?.Report(new(percent,"Optimizing strokes"));}string body=line.TrimEnd('\r','\n');
            if(!seen&&Header.IsMatch(body)){seen=inside=true;output.Append(line);continue;}if(inside&&End.IsMatch(body)){Flush();inside=false;output.Append(line);continue;}
            TomlTable? row=null;if(inside&&Row.IsMatch(body)&&body.Contains("tool",StringComparison.Ordinal)){try{var parsed=Recipe(Toml.ToModel("recipe = ["+body+"]"));if(parsed.Length==1)row=parsed[0] as TomlTable;}catch(Exception ex) when(ex is not OutOfMemoryException and not OperationCanceledException){/* Preserve unfamiliar row. */}}
            if(row is null||!Eligible(row,opt.Sculpt)||opt.BatchSize==1||((TomlArray)row["points"]!).Count>opt.BatchSize){Flush();output.Append(line);continue;}
            var sig=Signature(row);var pp=(TomlArray)row["points"]!;if(key!=sig||points.Count+pp.Count>opt.BatchSize)Flush();key=sig;pending.Add((line,row));foreach(var p in pp)points.Add(p);
        }
        Flush();string result=output.ToString();if(opt.Rename is string name){if(!Regex.IsMatch(name,@"\A[a-z0-9_]+\z")||Get(original,"name") is not string)throw new InvalidDataException("Invalid map name or no top-level name");if(!Name.IsMatch(result))throw new InvalidDataException("Cannot safely rename map");result=Name.Replace(result,m=>m.Groups["prefix"].Value+Quote(name)+m.Groups["suffix"].Value+m.Groups["cr"].Value,1);}
        ct.ThrowIfCancellationRequested();progress?.Report(new(80,"Verifying recipe and metadata"));var after=Toml.ToModel(result);Verify(original,after,opt,ct);var a=Count(before,false);var b=Count(Recipe(after),false);var c=Count(before,true);var d=Count(Recipe(after),true);progress?.Report(new(95,"Verified"));return new(result,new(Encoding.UTF8.GetByteCount(text),Encoding.UTF8.GetByteCount(result),a.Rows,b.Rows,a.Points,c.Rows,d.Rows,c.Points));
    }
    public static OptimizeStats Run(string source,string destination,OptimizeOptions? options=null,IProgress<OptimizeProgress>? progress=null,CancellationToken ct=default)
    {
        source=Path.GetFullPath(source);destination=Path.GetFullPath(destination);if(string.Equals(source,destination,OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal)||File.Exists(destination))throw new IOException("Destination must be a new file");
        ct.ThrowIfCancellationRequested();var bytes=File.ReadAllBytes(source);bool bom=bytes.AsSpan().StartsWith(new byte[]{239,187,191});var encoding=new UTF8Encoding(false,true);var result=Optimize(encoding.GetString(bytes,bom?3:0,bytes.Length-(bom?3:0)),options,progress,ct);var payload=encoding.GetBytes(result.Text);ct.ThrowIfCancellationRequested();progress?.Report(new(96,"Writing verified output"));
        string temp=Path.Combine(Path.GetDirectoryName(destination)!,"."+Guid.NewGuid().ToString("N")+".tmp");try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){if(bom)f.Write(new byte[]{239,187,191});f.Write(payload);f.Flush(true);}ct.ThrowIfCancellationRequested();File.Move(temp,destination,false);}finally{if(File.Exists(temp))File.Delete(temp);}progress?.Report(new(100,"Complete"));return result.Stats with{OldBytes=bytes.Length,NewBytes=payload.Length+(bom?3:0)};
    }
}
