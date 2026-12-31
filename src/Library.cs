using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
namespace ThreadView;
internal record Folder(string Name,string Count,int Index,bool Selected);
internal record Post(string Title,string Author,string Time,string Url,string Body,string[]? Pictures=null,WatchMark? Watch=null);
internal sealed class LibraryData {
    public Post[] Items{get;set;}=[];
    public Folder[] Folders{get;set;}=[];
    public bool Next{get;set;}
    public bool Prev{get;set;}
    public bool Empty{get;set;}
    public bool Login{get;set;}
    public int Page{get;set;}=1;
    public HistoryCursor? Cursor{get;set;}
}
public partial class Shell {
    static readonly string LibraryScript=Script("Shelf").Replace("/*album*/",Script("Album"));
    const string MyProfile="""
    (()=>{if(location.origin!=='https://www.bilibili.com')return null;
      return document.querySelector('.header-avatar-wrap a[href*="space.bilibili.com/"],a.header-entry-mini[href*="space.bilibili.com/"],.header-entry-mini a[href*="space.bilibili.com/"]')?.pathname.match(/^\/(\d+)/)?.[1]||null})()
    """;
    CoreWebView2? shelfWeb;
    Task<CoreWebView2>? prepareShelf;
    enum ShelfKind { Favorites, Activity, History }
    ShelfKind shelfKind;
    bool dynamicFeed=>shelfKind==ShelfKind.Activity;
    bool historyFeed=>shelfKind==ShelfKind.History;
    bool personal,filterSubset,shelfDetached;
    LibraryData library=new();
    Folder? folder;
    string rootSearch="";
    double rootOffset;
    void Dynamics(object s,RoutedEventArgs e)=>OpenShelf(ShelfKind.Activity);
    void Favorites(object s,RoutedEventArgs e)=>OpenShelf(ShelfKind.Favorites);
    void WatchHistory(object s,RoutedEventArgs e)=>OpenShelf(ShelfKind.History);
    int shelfRequest;
    bool loadingShelf;
    void CancelShelfRequest(){
        shelfRequest++;loadingShelf=false;
        Shelf.Visibility=Visibility.Hidden;
        Next.IsEnabled=Prev.IsEnabled=true;
    }
    void LeaveShelf(){
        CancelShelfRequest();ResetHistoryRows();
        if(playing||native){rightOn=null;wide=false;}
        CloseThreads();personal=false;library=new();folder=null;Filter.Clear();rootSearch="";
        Shelf.Visibility=Visibility.Hidden;
        if(shelfWeb!=null&&shelfWeb.Source!="about:blank"){shelfWeb.Stop();shelfWeb.Navigate("about:blank");}
    }
    void FolderRoot(object s,RoutedEventArgs e){
        if(covered||busy)return;
        if(loadingShelf)return;
        RememberVisit();folder=null;lastScroll=rootOffset;Filter.Text=rootSearch;ShowShelf(false);
    }
    void ClearFilter(object s,RoutedEventArgs e){
        if(busy)return;
        filterSubset=false;
        if(Filter.Text.Length>0)Filter.Clear();
        else{DrawShelf();Feed.ScrollToTop();}
    }
    void FilterChanged(object s,TextChangedEventArgs e){
        if(!personal||covered||busy)return;
        if(historyFeed&&library.Items.Length>60){
            int revision=++filterRevision;
            _=ApplyFilter(revision);
            return;
        }
        DrawShelf();Feed.ScrollToTop();
    }
    int filterRevision;
    async Task ApplyFilter(int revision){
        await Task.Delay(75);
        if(revision!=filterRevision||closed||!personal||covered||busy)return;
        DrawShelf();Feed.ScrollToTop();
    }
    void FilterPosts(object s,RoutedEventArgs e){
        if(busy)return;filterSubset=!filterSubset;DrawShelf();Feed.ScrollToTop();
    }
    void ShelfPage(int offset){
        if(busy||loadingShelf)return;
        if(historyFeed){
            if(offset>0&&library.Next)_=FetchShelf("more",null);
            return;
        }
        if(!dynamicFeed&&folder==null)return;
        if(!dynamicFeed&&!shelfDetached)RememberVisit();
        if(shelfDetached){
            if(folder!=null)_=FetchShelf("folder",folder);else if(CompactPlayer)_=FetchShelf("load",null);else OpenShelf(shelfKind);
            return;
        }
        _=FetchShelf(dynamicFeed?"more":offset>0?"next":"prev",null);
    }
    void OpenShelf(ShelfKind kind){
        if(env==null||!ready||covered)return;
        if(playing||native){rightOn=null;wide=false;}
        if(!personal||shelfKind!=kind||folder!=null||playing||CreatorActive)RememberVisit();
        shelfDetached=false;Stop();BeginPage();blank=false;keyword="";page=1;pendingScroll=0;current=null;
        shelfKind=kind;
        listUrl=historyFeed?HistoryUrl:dynamicFeed?"https://t.bilibili.com/":"https://space.bilibili.com/";
        ResetHistoryRows();library=new();cards.Clear();ForgetStats(Feed);Rows.Children.Clear();EndCode.Children.Clear();RenderSource();lastScroll=0;folder=null;filterSubset=false;
        personal=false;Filter.Clear();personal=true;rootSearch="";rootOffset=0;
        Section.Text=historyFeed?"历史记录":dynamicFeed?"关注动态":"收藏夹";Header();
        _=FetchShelf("load",null);
    }
    async Task<LibraryData?> LibraryRead(){
        if(shelfWeb==null)return null;
        return JsonSerializer.Deserialize<LibraryData>(await shelfWeb.ExecuteScriptAsync("("+LibraryScript+")('read',0)"));
    }
    void ShelfError(string title,string detail){
        if(CompactPlayer){Next.Content="加载失败，点击重试";Info(title);return;}
        busy=false;Empty(title,detail,true);Header();Info("请从左下角检查 B 站登录状态，或点击刷新。");
    }
    async Task FetchShelf(string action,Folder? choice){
        if(env==null||!personal||covered||busy||loadingShelf)return;
        BeginPage();int stamp=++shelfRequest;
        bool Gone()=>closed||covered||stamp!=shelfRequest||!personal;
        loadingShelf=true;
        bool append=action=="more";
        if(!CompactPlayer)busy=true;
        Next.IsEnabled=Prev.IsEnabled=false;
        if(!append&&!CompactPlayer)Empty("正在读取"+(Masked?"数据":choice?.Name??Section.Text)+"…");
        Info("正在同步网页内容…");
        try{
            // Keep layout active while reading lazy-loaded cards. The control is clipped by the window.
            Shelf.Visibility=Yes;
            prepareShelf??=Site.Setup(Shelf,env,_=>{},()=>{});
            shelfWeb=await prepareShelf;
            if(Gone())return;
            if(historyFeed){
                await FetchHistory(shelfWeb,append,stamp,Gone);
                return;
            }
            bool dyn=dynamicFeed;
            bool reconnect=shelfDetached;
            if(action=="load"||reconnect){
                shelfWeb.Stop();
                if(dyn)shelfWeb.Navigate("https://t.bilibili.com/");
                else{
                    shelfWeb.Navigate(Site.Home);
                    string? uid=null;
                    for(int i=0;i<24&&uid==null;i++){
                        await Task.Delay(300);if(Gone())return;
                        if(!Site.IsContent(shelfWeb.Source))continue;
                        uid=JsonSerializer.Deserialize<string>(await shelfWeb.ExecuteScriptAsync(MyProfile));
                        if(Gone())return;
                    }
                    if(string.IsNullOrWhiteSpace(uid)||!uid.All(char.IsAsciiDigit)){
                        ShelfError("还没有读取到账号","请从左下角登录后再打开收藏夹。");return;
                    }
                    shelfWeb.Navigate("https://space.bilibili.com/"+uid+"/favlist");
                }
            }else{
                var ok=await shelfWeb.ExecuteScriptAsync("("+LibraryScript+")("+JsonSerializer.Serialize(action)+","+(choice?.Index??0)+")");
                if(Gone())return;
                if(ok!="true"){ShowShelf(false);Info("当前页面没有更多内容，或目录已更新，请刷新。");return;}
            }
            var target=action=="next"?library.Page+1:action=="prev"?library.Page-1:0;
            for(int i=0;i<24;i++){
                await Task.Delay(i==0&&action!="load"?850:390);if(Gone())return;
                if(!shelfWeb.Source.StartsWith(dyn?"https://t.bilibili.com/":"https://space.bilibili.com/",StringComparison.Ordinal))continue;
                var snap=await LibraryRead();if(Gone())return;
                if(snap==null)continue;
                if(snap.Login){ShelfError("请先登录","从左下角登录 B 站后再查看。");return;}
                if(!dyn){
                    if(snap.Folders.Length==0)continue;
                    if(reconnect&&choice!=null){
                        choice=snap.Folders.FirstOrDefault(f=>f.Name==choice.Name);
                        if(choice==null){ShelfError("目录已更新","请刷新收藏夹。");return;}
                        reconnect=false;shelfDetached=false;
                        await shelfWeb.ExecuteScriptAsync("("+LibraryScript+")('folder',"+choice.Index+")");
                        continue;
                    }
                    if(choice!=null&&!snap.Folders.Any(f=>f.Index==choice.Index&&f.Selected))continue;
                    if(target>0&&snap.Page!=target)continue;
                    if(action!="load"&&snap.Items.Length==0&&i<(snap.Empty?4:12))continue;
                    if(action=="load"&&i<2)continue;
                    if(choice!=null)folder=choice;
                    library=snap;
                }else{
                    if(snap.Items.Length==0&&!snap.Empty)continue;
                    if(append){
                        int count=library.Items.Length;
                        library.Items=library.Items.Concat(snap.Items).DistinctBy(x=>(x.Title,x.Author,x.Url,x.Pictures?.FirstOrDefault())).ToArray();
                        if(count==library.Items.Length&&i<9)continue;
                        if(count==library.Items.Length)library.Next=false;
                    }else{library=snap;shelfDetached=false;}
                }
                if(!append){lastScroll=0;Filter.Clear();}
                else lastScroll=Feed.VerticalOffset;
                busy=false;ShowShelf(false);return;
            }
            if(action!="load"){busy=false;ShowShelf(false);Info("暂时没有新内容，请稍后重试。");}
            else ShelfError("暂时没有读取到内容","请检查网络或完成站点验证。");
        }catch{if(!Gone())ShelfError("加载失败","请检查网络并刷新。");}
        finally{
            if(stamp==shelfRequest){
                loadingShelf=false;
                if(!closed){Shelf.Visibility=Visibility.Hidden;if(!playing)busy=false;Next.IsEnabled=Prev.IsEnabled=true;}
            }
        }
    }
    void ShowShelf(bool reset){
        if(!personal||covered)return;
        if(historyFeed&&!busy&&!library.Empty&&library.Items.Length==0){
            // A previous request may have been interrupted by navigation.
            _=FetchShelf("load",null);return;
        }
        Section.Text=historyFeed?"历史记录":dynamicFeed?"关注动态":folder==null?"收藏夹":"收藏夹   /   "+folder.Name;
        Prompt.Text=Section.Text;
        Header();DrawShelf();Notice.Visibility=No;
        Feed.ScrollToVerticalOffset(reset?0:lastScroll);
        Info(historyFeed?"按观看时间倒序排列，点击继续播放":dynamicFeed?"点击投稿可播放，点击文字动态可展开":"点击目录查看收藏内容   ·   "+Shortcut("Alt+←")+" 返回上一级");
    }
    void DrawShelf(){
        if(historyFeed){DrawWatchHistory();return;}
        bool root=!dynamicFeed&&folder==null;
        OnlyVideos.Visibility=dynamicFeed?Yes:No;
        OnlyVideos.ToolTip=null;
        OnlyVideos.Content=filterSubset?"显示全部":"只看视频";
        UpFolder.Visibility=folder!=null?Yes:No;
        FilterHint.Text=Masked?"Filter…":root?"按名称筛选收藏夹":"筛选已加载的标题、作者或内容";
        FilterHint.Visibility=Filter.Text.Length==0?Yes:No;
        bool Hit(string text)=>text.Contains(Filter.Text.Trim(),StringComparison.CurrentCultureIgnoreCase);
        if(root){
            var folders=library.Folders.Where(f=>Hit(f.Name)).ToList();
            FileStart("collections","收藏夹","folder",folders.Count);
            foreach(var f in folders)RecordLine("folder",f.Name,"",f.Count,()=>{
                if(busy||loadingShelf)return;rootOffset=Feed.VerticalOffset;rootSearch=Filter.Text;
                RememberVisit();_=FetchShelf("folder",f);
            });
            if(folders.Count==0)Rows.Children.Add(Text("    // 未找到匹配的目录","Note"));
        }else{
            var items=library.Items.Where(p=>Hit(p.Title+" "+p.Author+" "+p.Body)&&(!filterSubset||MediaLink.Clean(p.Url)!=null)).ToArray();
            FileStart(dynamicFeed?"activity":"bookmarks",dynamicFeed?"关注动态":"收藏夹   /   "+folder?.Name+"   /   第 "+library.Page+" 页","entry",items.Length);
            foreach(var p in items){
                var u=MediaLink.Clean(p.Url);
                if(u!=null)RecordLine("entry",p.Title,p.Author,p.Time,()=>Open(new Clip(p.Title,p.Author,p.Time,u)),p.Title+"\n"+p.Author+"  "+p.Time+"\n"+Compact(p.Body,180),u);
                if(u==null||p.Pictures is {Length:>0}){
                    int count=p.Pictures?.Length??0;
                    var more=PostDetail(p.Body.Length==0&&count==0?"此条目不是可播放的普通视频。":p.Body,p.Pictures,55);
                    void Toggle()=>more.Visibility=more.Visibility==Yes?No:Yes;
                    if(u==null)RecordLine("entry",p.Title,p.Author,p.Time,Toggle);
                    if(count>0){
                        var link=Line(Rows,Toggle,"查看 "+count+" 张配图");
                        Token(link,"  // assets["+count+"]","Note");
                    }
                    Rows.Children.Add(more);
                }
            }
            if(items.Length==0)Rows.Children.Add(Text("    // 暂无匹配内容","Note"));
        }
        FileEnd();
        Prev.Visibility=!root&&!dynamicFeed&&library.Prev?Yes:No;
        Next.Visibility=!root&&library.Next?Yes:No;
        Next.Content=dynamicFeed?"加载更多":"下一页";
        if(shelfDetached&&!root){
            Prev.Visibility=No;Next.Visibility=Yes;Next.Content="刷新列表";
        }
        Next.IsEnabled=Prev.IsEnabled=!busy;
    }
}
