using DirtTown.Optimization;
using System.Text;
static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
static string Paint(int x,string material="sand",string extra="")=>$"  {{ tool = \"paint\", material = \"{material}\", x = {x}, z = 2, radius = 3, thickness = 1{extra}, points = [[{x}, 2, 0]] }},\n";
static string Doc(string rows)=>"name = \"old\"\nrecipe = [\n"+rows+"]\n[site]\ncells = 4096\ncell_size = 0.25\n";
static string Sculpt(int x,string tool="raise",string strength="0.1",string extra="")=>$"  {{ tool = \"{tool}\", x = {x}, z = 2, radius = 6, hardness = 0.5, {(tool is "smooth" or "flatten" or "terrace"?"weight":"thickness")} = {strength}{extra}, points = [[{x}, 2, {strength}], [{x}, 3, 0.02]] }},\n";
Console.WriteLine("Optimizer build: " + MapOptimizer.BuildId);
Console.WriteLine("Optimizer DLL: " + typeof(MapOptimizer).Assembly.Location);
var input=Doc(string.Concat(Enumerable.Range(0,10).Select(i=>Paint(i))));var a=MapOptimizer.Optimize(input,new(4));Check(a.Stats is {OldPaint:10,NewPaint:3,Points:10},"batch size and count");
Check(MapOptimizer.Optimize(a.Text,new(4)).Text==a.Text,"idempotence");
Check(MapOptimizer.Optimize(Doc(Paint(1)+Paint(2,"rock")+Paint(3))).Stats.NewPaint==3,"material order");
string mission="  { tool = \"task_add\", id = \"task:2\", kind = \"fill\", tonnes = 55 },\n";var m=MapOptimizer.Optimize(Doc(Paint(1)+mission+Paint(2)));Check(m.Stats.NewPaint==2&&m.Text.Contains(mission),"mission barrier");
Check(MapOptimizer.Optimize(Doc(Paint(1)+Paint(2,extra:", taper = false")+Paint(3,extra:", taper = false"))).Stats.NewPaint==2,"parameter barrier");
foreach(var (d,n) in new[]{(Doc(Paint(1,extra:", unknown = 1")+Paint(2,extra:", unknown = 1")),"unknown field"),(Doc(Paint(1)+"  # do not move\n"+Paint(2)),"comment barrier"),(Doc(Paint(1).Replace(", 2, 0]]",", 2, 1]]")+Paint(2)),"nonzero paint weight"),(Doc(Sculpt(1)+Sculpt(2,strength:"0.2")),"sculpt strength barrier"),(Doc(Sculpt(1,"flatten",extra:", height = 2")+Sculpt(2,"flatten",extra:", height = 3")),"flatten height barrier"),(Doc(Sculpt(1)+Sculpt(2,"lower")+Sculpt(3)),"sculpt tool barrier"),(Doc(Sculpt(1,extra:", mystery = 1")+Sculpt(2,extra:", mystery = 1")),"unknown sculpt field"),(Doc(Sculpt(1).Replace("thickness = 0.1","thickness = 0.2")+Sculpt(2)),"sculpt header mismatch")})Check(MapOptimizer.Optimize(d).Text==d,n);
var sculpt=Doc(Sculpt(1)+Sculpt(2));Check(MapOptimizer.Optimize(sculpt).Stats is {OldSculpt:2,NewSculpt:1,SculptPoints:4},"sculpt batching");Check(MapOptimizer.Optimize(sculpt,new(Sculpt:false)).Text==sculpt,"sculpt disabled");
var spread=Sculpt(1,"spread").Replace(", 2, 0.1]",", 2, 0]").Replace(", 3, 0.02]",", 3, 0]");Check(MapOptimizer.Optimize(Doc(spread+spread)).Stats.NewSculpt==1,"spread batching");
Check(MapOptimizer.Optimize(input,new(Rename:"new_map")).Text.StartsWith("name = \"new_map\""),"rename");
var crlf=input.Replace("\n","\r\n");var cr=MapOptimizer.Optimize(crlf,new(Rename:"new_map"));Check(!cr.Text.Replace("\r\n","").Contains('\n'),"CRLF preserved");
Check(MapOptimizer.Optimize(input,new(1)).Text==input,"batch one unchanged");
Check(MapOptimizer.Optimize(Doc(Paint(1).Replace("radius = 3","radius = 3.0")+Paint(2))).Stats.NewPaint==2,"numeric type barrier");
var multi=Doc(Paint(1)+Paint(2).Replace("points = [[","points = [\n    [").Replace("]] }", "]\n  ] }")+Paint(3));Check(MapOptimizer.Optimize(multi).Text==multi,"multiline preserved");
var dir=Path.Combine(Path.GetTempPath(),"dirttown-opt-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);try{var src=Path.Combine(dir,"src.toml");var dst=Path.Combine(dir,"dst.toml");File.WriteAllText(src,input,new UTF8Encoding(true));var r=MapOptimizer.Run(src,dst,new(4));Check(File.ReadAllBytes(dst).AsSpan().StartsWith(new byte[]{239,187,191}),"BOM preserved");Check(r.NewBytes==new FileInfo(dst).Length,"file statistics");var existing=File.ReadAllBytes(dst);bool rejected=false;try{MapOptimizer.Run(src,dst);}catch(IOException){rejected=true;}Check(rejected&&File.ReadAllBytes(dst).SequenceEqual(existing),"overwrite protection");using var cts=new CancellationTokenSource();cts.Cancel();var cancel=Path.Combine(dir,"cancel.toml");rejected=false;try{MapOptimizer.Run(src,cancel,ct:cts.Token);}catch(OperationCanceledException){rejected=true;}Check(rejected&&!File.Exists(cancel),"cancellation");}finally{Directory.Delete(dir,true);}
var grouped = Doc(Paint(1,extra:", group = \"gravel group\"") + Paint(2,extra:", group = \"gravel group\""));
var groupedResult = MapOptimizer.Optimize(grouped);
Check(groupedResult.Stats is {OldPaint:2,NewPaint:1,Points:2} && groupedResult.Text.Contains("group = \"gravel group\""), "same group batching and preservation");
Check(MapOptimizer.Optimize(groupedResult.Text).Text == groupedResult.Text, "grouped idempotence");
Check(MapOptimizer.Optimize(Doc(Paint(1,extra:", group = \"a\"") + Paint(2,extra:", group = \"b\""))).Stats.NewPaint == 2, "different group barrier");
Check(MapOptimizer.Optimize(Doc(Paint(1) + Paint(2,extra:", group = \"a\""))).Stats.NewPaint == 2, "missing group barrier");
Check(MapOptimizer.Optimize(Doc(Paint(1,extra:", group = 1") + Paint(2,extra:", group = 1"))).Stats.NewPaint == 2, "non-string group barrier");
if(args.Length == 1) {
    var real = MapOptimizer.Optimize(File.ReadAllText(args[0]),new(1024,Rename:"quary_test_optimized"));
    Check(real.Stats is {OldPaint:84153,NewPaint:1759,Points:84153}, "quary real-map parity");
    Check(real.Stats.NewBytes <= 2040000, "quary size regression");
    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(real.Stats));
}
Console.WriteLine("Optimization checks passed.");
