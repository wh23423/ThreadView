using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace ThreadView;

public partial class Shell {
    sealed record PlayerSample(int Page,int Width,int Height,int Elapsed,int Duration,double Rate);
    const string SampleScript="""
    (()=>{
        const v=document.querySelector('#bilibili-player video');
        if(!v)return null;
        const seconds=n=>Number.isFinite(n)&&n>0?Math.floor(n):0;
        return {Page:seconds(Number(new URL(location.href).searchParams.get('p')))||1,
            Width:v.videoWidth,Height:v.videoHeight,Elapsed:seconds(v.currentTime),
            Duration:seconds(v.duration),Rate:v.playbackRate};
    })()
    """;
    int videoPanelTicket;
    bool showVideoNames;
    string inspectedUrl="";
    Metrics? videoMetrics;
    PlayerSample? playback;
    bool VideoPanelOpen=>VideoPanel.Visibility==Yes;
    bool CanInspectVideo=>playing&&!native&&CanSee&&ShowPanel&&!CreatorActive&&!threadOpen&&current!=null;

    void ToggleVideoPanel(object sender,RoutedEventArgs e){
        if(VideoPanelOpen){CloseVideoPanelClick(sender,e);return;}
        if(!CanInspectVideo)return;
        VideoPanel.Visibility=Yes;VideoPanel.ScrollToTop();
        showVideoNames=!Masked;
        WindowLayout();ReadVideoPanel();
    }
    void HideVideoPanel(){
        if(!VideoPanelOpen)return;
        videoPanelTicket++;
        VideoPanel.Visibility=No;
        videoMetrics=null;playback=null;inspectedUrl="";
        VideoTitle.Text=VideoByline.Text=VideoId.Text="";
    }
    void CloseVideoPanelClick(object sender,RoutedEventArgs e){HideVideoPanel();WindowLayout();}
    void VideoEyeClick(object sender,RoutedEventArgs e)=>SetVideoNames(!showVideoNames);
    void CopyVideoLink(object sender,RoutedEventArgs e)=>CopyValue(inspectedUrl);
    void RetryVideoInfoClick(object sender,RoutedEventArgs e)=>ReadVideoPanel();
    void SetVideoNames(bool show){
        showVideoNames=show;
        VideoEye.Content=show?"\uE890":"\uE7B3";
        VideoEye.ToolTip=show?"隐藏标题与 UP 主":"显示标题与 UP 主";
        VideoTitle.Visibility=show?Yes:No;
        VideoTitle.Text=show?(videoMetrics?.Title is {Length:>0} title?title:current?.Title??""):"";
        var author=videoMetrics?.Owner is {Length:>0} owner?owner:current?.Author;
        VideoByline.Text=(show&&!string.IsNullOrEmpty(author)?author+"   ·   ":"")+"发布于 "+MetricDate(videoMetrics);
    }
    void DrawVideoNumbers(){
        var m=videoMetrics;
        VideoNumbers.Children.Clear();
        void Field(string label,string value){
            bool left=VideoNumbers.Children.Count%2==0;
            var pair=new DockPanel{Margin=left?new(2,5,10,5):new(10,5,2,5)};
            var caption=Text(label,"Muted",12);caption.FontFamily=FontFamily;
            pair.Children.Add(caption);
            var number=Text(value,"Ink",12.5);
            number.TextAlignment=TextAlignment.Right;number.Margin=new(5,0,0,0);
            number.ToolTip=value;pair.Children.Add(number);
            if(label=="分 P"){
                var link=new Button{Content=pair,Padding=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,ToolTip="查看分 P 与章节"};
                caption.SetResourceReference(ForegroundProperty,"Link");
                link.Click+=PartsClick;VideoNumbers.Children.Add(link);
            }else VideoNumbers.Children.Add(pair);
        }
        Field("播放",Exact(m?.Views));Field("弹幕",Exact(m?.Danmaku));
        Field("点赞",Exact(m?.Likes));Field("投币",Exact(m?.Coins));
        Field("收藏",Exact(m?.Favorites));Field("分享",Exact(m?.Shares));
        Field("评论",Exact(m?.Replies));
        Field("分 P",playback==null?"–":playback.Page+" / "+(m?.Pages?.ToString()??"–"));
    }
    static string PlaybackTime(int value)=>value>=3600
        ?$"{value/3600}:{value/60%60:00}:{value%60:00}":$"{value/60:00}:{value%60:00}";
    void DrawSample(PlayerSample? sample){
        bool partChanged=sample?.Page!=playback?.Page;
        playback=sample;
        if(partChanged)DrawVideoNumbers();
        double fraction=sample?.Duration>0?Math.Clamp((double)sample.Elapsed/sample.Duration,0,1):0;
        VideoElapsed.Width=new(fraction,GridUnitType.Star);
        VideoRemaining.Width=new(1-fraction,GridUnitType.Star);
        VideoClock.Text=sample==null?"–":PlaybackTime(sample.Elapsed)+" / "+(sample.Duration>0?PlaybackTime(sample.Duration):"–");
        VideoFormat.Text=sample==null?"等待播放器就绪…":
            (sample.Width>0&&sample.Height>0?$"{sample.Width} × {sample.Height}":"分辨率暂不可用")+$"    ·    {sample.Rate:0.##}×";
    }
    async void ReadVideoPanel(){
        if(web==null||!VideoPanelOpen||!CanInspectVideo)return;
        int ticket=++videoPanelTicket;
        bool Stale()=>closed||ticket!=videoPanelTicket||!CanInspectVideo||!VideoPanelOpen;
        RetryVideoInfo.Visibility=No;
        VideoId.Text="正在读取参数…";CopyVideoUrl.IsEnabled=false;
        videoMetrics=null;DrawSample(null);DrawVideoNumbers();SetVideoNames(showVideoNames);
        try{
            for(int i=0;i<80&&!mediaReady&&previewError=="";i++){
                await Task.Delay(200);if(Stale())return;
            }
            if(!mediaReady||MediaLink.Clean(web.Source) is not string url){
                VideoId.Text="播放器未就绪";RetryVideoInfo.Visibility=Yes;return;
            }
            inspectedUrl=url;CopyVideoUrl.IsEnabled=true;
            var canonical=new Uri(url);
            var id=canonical.Segments.Last().Trim('/');
            VideoId.Text=id;
            Metrics? result;
            if(stats.TryGetValue(id,out var cached)&&cached.Until>DateTime.UtcNow&&cached.Data?.Views!=null)
                result=cached.Data;
            else{
                try{result=await ReadMetrics(web,id,ticket,true,Stale);}
                catch(Exception){result=null;}
            }
            if(Stale())return;
            videoMetrics=result;
            if(videoMetrics?.Bvid is {Length:>0} bv)VideoId.Text=bv;
            SetVideoNames(showVideoNames);DrawVideoNumbers();
            if(videoMetrics?.Views==null)RetryVideoInfo.Visibility=Yes;
            while(!Stale()){
                if(MediaLink.Clean(web.Source) is not string actual||new Uri(actual).AbsolutePath!=canonical.AbsolutePath){
                    CloseVideoPanelClick(this,new());return;
                }
                inspectedUrl=actual;
                var raw=await web.ExecuteScriptAsync(SampleScript).WaitAsync(TimeSpan.FromSeconds(3));
                if(Stale())return;
                DrawSample(JsonSerializer.Deserialize<PlayerSample>(raw));
                await Task.Delay(1000);
            }
        }catch(Exception){
            if(!Stale()){RetryVideoInfo.Visibility=Yes;VideoFormat.Text="播放器数据暂时不可用";}
        }
    }
}
