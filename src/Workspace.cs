using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
namespace ThreadView;

public partial class Shell
{
    bool leftOn=true, sourceOn, wide, appReady;
    bool? rightOn;
    readonly Stopwatch pageClock=new();
    string fileName="index.ts", lastLabel="", openingFile="ThreadView.exe";
    const string homeTask="检查入口文件和模块依赖";
    const string hotTask="按优先级整理任务列表";
    const string activeTask="同步项目变更记录";
    const string historyTask="查看历史记录";
    const string libraryTask="建立资源目录索引";
    string SessionTitle=>personal?(historyFeed?historyTask:dynamicFeed?activeTask:folder==null?libraryTask:"检查当前目录中的资源引用"):keyword!=""?"查找匹配项并整理查询结果":listUrl==Popular?hotTask:homeTask;
    bool ShowPanel=>!covered&&(Docked||threadOpen&&playing&&!native||(rightOn??(ActualWidth>=1160&&(!playing||CompactPlayer)&&!native)));
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern int GetSystemMetricsForDpi(int index,uint dpi);
    void UpdateFrame(){
        if(!appReady)return;
        bool zoom=WindowState==WindowState.Maximized;
        MaxButton.Content=zoom?"\uE923":"\uE922";
        double edge=0;
        if(zoom){
            double scale=VisualTreeHelper.GetDpi(this).DpiScaleX;
            uint dpi=(uint)Math.Round(scale*96);
            try{edge=(GetSystemMetricsForDpi(32,dpi)+GetSystemMetricsForDpi(92,dpi))/scale;}
            catch(EntryPointNotFoundException){edge=8;}
        }
        Frame.Margin=new Thickness(edge);
    }
    void WindowLayout(){
        if(!appReady)return;
        double width=(ActualWidth>0?ActualWidth:Width)-Frame.Margin.Left-Frame.Margin.Right;
        double side=Math.Clamp(width*.2135,224,410);
        bool right=ShowPanel;
        if(width<1450&&right)side=Math.Clamp(width*.192,218,286);
        bool showLeft=leftOn&&!(right&&(width<1030||wide));
        Rail.Width=new(showLeft?side:0);
        Sidebar.Visibility=showLeft?Yes:No;
        double free=width-(showLeft?side:0);
        double target=wide?free*.60:Math.Clamp(width*.2646,306,620);
        if(threadOpen&&playing&&!native&&!wide)target=Math.Max(330,target);
        if(Docked&&!wide){
            int custom=sizing!=null&&sizing!=MoveHandle?dragWidth+DockPadding:ActiveSlot.DockWidth;
            if(custom>0)target=custom;
        }
        target=Math.Min(target,free-395);
        bool inComments=playing&&!native&&threadOpen&&(!CompactPlayer||!hiddenPreview||held);
        PaneWidth.Width=new(right?Math.Max(280,target):0);
        PreviewPanel.Visibility=right?Yes:No;
        FilePreview.Visibility=inComments?No:Yes;
        CreateTab.Visibility=target<425?No:Yes;
        AddTab.Visibility=target<365?No:Yes;
        FindFile.Visibility=target<463?No:Yes;FolderIcon.Visibility=target<405?No:Yes;
        RightToggle.Visibility=right?No:Yes;
        TabLabel.Text=inComments?"comments.ts":sourceOn?fileName:openingFile;
        Crumb.Text=sourceOn?"…   /  workspace  /  "+fileName:"…   /  outputs  /  "+openingFile;
        Crumb.ToolTip=sourceOn?"src/workspace/"+fileName:Environment.ProcessPath;
        OpenLabel.Text=sourceOn?"定位行":"打开";OpenGlyph.Text=sourceOn?"\uE71B":"\uE8B7";
        OpenFile.ToolTip=sourceOn?"跳转到会话代码":"在文件资源管理器中定位程序";
        SourceView.Visibility=sourceOn?Yes:No;BinaryHint.Visibility=sourceOn?No:Yes;
        LayoutCreator();
        if(ToolsOpen){
            SourceView.Visibility=BinaryHint.Visibility=No;
            TabLabel.Text=toolTab switch{ToolTab.Parts=>"parts.ts",ToolTab.Marks=>"timestamps.ts",_=>"queue.ts"};
        }
        ArrangePreview();
        if(!right&&wide)wide=false;
        UpdateTravel();
        DockBox.Visibility=covered?No:Yes;
        UpdateJump();
    }
    void BeginPage(){
        pageClock.Restart();
    }
    void PresentFile(string file,string label,int count){
        fileName=file+".ts";lastLabel=label;
        if(pageClock.IsRunning)pageClock.Stop();
        var time=pageClock.Elapsed;
        Duration.Text="用时 "+(time.TotalMinutes>=1?(int)time.TotalMinutes+"分钟 ":"")+Math.Max(1,time.Seconds)+"秒  ›";
        Duration.ToolTip="本次加载耗时";
        PromptBox.Visibility=SummaryBar.Visibility=Yes;
        ProgressNote.Text=Masked?"我会检查当前工作区的条目和引用，保留原始顺序，再生成一份可以逐行查看的索引。":"当前内容来自 B 站。可以点击条目打开，或在下方搜索其他内容。";
        Prompt.Text=Masked?file switch {
            "index"=>"把当前工作区的入口整理成一个 TypeScript 文件",
            "trending"=>"按优先级列出当前任务，保留原来的顺序",
            "activity"=>"看看最近有哪些更新",
            "history"=>"按时间倒序整理历史记录，标记上次处理的位置",
            "collections"=>"整理资源目录，方便按名称查找",
            "bookmarks"=>"列出这个目录下的所有引用",
            _=>"整理匹配的结果"
        }:keyword!=""?"搜索「"+keyword+"」":label;
        Section.Text=Masked?"已生成 "+fileName+"，共 "+count+" 个条目。":label+"  ·  共 "+count+" 条";
        FileLink.Text="src/workspace/"+fileName;ProjectPath.Text="src / workspace / "+fileName;
        FileTab.Text="TypeScript";FileDetail.Text=fileName;
        MaskButton.Content=Masked?"\uE7B3":"\uE890";
        CountLabel.Text="";
        ActiveSession.Text=Masked?SessionTitle:label;
        if(!playing&&!blank&&!covered)Heading.Text=ActiveSession.Text;
        WindowLayout();
    }
    void UpdateJump(){
        if(!appReady)return;
        Jump.Visibility=Feed.Visibility==Yes&&Feed.ScrollableHeight>Feed.VerticalOffset+46&&!covered&&!blank&&!busy&&(!playing||CompactPlayer)&&!native?Yes:No;
    }
    void Moved(object sender,ScrollChangedEventArgs e)=>UpdateJump();
    void JumpClick(object s,RoutedEventArgs e)=>Feed.ScrollToEnd();
    void WorkspaceClick(object s,RoutedEventArgs e)=>WorkspaceFiles.Visibility=WorkspaceFiles.Visibility==Yes?No:Yes;
    void IndexClick(object s,RoutedEventArgs e)=>ProjectFiles.Visibility=ProjectFiles.Visibility==Yes?No:Yes;
    void MinimizeClick(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
    void MaximizeClick(object s,RoutedEventArgs e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
    void CloseClick(object s,RoutedEventArgs e)=>Close();
    void LeftClick(object s,RoutedEventArgs e){leftOn=!leftOn;if(leftOn&&ShowPanel&&ActualWidth<1030)RightClick(s,e);wide=false;WindowLayout();}
    void RightClick(object s,RoutedEventArgs e){
        if(covered)return;
        CloseTools();
        if(Docked){docked=false;rightOn=false;wide=false;CloseThreads();Header();return;}
        if(threadOpen){rightOn=false;ToggleComments(s,e);return;}
        if(!ShowPanel&&playing&&!native&&Talk.Visibility==Yes){ToggleComments(s,e);return;}
        rightOn=!ShowPanel;wide=false;WindowLayout();
    }
    void ExpandClick(object s,RoutedEventArgs e){wide=!wide;WindowLayout();}
    void GoToList(object s,RoutedEventArgs e){
        if(playing||native||blank)GoBack();else Feed.ScrollToTop();
    }
    void ShowCode(object s,RoutedEventArgs e){
        if(covered)return;
        CloseTools();HideVideoPanel();CloseCreator();
        if(threadOpen)ToggleComments(s,e);
        
        if(!code)ToggleCode(s,e);
        sourceOn=true;rightOn=true;WindowLayout();RenderSource();
    }
    void ShowBinary(object s,RoutedEventArgs e){
        if(covered)return;
        CloseTools();HideVideoPanel();CloseCreator();
        if(threadOpen)ToggleComments(s,e);
        
        sourceOn=false;rightOn=true;WindowLayout();
    }
    IEnumerable<(string number,TextBlock body)> Lines(){
        foreach(var element in Rows.Children.Cast<UIElement>().Concat(EndCode.Children.Cast<UIElement>())){
            var item=element is Button btn?btn.Content:element;
            if(item is DockPanel line&&line.Children.Count>=2&&line.Children[0] is TextBlock n&&line.Children[1] is TextBlock body)
                yield return(n.Text,body);
        }
    }
    void RenderSource(){
        ForgetStats(SourceView);SourceLines.Children.Clear();
        if(!sourceOn)return;
        if(!code||blank){SourceLines.Children.Add(Text("    // 请先打开代码视图","Note"));return;}
        foreach(var (number,body) in Lines()){
            var line=new DockPanel{Margin=new(0,1,0,1)};
            var n=Text(number,"Gutter",12);n.Width=30;n.Margin=new(0,0,10,0);n.TextAlignment=TextAlignment.Right;n.VerticalAlignment=VerticalAlignment.Top;
            line.Children.Add(n);
            var txt=Text("","Ink",12);txt.LineHeight=18;txt.TextWrapping=TextWrapping.Wrap;
            foreach(var r in body.Inlines.OfType<Run>()){
                if(r.Tag as string=="stats")continue;
                txt.Inlines.Add(new Run(r.Text){Foreground=r.Foreground,Tag=r.Tag});
            }
            line.Children.Add(txt);
            if(body.Tag is Clip item){
                var link=new Button{Content=line,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(0)};
                link.Click+=(_,_)=>Open(item);
                SourceLines.Children.Add(link);
                CodeStats(txt,item,SourceView,link);
            }else SourceLines.Children.Add(line);
        }
        if(historyClips.Length>0&&SourceLines.Children.Count>0)
            SourceLines.Children.Insert(SourceLines.Children.Count-1,HistoryCanvas(SourceView));
    }
    void CopyValue(string? text){
        if(covered||string.IsNullOrWhiteSpace(text))return;
        try{Clipboard.SetText(text);Info("已复制到剪贴板");}catch{Info("无法访问剪贴板，请重试。");}
    }
    string CodeText(){
        var lines=Lines().Select(l=>string.Concat(l.body.Inlines.OfType<Run>().Select(run=>run.Text))).ToList();
        if(code&&historyClips.Length>0&&lines.Count>0)
            lines.InsertRange(lines.Count-1,historyClips.Select((c,i)=>HistoryCall(c,i)+"  // "+c.Time));
        return string.Join(Environment.NewLine,lines);
    }
    void CopyCode(object s,RoutedEventArgs e){
        if(!code||blank||covered)return;
        CopyValue(CodeText());
    }
    void CopyPreview(object s,RoutedEventArgs e){if(sourceOn)CopyCode(s,e);else CopyValue(Environment.ProcessPath);}
    void Locate(object s,RoutedEventArgs e){
        if(covered)return;
        try{var path=Environment.ProcessPath;if(path!=null)Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+path+"\""){UseShellExecute=true});}
        catch{Info("无法打开程序所在文件夹。");}
    }
    void OpenClick(object s,RoutedEventArgs e){
        if(sourceOn){if((playing&&!CompactPlayer)||native)GoBack();Rows.BringIntoView();}else Locate(s,e);
    }
    void FileMenu(object s,RoutedEventArgs e)=>MenuAt(s,("新聊天       Ctrl+N",()=>New()),("打开程序所在文件夹",()=>Locate(s,e)),("账号管理",()=>Manage(s,e)),("退出 ThreadView",Close));
    void EditMenu(object s,RoutedEventArgs e)=>MenuAt(s,("搜索       Ctrl+K",()=>FocusBox(s,e)),("粘贴到输入框",()=>{Query.Focus();Query.Paste();}),("复制当前代码",()=>CopyCode(s,e)),("清空输入",Query.Clear));
    void HelpMenu(object s,RoutedEventArgs e)=>MenuAt(s,("快捷键设置",()=>OpenSettings(0)),("检查更新",()=>OpenSettings(2)),("关于 ThreadView",()=>ShowPanelDialog("关于 ThreadView","ThreadView "+ReleaseUpdater.Current+"  ·  Windows x64\nCodex 风格的非官方 B 站客户端。")));
    void ViewMenu(object s,RoutedEventArgs e){
        var menu=Surface(s);
        AddCommand(menu,"设置…",()=>OpenSettings(0),"\uE713");
        AddCommand(menu,"布局与预览选项",()=>PreviewOptions(s,e),"\uE713","F6");
        AddCommand(menu,"切到「"+slots[1-currentSlot].Name+"」",()=>SelectSlot(1-currentSlot),"\uE8AB","F9");
        Divide(menu);
        AddCommand(menu,leftOn?"隐藏左栏":"显示左栏",()=>LeftClick(s,e),"\uE700","Ctrl+B");
        AddCommand(menu,ShowPanel?"隐藏右栏":"显示右栏",()=>RightClick(s,e),"\uE8A9","F4");
        AddCommand(menu,dark?"切换浅色模式":"切换深色模式",()=>SwitchTheme(s,e),dark?"\uE793":"\uE708");
        Divide(menu);
        AddCommand(menu,Masked?"显示标题":"隐藏标题",()=>MaskClick(s,e),"\uE890","Ctrl+M");
        AddCommand(menu,code?"文字列表":"代码视图",()=>ToggleCode(s,e),code?"\uE8FD":"\uE943","Ctrl+L");
        AddCommand(menu,"收起并静音",Cover,"\uE74F","Esc");
        ShowSurface(menu);
    }
    void QuickMenu(object s,RoutedEventArgs e)=>MenuAt(s,("UP 搜索",()=>SearchCreators(s,e)),("今日推荐",()=>Home()),("热门排行",()=>Hot(s,e)),("关注动态",()=>Dynamics(s,e)),("收藏夹",()=>Favorites(s,e)),("历史记录",()=>WatchHistory(s,e)),("新聊天",()=>New()));
    void ActionsMenu(object s,RoutedEventArgs e)=>MenuAt(s,("布局与预览选项    F6",()=>PreviewOptions(s,e)),("刷新",()=>Reload(s,e)),(native?"返回主题":"原网页",()=>{if(!blank)Native(s,e);}),("代码预览",()=>ShowCode(s,e)),("打开或关闭右栏",()=>RightClick(s,e)),("收起并静音    Esc",Cover));
    void ShareMenu(object s,RoutedEventArgs e)=>MenuAt(s,("复制当前链接",()=>CopyValue(playing?videoUrl:listUrl)),("复制当前代码",()=>CopyCode(s,e)));
    void TabMenu(object s,RoutedEventArgs e){
        var entries=new List<(string,Action)>{(openingFile,()=>ShowBinary(s,e)),(fileName,()=>ShowCode(s,e))};
        if(sourceOn)entries.Add(("复制当前代码",()=>CopyCode(s,e)));
        entries.Add(("UP 搜索",()=>SearchCreators(s,e)));
        if(Talk.Visibility==Yes)entries.Add(("评论  ·  comments.ts",()=>ToggleComments(s,e)));
        MenuAt(s,entries.ToArray());
    }
}
