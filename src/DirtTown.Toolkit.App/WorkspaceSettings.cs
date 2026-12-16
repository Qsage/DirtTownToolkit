using System.IO;
using System.Text.Json;
namespace DirtTown.Toolkit.App;
public sealed class WorkspaceSettings
{
    public double Width {get;set;} = 1280;
    public double Height {get;set;} = 800;
    public double? Left {get;set;}
    public double? Top {get;set;}
    public bool Maximized {get;set;}
    public double Scale {get;set;} = 1;
    public double NavWidth {get;set;} = 210;
    public double RightWidth {get;set;} = 350;
    public double GeneratorHeight {get;set;} = 140;
    public double PreviewFraction {get;set;} = .6;
    public bool Generator {get;set;} = true;
    public string MapDirectory {get;set;} = "";
    public string ProjectDirectory {get;set;} = "";
    public string OutputDirectory {get;set;} = "";
    public int Batch {get;set;} = 1024;
    public bool Sculpt {get;set;} = true;
    public bool Rename {get;set;} = true;
    public List<string> RecentMaps {get;set;} = new();
    public List<string> RecentProjects {get;set;} = new();
    public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DirtTownToolkit", "workspace.json");
    public static WorkspaceSettings Load() { try { return JsonSerializer.Deserialize<WorkspaceSettings>(File.ReadAllText(FilePath)) ?? new(); } catch { return new(); } }
    public void Save() { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!); string tmp=FilePath+".tmp"; File.WriteAllText(tmp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true})); File.Move(tmp,FilePath,true); }
}
