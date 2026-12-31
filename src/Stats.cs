using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace ThreadView;

public partial class Shell {
    sealed record Metrics(long? Date=null,long? Views=null,long? Likes=null,long? Coins=null,string? Title=null,bool Limited=false,
        long? Favorites=null,long? Shares=null,long? Replies=null,long? Danmaku=null,string? Owner=null,int? Pages=null,string? Bvid=null);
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
            if((scroll==SourceView||scroll==CreatorScroll)&&Masked){host.ToolTip=null;return;}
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
        QueueMenu(host,item);
        TextBlock? hover=null;
        if(scroll==SourceView&&Masked&&t.Parent is DockPanel panel){
            panel.Children.Remove(t);
            var holder=new Grid();holder.Children.Add(t);
            hover=HoverComment(host,holder,t,item);
            panel.Children.Add(holder);
        }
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
            if(hover!=null)hover.Text=CommentText(item,m)+"\n    // "+Summary(m);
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
    async Task<Metrics?> ReadMetrics(CoreWebView2 view,string id,int token,bool details,Func<bool> stale){
        string script="("+StatsScript+")("+JsonSerializer.Serialize(id)+","+token+","+(details?"true":"false")+")";
        var data=await view.ExecuteScriptAsync(script);
        var channel=details?"window.__tvDetailStats":"window.__tvStats";
        for(int i=0;data=="false"&&i<21;i++){
            await Task.Delay(250);
            if(closed||covered||stale())return null;
            data=await view.ExecuteScriptAsync(channel+"?.token==="+token+"?("+channel+".result||false):null");
        }
        if(data=="null")return null;
        return data=="false"?new Metrics():JsonSerializer.Deserialize<Metrics>(data);
    }
    async void ReadNextStat(object? sender,EventArgs args){
        if(closed||covered||readingStats||native||busy||!IsVisible||DateTime.UtcNow<statsResume)return;
        try{
            var row=statRows.Where(x=>!stats.TryGetValue(x.Id,out var cached)||cached.Until<=DateTime.UtcNow)
                .Where(InView).OrderByDescending(x=>x.Host.IsMouseOver?3:x.Scroll==CreatorScroll?2:x.Scroll==SourceView?1:0).FirstOrDefault();
            if(row==null||StatsView() is not {} view)return;
            readingStats=true;
            int token=++statToken;
            var metrics=await ReadMetrics(view,row.Id,token,false,()=>token!=statToken);
            if(closed||covered||token!=statToken||metrics==null)return;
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
