using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace ThreadView;

public partial class Shell
{
    bool avoidInput=true,inputActive,avoiding,startedAvoiding;
    Rect composerBounds=Rect.Empty;
    void InitAvoidance(){
        Query.GotKeyboardFocus+=(_,_)=>SetInput(true);
        DockBox.IsKeyboardFocusWithinChanged+=(_,_)=>{
            if(!DockBox.IsKeyboardFocusWithin)SetInput(false);
        };
        PreviewMouseDown+=(_,_)=>{
            if(inputActive&&!DockBox.IsMouseOver&&!FloatLayer.IsMouseOver)EndInput();
        };
        DockBox.LayoutUpdated+=(_,_)=>{
            if(!inputActive||closed||!CompactPlayer||!DockBox.IsVisible)return;
            var bounds=ReadComposerBounds();
            if(bounds==composerBounds)return;
            composerBounds=bounds;
            if(sizing==null)PlacePlayer();
        };
    }
    Rect ReadComposerBounds(){
        if(!DockBox.IsVisible||DockBox.RenderSize.Width==0)return Rect.Empty;
        Point corner=DockBox.TranslatePoint(new Point(),Frame);
        return new Rect(corner.X,corner.Y-35,DockBox.ActualWidth,DockBox.ActualHeight);
    }
    void SetInput(bool active){
        if(closed)return;
        inputActive=active;
        composerBounds=active?ReadComposerBounds():Rect.Empty;
        if(CompactPlayer&&sizing==null)PlacePlayer();
    }
    void EndInput(){
        SetInput(false);
        if(DockBox.IsKeyboardFocusWithin)Fold.Focus();
    }

    // Calculate a temporary rectangle only. LayoutSlot retains the preferred size and position.
    void AvoidComposer(ref double outerW,ref double outerH){
        if(!avoidInput||!inputActive||composerBounds.IsEmpty||!new Rect(position,new Size(outerW,outerH)).IntersectsWith(composerBounds))return;
        avoiding=true;
        const int gap=12;
        double bottom=composerBounds.Top-gap;
        if(outerH>bottom-Rim){
            double oldW=outerW,oldH=outerH;
            int fit=Math.Max(MinPreviewHeight,(int)Math.Floor(bottom-Rim-ExtraHeight));
            displayWidth=Math.Max(MinPreviewWidth,(int)Math.Round(displayWidth*(double)fit/displayHeight));
            displayHeight=fit;
            outerW=displayWidth+ExtraWidth;outerH=displayHeight+ExtraHeight;
            spanX+=oldW-outerW;spanY+=oldH-outerH;
            position.X=Rim+anchor.X*spanX;
        }
        position.Y=Math.Max(Rim,Math.Floor(bottom-outerH));
    }

    CoreWebView2? resultsWeb;
    Task<CoreWebView2>? initializingResults;
    int lookupEpoch;
    void CancelLookup(){
        lookupEpoch++;
        if(resultsWeb==null||closed)return;
        try{
            resultsWeb.Stop();
            if(resultsWeb.Source!="about:blank")resultsWeb.Navigate("about:blank");
        }catch(InvalidOperationException){resultsWeb=null;initializingResults=null;}
    }

    // A search must not navigate away from the player or change its mute state.
    async void Lookup(string text,int number){
        if(!CompactPlayer||covered||closed||env==null)return;
        int ticket=++lookupEpoch;
        bool Stale()=>closed||ticket!=lookupEpoch||!CompactPlayer||covered;
        var url="https://search.bilibili.com/video?keyword="+Uri.EscapeDataString(text)+(number==1?"":"&page="+number);
        Info("正在搜索…");
        try{
            initializingResults??=Site.Setup(ResultsView,env,_=>{},()=>{});
            var lookup=await initializingResults;
            if(Stale())return;
            resultsWeb=lookup;
            lookup.Stop();
            var loaded=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            ulong id=0;
            void Started(object? s,CoreWebView2NavigationStartingEventArgs e){
                if(id==0&&Uri.TryCreate(e.Uri,UriKind.Absolute,out var target)&&target.Equals(new Uri(url)))id=e.NavigationId;
            }
            void CompletedQuery(object? s,CoreWebView2NavigationCompletedEventArgs e){
                if(e.NavigationId==id)loaded.TrySetResult(e.IsSuccess);
            }
            lookup.NavigationStarting+=Started;
            lookup.NavigationCompleted+=CompletedQuery;
            try{
                lookup.Navigate(url);
                if(!await loaded.Task.WaitAsync(TimeSpan.FromSeconds(14)))throw new InvalidOperationException();
            }finally{
                lookup.NavigationStarting-=Started;
                lookup.NavigationCompleted-=CompletedQuery;
            }
            for(int i=0;i<25&&!Stale();i++){
                if(i>0)await Task.Delay(350);
                if(Stale())return;
                if(!lookup.Source.StartsWith("https://search.bilibili.com/",StringComparison.Ordinal))break;
                var data=JsonSerializer.Deserialize<Snapshot>(await lookup.ExecuteScriptAsync(PageScripts.List));
                if(Stale())return;
                if(data==null)continue;
                if(data.Check){Info("需要站点验证，请关闭浮窗后重新搜索。");return;}
                if(data.Empty&&i>=3){Info("没有找到匹配项，已保留当前列表");return;}
                if(data.Items.Length==0)continue;
                var items=data.Items.Where(v=>MediaLink.Clean(v.Url)!=null&&!string.IsNullOrWhiteSpace(v.Title)).ToArray();
                if(items.Length==0)continue;
                RememberVisit();
                if(personal)LeaveShelf();
                keyword=text;page=number;listUrl=url;lastScroll=0;
                cards.Clear();AddRows(items);Section.Text="搜索结果  ·  第 "+number+" 页";
                RenderList();Feed.ScrollToTop();return;
            }
            if(!Stale())Info("没有读取到结果，请稍后重试。");
        }catch(Exception){
            if(!Stale()){
                if(initializingResults?.IsFaulted==true)initializingResults=null;
                Info("搜索未完成，已保留播放和列表。请重试。");
            }
        }finally{
            if(!Stale())CancelLookup();
        }
    }
}
