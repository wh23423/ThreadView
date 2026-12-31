using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace ThreadView;

internal record Remark(string Name,string Body,string Time,string Likes);
internal record Conversation(int Index,Remark Top,Remark[] Children,int Total,bool Pinned);
internal record ThreadData(Conversation[] List,string Count,bool End,bool Limit);

public partial class Shell{
    static readonly string CommentScript=Script("Comments");
    bool threadOpen,latest,writing,reading;
    int threadStamp;
    ThreadData? discussion;
    HashSet<int> expanded=new();
    void CloseThreads(){
        threadStamp++;threadOpen=reading=writing=latest=false;discussion=null;expanded.Clear();
        Threads.Children.Clear();Discussion.Visibility=No;Talk.Visibility=No;
        EditToggle.Content="写评论";
    }
    async Task<string> CommentOp(string action,int index=0){
        if(web==null||closed||!playing||!Site.IsContent(web.Source))return "null";
        return await web.ExecuteScriptAsync("("+CommentScript+")("+JsonSerializer.Serialize(action)+","+index+")");
    }
    async void ToggleComments(object s,RoutedEventArgs e){
        if(covered||native||!playing||busy||web==null)return;
        if(threadOpen){
            if(writing)await EndEdit();
            threadOpen=false;threadStamp++;reading=false;wide=false;SyncPanels();return;
        }
        if(!CompactPlayer)rightOn=false;threadOpen=true;SyncPanels();ReadComments("start");
    }
    void RefreshComments(object s,RoutedEventArgs e)=>ReadComments("start");
    void MoreComments(object s,RoutedEventArgs e)=>ReadComments("more");
    void SortBest(object s,RoutedEventArgs e)=>ReadComments("best");
    void SortNew(object s,RoutedEventArgs e)=>ReadComments("new");
    async void ReadComments(string action,int index=0){
        if(reading||!threadOpen||covered||web==null||native||!playing)return;
        int seq=++threadStamp;
        bool StopReading()=>seq!=threadStamp||!threadOpen||closed||covered||native||!playing;
        reading=true;TalkStatus.Text="正在读取评论…";MoreReplies.IsEnabled=false;
        try{
            if(writing)await EndEdit();
            if(StopReading())return;
            var ok=await CommentOp(action,index);
            if(StopReading())return;
            if(action is "best" or "new"){
                if(ok!="true"){TalkStatus.Text="排序暂不可用，请重新读取。";return;}
                latest=action=="new";expanded.Clear();ThreadScroll.ScrollToTop();
            }
            Best.SetResourceReference(BackgroundProperty,latest?"Paper":"Hover");
            Latest.SetResourceReference(BackgroundProperty,latest?"Hover":"Paper");
            int count=discussion?.List.Length??0;
            var oldCount=discussion?.List.FirstOrDefault(x=>x.Index==index)?.Children.Length??0;
            for(int n=0;n<15;n++){
                await Task.Delay(n==0&&action!="start"?850:420);if(StopReading())return;
                var snapshot=JsonSerializer.Deserialize<ThreadData>(await CommentOp("read"));if(StopReading())return;
                if(snapshot==null||snapshot.List.Length==0){
                    if(n<14){if(n==4)await CommentOp("start");continue;}
                    Threads.Children.Clear();discussion=null;TalkStatus.Text="暂无可见评论，请稍后重新读取。";MoreReplies.Visibility=No;return;
                }
                if(action=="more"&&snapshot.List.Length<=count&&!snapshot.Limit&&n<7)continue;
                if(action=="expand"&&(snapshot.List.FirstOrDefault(t=>t.Index==index)?.Children.Length??0)<=oldCount&&n<5)continue;
                discussion=snapshot;
                RenderComments();
                if(action=="more"&&count>=snapshot.List.Length)TalkStatus.Text=snapshot.Limit?"更多评论需登录后查看。":"已读到当前列表末尾。";
                if(action=="expand"&&(snapshot.List.FirstOrDefault(t=>t.Index==index)?.Children.Length??0)<=oldCount)
                    TalkStatus.Text="当前只显示站点已加载的回复。";
                return;
            }
        }catch{if(!StopReading())TalkStatus.Text="读取失败，请重试。";}
        finally{if(seq==threadStamp){reading=false;MoreReplies.IsEnabled=true;}}
    }
    Button Small(string label,Action run){
        var b=new Button{Content=label,FontSize=12,Padding=new Thickness(6,4,6,4)};
        b.SetResourceReference(ForegroundProperty,"Blue");b.Click+=(_,_)=>run();return b;
    }
    StackPanel MessageView(Remark item,bool nested,bool pinned=false){
        var stack=new StackPanel{Margin=new Thickness(nested?15:2,10,3,3)};
        var top=Text("","Muted",12);
        Token(top,nested?"↳ ":"// ","Note");Token(top,item.Name,"Blue");
        if(pinned)Token(top,"  置顶","Method");
        stack.Children.Add(top);
        var body=Text(item.Body,"Ink",13);body.TextWrapping=TextWrapping.Wrap;body.Margin=new(2,6,3,4);body.LineHeight=21;
        stack.Children.Add(body);
        stack.Children.Add(Text(item.Time+(item.Likes=="0"?"":"   ·   "+item.Likes+" 赞"),"Muted",11));return stack;
    }
    void RenderComments(){
        if(discussion==null)return;
        Threads.Children.Clear();
        foreach(var topic in discussion.List){
            var stack=MessageView(topic.Top,false,topic.Pinned);
            var bar=new WrapPanel{Margin=new(0,3,0,0)};
            bool open=expanded.Contains(topic.Index);
            if(topic.Total>0)bar.Children.Add(Small(open?"收起回复":"展开 "+topic.Total+" 条回复",()=>{
                if(!expanded.Remove(topic.Index))expanded.Add(topic.Index);
                RenderComments();
                if(expanded.Contains(topic.Index)&&topic.Children.Length==0)ReadComments("expand",topic.Index);
            }));
            bar.Children.Add(Small("回复",()=>BeginEdit(topic.Index)));stack.Children.Add(bar);
            if(open){
                foreach(var reply in topic.Children)stack.Children.Add(MessageView(reply,true));
                if(topic.Total>topic.Children.Length)stack.Children.Add(Small("更多回复",()=>ReadComments("expand",topic.Index)));
            }
            var border=new Border{Child=stack,BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(0,1,0,8)};
            border.SetResourceReference(Border.BorderBrushProperty,"Line");Threads.Children.Add(border);
        }
        TalkStatus.Text="已读取 "+discussion.List.Length+" 条主评论"+(discussion.Count.Length>0?"   ·   共 "+discussion.Count:"");
        MoreReplies.Visibility=discussion.End?No:Yes;
        MoreReplies.Content=discussion.Limit?"重新检查可见评论":"加载更多评论";
    }
    async Task EndEdit(){
        try{await CommentOp("close");}catch{}
        writing=false;EditToggle.Content="写评论";
    }
    async void WriteComment(object s,RoutedEventArgs e){
        if(writing){await EndEdit();ReadComments("start");}else BeginEdit(-1);
    }
    async void BeginEdit(int index){
        if(covered||reading||web==null||!threadOpen)return;
        if(CompactPlayer){TalkStatus.Text="请先按 "+Shortcut("F6")+"，选择在中间展开画面，再打开编辑器。";return;}
        if(!authenticated){TalkStatus.Text="登录后即可使用站内编辑器。";return;}
        var stamp=threadStamp;
        try{
            if(writing)await EndEdit();
            if(stamp!=threadStamp||covered)return;
            var ok=await CommentOp(index<0?"write":"reply",index);
            if(stamp!=threadStamp||covered)return;
            if(ok=="true"){
                writing=true;EditToggle.Content="关闭编辑";
                TalkStatus.Text="请在播放区下方手动发布。下方搜索栏不会发送评论。";return;
            }
        }catch{}
        TalkStatus.Text="暂时无法调出编辑器，请使用原网页。";
    }
}
