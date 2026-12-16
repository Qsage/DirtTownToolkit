using DirtTown.Export;
using DirtTown.Generation;
using DirtTown.Imaging;
using DirtTown.Projects;
using Editor.Core.Models;
using Editor.Core.Serialization;
using Tomlyn.Model;

internal static partial class Program
{
    private static void ToolkitIntegration(string dir)
    {
        var source = Path.Combine(dir, "toolkit-import.toml"); Write(source, Fixture);
        var original = Bytes(source);
        var map = new MapProject { Name = "mission_integration", Size = 128, Missions = MissionRecipeIO.ReadRows(source) };
        Check(map.Missions.Count == 5 && map.Missions.All(MissionRows.IsSupported), "import retains all five historical mission operations in order");
        Check(Same(original, Bytes(source)), "import does not change source map");
        var snapshot = Path.Combine(dir, "project-session.toml");
        using (var w = File.CreateText(snapshot)) TomlWriter.WriteMissionSnapshot(w, map);
        var session = TomlDocumentLoader.Load(snapshot);
        Check(session.MapSize == map.Size && session.Missions.Count == 1 && session.Missions[0].Title == "Second", "project snapshot reconstructs mission history and world grid");
        Task(session).Properties["name"] = "Integrated editor task";
        session.SetRoad(session.Missions[0], null);
        session.Missions[0].Tasks.Insert(0, new MissionTask { Properties = new TomlTable { ["id"] = "task:900", ["kind"] = "todo", ["name"] = "New objective" } });
        session.ReindexMissions();
        TomlMissionWriter.Save(session, snapshot);
        map.Missions = MissionRecipeIO.ReadRows(snapshot);
        Check(map.Missions.Any(m => m.GetProperty("tool").GetString() == "task_move") && map.Missions.Any(m => m.GetProperty("tool").GetString() == "mission_delete"), "session retains task movement and mission deletion commands");
        var projectPath = Path.Combine(dir, "mission-project.json");
        ProjectStore.SaveNew(new ToolkitProject { Map = map }, projectPath);
        var loaded = ProjectStore.Load(projectPath).Project.Map;
        Check(loaded.Missions.Count == map.Missions.Count, "project JSON preserves mission rows");
        // A final exported recipe must replay the same mission state; no terrain solve required for this regression.
        var generated = new GenerationResult(new ImageBuffer(1,1,16,1,new ushort[]{0}), [], [], [], 0);
        var output = Path.Combine(dir, "toolkit-final.toml");
        using (var w = File.CreateText(output)) TomlWriter.Write(w, loaded, generated);
        var actual = TomlDocumentLoader.Load(output);
        Check(actual.Missions.Count == 1 && actual.Missions[0].Road == null, "export replays edited mission metadata and road removal");
        Check(actual.Missions[0].Tasks.Select(t => t.Name).SequenceEqual(new[]{"New objective", "Integrated editor task"}), "export replays project task order and names");
        Check(actual.Operations.Count == map.Missions.Count + 4, "export statistics count remains consistent with appended mission rows");
        Check(Same(original, Bytes(source)), "original map remains byte-identical after project edit and export");
        var unknown = Path.Combine(dir, "unknown-mission.toml");
        Write(unknown, "recipe = [{ tool = \"mission_future\", kind = \"unknown\" }]\n");
        ExpectFailure(() => MissionRecipeIO.ReadRows(unknown), "unknown mission commands cannot be silently discarded");
        var empty = new MapProject { Name = "empty_project", Size = 1024 };
        var emptyPath = Path.Combine(dir, "empty-session.toml");
        using(var w=File.CreateText(emptyPath)) TomlWriter.WriteMissionSnapshot(w,empty);
        var emptyDoc=TomlDocumentLoader.Load(emptyPath);
        Check(emptyDoc.Missions.Count==0 && emptyDoc.MapSize==1024,"empty project snapshot opens without generated terrain");
        var mission=new Mission(); mission.Properties["title"]="First mission";
        mission.Tasks.Add(new MissionTask { Properties=new TomlTable { ["kind"]="todo", ["id"]="task:0" } });
        emptyDoc.Missions.Add(mission); emptyDoc.ReindexMissions();
        TomlMissionWriter.Save(emptyDoc,emptyPath);
        Check(MissionRecipeIO.ReadRows(emptyPath).Count==2,"first mission can be created in an empty project");
        Console.WriteLine("PASS Toolkit project bridge round trip and empty project editing.");
    }
}
