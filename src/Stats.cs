using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace ThreadView;

public partial class Shell {
    sealed record Metrics(long? Date,long? Views,long? Likes,long? Coins,string? Title,bool Limited);
    sealed record StatRow(string Id,FrameworkElement Host,ScrollViewer Scroll,Action<Metrics?> Update);
    static readonly string StatsScript=Script("Stats");
    readonly List<StatRow> statRows=new();
    readonly Dictionary<string,(Metrics? Data,DateTime Until)> stats=new();
    readonly DispatcherTimer statTimer=new(){Interval=TimeSpan.FromMilliseconds(690)};
    int statToken,statFailures;
    bool readingStats;
    DateTime statsResume;

    static string RecordAlias(string key)=>"ref_"+StringComparer.Ordinal.GetHashCode(key).ToString("x8");
    static string ShortCount(long? value)=>value switch{
        null=>"–",>=1000000=>(value.Value/1000000d).ToString("0.##",CultureInfo.InvariantCulture)+"m",
        >=1000=>(value.Value/1000d).ToString("0.#",CultureInfo.InvariantCulture)+"k",_=>value.Value.ToString()
    };
    static string MetricDate(Metrics? m)=>m?.Date is >0 and <253402214400
        ?DateTimeOffset.FromUnixTimeSeconds(m.Date.Value).ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd"):"–";
    static string Summary(Metrics? m)=>string.Join("  ",MetricDate(m),ShortCount(m?.Views),ShortCount(m?.Likes),ShortCount(m?.Coins));
    static string Exact(long? n)=>n?.ToString("N0",CultureInfo.InvariantCulture)??"暂无";
    void AttachStats(ScrollViewer scroll,FrameworkElement host,string url,string title,Action<Metrics?> render){
        if(MediaLink.Clean(url) is not string clean)return;
        var id=new Uri(clean).Segments.Last().Trim('/');
        void Update(Metrics? m){
            render(m);
            var name=string.IsNullOrEmpty(m?.Title)?title:m.Title;
            host.ToolTip=new TextBlock{MaxWidth=415,TextWrapping=TextWrapping.Wrap,LineHeight=21,
                Text=name+"\n发布 "+MetricDate(m)+"    播放 "+Exact(m?.Views)+"\n点赞 "+Exact(m?.Likes)+"    投币 "+Exact(m?.Coins)};
        }
        ToolTipService.SetInitialShowDelay(host,380);
        statRows.Add(new(id,host,scroll,Update));
        Update(stats.GetValueOrDefault(id).Data);
    }
    void CodeStats(TextBlock t,Clip item,ScrollViewer scroll,FrameworkElement host){
        t.Tag=item;
        if(scroll==SourceView)t.Inlines.Add(new LineBreak());
        else if(t.Parent is DockPanel line){
            line.Height=double.NaN;line.MinHeight=23;t.TextWrapping=TextWrapping.Wrap;t.LineHeight=20;
        }
        var run=new Run{Tag="stats",FontSize=11.5};
        run.SetResourceReference(TextElement.ForegroundProperty,"Gutter");
        t.Inlines.Add(run);
        if(item.Watch is {} watch){
            run.Text=(scroll==SourceView?"    // ":"  // ")+watch.Label;
            host.ToolTip=WatchHint(item);
            ToolTipService.SetInitialShowDelay(host,380);
            return;
        }
        AttachStats(scroll,host,item.Url,item.Title,m=>{
            run.Text=(scroll==SourceView?"    // ":"  // ")+Summary(m);
            if(!Masked&&item.Title=="视频"&&!string.IsNullOrWhiteSpace(m?.Title))
                if(t.Inlines.OfType<Run>().FirstOrDefault(x=>x.Tag as string=="video-title") is Run token)
                    token.Text=Quote(m.Title,39);
        });
    }
    void ForgetStats(ScrollViewer scroll)=>statRows.RemoveAll(x=>x.Scroll==scroll);
    static bool InView(StatRow row){
        if(!row.Host.IsVisible||row.Scroll.ActualHeight<1||!row.Scroll.IsAncestorOf(row.Host))return false;
        double y=row.Host.TranslatePoint(new Point(),row.Scroll).Y;
        return y+row.Host.ActualHeight>0&&y<row.Scroll.ActualHeight;
    }
    CoreWebView2? StatsView(){
        foreach(var candidate in new[]{web,creatorWeb,shelfWeb}){
            if(candidate==null||!Site.Allowed(candidate.Source))continue;
            if(new Uri(candidate.Source).Host is "www.bilibili.com" or "search.bilibili.com" or "space.bilibili.com" or "t.bilibili.com")return candidate;
        }
        return null;
    }
    async void ReadNextStat(object? sender,EventArgs args){
        if(closed||covered||readingStats||native||busy||!IsVisible||DateTime.UtcNow<statsResume)return;
        try{
            var row=statRows.Where(x=>!stats.TryGetValue(x.Id,out var cached)||cached.Until<=DateTime.UtcNow)
                .Where(InView).OrderByDescending(x=>x.Host.IsMouseOver?3:x.Scroll==CreatorScroll?2:x.Scroll==SourceView?1:0).FirstOrDefault();
            if(row==null||StatsView() is not {} view)return;
            readingStats=true;
            int token=++statToken;
            string script="("+StatsScript+")("+JsonSerializer.Serialize(row.Id)+","+token+")";
            var data=await view.ExecuteScriptAsync(script);
            if(data=="false"){
                for(int i=0;i<21;i++){
                    await Task.Delay(250);
                    if(closed||covered||token!=statToken)return;
                    data=await view.ExecuteScriptAsync("window.__tvStats?.token==="+token+"?(window.__tvStats.result||false):null");
                    if(data!="false")break;
                }
            }
            if(closed||covered||token!=statToken||data=="null")return;
            var metrics=data=="false"?null:JsonSerializer.Deserialize<Metrics>(data);
            bool ok=metrics?.Date!=null||metrics?.Views!=null;
            if(ok)statFailures=0;
            else if(metrics?.Limited==true||++statFailures>=3){statsResume=DateTime.UtcNow.AddMinutes(2);statFailures=0;}
            if(stats.Count>=450)stats.Remove(stats.Keys.First());
            stats[row.Id]=(metrics,DateTime.UtcNow.AddMinutes(ok?10:2));
            foreach(var binding in statRows.Where(x=>x.Id==row.Id))binding.Update(metrics);
        }catch(Exception){statsResume=DateTime.UtcNow.AddSeconds(8);}
        finally{readingStats=false;}
    }
}
