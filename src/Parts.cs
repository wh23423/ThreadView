using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace ThreadView;
public partial class Shell {
    sealed record VideoPart(int Page,string Name,int Duration);
    sealed record Chapter(int Start,string Name);
    sealed record PartList(int Page,VideoPart[] Parts,Chapter[] Chapters);
    PartList? directory;
    string directoryUrl="";
    static readonly string PartsScript=Script("Parts");
    async void ReadDirectory(){
        if(!CanSample||MediaLink.Clean(web!.Source) is not string url){ToolsStatus.Text="请先打开视频";return;}
        int ticket=++toolTicket;
        directoryUrl=url;
        bool Stale()=>ticket!=toolTicket||!CanSample||MediaLink.Clean(web.Source)!=url;
        try{
            if(await web.ExecuteScriptAsync("("+PartsScript+")("+ticket+")")=="true"){
                for(int i=0;i<50;i++){
                    await Task.Delay(200);
                    if(Stale())return;
                    string data=await web.ExecuteScriptAsync($"(()=>{{let t=window.__tvParts;return t?.token==={ticket}?[t.done||false,t.result||null]:null}})()");
                    if(Stale()||data=="null")return;
                    using var json=JsonDocument.Parse(data);
                    var root=json.RootElement;
                    bool done=root[0].GetBoolean();
                    if((directory==null||done)&&root[1].ValueKind==JsonValueKind.Object){
                        var result=root[1].Deserialize<PartList>();
                        if(result?.Parts is {Length:>0}&&result.Chapters!=null&&result.Page==MediaLink.Part(url)){
                            if(directory==null||directory.Chapters.Length!=result.Chapters.Length){
                                directory=result;DrawTools();
                            }
                            if(done)return;
                        }
                    }
                    if(done)break;
                }
            }
        }catch(Exception){ /* Fall through to a manual retry when the page is unavailable. */ }
        if(!Stale()&&directory==null){
            ToolsStatus.Text="暂时无法获取目录";
            var retry=new Button{Content="重新读取"};retry.Click+=PartsClick;ToolRows.Children.Add(retry);
        }
    }
    void PreviousClick(object s,RoutedEventArgs e)=>GoPart(-1);
    void NextClick(object s,RoutedEventArgs e)=>GoPart(1);
    void CurrentClick(object s,RoutedEventArgs e){
        ToolInput.Clear();DrawDirectory(true);
    }
    void GoPart(int delta){
        if(directory==null)return;
        int i=Array.FindIndex(directory.Parts,p=>p.Page==directory.Page);
        if(i>=0&&i+delta>=0&&i+delta<directory.Parts.Length)OpenPart(directory.Parts[i+delta]);
    }
    void OpenPart(VideoPart part,int seconds=0){
        if(!CanSample||directory==null)return;
        if(MediaLink.Clean(web!.Source)!=directoryUrl){ShowTools(ToolTab.Parts);return;}
        Open(new Clip(part.Name,current!.Author,PlaybackTime(part.Duration),MediaLink.At(directoryUrl,part.Page,seconds)));
    }
    void DrawDirectory(bool locate=false){
        ToolRows.Children.Clear();
        PreviousPart.IsEnabled=NextPart.IsEnabled=false;
        if(directory==null){ToolsStatus.Text="读取分 P 与章节…";return;}
        var parts=directory.Parts;
        int index=Array.FindIndex(parts,p=>p.Page==directory.Page);
        PreviousPart.IsEnabled=index>0;NextPart.IsEnabled=index>=0&&index+1<parts.Length;
        string term=ToolInput.Text.Trim();
        bool Match(string value)=>value.Contains(term,StringComparison.CurrentCultureIgnoreCase);
        var matches=parts.Where(p=>Match($"P{p.Page} {p.Name}")).ToArray();
        var chapters=directory.Chapters.Where(c=>Match(c.Name)).ToArray();
        ToolsStatus.Text=$"P{directory.Page} / {parts.Length}   ·   {matches.Length} 集   ·   {chapters.Length} 个本集章节";
        if(index>=0)foreach(var chapter in chapters)
            ToolRow("seek("+chapter.Start+")",PlaybackTime(chapter.Start),chapter.Name,()=>OpenPart(parts[index],chapter.Start));
        int start=locate?Math.Max(index,0):0;
        Button? highlighted=null;
        void Slice(int from){
            foreach(var p in matches.Skip(from).Take(60)){
                bool active=p.Page==directory.Page;
                var link=ToolRow("part("+p.Page+")",(active?"当前  ·  ":"")+"P"+p.Page+"   "+PlaybackTime(p.Duration),p.Name,()=>OpenPart(p));
                if(active){highlighted=link;link.SetResourceReference(BackgroundProperty,"Hover");}
            }
            if(from+60>=matches.Length)return;
            var more=new Button{Content="加载更多"};ToolRows.Children.Add(more);
            more.Click+=(_,_)=>{ToolRows.Children.Remove(more);Slice(from+60);};
        }
        if(start>0){
            var all=new Button{Content="从第一集开始显示"};ToolRows.Children.Add(all);
            all.Click+=(_,_)=>DrawDirectory();
        }
        Slice(start);
        if(locate&&highlighted!=null)Dispatcher.InvokeAsync(()=>highlighted.BringIntoView());
    }
}
