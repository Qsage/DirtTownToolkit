using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Tomlyn;
using Tomlyn.Model;

namespace DirtTown.Materials;

// Only custom definitions are persisted. The base registry is read from the user's local copy.
public sealed record MaterialState(string? BasePath,List<Dictionary<string,string>> Custom,List<string> Palette,bool UseSitePalette=false)
{
    public string[] Names()=> (Custom??[]).Where(x=>x!=null&&x.ContainsKey("name")).Select(x=>MaterialCodec.Unquote(x["name"])).Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public Dictionary<string,double[]> Colors(){var result=new Dictionary<string,double[]>(StringComparer.Ordinal);foreach(var row in Custom??[]){if(row==null||!row.TryGetValue("name",out var raw))continue;var name=MaterialCodec.Unquote(raw);if(string.IsNullOrWhiteSpace(name))continue;result[name]=row.TryGetValue("color",out var color)&&MaterialCodec.RGB(color,out var rgb)?rgb:[.57,.44,.29];}return result;}
}
public sealed record ModMetadata(string Id,string Name,string Version,string Author,string Description);
public static class MaterialModExporter
{
    public const string RegistryPath="materials/materials.toml";
    private static readonly UTF8Encoding Utf8=new(false,true);
    public static void ValidateMetadata(ModMetadata metadata){
        if(metadata.Id is null || !Regex.IsMatch(metadata.Id,@"^[a-z0-9][a-z0-9_-]{0,63}$") || Regex.IsMatch(metadata.Id,@"^(con|prn|aux|nul|com[1-9]|lpt[1-9])$",RegexOptions.IgnoreCase))throw new ArgumentException("Mod ID must contain lowercase ASCII letters, digits, _ or -, and must not be a reserved Windows name.");
        if(string.IsNullOrWhiteSpace(metadata.Name)||string.IsNullOrWhiteSpace(metadata.Version))throw new ArgumentException("Mod name and version are required.");
        foreach(var value in new[]{metadata.Name,metadata.Version,metadata.Author,metadata.Description})if(value.Any(char.IsControl))throw new ArgumentException("Mod metadata must be single-line text.");
    }
    public static string BuildManifest(ModMetadata metadata,IEnumerable<Material> definitions){
        ValidateMetadata(metadata);
        var materials=definitions.ToList();if(materials.Count==0)throw new InvalidOperationException("Create a custom material first.");
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var material in materials){if(!material.Custom)throw new InvalidOperationException("Base definitions may not be exported.");if(!names.Add(material.Name))throw new InvalidOperationException("Duplicate material: "+material.Name);if(material.Values.Any(kv=>!Regex.IsMatch(kv.Key,@"^[A-Za-z0-9_-]+$")||kv.Value.Contains('\n')||kv.Value.Contains('\r')))throw new InvalidDataException("Invalid single-line property in "+material.Name);var errors=MaterialCodec.Validate(material,true);if(errors.Count>0)throw new InvalidOperationException(material.Name+": "+string.Join("; ",errors));}
        var rows=MaterialCodec.Write(materials).Replace("\r\n","\n");
        var parsed=Toml.ToModel(rows);if(parsed.Count!=1||!parsed.TryGetValue("material",out var entries)||entries is not TomlTableArray array||array.Count!=materials.Count)throw new InvalidDataException("Invalid material table structure.");
        // Documented multiline basic string, with TOML escaping preserved in the payload.
        var encoded=rows.Replace("\\","\\\\").Replace("\"\"\"","\\\"\\\"\\\"");
        var manifest=$"name = {MaterialCodec.Quote(metadata.Name)}\nversion = {MaterialCodec.Quote(metadata.Version)}\nauthor = {MaterialCodec.Quote(metadata.Author)}\ndescription = {MaterialCodec.Quote(metadata.Description)}\nloader = \"3.0\"\n\n[[site_edit]]\nfile = \"{RegistryPath}\"\nappend = \"\"\"\n{encoded}\"\"\"\n";
        var check=Toml.ToModel(manifest);if(check["site_edit"] is not TomlTableArray edits||edits.Count!=1||!Equals(edits[0]["append"],rows))throw new InvalidDataException("Manifest payload round-trip failed.");
        return manifest;
    }
    public static List<Material> ReadCustom(string path){
        string text;
        if(Path.GetExtension(path).Equals(".zip",StringComparison.OrdinalIgnoreCase)){
            using var zip=ZipFile.OpenRead(path);var manifests=zip.Entries.Where(e=>e.Name.Equals("mod.toml",StringComparison.OrdinalIgnoreCase)).ToArray();if(manifests.Length!=1||manifests[0].Length>16*1024*1024)throw new InvalidDataException("Expected one material mod manifest (max 16 MiB).");using var reader=new StreamReader(manifests[0].Open(),Utf8,true);text=reader.ReadToEnd();
        }else text=File.ReadAllText(path,Utf8);
        if(!text.Contains("[[site_edit]]",StringComparison.Ordinal))return MaterialCodec.Parse(text,true);
        var model=Toml.ToModel(text);if(!model.TryGetValue("site_edit",out var edits)||edits is not TomlTableArray tables)throw new InvalidDataException("Expected material append edits.");
        var result=new List<Material>();foreach(var edit in tables)if(edit.TryGetValue("file",out var file)&&Equals(file,RegistryPath)&&edit.TryGetValue("append",out var append)&&append is string content)result.AddRange(MaterialCodec.Parse(content,true));
        if(result.Count==0)throw new InvalidDataException("No material append entries found.");return result;
    }
    private static string Readme(ModMetadata m)=>$"{m.Name} {m.Version}\n\nRequires Dirt Town Mod Loader by veilednet.\nResource mod: appends custom materials to {RegistryPath}.\nGenerated by DirtTown Toolkit. Game/build compatibility must be tested before sharing.\nInstall: put the ZIP or the extracted {m.Id} folder under Dirt Town/mods. Do not install both.\nDisable: remove the package or prefix its filename with an underscore. Restart the game.\nUse unique material names; another mod can register the same ID. Back up your sites before testing.\n";
    public static string WriteFolder(string parent,ModMetadata metadata,string manifest){
        ValidateMetadata(metadata);string target=Path.Combine(parent,metadata.Id);if(Directory.Exists(target)||File.Exists(target))throw new IOException("Mod folder already exists. Select a different parent or ID.");string temp=Path.Combine(parent,".toolkit-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);try{File.WriteAllText(Path.Combine(temp,"mod.toml"),manifest,Utf8);File.WriteAllText(Path.Combine(temp,"README.txt"),Readme(metadata),Utf8);Directory.Move(temp,target);return target;}finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
    }
    public static void WriteZip(string path,ModMetadata metadata,string manifest){
        ValidateMetadata(metadata);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)){void Add(string name,string text){using var writer=new StreamWriter(zip.CreateEntry("mods/"+metadata.Id+"/"+name,CompressionLevel.Optimal).Open(),Utf8);writer.Write(text);}Add("mod.toml",manifest);Add("README.txt",Readme(metadata));}File.Move(temp,path,false);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
}
