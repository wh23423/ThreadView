using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.IO;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace ThreadView;
public partial class Shell : Window
{
    static readonly Visibility Yes=Visibility.Visible, No=Visibility.Collapsed;
    CoreWebView2? web;
    CoreWebView2Environment? env;
    const string Popular=Site.Home+"v/popular/all/";
    string listUrl=Site.Home,keyword="",videoUrl="",draft="",lastStatus="";
    int page=1,generation;
    double lastScroll;
    bool dark,covered,native,closed,blank,playing,ready,busy,authenticated;
    ulong activeNavigation;
    int pendingScroll;
    bool closingMedia;
    readonly List<Clip> recent=new();
    readonly List<Clip> cards=new();
    Clip? current;
    string SettingsPath=>Path.Combine(Site.Root,"appearance.txt");
    public Shell(){
        InitializeComponent();
        Width=Math.Min(Width,SystemParameters.WorkArea.Width*.95);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height*.94);
        try{dark=!File.Exists(SettingsPath)||File.ReadAllText(SettingsPath)=="dark";}catch{}
        PreviewMouseDown+=SideButton;PreviewMouseUp+=SideButton;
        CreatorQuery.TextChanged+=(_,_)=>CreatorHint.Visibility=CreatorQuery.Text.Length==0?Yes:No;
        RefreshBindings();InitPreview();InitAvoidance();appReady=true;Theme();
        openingFile=Path.GetFileName(Environment.ProcessPath)??"ThreadView.exe";
        Loaded+=(_,_)=>{UpdateFrame();WindowLayout();};
        DpiChanged+=(_,_)=>Dispatcher.InvokeAsync(()=>{UpdateFrame();WindowLayout();});
        statTimer.Tick+=ReadNextStat;statTimer.Start();
        Loaded+=Start;Loaded+=OnReadyForUpdates;
        Closed+=(_,_)=>{statTimer.Stop();releaseTimer.Stop();volumeTimer.Stop();closed=true;StopUpdates();generation++;CreatorBrowser.Dispose();ResultsView.Dispose();Shelf.Dispose();Browser.Dispose();};
        SizeChanged+=(_,_)=>{SyncPanels();};
        StateChanged+=(_,_)=>{
            UpdateFrame();WindowLayout();
            if(WindowState==WindowState.Minimized&&!covered&&web!=null&&(playing||native))Cover();};
        WindowState=WindowState.Maximized;
        Empty("正在打开工作区","正在初始化本机 WebView2…");
    }
    void Theme(){
        string[] labels=["Paper","Ink","SideBg","Line","Muted","Hover","Soft","Rule","ComposerLine","ComposerBg","Link","Orange","CodeBg","SurfaceBg","SurfaceLine","SurfaceHover","Danger","AvatarBg","AvatarInk"];
        string[] values=dark
            ?["#18191B","#F0F1F3","#1E1F22","#303236","#A0A4AB","#2D3035","#CDD0D6","#35373D","#40434A","#2A2C30","#74B8F5","#FFAD73","#1D1F22","#24262A","#40434A","#35383E","#FFA49F","#414852","#E3EAF5"]
            :["#FFFFFF","#202329","#F6F7F9","#E3E6EB","#606773","#EAEDF1","#4B5260","#DEE2E8","#DADFE6","#F3F5F7","#1468B0","#965016","#F7F8FA","#FFFFFF","#D9DDE4","#EBEFF4","#B12928","#DFE6EE","#303947"];
        for(int n=0;n<labels.Length;n++)Resources[labels[n]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(values[n]));
        StyleTextMenus();CodePalette();
        Appearance.Content=dark?"\uE793":"\uE708"; if(appReady)RenderSource();
    }
    void SwitchTheme(object s,RoutedEventArgs e){
        dark=!dark;Theme();
        try{Directory.CreateDirectory(Site.Root);File.WriteAllText(SettingsPath,dark?"dark":"light");}catch{}
    }
    async void Start(object sender,RoutedEventArgs e){
        try{
            env=await Site.Create();
            if(closed)return;
            web=await Site.Setup(Browser,env,url=>Dispatcher.InvokeAsync(()=>Popup(url)),()=>Info("仅支持 B 站网页，外部跳转已取消。"));
            if(closed)return;
            StartAudio();web.NavigationStarting+=Navigation;
            web.NavigationCompleted+=Completed;
            web.ProcessFailed+=(_,ev)=>{if(ev.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited){
                generation++;Browser.Visibility=Visibility.Hidden;Empty("网页进程已退出","请关闭并重新打开 ThreadView。");}};
            ready=true;Account.IsEnabled=true;AccountLabel.Text="登录 B 站";LoadList();
        }catch(Exception ex){
            if(!closed){Empty("浏览器组件未就绪","请安装 Microsoft Edge WebView2 Runtime 后重新打开。"+ex.GetType().Name);Toolbar.Visibility=No;Composer.IsEnabled=false;}
        }
    }
    void Info(string text){lastStatus=text;if(!covered)Status.Text=Masked&&!playing&&!native&&Notice.Visibility!=Yes?"TypeScript    ·    UTF-8    ·    LF":text;}
    void Empty(string main,string detail="",bool actions=false){
        Notice.Visibility=Yes;Message.Text=main;Detail.Text=detail;Actions.Visibility=actions?Yes:No;
    }
    void Header(){
        SyncPanels();
        Heading.Text=covered||blank?"新建会话":native?"B 站原网页":playing?current?.Title??"播放":"工作区   /   "+Section.Text;
        if(Masked&&playing&&!covered&&!native)Heading.Text=CompactPlayer?SessionTitle:"Workspace   /   Preview";
        if(!covered&&!playing&&!native&&!blank&&Masked)Heading.Text=SessionTitle;
        if(covered||blank)Heading.Text="新聊天";
        Toolbar.Visibility=covered||blank?No:Yes;
        Sound.Visibility=(playing&&!CompactPlayer||native)?Yes:No;
        Sound.Content=web?.IsMuted!=false?"取消静音":"静音";
        Original.Visibility=native||playing&&!CompactPlayer?Yes:No;
        Original.Content=native?"返回主题":"原网页";
        SideNav.Visibility=History.Visibility=covered?No:Yes;
        Account.Visibility=covered?No:Yes;
        AccountLabel.Text=authenticated?(Masked?"账号管理":"已登录   ·   账号管理"):(Masked?"登录":"登录 B 站");
        BackBtn.Visibility=covered?No:Yes;
        Composer.Visibility=covered?No:Yes;
        FoldText.Text=covered?"\uE7B3":"\uE890";
        Fold.ToolTip=covered?"恢复  "+Shortcut("Ctrl+Shift+H"):"收起并静音  "+Shortcut("Esc");
        WindowLayout();
        HomeBtn.SetResourceReference(BackgroundProperty,listUrl==Site.Home&&!blank&&!CreatorSearching?"Hover":"SideBg");
        HotBtn.SetResourceReference(BackgroundProperty,listUrl==Popular&&!blank&&!CreatorSearching?"Hover":"SideBg");
    }
    void HideWeb(){
        if(web==null)return;
        SuppressAudio();Browser.Visibility=Visibility.Hidden;
    }
    void Stop(){
        CancelShelfRequest();CloseCreator();StopPreview();CloseThreads();generation++;HideWeb();
        if(web!=null){web.Stop();web.Navigate("about:blank");}
        playing=native=busy=false;
    }
    void LoadList(){
        if(!ready||covered||web==null)return;
        CloseCreator();StopPreview();LeaveShelf();BeginPage();
        generation++;HideWeb();web.Stop();
        blank=playing=native=false;busy=true;current=null;lastScroll=0;
        Section.Text=keyword!=""?"搜索结果  ·  第 "+page+" 页":listUrl==Popular?"热门排行":"今日推荐";
        Prompt.Text=keyword!=""?"搜索「"+keyword+"」":listUrl==Popular?"最近大家都在看什么？":"看看今天有什么值得看的";
        cards.Clear();Rows.Children.Clear();Header();Empty("正在加载"+(keyword==""?Section.Text:"搜索结果")+"…");
        Info("正在从 B 站读取内容");web.Navigate(listUrl);
    }
    void Home(object? s=null,RoutedEventArgs? e=null){if(playing||native||personal||blank||CreatorActive||listUrl!=Site.Home)RememberVisit();keyword="";page=1;listUrl=Site.Home;LoadList();}
    void Hot(object s,RoutedEventArgs e){if(playing||native||personal||blank||CreatorActive||listUrl!=Popular)RememberVisit();keyword="";page=1;listUrl=Popular;LoadList();}
    void Search(int p,string? term=null){RememberVisit();keyword=term??keyword;page=p;listUrl="https://search.bilibili.com/video?keyword="+Uri.EscapeDataString(keyword)+(p==1?"":"&page="+p);LoadList();}
    void PagePrev(object s,RoutedEventArgs e){if(CompactPlayer&&!personal&&keyword!=""&&page>1){Lookup(keyword,page-1);return;}if(personal){ShelfPage(-1);return;}if(CompactPlayer)GoBack();if(page>1)Search(page-1);}
    async void PageNext(object s,RoutedEventArgs e){
        if(web==null||busy||covered)return;
        if(CompactPlayer&&!personal&&keyword!=""){Lookup(keyword,page+1);return;}
        if(personal){ShelfPage(1);return;}
        if(CompactPlayer)GoBack();
        if(keyword!=""){Search(page+1);return;}
        if(!Site.IsContent(web.Source)||MediaLink.Clean(web.Source)!=null||web.Source=="about:blank"){
            // A video has replaced the original list page. Restore the listing before requesting more.
            pendingScroll=cards.Count;LoadList();return;
        }
        int stamp=generation;
        busy=true;Next.IsEnabled=false;Info("正在读取下一批视频…");
        try{
            for(int n=0;n<5;n++){
                await web.ExecuteScriptAsync("window.scrollTo(0,document.documentElement.scrollHeight);window.dispatchEvent(new Event('scroll'))");
                await Task.Delay(850);if(stamp!=generation)return;
                var snap=await ReadList();if(stamp!=generation)return;
                if(snap!=null&&AddRows(snap.Items)>0){Info("已加载 "+cards.Count+" 条视频");return;}
            }
            Info("本页没有更多内容，可刷新或从原网页继续浏览。");
        }catch{Info("加载失败，请刷新重试。");}
        finally{if(stamp==generation)busy=false;Next.IsEnabled=true;}
    }
    async Task<Snapshot?> ReadList(){
        if(web==null||!Site.IsContent(web.Source))return null;
        return JsonSerializer.Deserialize<Snapshot>(await web.ExecuteScriptAsync(PageScripts.List));
    }
    void Navigation(object? sender,CoreWebView2NavigationStartingEventArgs e){
        if(e.Cancel||closed)return;
        activeNavigation=e.NavigationId;
        HideVideoPanel();
        if(e.Uri=="about:blank")return;
        if(covered){e.Cancel=true;return;}
        if(playing&&threadOpen)CloseThreads();
        if(playing&&!native){previewEpoch++;previewError="";MiniState.ToolTip=null;mediaReady=false;HideWeb();busy=true;Header();}
        if(!native&&playing&&MediaLink.Clean(e.Uri)==null&&new Uri(e.Uri).Host!="b23.tv"){
            if(CompactPlayer){e.Cancel=true;Fail("此链接需要原网页","请手动选择查看原网页。");return;}
            native=true;Header();}
        if(!native&&!playing&&MediaLink.Clean(e.Uri) is string u){
            e.Cancel=true;Dispatcher.InvokeAsync(()=>Open(new Clip("视频","","",u)));return;
        }
        int stamp=++generation;
        _=WaitPage(stamp);
    }
    async Task WaitPage(int stamp){
        await Task.Delay(16500);
        if(stamp==generation&&!closed&&!covered&&busy&&!native)Fail("网页响应较慢","请检查网络或打开原网页完成验证。");
    }
    void Fail(string title,string detail){
        busy=false;mediaReady=false;HideWeb();
        if(CompactPlayer){
            previewError=title;MiniState.ToolTip=detail;Notice.Visibility=No;
            if(threadOpen)CloseThreads();
            Header();return;
        }
        Header();Empty(title,detail,true);Info("可重试或查看原网页");
    }
    async void Completed(object? s,CoreWebView2NavigationCompletedEventArgs e){
        if(e.NavigationId!=activeNavigation||web==null||closed||covered||blank||web.Source=="about:blank"||e.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled)return;
        int stamp=generation;
        if(!e.IsSuccess){Fail("页面未能加载",e.WebErrorStatus.ToString());return;}
        if(native){Browser.Visibility=Yes;Notice.Visibility=No;busy=false;Header();Info("原网页   ·   使用左上角返回列表");return;}
        if(!Site.IsContent(web.Source)){Fail("请在原网页继续","此页面需要站内验证或登录。");return;}
        try{
            for(int i=0;i<22;i++){
                if(i>0)await Task.Delay(450);
                if(stamp!=generation||closed||covered||native)return;
                if(playing){
                    string ok=await web.ExecuteScriptAsync(PageScripts.Focus);
                    if(stamp!=generation||covered||native)return;
                    if(ok=="\"login\""){
                        if(CompactPlayer){Fail("需要登录或站点验证","请从左下角登录，或手动打开原网页完成验证。");return;}
                        busy=false;native=true;Header();Browser.Visibility=Yes;Notice.Visibility=No;
                        Info("请先完成 B 站网页提示，或使用左下角的登录入口。");return;
                    }
                    if(ok=="true"){
                        busy=false;mediaReady=true;Notice.Visibility=No;
                        PreparePlayer();
                        if(current!=null&&current.Author==""&&web.DocumentTitle.Length>0){
                            current=current with {Title=web.DocumentTitle.Split("_哔哩哔哩")[0]};
                        }
                        Remember();Header();Info(CompactPlayer?"TypeScript    ·    UTF-8    ·    LF":"点击播放器播放   ·   可在设置中调整音量");
                        return;
                    }
                }else{
                    var snap=await ReadList();
                    if(stamp!=generation||covered||native)return;
                    if(snap==null)continue;
                    if(snap.SignedIn is bool yes && (yes||listUrl==Site.Home))AccountState(yes);
                    if(snap.SignedIn==null && listUrl==Site.Home && i<3)continue;
                    if(snap.Check){Fail("需要 B 站验证","请打开原网页，完成验证后返回主题。");return;}
                    if(snap.Empty&&i>=4){Fail("没有找到视频","请更换搜索词。");return;}
                    if(snap.Items.Length>0&&(i>2||snap.Items.Length>=6)){
                        if(AddRows(snap.Items)>0){
                            busy=false;RenderList();
                            if(pendingScroll>0){
                                pendingScroll=0;PageNext(this,new RoutedEventArgs());
                            }
                            return;
                        }
                    }
                }
            }
            Fail(playing?"播放器还未就绪":"没有读取到视频","请检查搜索词，或到原网页查看登录、验证和播放限制。");
        }catch{if(!closed&&stamp==generation)Fail("内容加载失败","请重试或使用原网页。");}
    }
    void AccountState(bool signed){
        authenticated=signed;AccountLabel.Text=signed?"已登录   ·   账号管理":"登录 B 站";
    }
    void RenderList(){
        DrawCards();Header();Feed.Visibility=Yes;Notice.Visibility=No;Next.IsEnabled=true;
        Next.Visibility=Yes;Next.Content=keyword!=""?"下一页":"加载更多";Prev.Visibility=page>1?Yes:No;
        Info("已加载 "+cards.Count+" 条视频   ·   点击标题打开");
        Feed.ScrollToVerticalOffset(lastScroll);UpdateJump();
    }
    int AddRows(IEnumerable<Clip> items){
        int before=cards.Count;
        foreach(var entry in items){
            if(MediaLink.Clean(entry.Url) is not string url||cards.Any(x=>x.Url==url)||string.IsNullOrWhiteSpace(entry.Title))continue;
            var clip=entry with {Url=url};cards.Add(clip);
        }
        if(before>0&&cards.Count>before)DrawCards();
        return cards.Count-before;
    }
    void Remember(){
        if(current==null)return;
        recent.RemoveAll(c=>MediaLink.PartKey(c.Url)==MediaLink.PartKey(current.Url));recent.Insert(0,current);
        if(recent.Count>24)recent.RemoveAt(24);
        DrawHistory();
    }
    void DrawHistory(){
        History.Children.Clear();
        int i=0;
        foreach(var entry in recent){
            var btn=new Button{Content=new TextBlock{Text=Masked?"session_"+(++i).ToString("D2")+".ts":entry.Title,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13},ToolTip=entry.Title,Style=(Style)Resources["Side"]};
            QueueMenu(btn,entry);btn.Click+=(_,_)=>Open(entry);History.Children.Add(btn);
        }
    }
    void Open(Clip clip,bool keepCreator=false,bool? restoreHidden=null){
        if(web==null||covered)return;
        if(!playing||native||clip.Url!=current?.Url||CreatorActive&&!keepCreator)RememberVisit();
        if(!keepCreator)CloseCreator();
        CancelShelfRequest();
        StopPreview();CloseThreads();wide=false;
        Shelf.Visibility=Visibility.Hidden;
        if(!playing&&!native)lastScroll=Feed.VerticalOffset;
        generation++;HideWeb();web.Stop();blank=native=false;playing=busy=true;
        if(!personal&&(cards.Count==0||Rows.Children.Count==0)){cards.Clear();cards.Add(clip);DrawCards();}
        current=clip;videoUrl=clip.Url;BeginPreview(restoreHidden);Header();
        if(!CompactPlayer){Empty("正在打开视频…","正在应用声音偏好");Info("正在连接 B 站播放器");}
        web.Navigate(videoUrl);
    }
    void Popup(string address){
        if(closed||covered||web==null)return;
        if(MediaLink.Clean(address) is string u){Open(new Clip("视频","","",u));return;}
        if(new Uri(address).Host=="passport.bilibili.com"){SignIn();return;}
        RememberVisit();CloseCreator();StopPreview();native=true;blank=false;Header();web.IsMuted=true;web.Navigate(address);
    }
    void GoBack(object? s=null,RoutedEventArgs? e=null){
        if(covered||!ready)return;
        if(!playing&&!native&&!blank&&personal){if(folder!=null)FolderRoot(this,new());else Home();return;}
        if(!playing&&!native&&!blank){if(listUrl!=Site.Home)Home();return;}
        if(CompactPlayer)lastScroll=Feed.VerticalOffset;
        RememberVisit();
        bool same=playing||native;
        Stop();rightOn=null;wide=false;blank=false;
        if(same&&personal){ShowShelf(false);return;}
        if(same&&cards.Count>0)RenderList();else LoadList();
    }
    async void Native(object s,RoutedEventArgs e){
        if(web==null||covered)return;
        if(writing)await EndEdit();
        generation++;busy=false;
        if(native){
            native=false;
            if(playing&&MediaLink.Clean(web.Source) is string normalized){
                videoUrl=normalized;Header();
                try{if(await web.ExecuteScriptAsync(PageScripts.Focus)=="true"&&!covered&&playing&&!native){mediaReady=true;BeginPreview();PreparePlayer();return;}}catch{}
                if(!covered&&current!=null)Open(current with {Url=normalized});
            }else if(personal){GoBack();}else LoadList();
        }else{
            if(personal&&!playing){
                var address=shelfWeb?.Source;
                Popup(historyFeed?HistoryUrl:Site.Allowed(address)?address!:Site.Home);return;
            }
            RememberVisit();CloseCreator();StopPreview();CloseThreads();native=true;Header();Notice.Visibility=No;Browser.Visibility=Yes;Info("原网页   ·   验证完成后可返回主题");
            if(web.Source=="about:blank"||string.IsNullOrEmpty(web.Source))web.Navigate(playing?videoUrl:listUrl);
            else if(Site.IsContent(web.Source))try{await web.ExecuteScriptAsync(PageScripts.Unfocus);}catch{}
        }
    }
    void Reload(object s,RoutedEventArgs e){
        if(covered||web==null)return;
        if(personal&&!playing&&!native){OpenShelf(shelfKind);return;}
        if(native)web.Reload();else if(playing&&current!=null)Open(current);else LoadList();
    }
    void New(object? s=null,RoutedEventArgs? e=null){
        if(covered||!ready)return;
        if(!blank||CreatorActive)RememberVisit();
        LeaveShelf();Stop();blank=true;Header();RenderSource();Empty("我们要做什么？","可以搜索关键词、输入 BV 号或粘贴站内链接。");Query.Clear();Query.Focus();Info("新建会话");
    }
    void FocusBox(object s,RoutedEventArgs e){if(!covered){Query.Focus();Query.SelectAll();SetInput(true);}}
    void InputChanged(object s,TextChangedEventArgs e){if(Hint==null||Arrow==null)return;Hint.Visibility=Wave.Visibility=Query.Text.Length==0?Yes:No;Arrow.Visibility=Query.Text.Length==0?No:Yes;}
    void SubmitKey(object s,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;Submit(s,e);}}
    void Submit(object s,RoutedEventArgs e){
        if(!ready||covered)return;
        var val=Query.Text.Trim();if(val==""){QuickMenu(Send,e);return;}
        if(MediaLink.Clean(val) is string link){EndInput();Query.Clear();Open(new Clip("视频","","",link));return;}
        if(Uri.TryCreate(val,UriKind.Absolute,out var shortUrl)&&shortUrl.Host=="b23.tv"&&Site.Allowed(val)){
            EndInput();Query.Clear();Open(new Clip("视频","","",val));return;
        }
        if(val.Contains("://")||val.Length>160){Info("请使用 BV 号、B 站普通视频链接或 160 字以内的搜索词。");return;}
        EndInput();Query.Clear();
        if(CompactPlayer){Lookup(val,1);return;}
        Search(1,val);
    }
    void SignIn(){
        if(env==null||covered)return;
        if(web!=null)web.IsMuted=true;
        LeaveShelf();Stop();blank=true;Empty("请在登录窗口完成操作");
        new Passport(env,this){Owner=this}.ShowDialog();
        if(!closed){AccountState(false);recent.Clear();History.Children.Clear();Home();ResetVisits();}
    }
    void Manage(object s,RoutedEventArgs e){
        if(covered||web==null)return;
        if(!authenticated){SignIn();return;}
        ShowSurface(AccountMenu());
    }
    async void Logout(){
            if(web==null||!ShowPanelDialog("退出当前账号？","这会清除 ThreadView 的本机登录状态、站点缓存和本次会话记录。其他浏览器不受影响。",true))return;
            ResetVisits();LeaveShelf();Stop();blank=true;recent.Clear();History.Children.Clear();cards.Clear();Rows.Children.Clear();Query.Clear();Empty("正在清除本机站点数据…");
            IsEnabled=false;
            try{await web.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllProfile);AccountState(false);Home();ResetVisits();}
            catch{Empty("未能清除全部数据","请重新打开后重试。");}finally{IsEnabled=true;}
    }
    bool wasWeb,wasNotice;
    string oldMessage="",oldDetail="";
    bool oldActions;
    void CoverClick(object s,RoutedEventArgs e){if(covered)Restore();else Cover();}
    async void Cover(){
        if(covered||web==null)return;
        CloseTools();CancelShelfRequest();ClosePhotos();if(!CompactPlayer)CloseCreator();CancelLookup();RenamePopup.IsOpen=false;if(activeMenu!=null)activeMenu.IsOpen=false;
        if(CompactPlayer)Conceal();else previewEpoch++;
        covered=true;generation++;threadStamp++;reading=false;
        wasWeb=Browser.Visibility==Yes;wasNotice=Notice.Visibility==Yes;oldMessage=Message.Text;oldDetail=Detail.Text;oldActions=Actions.Visibility==Yes;
        HideWeb();Shelf.Visibility=Visibility.Hidden;draft=Query.Text;Query.Clear();Header();Status.Text="";Empty("有什么需要处理的？");
        Fold.Focus();
        if(busy){web.Stop();return;}
        if(wasWeb){
            closingMedia=true;
            try{
                string result=Site.IsContent(web.Source)?await web.ExecuteScriptAsync(PageScripts.Pause).WaitAsync(TimeSpan.FromSeconds(2)):"false";
                if(covered&&result!="true"){web.Navigate("about:blank");wasWeb=false;busy=true;}
            }catch{if(covered&&!closed){web.Navigate("about:blank");wasWeb=false;busy=true;}}
            finally{closingMedia=false;}
        }
    }
    void Restore(){
        if(!covered||web==null||closingMedia)return;
        covered=false;Header();Query.Text=draft;Status.Text=lastStatus;
        if(busy){
            busy=false;if(personal&&!playing&&!native){OpenShelf(shelfKind);return;}if(playing||native){native=false;Header();Fail("播放已中断","可点击重试重新打开。");}else LoadList();
            return;
        }
        if(wasWeb){Notice.Visibility=No;if(playing&&!native&&mediaReady)ApplyMedia(false);else Browser.Visibility=Yes;Header();Info("已恢复视图，点击播放器继续");}
        else if(wasNotice)Empty(oldMessage,oldDetail,oldActions);else Notice.Visibility=No;
        Info(lastStatus);
    }
}
