using System.Windows;

namespace ThreadView;

public partial class Shell {
    // Only view models are kept here. Never hold on to controls, browser profiles or decoded images.
    sealed record CreatorVisit(string Mode,string Key,string Name,string Query,bool FromSearch,
        bool Popular,bool Local,bool Home,CreatorPage Page,CreatorPage? Latest,double Offset,string Status);
    sealed record ShelfVisit(ShelfKind Kind,LibraryData Data,Folder? Folder,string Filter,bool RestrictedList,
        string RootSearch,double RootOffset);
    sealed record Visit(string Url,string Keyword,int Page,bool Blank,Clip[] Cards,double Offset,
        ShelfVisit? Shelf,Clip? Video,bool Source,bool? Right,CreatorVisit? Creator,string? NativeUrl,bool Hidden);
    readonly List<Visit> past=[],ahead=[];
    bool traveling;
    Visit CaptureVisit()=>new(listUrl,keyword,page,blank,cards.ToArray(),
        Feed.IsVisible?Feed.VerticalOffset:lastScroll,
        personal?new(shelfKind,library,folder,Filter.Text,filterSubset,rootSearch,rootOffset):null,
        playing?current:null,mini?previousSource:sourceOn,rightOn,
        CreatorActive?new(creatorMode,creatorKey,creatorName,CreatorQuery.Text,creatorFromSearch,
            creatorPopular,creatorLocal,creatorHome,creatorPage,latestUploads,
            CreatorScroll.VerticalOffset,CreatorStatus.Text.Replace(" · 刷新后可继续加载","")):null,
        native&&web!=null&&Site.Allowed(web.Source)?web.Source:null,CompactPlayer&&hiddenPreview);
    void UpdateTravel(){
        BackBtn.IsEnabled=!covered&&(past.Count>0||ViewingPhotos||VideoPanelOpen||ToolsOpen);
        ForwardBtn.IsEnabled=!covered&&!ViewingPhotos&&ahead.Count>0;
    }
    void ResetVisits(){
        queue.Clear();AutoNext.IsChecked=false;CloseTools();past.Clear();ahead.Clear();ClosePhotos();UpdateTravel();
        stats.Clear();creatorCache.Clear();reactions.Clear();statToken++;
    }
    void RememberVisit(){
        if(traveling||!ready||covered||closed)return;
        if(past.Count>=40)past.RemoveAt(0);
        past.Add(CaptureVisit());ahead.Clear();UpdateTravel();
    }
    void HistoryBack(object s,RoutedEventArgs e)=>Travel(false);
    void ForwardClick(object s,RoutedEventArgs e)=>Travel(true);
    void Travel(bool forward){
        if(closed||!ready||web==null||covered||held||writing||traveling)return;
        if(ViewingPhotos){if(!forward)ClosePhotos();return;}
        if(ToolsOpen&&!forward){ToolsCloseClick(this,new());return;}
        if(VideoPanelOpen&&!forward){CloseVideoPanelClick(this,new());return;}
        var from=forward?ahead:past;
        if(from.Count==0)return;
        var destination=from[^1];from.RemoveAt(from.Count-1);
        (forward?past:ahead).Add(CaptureVisit());
        traveling=true;
        try{RestoreVisit(destination);}
        finally{traveling=false;UpdateTravel();}
    }
    void RestoreVisit(Visit v){
        bool keepVideo=playing&&!native&&v.NativeUrl==null&&v.Video!=null&&current?.Url==v.Video.Url;
        bool sameList=listUrl==v.Url&&!blank&&!v.Blank&&!busy&&v.Shelf==null&&!personal&&cards.SequenceEqual(v.Cards);
        bool keepShelf=personal&&v.Shelf?.Data==library&&!busy;
        CloseTools();CancelShelfRequest();CancelLookup();CloseCreator();CloseThreads();
        if(!keepVideo&&(playing||native||busy||v.NativeUrl!=null||v.Video!=null||!sameList))Stop();
        if(personal&&!keepShelf)LeaveShelf();
        pendingScroll=0;wide=false;
        keyword=v.Keyword;listUrl=v.Url;page=v.Page;blank=v.Blank;lastScroll=v.Offset;
        if(!keepVideo)sourceOn=v.Source;
        else previousSource=v.Source;
        rightOn=v.Right;
        cards.Clear();cards.AddRange(v.Cards);
        if(v.Shelf is {} shelf){
            personal=false;Filter.Text=shelf.Filter;personal=true;
            shelfKind=shelf.Kind;library=shelf.Data;folder=shelf.Folder;
            filterSubset=shelf.RestrictedList;rootSearch=shelf.RootSearch;rootOffset=shelf.RootOffset;
            if(!keepShelf)shelfDetached=!historyFeed;
            ShowShelf(false);
        }else if(blank){
            Header();RenderSource();Empty("我们要做什么？","可以搜索关键词、输入 BV 号或粘贴站内链接。");
        }else if(cards.Count>0){
            RenderList();
        }else if(v.Video==null&&v.NativeUrl==null)LoadList();
        if(v.NativeUrl!=null){
            native=true;current=v.Video;playing=current!=null;videoUrl=current?.Url??"";
            Notice.Visibility=No;web!.Navigate(v.NativeUrl);
        }else if(v.Video!=null&&!keepVideo)Open(v.Video,restoreHidden:v.Hidden||holdDefault);
        else if(keepVideo&&v.Hidden&&!hiddenPreview)Conceal();
        if(v.Creator is {} up){
            creatorSuspended=v.Hidden;creatorMode=up.Mode;creatorKey=up.Key;creatorName=up.Name;CreatorQuery.Text=up.Query;
            creatorFromSearch=up.FromSearch;creatorPopular=up.Popular;creatorLocal=up.Local;
            creatorHome=up.Home;creatorPage=up.Page;latestUploads=up.Latest;creatorDetached=true;
            DrawCreator(true);
            CreatorMore.Visibility=No;
            CreatorStatus.Text=up.Page.Items.Length==0&&up.Key!=""?"点击刷新重新加载":up.Status;
            if(up.Page.Next)CreatorStatus.Text+=" · 刷新后可继续加载";
            CreatorScroll.ScrollToVerticalOffset(up.Offset);
        }
        Header();
        if(!blank)Feed.ScrollToVerticalOffset(v.Offset);
    }
}
