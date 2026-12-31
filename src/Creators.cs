using Microsoft.Web.WebView2.Core;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ThreadView;

internal sealed class CreatorItem {
    public string Id{get;set;}="";
    public string Title{get;set;}="";
    public string Body{get;set;}="";
    public string[] Pictures{get;set;}=[];
    public string Image{get;set;}="";
    public string Meta{get;set;}="";
    public string Url{get;set;}="";
    public string Views{get;set;}="";
    public string Duration{get;set;}="";
}
internal sealed class CreatorPage {
    public CreatorItem[] Items{get;set;}=[];
    public string Name{get;set;}="";
    public bool Next{get;set;}
    public bool Popular{get;set;}
    public bool Empty{get;set;}
    public bool Blocked{get;set;}
}
public partial class Shell {
    static readonly string CreatorScript=Script("Creators").Replace("/*album*/",Script("Album"));
    Task<CoreWebView2>? creatorInit;
    CoreWebView2? creatorWeb;
    string creatorMode="",creatorKey="",creatorName="";
    bool creatorPopular,creatorLocal,creatorLoading,creatorFromSearch;
    int creatorTicket;
    CreatorPage creatorPage=new();
    CreatorPage? latestUploads;
    bool creatorHome,creatorDetached;
    // Keep recent successful lists in memory only. Never show one for a different UID.
    readonly Dictionary<(string Mode,string Uid,bool Popular),(CreatorPage Page,string Name,DateTime Until)> creatorCache=new();
    void CacheCreator(string mode,string uid,CreatorPage page){
        if(mode=="search"||page.Items.Length==0)return;
        if(creatorCache.Count>=25)creatorCache.Remove(creatorCache.Keys.First());
        creatorCache[(mode,uid,page.Popular)]=(page,creatorName,DateTime.UtcNow.AddMinutes(10));
    }
    bool RestoreCreator(string mode,string uid,bool popular){
        if(!creatorCache.TryGetValue((mode,uid,popular),out var old)||old.Until<DateTime.UtcNow)return false;
        creatorPage=new CreatorPage{Items=old.Page.Items,Name=old.Name,Popular=popular};
        creatorName=old.Name;creatorHome=false;DrawCreator(true);
        CreatorStatus.Text+=" · 缓存";
        return true;
    }
    bool CreatorActive=>creatorMode!="";
    bool CreatorSearching=>creatorMode=="search";
    bool CreatorVisible=>CreatorActive&&!creatorSuspended;
    bool CreatorToolbar=>CreatorVisible||playing&&!native&&CanSee;

    void LayoutCreator(){
        FileTools.Visibility=CreatorToolbar?No:Yes;
        CreatorTools.Visibility=CreatorToolbar?Yes:No;
        CreatorPane.Visibility=CreatorVisible?Yes:No;
        if(VideoPanelOpen&&!CanInspectVideo)HideVideoPanel();
        if(VideoPanelOpen)BinaryHint.Visibility=SourceView.Visibility=No;
        CreatorPath.SetResourceReference(ForegroundProperty,VideoPanelOpen?"Link":"Ink");
        if(CreatorVisible){
            BinaryHint.Visibility=SourceView.Visibility=No;
            if(!threadOpen)TabLabel.Text=CreatorSearching?"users.ts":creatorMode=="posts"?"activity.ts":"uploads.ts";
        }
        CreatorSearchBox.Visibility=CreatorSearching?Yes:No;
        CreatorCaption.Text=CreatorSearching?"UP 搜索":CreatorActive
            ?(creatorFromSearch?"‹  ":"")+(Masked?(creatorMode=="posts"?"activity.ts":"uploads.ts"):creatorName.Length>0?creatorName:"UP 主页")
            :"… / "+fileName;
        CreatorPath.ToolTip=Masked&&CreatorActive&&creatorName.Length>0?creatorName:creatorFromSearch&&!CreatorSearching?"返回 UP 搜索结果":CreatorActive?"UP 搜索":VideoPanelOpen?"收起视频参数":"查看当前视频参数";
        CreatorSort.Visibility=CreatorVideos.Visibility=CreatorPosts.Visibility=CreatorSearching?No:Yes;
        SortLabel.Text=creatorPopular?"播放量":"时间";
        CreatorSort.ToolTip=creatorPopular?"切换到最新发布":"切换到最多播放";
        CreatorVideos.ToolTip=creatorMode=="videos"?"收起投稿列表":"查看 UP 主投稿";
        CreatorVideos.SetResourceReference(ForegroundProperty,creatorMode=="videos"?"Link":"Ink");
        CreatorPosts.SetResourceReference(ForegroundProperty,creatorMode=="posts"?"Link":"Ink");
        CreatorEye.Visibility=CreatorSearching?No:Yes;
        CreatorEye.Content=Masked?"\uE7B3":"\uE890";
        UpSearchButton.SetResourceReference(BackgroundProperty,CreatorSearching?"Hover":"SideBg");
    }
    void CancelCreator(){
        creatorTicket++;creatorLoading=false;
        CreatorBrowser.Visibility=Visibility.Hidden;
        if(creatorWeb!=null&&!closed){
            try{creatorWeb.Stop();if(creatorWeb.Source!="about:blank")creatorWeb.Navigate("about:blank");}
            catch(InvalidOperationException){creatorWeb=null;creatorInit=null;}
        }
    }
    void CloseCreator(){
        if(!CreatorActive)return;
        creatorSuspended=false;savedCreatorOffset=null;
        CancelCreator();creatorMode=creatorKey=creatorName="";
        creatorPopular=creatorLocal=creatorFromSearch=false;
        latestUploads=null;creatorHome=false;creatorPage=new();ForgetStats(CreatorScroll);CreatorRows.Children.Clear();CreatorQuery.Clear();
    }
    void CloseCreatorClick(object s,RoutedEventArgs e){RememberVisit();CloseCreator();Header();}
    void CreatorBack(object s,RoutedEventArgs e){
        if(!CreatorActive){ToggleVideoPanel(s,e);return;}
        if(creatorFromSearch&&past.LastOrDefault()?.Creator?.Mode=="search"){Travel(false);return;}
        bool results=creatorFromSearch;
        SearchCreators(s,e);
        if(results&&CreatorQuery.Text.Trim().Length>0)RunCreatorSearch(s,e);
    }
    void SearchCreators(object s,RoutedEventArgs e){
        if(covered||closed||!ready||writing)return;
        CloseTools();creatorSuspended=false;savedCreatorOffset=null;
        if(!CreatorSearching)RememberVisit();
        if(threadOpen)CloseThreads();
        if(!CreatorSearching){
            CancelCreator();creatorMode="search";creatorKey=creatorName="";
            creatorFromSearch=creatorPopular=creatorLocal=false;
            latestUploads=null;creatorHome=false;creatorPage=new();ForgetStats(CreatorScroll);CreatorRows.Children.Clear();
            CreatorStatus.Text="输入昵称查找，或直接打开 UID 对应的空间。";
            CreatorMore.Visibility=No;
        }
        rightOn=true;Header();
        Dispatcher.InvokeAsync(()=>{if(CreatorSearching){CreatorQuery.Focus();CreatorQuery.SelectAll();}});
    }
    void CreatorKey(object s,KeyEventArgs e){
        if(e.Key==Key.Enter){e.Handled=true;RunCreatorSearch(s,e);}
    }
    void RunCreatorSearch(object s,RoutedEventArgs e){
        string q=CreatorQuery.Text.Trim();
        var uid=Regex.Match(q,@"^(?:uid\s*[:：]?\s*)?([1-9][0-9]{0,19})$",RegexOptions.IgnoreCase);
        if(!uid.Success)uid=Regex.Match(q,@"^(?:https?://)?space\.bilibili\.com/([1-9][0-9]{0,19})(?:[/?#].*)?$",RegexOptions.IgnoreCase);
        if(uid.Success){
            creatorFromSearch=false;
            _=LoadCreator("videos",uid.Groups[1].Value);return;
        }
        if(q.Length is 0 or >80||q.Contains("://")||q.Any(char.IsControl)){
            CreatorStatus.Text="请输入昵称、数字 UID 或 B 站个人空间链接。";return;
        }
        _=LoadCreator("search",q);
    }
    void OpenCreatorVideos(object s,RoutedEventArgs e){
        if(creatorMode=="videos"){CloseCreatorClick(s,e);return;}
        _=LoadCreator("videos",creatorKey);
    }
    void OpenCreatorPosts(object s,RoutedEventArgs e){
        if(creatorMode=="posts"){CloseCreatorClick(s,e);return;}
        _=LoadCreator("posts",creatorKey);
    }
    void SortCreator(object s,RoutedEventArgs e)=>_=LoadCreator("videos",creatorKey,!creatorPopular);
    void CreatorMoreClick(object s,RoutedEventArgs e){
        if(!creatorLoading&&creatorPage.Next)_=LoadCreator(creatorMode,creatorKey,creatorPopular,true);
    }
    void RefreshCreatorClick(object s,RoutedEventArgs e){
        if(CreatorSearching)RunCreatorSearch(s,e);
        else _=LoadCreator(creatorMode,creatorKey,creatorPopular);
    }
    void CreatorMaskClick(object sender,RoutedEventArgs e)=>MaskClick(sender,e);
    static string CreatorCommand(string mode,string key,string action)=>
        "("+CreatorScript+")("+JsonSerializer.Serialize(mode)+","+JsonSerializer.Serialize(key)+","+JsonSerializer.Serialize(action)+")";
    static bool CreatorId(string? value)=>value is {Length:>0 and <=20}&&value.All(char.IsAsciiDigit);
    static double ViewCount(CreatorItem card){
        var s=card.Views.Replace(",","").Trim();
        if(!double.TryParse(s.TrimEnd('万','亿','+'),NumberStyles.Float,CultureInfo.InvariantCulture,out var number))return -1;
        return number*(s.Contains('亿')?100000000:s.Contains('万')?10000:1);
    }
    async Task LoadCreator(string mode,string key,bool popular=false,bool append=false){
        if(closed||covered||env==null||web==null||mode=="")return;
        bool same=creatorMode==mode&&key==creatorKey;
        bool sorting=same&&mode=="videos"&&popular!=creatorPopular;
        if(!append&&(!same||sorting)&&!(CreatorSearching&&creatorKey==""&&mode=="search"))RememberVisit();
        var prior=same?creatorPage:new CreatorPage();
        bool reuse=!creatorDetached&&(append||sorting&&!creatorLocal&&!creatorLoading&&prior.Items.Length>0);
        creatorDetached=false;
        if(sorting&&!popular&&creatorLocal&&latestUploads!=null){
            creatorPopular=creatorLocal=false;creatorPage=new CreatorPage{Items=latestUploads.Items,Name=latestUploads.Name};
            CreatorMore.Visibility=No;DrawCreator(true);LayoutCreator();return;
        }
        int ticket=++creatorTicket;
        bool Stale()=>closed||covered||ticket!=creatorTicket;
        if(!same){
            latestUploads=null;creatorHome=false;creatorPage=new();ForgetStats(CreatorScroll);CreatorRows.Children.Clear();CreatorScroll.ScrollToTop();
            if(key!=creatorKey||CreatorSearching)creatorName="";
        }
        creatorMode=mode;creatorKey=key;creatorPopular=popular;
        creatorLoading=true;creatorLocal=false;rightOn=true;
        CreatorStatus.Text=append?"正在加载更多…":CreatorSearching?"正在查找 UP 主…":mode=="posts"?"正在读取动态…":"正在读取投稿…";
        CreatorMore.Visibility=No;WindowLayout();
        try{
            if(mode!="search"&&key==""){
                for(int i=0;i<24;i++){
                    if(Stale()||!playing||native) return;
                    if(mediaReady&&Site.IsContent(web.Source)){
                        var owner=JsonSerializer.Deserialize<string>(await web.ExecuteScriptAsync(CreatorCommand("owner","","read")));
                        if(Stale())return;
                        if(CreatorId(owner)){key=creatorKey=owner!;break;}
                    }
                    await Task.Delay(240);
                }
                if(Stale())return;
                if(key.Length==0){CreatorStatus.Text="暂未识别 UP 主，请刷新或使用 UP 搜索。";return;}
            }
            if(mode!="search"&&!CreatorId(key))return;
            string url=mode=="search"?"https://search.bilibili.com/upuser?keyword="+Uri.EscapeDataString(key):
                "https://space.bilibili.com/"+key+(mode=="posts"?"/dynamic":"/upload/video");
            CreatorBrowser.Visibility=Yes;
            creatorInit??=Site.Setup(CreatorBrowser,env,_=>{},()=>{});
            var view=await creatorInit;
            if(Stale())return;
            creatorWeb=view;
            async Task<string> Op(string action)=>await view.ExecuteScriptAsync(CreatorCommand(mode,key,action)).WaitAsync(TimeSpan.FromSeconds(4));
            if(reuse){
                string ok=await Op(append?"next":popular?"popular":"latest");
                if(Stale())return;
                if(ok!="true")throw new InvalidOperationException();
            }else{
                // Ignore the previous document even when refreshing the exact same URL.
                view.Stop();
                await view.ExecuteScriptAsync("window.__tvLeaving=true");
                if(Stale())return;
                view.Navigate(url);
            }
            bool changedSort=reuse&&sorting;
            bool home=reuse&&new Uri(view.Source).AbsolutePath.TrimEnd('/')=="/"+key;
            CreatorPage? latest=latestUploads;
            if(mode=="videos"&&prior.Items.Length>0&&!prior.Popular)latest=prior;
            CreatorPage beforeSort=prior;
            int changedAt=reuse?0:-1;
            for(int i=0;i<38;i++){
                await Task.Delay(i==0&&reuse?600:340);
                if(Stale())return;
                var page=JsonSerializer.Deserialize<CreatorPage>(await Op("read"));
                if(Stale())return;
                if(page==null)continue;
                if(page.Name.Length>0)creatorName=page.Name;
                if(page.Blocked){
                    if(mode=="videos"&&!home&&!append&&page.Name.Length>0){
                        home=true;changedSort=false;
                        await view.ExecuteScriptAsync("window.__tvLeaving=true");
                        if(Stale())return;
                        view.Navigate("https://space.bilibili.com/"+key+"/");
                        continue;
                    }
                    break;
                }
                if(page.Items.Length==0&&(!page.Empty||i<10)){
                    if(i>=15&&mode=="videos"&&home)break;
                    continue;
                }
                if(page.Items.Length==0&&!append&&RestoreCreator(mode,key,popular))return;
                if(mode=="videos"&&!page.Popular&&!append&&!changedSort&&page.Items.Length>0){
                    latest=page;
                    CacheCreator(mode,key,page);
                }
                if(mode=="videos"&&page.Popular!=popular){
                    if(!changedSort){
                        beforeSort=page;
                        var ok=await Op(popular?"popular":"latest");
                        if(Stale())return;
                        if(ok!="true")break;
                        changedSort=true;changedAt=i;
                    }
                    continue;
                }
                if(changedSort){
                    // The selected tab changes before Bilibili replaces the previous cards.
                    var old=beforeSort.Items.Take(page.Items.Length).Select(v=>MediaLink.Clean(v.Url));
                    bool unchanged=page.Items.Select(v=>MediaLink.Clean(v.Url)).SequenceEqual(old);
                    if(unchanged&&i-changedAt<10)continue;
                    if(unchanged&&popular&&latest?.Items.Length>0)break;
                    if(unchanged&&!popular&&latest?.Items.Length>0){page=new CreatorPage{Items=latest.Items,Name=latest.Name};}
                    if(unchanged&&!popular&&prior.Popular&&latest==null)break;
                }
                if(append){
                    var combined=prior.Items.Concat(page.Items).DistinctBy(item=>(item.Id,item.Url,item.Title,item.Meta,item.Pictures.FirstOrDefault())).ToArray();
                    if(combined.Length==prior.Items.Length){
                        if(i<12)continue;
                        CreatorStatus.Text="暂时没有更多内容，可重新加载。";return;
                    }
                    page.Items=combined;
                }
                if(mode=="videos"){
                    if(!page.Popular)latestUploads=page;
                    else if(latest?.Items.Length>0)latestUploads=latest;
                }
                CacheCreator(mode,key,page);
                creatorHome=home;creatorPage=page;DrawCreator(!append);return;
            }
            if(!append&&RestoreCreator(mode,key,popular))return;
            if(!popular&&latest?.Items.Length>0&&!append){
                creatorPage=latest;DrawCreator(true);CreatorStatus.Text+=" · 已保留上次结果";return;
            }
            if(popular&&!append&&latest?.Items.Length>0){
                creatorPage=latestUploads=latest;creatorLocal=true;creatorHome=false;DrawCreator(true);return;
            }
            if(sorting)creatorPopular=prior.Popular;
            CreatorStatus.Text="暂未读到内容，请检查登录或稍后刷新。";
        }catch(Exception){
            if(Stale())return;
            if(sorting)creatorPopular=prior.Popular;
            if(creatorInit?.IsFaulted==true)creatorInit=null;
            if(!append&&RestoreCreator(mode,key,creatorPopular))return;
            CreatorStatus.Text="读取失败，请稍后刷新。";
        }finally{
            if(!Stale()){
                creatorLoading=false;CreatorBrowser.Visibility=Visibility.Hidden;
                CreatorMore.Visibility=creatorPage.Next&&!creatorLocal?Yes:No;
                LayoutCreator();
            }
        }
    }
}
