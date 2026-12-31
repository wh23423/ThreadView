using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace ThreadView;

internal sealed record HistoryCursor(string Max,string ViewAt,string Business);
internal sealed record HistoryBatch(Post[]? Items,HistoryCursor? Cursor,bool Login,bool Error);
internal sealed record WatchMark(long At,int Page,int Seconds,int Duration,bool Done){
    static string Clock(int seconds)=>seconds>=3600
        ?$"{seconds/3600}:{seconds/60%60:00}:{seconds%60:00}":$"{seconds/60:00}:{seconds%60:00}";
    string Date=>At is >0 and <253402214400
        ?DateTimeOffset.FromUnixTimeSeconds(At).ToLocalTime().ToString("yyyy-MM-dd HH:mm"):"–";
    public string Position=>Done?"100%":Clock(Seconds)+(Duration>0?" / "+Clock(Duration):"");
    public string Label=>Date+"  "+(Page>1?"P"+Page+"  ":"")+Position;
}

public partial class Shell {
    const string HistoryUrl=Site.Home+"history";
    static readonly string HistoryScript=Script("WatchHistory");
    static string WatchHint(Clip clip)=>clip.Title+"\n"+clip.Author+"\n"+clip.Time+
        (clip.Watch?.Done==true?"  ·  已看完，点击重播":"  ·  点击继续播放");

    // Run only inside the official history page. The app never handles login cookies.
    async Task FetchHistory(CoreWebView2 view,bool append,int stamp,Func<bool> gone){
        try{
            if(!view.Source.TrimEnd('/').Equals(HistoryUrl,StringComparison.Ordinal)){
                view.Stop();
                view.Navigate(HistoryUrl);
            }
            var cursor=append?library.Cursor:null;
            var script="("+HistoryScript+")("+stamp+","+JsonSerializer.Serialize(cursor)+")";
            bool started=false;
            for(int attempt=0;attempt<60;attempt++){
                await Task.Delay(200);
                if(gone())return;
                if(view.Source.StartsWith("https://passport.bilibili.com/",StringComparison.Ordinal)){
                    HistoryLogin();return;
                }
                if(!started){
                    if(!Site.IsContent(view.Source))continue;
                    started=await view.ExecuteScriptAsync(script)=="true";
                    continue;
                }
                var json=await view.ExecuteScriptAsync("window.__tvHistory?.token==="+stamp+"?(window.__tvHistory.result||false):null");
                if(gone())return;
                if(json=="false")continue;
                if(json=="null"){started=false;continue;}
                var batch=JsonSerializer.Deserialize<HistoryBatch>(json);
                if(batch?.Login==true){HistoryLogin();return;}
                if(batch==null||batch.Error||batch.Items==null)break;
                AccountState(true);
                // A timestamp changes on replay. Keep the newest entry for each video part.
                var prior=append?library.Items:Array.Empty<Post>();
                var items=prior.Concat(batch.Items)
                    .Where(x=>x.Watch!=null&&MediaLink.Clean(x.Url)==x.Url)
                    .DistinctBy(x=>(x.Url.Split('?')[0],x.Watch!.Page))
                    .ToArray();
                library=new LibraryData{Items=items,Cursor=batch.Cursor,
                    Next=batch.Cursor!=null&&batch.Cursor!=cursor,Empty=items.Length==0};
                lastScroll=append?Feed.VerticalOffset:0;busy=false;
                ShowShelf(false);return;
            }
        }catch(Exception) when(!gone()){
            // A failed page request must not discard previous results or their cursor.
        }
        if(gone())return;
        if(append){busy=false;Next.Content="加载失败，点击重试";return;}
        ShelfError("历史记录暂时无法加载","请检查网络或完成站点验证后重试。");
    }
    void HistoryLogin(){
        if(authenticated){ResetVisits();recent.Clear();History.Children.Clear();}
        AccountState(false);library=new();
        ResetHistoryRows();Rows.Children.Clear();EndCode.Children.Clear();RenderSource();
        ShelfError("登录后查看历史记录","请从左下角登录 B 站，再打开历史记录。");
    }
    void DrawWatchHistory(){
        OnlyVideos.Visibility=Yes;UpFolder.Visibility=Prev.Visibility=No;
        OnlyVideos.Content=filterSubset?"显示全部":Masked?"仅未完成":"只看未看完";
        OnlyVideos.ToolTip=filterSubset?"显示全部记录":"只看未看完的视频";
        FilterHint.Text=Masked?"Filter…":"筛选已加载的标题、UP 主或分 P";
        FilterHint.Visibility=Filter.Text.Length==0?Yes:No;
        var term=Filter.Text.Trim();
        var items=library.Items.Where(x=>x.Watch!=null&&(!filterSubset||!x.Watch.Done)&&
            (x.Title+" "+x.Author+" "+x.Body+" P"+x.Watch.Page).Contains(term,StringComparison.CurrentCultureIgnoreCase)).ToArray();
        FileStart("history","历史记录","resume",items.Length);
        historyClips=items.Select(item=>{
            var mark=item.Watch!;
            var title=item.Title;
            if(item.Body.Length>0&&item.Body!=title)title+=" · "+item.Body;
            return new Clip(title,item.Author,mark.Label,item.Url,mark);
        }).ToArray();
        historyBase=number;
        if(items.Length>0){
            Rows.Children.Add(HistoryCanvas(Feed));
            number+=items.Length;
        }
        if(items.Length==0)Rows.Children.Add(Text(library.Empty?
            "    // 暂无可播放的视频记录":"    // 当前列表没有匹配的记录","Note"));
        FileEnd();
        Next.Visibility=library.Next?Yes:No;
        Next.Content="加载更多";Next.IsEnabled=!busy;
    }
}
