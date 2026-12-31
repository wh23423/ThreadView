using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ThreadView;
public partial class Shell
{
    bool code=true,maskTitles=true;
    bool Masked=>code&&maskTitles;
    void MaskClick(object s,RoutedEventArgs e){
        if(covered)return;
        maskTitles=!Masked;code=true;
        if(VideoPanelOpen)SetVideoNames(!Masked);
        CodePalette();Redraw();Header();DrawHistory();Info(lastStatus);
    }
    static readonly FontFamily Mono=new("Cascadia Mono, Consolas, Microsoft YaHei UI");
    static string Script(string file){
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("ThreadView."+file+".js")!;
        return new StreamReader(stream).ReadToEnd();
    }
    void CodePalette(){
        string[] names=["Blue","Violet","Literal","Method","Note","Numeric","Gutter"];
        string[] shades=dark?["#85B9EF","#C59BE4","#D8AB8F","#DDD39D","#8EAE79","#A2D3BC","#82878C"]:["#155DBA","#843F9C","#995025","#755700","#487540","#12705A","#8C9297"];
        for(int i=0;i<names.Length;i++)Resources[names[i]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(shades[i]));
        ViewButton.Content=code?"TypeScript  高亮":"文字列表";
    }
    void ToggleCode(object s,RoutedEventArgs e){
        if(covered)return;code=!code;if(VideoPanelOpen)SetVideoNames(!Masked);CodePalette();Redraw();Header();DrawHistory();Info(lastStatus);
    }
    void Redraw(){
        if(ToolsOpen)DrawTools();if(personal)DrawShelf();else DrawCards();if(CreatorActive&&!creatorLoading)DrawCreator(false);
    }
    static string Compact(string s,int max=100){
        string line=string.Join(" ",s.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
        if(line.Length<=max)return line;
        return line[..(char.IsHighSurrogate(line[max-1])?max-1:max)]+"…";
    }
    static string Quote(string text,int length=40)=>"\""+Compact(text,length).Replace("\\","\\\\").Replace("\"","\\\"")+"\"";
    static TextBlock Text(string value,string color="Ink",double size=13){
        var t=new TextBlock{Text=value,FontFamily=Mono,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        t.SetResourceReference(ForegroundProperty,color);return t;
    }
    static void Token(TextBlock block,string value,string color="Ink"){
        var run=new Run(value);run.SetResourceReference(TextElement.ForegroundProperty,color);block.Inlines.Add(run);
    }
    int number,recordIndex;
    TextBlock Line(Panel panel,Action? action=null,string? hint=null){
        var line=new DockPanel{Height=23};
        var n=Text((++number).ToString(),"Gutter",12);
        n.Width=32;n.TextAlignment=TextAlignment.Right;n.Margin=new(0,0,17,0);
        line.Children.Add(n);
        var body=Text("",size:13);line.Children.Add(body);
        if(action==null)panel.Children.Add(line);
        else{
            var button=new Button{Content=line,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(0),ToolTip=hint};
            ToolTipService.SetInitialShowDelay(button,700);
            button.Click+=(_,_)=>action();panel.Children.Add(button);
        }
        return body;
    }
    void FileStart(string file,string label,string fn,int count){
        ResetHistoryRows();ForgetStats(Feed);Rows.Children.Clear();EndCode.Children.Clear();number=0;
        PromptBox.Visibility=SummaryBar.Visibility=code?No:Yes;
        FileBar.Visibility=code?Yes:No;FileTab.Text=file+".ts";
        FileDetail.Text=Masked?"src / workspace":label;CountLabel.Text=count+" items";
        FilterBar.Visibility=personal?Yes:No;PresentFile(file,label,count);
        if(!code)return;
        var a=Line(Rows);Token(a,"import ","Violet");Token(a,"{ ");Token(a,fn,"Method");if(Masked)Token(a,", records","Blue");Token(a," } ");Token(a,"from ","Violet");Token(a,"\"./workspace\"","Literal");Token(a,";");
        recordIndex=0;
        if(Masked){
            Line(Rows);
            var signature=Line(Rows);Token(signature,"function ","Blue");Token(signature,"resolve","Method");
            Token(signature,"(index: ");Token(signature,"number","Numeric");Token(signature,", key: ");Token(signature,"string","Numeric");Token(signature,") {");
            var local=Line(Rows);Token(local,"  const ","Blue");Token(local,"item","Blue");Token(local," = records[index];");
            var ret=Line(Rows);Token(ret,"  return ","Violet");Token(ret,"item ? ");Token(ret,fn,"Method");Token(ret,"(item, { key }) : ");Token(ret,"undefined","Blue");Token(ret,";");
            Token(Line(Rows),"}");Line(Rows);
        }
        var b=Line(Rows);Token(b,"export ","Violet");Token(b,"const ","Blue");Token(b,file,"Blue");Token(b," = [");
    }
    void FileEnd(){
        if(code){
            var end=Line(EndCode);Token(end,"]");
            if(Masked){Token(end,".");Token(end,"filter","Method");Token(end,"(");Token(end,"Boolean","Numeric");Token(end,")");}
            Token(end,";");
        }
        RenderSource();
    }
    void RecordLine(string method,string title,string author,string duration,Action click,string? detail=null,string? url=null,WatchMark? watch=null){
        var hint=title+"\n"+author+"  "+duration;
        if(code){
            var row=Line(Rows,click,detail??hint);
            void VideoMetrics(){
                if(url!=null&&row.Parent is DockPanel panel&&panel.Parent is Button host)
                    CodeStats(row,new Clip(title,author,duration,url,watch),Feed,host);
            }
            Token(row,"  ");Token(row,Masked?"resolve":method,"Method");Token(row,"(");
            if(Masked){
                int i=recordIndex++;
                Token(row,i.ToString(),"Numeric");Token(row,", ");
                Token(row,Quote(RecordAlias(url??(title+"|"+author))),"Literal");
                row.Inlines.LastInline!.Tag="video-title";Token(row,"),");
                var preview=Text("  // "+(watch!=null?watch.Position+"  ":"")+Compact(title,85)+(author.Length>0?"    ·    "+author:""),"Note",13.5);
                preview.Visibility=No;
                if(row.Parent is DockPanel parent && parent.Parent is Button button){
                    parent.Children.Add(preview);button.ToolTip=null;
                    button.MouseEnter+=(_,_)=>{row.Visibility=No;preview.Visibility=Yes;};
                    button.Click+=(_,_)=>{row.Visibility=Yes;preview.Visibility=No;};
                    button.MouseLeave+=(_,_)=>{row.Visibility=Yes;preview.Visibility=No;};
                }
                VideoMetrics();return;
            }
            Token(row,Quote(title,39),"Literal");row.Inlines.LastInline!.Tag="video-title";
            if(author.Length>0){Token(row,", ");Token(row,Quote(author,15),"Numeric");}
            Token(row,"),");
            if(url!=null)VideoMetrics();else if(duration.Length>0)Token(row,"  // "+duration,"Note");
        }else{
            var stack=new StackPanel();
            stack.Children.Add(Text(title,"Ink",14));stack.Children.Add(Text(author+"    "+duration,"Muted",12));
            var button=new Button{Content=stack,HorizontalContentAlignment=HorizontalAlignment.Stretch,ToolTip=detail??hint,Padding=new Thickness(10,10,10,10)};
            if(url!=null)QueueMenu(button,new(title,author,duration,url,watch));
            button.Click+=(_,_)=>click();Rows.Children.Add(button);
        }
    }
    void DrawCards(){
        if(personal)return;
        FileStart(keyword!=""?"results":listUrl==Popular?"trending":"index",keyword!=""?"搜索结果  ·  第 "+page+" 页":listUrl==Popular?"热门排行":"今日推荐","register",cards.Count);
        foreach(var clip in cards)RecordLine("register",clip.Title,clip.Author,clip.Time,()=>Open(clip),url:clip.Url);
        FileEnd();
    }
    void SyncPanels(){
        HomeBtn.Content=Masked?homeTask:"今日推荐";HotBtn.Content=Masked?hotTask:"热门排行";
        DynBtn.Content=Masked?activeTask:"关注动态";FavBtn.Content=Masked?libraryTask:"收藏夹";
        WatchBtn.Content=Masked?historyTask:"历史记录";
        HomeBtn.ToolTip="今日推荐";HotBtn.ToolTip="热门排行";DynBtn.ToolTip="关注动态";FavBtn.ToolTip="收藏夹";
        Hint.Text=Masked?"输入后续要求":"搜索视频，或粘贴 BV 号、B 站视频链接";
        Scope.Text=Masked?"本地访问":"视频搜索";
        DynBtn.SetResourceReference(BackgroundProperty,personal&&dynamicFeed&&!blank?"Hover":"SideBg");
        FavBtn.SetResourceReference(BackgroundProperty,personal&&shelfKind==ShelfKind.Favorites&&!blank?"Hover":"SideBg");
        WatchBtn.SetResourceReference(BackgroundProperty,personal&&historyFeed&&!blank?"Hover":"SideBg");
        bool allow=playing&&!native&&!busy&&!blank&&!covered&&Browser.Visibility==Yes;
        Talk.Visibility=allow&&!CompactPlayer?Yes:No;
        Discussion.Visibility=allow&&threadOpen?Yes:No;
        Talk.Content=threadOpen?"收起评论":"评论";
        WindowLayout();
        if(covered){Feed.Visibility=No;ViewButton.Visibility=No;}
        else {Feed.Visibility=playing&&!CompactPlayer||native?No:Yes;ViewButton.Visibility=Yes;}
    }
}
