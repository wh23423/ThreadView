using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ThreadView;
public partial class Shell {
    enum ToolTab { Parts,Marks,Queue }
    ToolTab toolTab;
    bool ToolsOpen=>PlaybackTools.Visibility==Yes;
    int toolTicket;
    void BookmarksClick(object s,RoutedEventArgs e)=>ShowTools(ToolTab.Marks);
    void QueueClick(object s,RoutedEventArgs e)=>ShowTools(ToolTab.Queue);
    void PartsClick(object s,RoutedEventArgs e)=>ShowTools(ToolTab.Parts);
    void ToolsCloseClick(object s,RoutedEventArgs e){CloseTools();Header();}
    void CloseTools(){
        if(!ToolsOpen)return;
        toolTicket++;PlaybackTools.Visibility=No;
        ToolInput.Clear();ToolRows.Children.Clear();directory=null;
    }
    bool CanSample=>!closed&&web!=null&&playing&&!native&&mediaReady&&CanSee&&!held&&current!=null;
    void ShowTools(ToolTab tab){
        if(covered||closed||writing||held||!ready)return;
        CloseTools();CloseThreads();HideVideoPanel();CloseCreator();
        toolTab=tab;rightOn=true;
        PlaybackTools.Visibility=Yes;
        PartsTab.IsEnabled=CanSample;
        foreach(var button in new[]{PartsTab,MarksTab,QueueTab})
            button.SetResourceReference(ForegroundProperty,button==(tab==ToolTab.Parts?PartsTab:tab==ToolTab.Marks?MarksTab:QueueTab)?"Link":"Ink");
        AutoNext.Visibility=tab==ToolTab.Queue?Yes:No;
        SaveMark.Visibility=tab==ToolTab.Marks?Yes:No;
        ToolInputBox.Visibility=tab==ToolTab.Queue||tab==ToolTab.Marks&&!CanSample?No:Yes;
        PartNavigation.Visibility=tab==ToolTab.Parts?Yes:No;
        ToolHint.Text=tab==ToolTab.Parts?"搜索分集名、P 号或章节":"当前位置的备注（选填）";
        ToolHint.Visibility=Yes;
        Header();ToolsScroll.ScrollToTop();
        DrawTools();
        if(tab==ToolTab.Parts)ReadDirectory();
    }
    void ToolInputChanged(object s,TextChangedEventArgs e){
        if(!ToolsOpen)return;
        ToolHint.Visibility=ToolInput.Text.Length==0?Yes:No;
        if(toolTab==ToolTab.Parts){DrawTools();ToolsScroll.ScrollToTop();}
    }
    void ToolInputKey(object s,KeyEventArgs e){
        if(e.Key!=Key.Enter||toolTab!=ToolTab.Marks)return;
        e.Handled=true;SaveMarkClick(s,e);
    }
    void DrawTools(){
        ToolRows.Children.Clear();
        if(toolTab==ToolTab.Parts)DrawDirectory();
        else if(toolTab==ToolTab.Marks)DrawMarks();
        else DrawQueue();
    }
    Button SmallAction(string text,string hint,Action action){
        var button=new Button{Content=text,ToolTip=hint,Width=27,Height=29,Padding=new(0)};
        if(text=="\uE8C8")button.Style=(Style)Resources["Glyph"];
        button.Click+=(_,_)=>action();return button;
    }
    Button ToolRow(string label,string details,string name,Action play,params Button[] actions){
        var row=new DockPanel{Margin=new(0,1,0,1)};
        var commands=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var a in actions)commands.Children.Add(a);
        DockPanel.SetDock(commands,Dock.Right);row.Children.Add(commands);
        var content=new StackPanel();
        var caption=Text(Masked?label:name,"Ink",13);content.Children.Add(caption);
        if(details!="")content.Children.Add(Text(details,"Gutter",11.5));
        var link=new Button{Content=content,Padding=new(6,6,2,6),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        if(Masked){
            link.MouseEnter+=(_,_)=>{caption.Text="// "+name;caption.SetResourceReference(ForegroundProperty,"Note");};
            link.MouseLeave+=(_,_)=>{caption.Text=label;caption.SetResourceReference(ForegroundProperty,"Ink");};
        }
        if(!Masked)link.ToolTip=name;
        link.Click+=(_,_)=>play();
        row.Children.Add(link);ToolRows.Children.Add(row);return link;
    }

    sealed record TimeMark(string Url,int Seconds,string Title,string Note);
    static string MarksPath=>Path.Combine(Site.Root,"bookmarks.json");
    List<TimeMark>? marks;
    bool LoadMarks(){
        if(marks!=null)return true;
        try{
            var saved=File.Exists(MarksPath)?JsonSerializer.Deserialize<TimeMark[]>(File.ReadAllText(MarksPath))??[]:[];
            marks=saved.Where(m=>m?.Url!=null&&m.Title!=null&&m.Note!=null&&m.Seconds>=0&&MediaLink.Clean(m.Url)==m.Url).ToList();
            return true;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException){
            Info("无法读取本地书签，原文件已保留");return false;
        }
    }
    bool CommitMarks(List<TimeMark> updated){
        try{
            Directory.CreateDirectory(Site.Root);
            File.WriteAllText(MarksPath+".tmp",JsonSerializer.Serialize(updated));
            File.Move(MarksPath+".tmp",MarksPath,true);marks=updated;
            if(ToolsOpen&&toolTab==ToolTab.Marks)DrawTools();
            return true;
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){
            Info("无法写入书签，请检查本地目录权限");return false;
        }
    }
    async void SaveMarkClick(object s,RoutedEventArgs e){
        if(!CanSample||MediaLink.Clean(web!.Source) is not string url){Info("请等待播放器就绪");return;}
        if(!LoadMarks())return;
        int stamp=generation,epoch=previewEpoch;
        string note=ToolsOpen&&toolTab==ToolTab.Marks?ToolInput.Text.Trim():"";
        try{
            var raw=await web.ExecuteScriptAsync(SampleScript).WaitAsync(TimeSpan.FromSeconds(3));
            if(!CanSample||stamp!=generation||epoch!=previewEpoch||MediaLink.Clean(web.Source)!=url)return;
            var sample=JsonSerializer.Deserialize<PlayerSample>(raw);
            if(sample==null){Info("请等待播放器就绪");return;}
            string link=MediaLink.At(url,sample.Page,sample.Elapsed);
            string id=new Uri(url).Segments.Last().Trim('/');
            var title=stats.GetValueOrDefault(id).Data?.Title??current!.Title;
            var old=marks!.FirstOrDefault(m=>m.Url==link);
            var mark=new TimeMark(link,sample.Elapsed,title,note.Length>0?note:old?.Note??"");
            if(!CommitMarks([mark,..marks!.Where(m=>m.Url!=link)]))return;
            if(ToolsOpen&&toolTab==ToolTab.Marks){if(ToolInput.Text.Trim()==note)ToolInput.Clear();ToolsScroll.ScrollToTop();}
            Info("书签已保存  ·  P"+sample.Page+"  "+PlaybackTime(sample.Elapsed));
        }catch(Exception){if(!closed&&stamp==generation)Info("无法读取当前进度，请重试");}
    }
    void DrawMarks(){
        if(!LoadMarks()){ToolsStatus.Text="本地书签读取失败";return;}
        ToolsStatus.Text=$"{marks!.Count} 个本机书签   ·   {Shortcut("Ctrl+Shift+B")} 保存当前进度";
        foreach(var mark in marks){
            var caption=mark.Note.Length==0?mark.Title:mark.Note+"  ·  "+mark.Title;
            ToolRow(RecordAlias(mark.Url),"P"+MediaLink.Part(mark.Url)+"   "+PlaybackTime(mark.Seconds),caption,
                ()=>Open(new(mark.Title,"","",mark.Url)),
                SmallAction("\uE8C8","复制带进度链接",()=>CopyValue(mark.Url)),
                SmallAction("×","移除书签",()=>CommitMarks(marks.Where(m=>m!=mark).ToList())));
        }
    }

    readonly List<Clip> queue=[];
    void QueueMenu(FrameworkElement host,Clip clip){
        host.PreviewMouseRightButtonUp+=(_,e)=>{
            if(covered||held||writing||MediaLink.Clean(clip.Url)==null)return;
            e.Handled=true;
            MenuAt(host,("加入待播",()=>Enqueue(clip)),("查看待播队列",()=>ShowTools(ToolTab.Queue)),("复制视频链接",()=>CopyValue(clip.Url)));
        };
    }
    void Enqueue(Clip clip){
        var key=MediaLink.PartKey(clip.Url);
        if(queue.Any(c=>MediaLink.PartKey(c.Url)==key)){Info("该分 P 已在待播队列中");return;}
        queue.Add(clip);QueueChanged();Info($"已加入待播  ·  {queue.Count} 条");
    }
    void QueueChanged(){
        if(ToolsOpen&&toolTab==ToolTab.Queue)DrawTools();
    }
    void PlayQueued(Clip clip){
        if(covered||closed||web==null||held||writing||!queue.Remove(clip))return;
        Open(clip);
    }
    void DrawQueue(){
        AutoNext.IsEnabled=!holdDefault;
        ToolsStatus.Text=holdDefault?"关闭「打开时隐藏画面」后可启用连播":queue.Count==0?"右键点击视频行，选择「加入待播」":$"{queue.Count} 条待播   ·   点击播放一次";
        foreach(var clip in queue){
            void Move(int delta){
                int i=queue.IndexOf(clip),j=i+delta;
                if(i<0||j<0||j>=queue.Count)return;
                (queue[i],queue[j])=(queue[j],queue[i]);QueueChanged();
            }
            var up=SmallAction("↑","上移",()=>Move(-1));up.IsEnabled=clip!=queue[0];
            var down=SmallAction("↓","下移",()=>Move(1));down.IsEnabled=clip!=queue[^1];
            ToolRow(RecordAlias(clip.Url),"P"+MediaLink.Part(clip.Url)+"   "+clip.Time,clip.Title,
                ()=>PlayQueued(clip),up,down,SmallAction("×","从待播移除",()=>{queue.Remove(clip);QueueChanged();}));
        }
    }
    bool pollingQueue;
    int armedEpoch=-1;
    void AutoNextClick(object s,RoutedEventArgs e){armedEpoch=-1;CheckQueue();}
    bool CanAdvance=>AutoNext.IsChecked==true&&queue.Count>0&&CanSample&&!writing&&!busy&&
        WindowState!=WindowState.Minimized&&Browser.IsVisible&&IsEnabled&&!holdDefault;
    async void CheckQueue(){
        if(!CanAdvance){armedEpoch=-1;return;}
        if(pollingQueue)return;
        int epoch=previewEpoch;
        pollingQueue=true;
        try{
            var state=await web!.ExecuteScriptAsync("(()=>{let v=document.querySelector('#bilibili-player video');return !v?0:v.ended?2:v.paused?0:1})()").WaitAsync(TimeSpan.FromSeconds(2));
            if(epoch!=previewEpoch||!CanAdvance)return;
            if(state=="1")armedEpoch=epoch;
            if(state=="2"&&armedEpoch==epoch){armedEpoch=-1;PlayQueued(queue[0]);}
        }catch(Exception){armedEpoch=-1;}
        finally{pollingQueue=false;}
    }
}
