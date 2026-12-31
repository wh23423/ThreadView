using System.Windows;
using System.Windows.Controls;

namespace ThreadView;
public partial class Shell {
    Clip[] historyClips=[];
    int historyBase;
    void ResetHistoryRows(){
        filterRevision++;
        historyClips=[];
    }
    static string CommentText(Clip clip,Metrics? m=null){
        var name=string.IsNullOrWhiteSpace(m?.Title)?clip.Title:m.Title;
        var author=string.IsNullOrWhiteSpace(m?.Owner)?clip.Author:m.Owner;
        return "  // "+Compact(name,85)+(string.IsNullOrEmpty(author)?"":"  ·  "+author);
    }
    static TextBlock HoverComment(FrameworkElement host,Grid holder,UIElement normal,Clip clip){
        var preview=Text(CommentText(clip),"Note",12);
        preview.Visibility=No;preview.LineHeight=18;
        holder.Children.Add(preview);
        // Keep the original measured height so the pointer stays on this row.
        void Show(bool over){
            normal.Visibility=over?Visibility.Hidden:Yes;
            preview.Visibility=over?Yes:No;
        }
        host.MouseEnter+=(_,_)=>Show(true);
        host.MouseLeave+=(_,_)=>Show(false);
        host.IsVisibleChanged+=(_,_)=>{if(!host.IsVisible)Show(false);};
        return preview;
    }
    string HistoryCall(Clip clip,int i)=>Masked
        ?$"  resolve({i}, {Quote(RecordAlias(clip.Url))}),"
        :"  resume("+Quote(clip.Title,39)+(clip.Author.Length>0?", "+Quote(clip.Author,15):"")+"),";

    // Both code views already have an outer ScrollViewer. Materialize a small
    // overscan on either side of the viewport, leaving the full scroll extent.
    Canvas HistoryCanvas(ScrollViewer scroll){
        bool side=scroll==SourceView;
        var clips=historyClips;
        double height=side?40:code?23:54;
        var canvas=new Canvas{Height=height*clips.Length,ClipToBounds=true};
        var visible=new Dictionary<int,Button>();
        void Refresh(){
            if(!canvas.IsVisible||canvas.ActualWidth<=0||clips!=historyClips||!scroll.IsAncestorOf(canvas))return;
            double offset=-canvas.TranslatePoint(new Point(),scroll).Y;
            int first=Math.Max(0,(int)Math.Floor(offset/height)-3);
            int end=Math.Min(clips.Length,(int)Math.Ceiling((offset+scroll.ActualHeight)/height)+3);
            foreach(int i in visible.Keys.Where(i=>i<first||i>=end).ToArray()){
                canvas.Children.Remove(visible[i]);visible.Remove(i);
            }
            for(int i=first;i<end;i++){
                if(!visible.TryGetValue(i,out var row)){
                    visible[i]=row=WatchRow(clips[i],i,side);
                    row.Height=height;Canvas.SetTop(row,height*i);canvas.Children.Add(row);
                }
                row.Width=canvas.ActualWidth;
            }
        }
        void Move(object sender,ScrollChangedEventArgs e)=>Refresh();
        canvas.Loaded+=(_,_)=>{scroll.ScrollChanged+=Move;Refresh();};
        canvas.Unloaded+=(_,_)=>scroll.ScrollChanged-=Move;
        canvas.SizeChanged+=(_,_)=>Refresh();
        canvas.IsVisibleChanged+=(_,_)=>{if(canvas.IsVisible)canvas.Dispatcher.InvokeAsync(Refresh);};
        return canvas;
    }
    Button WatchRow(Clip clip,int i,bool side){
        var button=new Button{Padding=new(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        button.Click+=(_,_)=>Open(clip);
        QueueMenu(button,clip);
        if(!Masked)button.ToolTip=WatchHint(clip);
        if(!code){
            var stack=new StackPanel{Margin=new(10,0,10,0)};
            stack.Children.Add(Text(clip.Title,"Ink",14));
            stack.Children.Add(Text(clip.Author+"    "+clip.Time,"Muted",12));
            button.Content=stack;return button;
        }
        var line=new DockPanel();button.Content=line;
        var n=Text((historyBase+i+1).ToString(),"Gutter",12);
        n.Width=32;n.TextAlignment=TextAlignment.Right;n.Margin=new(0,side?1:0,side?8:17,0);
        if(side)n.VerticalAlignment=VerticalAlignment.Top;
        line.Children.Add(n);
        var holder=new Grid();line.Children.Add(holder);
        var body=Text("",size:side?12:13);body.LineHeight=18;holder.Children.Add(body);
        var call=HistoryCall(clip,i);
        var quote=call.IndexOf('"');
        Token(body,call[..quote],"Method");Token(body,call[quote..^2],"Literal");Token(body,"),");
        Token(body,(side?"\n    // ":"  // ")+clip.Time,"Gutter");
        if(Masked){
            var comment=HoverComment(button,holder,body,clip);
            comment.Text=side?CommentText(clip)+"\n    // "+clip.Time:CommentText(clip)+"  ·  "+clip.Watch!.Position;
        }
        return button;
    }
}
