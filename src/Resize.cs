using System.Globalization;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ThreadView;

public partial class Shell
{
    const int MinPreviewWidth=160, MinPreviewHeight=90, DockPadding=36, DockTop=54, Rim=9, ExtraWidth=20, ExtraHeight=52;
    const double VideoRatio=16d/9;
    static readonly Point HomePosition=new(1,.09);
    Point startPointer, startPosition, position, dragPosition;
    int displayWidth=288, maximumWidth, dragWidth, startWidth;
    int displayHeight, maximumHeight, dragHeight, startHeight;
    double spanX, spanY, dropBoundary;
    bool docked, startDocked, snapPending;
    bool Docked=>docked&&CompactPlayer&&CanSee;
    double WorkWidth=>(ActualWidth>0?ActualWidth:Width)-Frame.Margin.Left-Frame.Margin.Right;
    double WorkHeight=>(ActualHeight>0?ActualHeight:Height)-Frame.Margin.Top-Frame.Margin.Bottom-35;
    double DropWidth=>ShowPanel?PaneWidth.Width.Value:Math.Clamp(WorkWidth*.2646,306,620);
    void ToggleDock(object sender,RoutedEventArgs e){
        if(!CompactPlayer||!CanSee||held)return;
        CancelGesture();docked=!docked;wide=false;WindowLayout();
    }
    Thumb? sizing;
    static bool ReadFraction(string s,out double n)=>
        double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&double.IsFinite(n)&&n>=0&&n<=1;

    // Keep the same WebView when docking. Reserve space in the sidebar above its current tab.
    void PlacePlayer(){
        bool compact=CompactPlayer;
        FloatLayer.HorizontalAlignment=compact?HorizontalAlignment.Left:HorizontalAlignment.Stretch;
        FloatLayer.VerticalAlignment=compact?VerticalAlignment.Top:VerticalAlignment.Stretch;
        double reserved=0;
        if(compact){
            bool error=previewError.Length>0;
            double width=WorkWidth-(threadOpen&&!Docked?PaneWidth.Width.Value:0);
            double height=WorkHeight;
            maximumWidth=(int)Math.Clamp(Math.Floor(width-2*Rim-ExtraWidth),MinPreviewWidth,16384);
            maximumHeight=(int)Math.Clamp(Math.Floor(height-2*Rim-ExtraHeight),MinPreviewHeight,16384);
            avoiding=false;
            if(Docked){
                displayWidth=Math.Max(MinPreviewWidth,(int)Math.Floor(PaneWidth.Width.Value)-DockPadding);
                int limit=Math.Max(MinPreviewHeight,(int)Math.Floor(height-DockTop-ExtraHeight-(threadOpen?204:116)));
                int requested=sizing!=null&&sizing!=MoveHandle?dragHeight:ActiveSlot.DockHeight;
                displayHeight=error?82:Math.Clamp(requested>0?requested:(int)Math.Round(displayWidth/VideoRatio),MinPreviewHeight,limit);
                position=new(WorkWidth-PaneWidth.Width.Value+8,DockTop);
                reserved=displayHeight+ExtraHeight+14;
            }else{
                displayWidth=error?Math.Min(288,maximumWidth):Math.Clamp(sizing==null?previewWidth:dragWidth,MinPreviewWidth,maximumWidth);
                displayHeight=error?82:Math.Clamp(sizing==null?ActiveSlot.VideoHeight():dragHeight,MinPreviewHeight,maximumHeight);
                double w=displayWidth+ExtraWidth,h=displayHeight+ExtraHeight;
                spanX=Math.Max(0,width-2*Rim-w);
                spanY=Math.Max(0,height-2*Rim-h);
                position=sizing==null
                    ? new(Rim+anchor.X*spanX,Rim+anchor.Y*spanY)
                    : new(Math.Clamp(dragPosition.X,Rim,Rim+spanX),Math.Clamp(dragPosition.Y,Rim,Rim+spanY));
                if(sizing==null&&CanSee)AvoidComposer(ref w,ref h);
            }
            FloatLayer.Width=ResizeArea.Width=displayWidth+ExtraWidth;
            FloatLayer.Height=displayHeight+ExtraHeight;
            FloatLayer.Margin=new Thickness(Math.Round(position.X),Math.Round(position.Y),0,0);
            MiniFrame.Width=Browser.Width=displayWidth;
            MiniFrame.Height=Browser.Height=displayHeight;
            ResizeArea.Height=displayHeight+18;
            Browser.Margin=new Thickness(10,34,10,18);
            RightEdge.Visibility=BottomRight.Visibility=Docked?No:Yes;
            LeftEdge.Visibility=BottomLeft.Visibility=Docked&&wide?No:Yes;
            StylePlayer();
        }else{
            FloatLayer.Width=FloatLayer.Height=Browser.Width=Browser.Height=double.NaN;
            FloatLayer.Margin=new Thickness(Rail.Width.Value+1,47,PaneWidth.Width.Value,
                1+(DockBox.Visibility==Yes?DockBox.Height+DockBox.Margin.Top+DockBox.Margin.Bottom:0));
            Browser.Margin=new Thickness(0);
        }
        FilePreview.Margin=Discussion.Margin=new Thickness(0,reserved,0,0);
        DockHint.Visibility=snapPending?Yes:No;
        if(snapPending){DockHint.Width=DropWidth-12;DockHint.Height=Math.Min(WorkHeight-80,DropWidth/VideoRatio+36);}
        if(web!=null&&!closed){
            double zoom=compact?Math.Clamp(Math.Min(displayWidth/660d,displayHeight/360d),.25,1.5):1;
            if(Math.Abs(Browser.ZoomFactor-zoom)>.001)Browser.ZoomFactor=zoom;
        }
    }
    void CancelGesture(){
        var thumb=sizing;
        if(thumb==null)return;
        sizing=null;snapPending=false;docked=startDocked;
        if(thumb.IsDragging)thumb.CancelDrag();
        WindowLayout();
    }
    void StartSizing(object sender,DragStartedEventArgs e){
        if(e.OriginalSource is not Thumb thumb||!CompactPlayer||!CanSee||closed)return;
        if(thumb!=MoveHandle&&!ResizeArea.IsVisible)return;
        sizing=thumb;startedAvoiding=avoiding;startDocked=Docked;
        dropBoundary=WorkWidth-DropWidth;
        startPointer=Mouse.GetPosition(Frame);
        startWidth=dragWidth=displayWidth;startHeight=dragHeight=displayHeight;
        startPosition=dragPosition=position;
        e.Handled=true;
    }
    void ContinueSizing(object sender,DragDeltaEventArgs e){
        if(sizing==null||sizing!=e.OriginalSource||!CompactPlayer||!CanSee||closed)return;
        DragTo(Mouse.GetPosition(Frame));e.Handled=true;
    }
    void DragTo(Point pointer){
        Vector delta=pointer-startPointer;
        if(sizing==MoveHandle){
            if(docked){
                if(delta.Length<10)return;
                docked=false;
                dragWidth=previewWidth;dragHeight=ActiveSlot.VideoHeight();
                startPosition.X=startPointer.X-Math.Clamp(startPointer.X-startPosition.X,12,Math.Max(12,dragWidth-24));
            }
            dragPosition=startPosition+delta;
            snapPending=pointer.X>=dropBoundary&&pointer.Y>=35&&pointer.Y<=WorkHeight+35&&pointer.X<=WorkWidth+12;
        }else{
            bool left=sizing==LeftEdge||sizing==BottomLeft;
            if(sizing!=BottomEdge)
                dragWidth=(int)Math.Clamp(Math.Round(startWidth+(left?-delta.X:delta.X)),MinPreviewWidth,maximumWidth);
            if(sizing!=LeftEdge&&sizing!=RightEdge)
                dragHeight=(int)Math.Clamp(Math.Round(startHeight+delta.Y),MinPreviewHeight,maximumHeight);
            dragPosition=new(startPosition.X-(left?dragWidth-startWidth:0),startPosition.Y);
        }
        WindowLayout();
    }
    void FinishSizing(object sender,DragCompletedEventArgs e){
        if(sizing==null||sizing!=e.OriginalSource)return;
        bool move=sizing==MoveHandle;
        e.Handled=true;
        if(closed)return;
        if(e.Canceled||!CompactPlayer||!CanSee){CancelGesture();return;}
        sizing=null;
        if(move&&snapPending){snapPending=false;docked=true;wide=false;WindowLayout();return;}
        if(Docked){
            if(!move){
                slots[currentSlot]=ActiveSlot with{
                    DockWidth=displayWidth!=startWidth?displayWidth+DockPadding:ActiveSlot.DockWidth,
                    DockHeight=displayHeight!=startHeight||displayWidth!=startWidth?displayHeight:ActiveSlot.DockHeight};
                SavePreview();
            }else WindowLayout();
            return;
        }
        if(!move){
            slots[currentSlot]=ActiveSlot with{
                Width=displayWidth!=startWidth?displayWidth:previewWidth,
                Height=displayHeight!=startHeight?displayHeight:ActiveSlot.VideoHeight()};
        }
        if(move||!startedAvoiding)anchor=new(spanX>.5?(position.X-Rim)/spanX:anchor.X,spanY>.5?(position.Y-Rim)/spanY:anchor.Y);
        anchor=new(Math.Clamp(anchor.X,0,1),Math.Clamp(anchor.Y,0,1));
        SavePreview();
    }
    void ResetSize(object sender,MouseButtonEventArgs e){
        if(e.ChangedButton!=MouseButton.Left||e.ClickCount!=2||!CompactPlayer||!CanSee||closed)return;
        e.Handled=true;
        slots[currentSlot]=Docked?ActiveSlot with{DockWidth=0,DockHeight=0}:ActiveSlot with{Width=288,Height=162};
        SavePreview();
    }
}
