using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ThreadView;
internal sealed class SettingsWindow:Window
{
    readonly Shell shell;
    readonly Preferences prefs;
    readonly Dictionary<string,string> edited;
    readonly Dictionary<string,Button> buttons=new();
    readonly string[] titles=["快捷键","播放与声音","版本更新"];
    readonly Button[] tabs=new Button[3];
    readonly StackPanel[] pages=[new(),new(),new()];
    readonly CheckBox startDocked=new(),danmaku=new(),muted=new(),check=new(),auto=new();
    readonly Slider opacity=new(){Minimum=10,Maximum=100,TickFrequency=5,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
    readonly Slider area=new(){Minimum=25,Maximum=100,TickFrequency=25,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
    readonly Slider level=new(){Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true};
    readonly TextBlock feedback=new(),updateText=new(){TextWrapping=TextWrapping.Wrap,LineHeight=23};
    readonly Button reset,checkNow,install;
    readonly ScrollViewer scroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    string? capture;
    Brush ColorOf(string key)=>(Brush)shell.Resources[key];
    Button ActionButton(string text,Action? run,string bg="Hover"){
        var b=new Button{Content=text,Background=ColorOf(bg),Margin=new Thickness(3),Padding=new Thickness(12,7,12,7)};
        if(run!=null)b.Click+=(_,_)=>run();return b;
    }
    TextBlock Line(string t,bool heading=false)=>new(){Text=t,FontSize=heading?16:13,FontWeight=heading?FontWeights.SemiBold:FontWeights.Normal,
        Foreground=ColorOf(heading?"Ink":"Muted"),TextWrapping=TextWrapping.Wrap,LineHeight=22,Margin=new Thickness(4,6,6,10)};
    internal SettingsWindow(Shell owner,Preferences original,int page){
        Owner=shell=owner;prefs=original;
        foreach(var k in owner.Resources.Keys)Resources[k]=owner.Resources[k];
        edited=Shortcuts.Resolve(original);
        Title="ThreadView · 设置";WindowStyle=WindowStyle.None;AllowsTransparency=true;
        ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Width=Math.Min(685,SystemParameters.WorkArea.Width-24);Height=Math.Min(528,SystemParameters.WorkArea.Height-24);
        Background=Brushes.Transparent;Foreground=ColorOf("Ink");FontFamily=owner.FontFamily;FontSize=14;
        var root=new DockPanel{Margin=new Thickness(21,16,21,16)};
        Content=new Border{Child=root,CornerRadius=new CornerRadius(15),Background=ColorOf("Paper"),BorderThickness=new Thickness(1),BorderBrush=ColorOf("SurfaceLine")};
        var top=new DockPanel{Margin=new Thickness(0,0,0,14)};
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var close=ActionButton("×",Close,"Paper");close.FontSize=17;DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
        var title=Line("设置",true);title.FontSize=19;title.MouseLeftButtonDown+=(_,_)=>DragMove();top.Children.Add(title);
        var foot=new DockPanel{Margin=new Thickness(0,12,0,0)};
        DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
        var save=ActionButton("保存",()=>{if(Commit())DialogResult=true;},"SurfaceHover");
        DockPanel.SetDock(save,Dock.Right);foot.Children.Add(save);
        var cancel=ActionButton("取消",Close,"Paper");DockPanel.SetDock(cancel,Dock.Right);foot.Children.Add(cancel);
        reset=ActionButton("恢复默认键位",Reset,"Paper");foot.Children.Add(reset);
        feedback.VerticalAlignment=VerticalAlignment.Center;feedback.FontSize=13;feedback.Foreground=ColorOf("Orange");feedback.TextWrapping=TextWrapping.Wrap;foot.Children.Add(feedback);
        var rail=new DockPanel{Width=160,Margin=new Thickness(0,0,20,0)};
        var version=Line("ThreadView  "+ReleaseUpdater.Current);DockPanel.SetDock(version,Dock.Bottom);rail.Children.Add(version);
        var list=new StackPanel();rail.Children.Add(list);root.Children.Add(rail);
        for(int i=0;i<3;i++){
            int target=i;
            tabs[i]=ActionButton(titles[i],()=>ShowTab(target));
            tabs[i].HorizontalContentAlignment=HorizontalAlignment.Left;list.Children.Add(tabs[i]);
        }
        root.Children.Add(scroll);
        pages[0].Children.Add(Line("点击键位后按键盘组合或鼠标侧键。未绑定时，侧键 1 后退、侧键 2 前进。仅在应用内生效。"));
        foreach(var (id,label) in Shortcuts.Actions){
            var key=ActionButton("",()=>BeginCapture(id));key.MinWidth=109;key.FontSize=13;
            buttons.Add(id,key);DockPanel.SetDock(key,Dock.Right);
            var row=new DockPanel{Margin=new Thickness(4,1,9,1)};
            row.Children.Add(key);row.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,FontSize=13});
            pages[0].Children.Add(new Border{Child=row,BorderThickness=new Thickness(0,0,0,1),BorderBrush=ColorOf("Line")});
        }
        void Toggle(int i,CheckBox b,string text,bool initial){
            b.Style=(Style)Resources[typeof(CheckBox)];b.Content=text;b.IsChecked=initial;b.Foreground=Foreground;b.VerticalContentAlignment=VerticalAlignment.Center;
            b.Margin=new Thickness(5,12,0,8);b.Padding=new Thickness(7,0,0,0);pages[i].Children.Add(b);
        }
        void Percent(Slider bar,string label,int current){
            var row=new DockPanel{Margin=new Thickness(5,6,12,6)};
            var caption=Line(label);caption.Width=92;caption.Margin=new Thickness(0);
            var value=Line(current+"%");value.TextAlignment=TextAlignment.Right;value.Width=50;value.Margin=new Thickness(0);
            DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);row.Children.Add(caption);
            bar.Style=(Style)Resources[typeof(Slider)];bar.VerticalAlignment=VerticalAlignment.Center;
            bar.Value=current;bar.ValueChanged+=(_,e)=>value.Text=Math.Round(e.NewValue)+"%";
            row.Children.Add(bar);pages[1].Children.Add(row);
        }
        pages[1].Children.Add(Line("小窗播放",true));
        Toggle(1,startDocked,"打开视频时默认停靠在右栏",original.StartDocked);
        pages[1].Children.Add(Line("切换窗口时继续播放。松开临时预览键时暂停并隐藏。"));
        Toggle(1,muted,"静音",original.Mute);
        Percent(level,"播放音量",original.Volume);
        Toggle(1,danmaku,"显示弹幕",original.Danmaku);
        Percent(opacity,"不透明度",original.DanmakuOpacity);
        Percent(area,"显示区域",original.DanmakuArea);
        pages[1].Children.Add(Line("区域从画面顶部向下计算。声音和弹幕设置会随视频切换保留。"));
        pages[2].Children.Add(Line("当前版本   "+ReleaseUpdater.Current+"    ·    Windows x64",true));
        pages[2].Children.Add(Line("从 wh23423/ThreadView 的 GitHub Releases 获取正式版。"));
        Toggle(2,check,"启动时自动检查更新",original.CheckUpdates);
        Toggle(2,auto,"自动下载并在退出时安装新版",original.AutoInstall);
        check.Click+=(_,_)=>{if(check.IsChecked!=true)auto.IsChecked=false;};
        auto.Click+=(_,_)=>{if(auto.IsChecked==true)check.IsChecked=true;};
        pages[2].Children.Add(Line("安装前验证发布签名。更新保留登录、布局和快捷键。"));
        updateText.Margin=new Thickness(5,12,3,9);pages[2].Children.Add(updateText);
        var controls=new WrapPanel();pages[2].Children.Add(controls);
        checkNow=ActionButton("检查更新",()=>shell.CheckForRelease(false));controls.Children.Add(checkNow);
        install=ActionButton("保存并更新",()=>{if(Commit()){shell.InstallRequested=true;DialogResult=true;}});controls.Children.Add(install);
        controls.Children.Add(ActionButton("发布页 ↗",OpenRelease,"Paper"));
        pages[2].Children.Add(Line("安装包缓存",true));
        pages[2].Children.Add(Line("保留当前版本、待安装版本和最近一个旧版本。仅清理更早的安装包和签名。"));
        var cleanup=ActionButton("",null);
        cleanup.HorizontalAlignment=HorizontalAlignment.Left;
        void ScanCache(bool cleaned){
            long bytes=InstallerCache.Bytes(shell.Prepared);
            cleanup.IsEnabled=bytes>0;
            cleanup.Content=bytes>0?$"清理旧安装包  ·  {bytes/1048576d:0.##} MiB":cleaned?"已清理旧安装包":"没有可清理的旧安装包";
        }
        cleanup.Click+=(_,_)=>{InstallerCache.Clean(shell.Prepared);ScanCache(true);};
        ScanCache(false);pages[2].Children.Add(cleanup);
        PreviewMouseDown+=(_,e)=>{
            if(capture!=null&&Shortcuts.Side(e.ChangedButton,Keyboard.Modifiers) is string choice){
                e.Handled=true;BindChoice(choice);
            }
        };
        PreviewKeyDown+=CaptureKey;ShowTab(page);ShowUpdateState();
    }
    void ShowTab(int i){
        capture=null;feedback.Text="";
        for(int n=0;n<3;n++)tabs[n].Background=ColorOf(n==i?"SurfaceHover":"Paper");
        scroll.Content=pages[i];scroll.ScrollToTop();reset.Visibility=i==0?Visibility.Visible:Visibility.Collapsed;RefreshKeys();
    }
    void RefreshKeys(){
        foreach(var (id,b) in buttons){
            b.Content=capture==id?"请按键…":edited[id];
            b.Background=ColorOf(capture==id?"SurfaceHover":"SideBg");b.Foreground=ColorOf(capture==id?"Link":"Ink");
        }
    }
    void BeginCapture(string id){
        capture=capture==id?null:id;feedback.Text=capture==null?"":"按键或鼠标侧键，再点一次取消";RefreshKeys();
    }
    void CaptureKey(object sender,KeyEventArgs e){
        var key=Shortcuts.MainKey(e);
        if(capture==null){if(key==Key.Escape){e.Handled=true;Close();}return;}
        e.Handled=true;
        if(!e.IsRepeat&&!Shortcuts.Modifier(key))Bind(key,Keyboard.Modifiers);
    }
    void Bind(Key key,ModifierKeys mods){
        if(capture==null)return;
        if(!Shortcuts.Allowed(key,mods)){feedback.Text="请用功能键或 Ctrl / Alt 组合键";return;}
        BindChoice(Shortcuts.Format(key,mods));
    }
    void BindChoice(string choice){
        if(capture==null)return;
        if(edited.Any(pair=>pair.Key!=capture&&pair.Value==choice)){feedback.Text=choice+" 已绑定其他操作";return;}
        edited[capture]=choice;capture=null;feedback.Text="保存后生效";RefreshKeys();
    }
    void Reset(){capture=null;foreach(string k in buttons.Keys)edited[k]=k;RefreshKeys();feedback.Text="保存后生效";}
    bool Commit(){
        if(capture!=null){feedback.Text="请先完成按键绑定";return false;}
        var draft=new Preferences{Bindings=new(edited),Mute=muted.IsChecked==true||level.Value==0,Volume=(int)level.Value,
            StretchVideo=prefs.StretchVideo,StartDocked=startDocked.IsChecked==true,Danmaku=danmaku.IsChecked==true,
            DanmakuOpacity=(int)opacity.Value,DanmakuArea=(int)area.Value,
            CheckUpdates=check.IsChecked==true,AutoInstall=auto.IsChecked==true};
        if(!draft.Save()){feedback.Text="保存失败，请检查目录权限";return false;}
        prefs.Bindings=draft.Bindings;prefs.Mute=draft.Mute;prefs.Volume=draft.Volume;
        prefs.StartDocked=draft.StartDocked;prefs.Danmaku=draft.Danmaku;
        prefs.DanmakuOpacity=draft.DanmakuOpacity;prefs.DanmakuArea=draft.DanmakuArea;
        prefs.CheckUpdates=draft.CheckUpdates;prefs.AutoInstall=draft.AutoInstall;return true;
    }
    void OpenRelease(){
        try{Process.Start(new ProcessStartInfo(ReleaseUpdater.Releases){UseShellExecute=true});}
        catch{updateText.Text="请在浏览器中打开 "+ReleaseUpdater.Releases;}
    }
    internal void ShowUpdateState(){
        updateText.Text=shell.UpdateStatus;checkNow.IsEnabled=!shell.UpdateBusy;
        install.Visibility=shell.Available!=null&&!shell.UpdateBusy?Visibility.Visible:Visibility.Collapsed;
        install.Content=shell.Prepared!=null?"保存并安装":"保存并更新";
    }
}
