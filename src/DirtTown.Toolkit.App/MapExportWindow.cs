using System.Windows;
using System.Windows.Controls;
using DirtTown.Projects;
using DirtTown.Generation;
using DirtTown.Export;

namespace DirtTown.Toolkit.App;
public sealed class MapExportWindow : Window
{
    private readonly CancellationTokenSource cancel = new();
    private bool running = true;
    public MapExportWindow(MapProject map,string folder)
    {
        Title="DIRT TOWN — Export Map"; Width=720; Height=480; WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty,"Canvas");
        var root=new DockPanel{Margin=new Thickness(16)}; Content=root;
        var bar=new ProgressBar{Minimum=0,Maximum=100,Height=8,Margin=new Thickness(0,8,0,8)}; bar.SetResourceReference(Control.ForegroundProperty,"Accent"); DockPanel.SetDock(bar,Dock.Top);root.Children.Add(bar);
        var button=new Button{Content="Cancel"};var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);actions.Children.Add(button);var copy=new Button{Content="Copy selected tab",Margin=new Thickness(8,0,0,0)};actions.Children.Add(copy);
        var summary=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var tabs=new TabControl();var logTab=new TabItem{Header="Log"};var statsTab=new TabItem{Header="Statistics",Content=summary};tabs.Items.Add(logTab);tabs.Items.Add(statsTab);root.Children.Add(tabs);
        var log=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};logTab.Content=log;copy.Click+=(_,_)=>{var text=tabs.SelectedItem==statsTab?summary.Text:log.Text;if(text.Length>0)Clipboard.SetText(text);};
        button.Click+=(_,_)=>{if(running){cancel.Cancel();button.IsEnabled=false;}else Close();};
        Closing+=(_,e)=>{if(running){e.Cancel=true;cancel.Cancel();}};
        Loaded+=async (_,_)=>{
            try {
                var progress=new Progress<GenerationProgress>(p=>{if(!running)return;bar.Value=p.Total==0?0:95.0*p.Completed/p.Total;log.AppendText(p.Stage+"\n");log.ScrollToEnd();});
                var r=await Task.Run(()=>SiteExporter.Export(map,folder,progress:progress,ct:cancel.Token));
                bar.Value=100;summary.Text=(r.Statistics?.Format()??"")+ $"\n\nTime: {r.Elapsed.TotalSeconds:F2}s\n\nCoverage (solver grid, not game):\n"+string.Join("\n",r.Reports.Select(x=>$"{x.Material} ({x.Kind}): {x.Stamps:N0} stamps; {x.Covered:N0}/{x.Target:N0} cells; spill {x.Spill:N0}"));tabs.SelectedItem=statsTab;log.AppendText($"Complete\n{r.TomlPath}\nStamps: {r.Stamps:N0}\nBatches: {r.Batches:N0}\nBytes: {r.TomlBytes:N0}\nTime: {r.Elapsed.TotalSeconds:F2}s\n"+string.Join("\n",r.Reports.Select(x=>$"{x.Material} ({x.Kind}): {x.Covered:N0}/{x.Target:N0}, spill {x.Spill:N0}"))+"\n"+string.Join("\n",r.Warnings));
            } catch(OperationCanceledException){log.AppendText("Cancelled\n");} catch(Exception ex){log.AppendText("Export failed: "+ex.Message+"\n");}
            finally {running=false;button.IsEnabled=true;button.Content="Close";cancel.Dispose();log.ScrollToEnd();}
        };
    }
}
