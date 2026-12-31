using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace ThreadView;

public partial class Shell
{
    bool mini, mediaReady, held, mouseHeld, hiddenPreview, previousSource;
    bool holdDefault, dim;
    string previewError="";
    int previewEpoch;
    bool CompactPlayer=>mini&&playing&&!native;
    bool CanSee=>!covered&&(!CompactPlayer||!hiddenPreview||held);
    readonly DispatcherTimer releaseTimer=new(){Interval=TimeSpan.FromMilliseconds(60)};
    string PreviewFile=>Path.Combine(Site.Root,"floating.txt");

    void InitPreview(){
        ReadLayouts();
        PreviewKeyUp+=HandleRelease;
        releaseTimer.Tick+=(_,_)=>{
            if(!held||closed){releaseTimer.Stop();return;}
            if(mouseHeld?Mouse.LeftButton!=MouseButtonState.Pressed:!HoldStillDown())Conceal();
        };
        Deactivated+=(_,_)=>{
            if(closed||covered||!playing)return;
            if(held)Conceal();
        };
    }
    bool creatorSuspended;
    double? savedCommentOffset,savedCreatorOffset;
    void BeginPreview(bool? restoreHidden=null){
        previousSource=sourceOn;
        docked=preferences.StartDocked;
        mini=sourceOn=true;hiddenPreview=restoreHidden??holdDefault;
        Notice.Visibility=No;
        RenderSource();
    }
    void ReleaseHold(){
        held=mouseHeld=false;releaseTimer.Stop();
        if(PressBtn.IsMouseCaptured)PressBtn.ReleaseMouseCapture();
    }
    void StopPreview(){
        CloseTools();HideVideoPanel();CancelLookup();CancelGesture();previewEpoch++;previewError="";ReleaseHold();
        if(mini)sourceOn=previousSource;
        mini=hiddenPreview=mediaReady=creatorSuspended=false;
        savedCommentOffset=savedCreatorOffset=null;
    }
    void ArrangePreview(){
        bool compact=CompactPlayer, error=previewError.Length>0;
        bool frame=compact&&CanSee&&(mediaReady||busy||error);
        PinControl.Visibility=playing&&!native&&!covered?Yes:No;
        PinControl.ToolTip=(compact?"固定或隐藏预览  ":"返回浮窗  ")+Shortcut("F7");
        PressBtn.Visibility=compact&&!covered?Yes:No;
        PressBtn.Content=error&&hiddenPreview?"提示 "+Shortcut("F7"):held?"松开隐藏":"按住 "+Shortcut("F8");
        MiniControls.Visibility=frame?Yes:No;
        ResizeArea.Visibility=frame&&!error&&!mouseHeld?Yes:No;
        MiniState.Text=error?previewError:busy?"正在加载…":"";
        MiniActions.Visibility=error?Yes:No;
        MiniPin.Content=hiddenPreview?"\uE718":"\uE77A";
        MiniDanmaku.IsEnabled=MiniChat.IsEnabled=MiniSound.IsEnabled=frame&&mediaReady&&!held;
        MiniDanmaku.SetResourceReference(ForegroundProperty,preferences.Danmaku?"Link":"Muted");
        MiniDanmaku.SetResourceReference(BackgroundProperty,preferences.Danmaku?"SurfaceHover":"SurfaceBg");
        MiniDanmaku.ToolTip=(preferences.Danmaku?"关闭弹幕":"开启弹幕")+"  "+Shortcut("Ctrl+D")+"  ·  在设置中调整透明度和区域";
        MiniSound.Content=web?.IsMuted==false?"\uE767":"\uE74F";
        PlacePlayer();
    }

    // Hide and mute before awaiting a page response.
    void Conceal(){
        if(!CompactPlayer||closed)return;
        CloseTools();hiddenPreview=true;
        if(CreatorActive){
            savedCreatorOffset??=CreatorScroll.VerticalOffset;
            creatorSuspended=true;
        }
        if(threadOpen)savedCommentOffset??=ThreadScroll.VerticalOffset;
        CancelGesture();ReadVolume();HideWeb();ReleaseHold();
        Header();
        if(mediaReady){ApplyMedia(false);ConfirmPause(previewEpoch);}
    }
    void PreparePlayer(){
        if(!CanSee){Conceal();return;}
        Header();ApplyMedia(true);
    }
    async void ApplyMedia(bool play){
        if(web==null||!mediaReady||!playing||native||closed||!Site.IsContent(web.Source))return;
        int epoch=++previewEpoch;
        bool show=CanSee;
        if(show)creatorSuspended=false;
        string command=PageScripts.Preview+"("+
            (CompactPlayer?"true":"false")+","+(dim?"true":"false")+","+
            (show?"true":"false")+","+(play?"true":"false")+","+AudioArguments+","+(preferences.StretchVideo?"true":"false")+")";
        try{
            var ok=await web.ExecuteScriptAsync(command).WaitAsync(TimeSpan.FromSeconds(2));
            if(epoch!=previewEpoch||closed||!mediaReady||native||!playing)return;
            if(ok=="\"login\""){
                Fail("需要登录或站点验证","请从左下角登录，或手动打开原网页完成验证。");return;
            }
            if(ok!="true")throw new InvalidOperationException();
            if(show&&CanSee){Browser.Visibility=Yes;web.IsMuted=preferences.Mute||preferences.Volume==0;ApplyDanmaku();Header();
                if(threadOpen&&savedCommentOffset is double y)ThreadScroll.ScrollToVerticalOffset(y);
                if(CreatorActive&&savedCreatorOffset is double top)CreatorScroll.ScrollToVerticalOffset(top);
                savedCreatorOffset=savedCommentOffset=null;
            }
        }catch{
            if(epoch!=previewEpoch||closed||!mediaReady)return;
            HideWeb();mediaReady=false;
            web.Navigate("about:blank");
            if(!covered)Fail("预览已停止","请重试或返回列表。");else busy=true;
        }
    }
    void Small(){
        if(!CompactPlayer){previousSource=sourceOn;mini=sourceOn=true;RenderSource();}
        wide=false;
    }
    void PinClick(object s,RoutedEventArgs e){
        if(!playing||native||covered||web==null||writing)return;
        if(CompactPlayer&&!hiddenPreview){Conceal();return;}
        bool resume=CompactPlayer&&hiddenPreview;
        ReleaseHold();Small();hiddenPreview=false;
        Header();ApplyMedia(resume);
    }
    void FullClick(object s,RoutedEventArgs e){
        if(!CompactPlayer||covered||!mediaReady||held)return;
        bool resume=hiddenPreview;
        ReleaseHold();mini=hiddenPreview=false;sourceOn=previousSource;wide=false;rightOn=threadOpen;
        Header();ApplyMedia(resume);
    }
    void BeginHold(bool mouse){
        if(!playing||native||covered||writing||held||web==null)return;
        CloseTools();Small();held=hiddenPreview=true;mouseHeld=mouse;
        if(mouse&&!PressBtn.CaptureMouse()){Conceal();return;}
        releaseTimer.Start();Header();ApplyMedia(true);
    }
    void HoldDown(object s,MouseButtonEventArgs e){e.Handled=true;BeginHold(true);}
    void HoldUp(object s,MouseButtonEventArgs e){if(held&&mouseHeld){e.Handled=true;Conceal();}}
    void HoldLost(object s,MouseEventArgs e){if(held&&mouseHeld)Conceal();}
}
