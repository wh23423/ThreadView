using System.Globalization;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ThreadView;

public partial class Shell
{
    const int MinPreviewWidth=160, Rim=9, ExtraWidth=20, ExtraHeight=52;
    const double VideoRatio=16d/9;
    static readonly Point HomePosition=new(1,.09);
    Point startPointer, startPosition, position, dragPosition;
    int displayWidth=288, maximumWidth, dragWidth, startWidth;
    double spanX, spanY;
    Thumb? sizing;
    static bool ReadFraction(string s,out double n)=>
        double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&double.IsFinite(n)&&n>=0&&n<=1;

    // The same native browser stays mounted for both the floating and expanded layouts.
    void PlacePlayer(){
        bool floating=CompactPlayer;
        FloatLayer.HorizontalAlignment=floating?HorizontalAlignment.Left:HorizontalAlignment.Stretch;
        FloatLayer.VerticalAlignment=floating?VerticalAlignment.Top:VerticalAlignment.Stretch;
        if(floating){
            double width=(ActualWidth>0?ActualWidth:Width)-Frame.Margin.Left-Frame.Margin.Right;
            double height=(ActualHeight>0?ActualHeight:Height)-Frame.Margin.Top-Frame.Margin.Bottom-35;
            // The discussion temporarily reserves its column. Never overwrite saved geometry on layout.
            if(threadOpen)width-=PaneWidth.Width.Value;
            double limit=Math.Min(width-2*Rim-ExtraWidth,(height-2*Rim-ExtraHeight)*VideoRatio);
            maximumWidth=(int)Math.Clamp(Math.Floor(limit),MinPreviewWidth,16384);
            bool error=previewError.Length>0;
            displayWidth=error?Math.Min(288,maximumWidth):Math.Clamp(sizing==null?previewWidth:dragWidth,MinPreviewWidth,maximumWidth);
            double videoHeight=error?82:Math.Round(displayWidth/VideoRatio);
            double outerW=displayWidth+ExtraWidth, outerH=videoHeight+ExtraHeight;
            spanX=Math.Max(0,width-2*Rim-outerW);
            spanY=Math.Max(0,height-2*Rim-outerH);
            position=sizing==null
                ? new(Rim+anchor.X*spanX,Rim+anchor.Y*spanY)
                : new(Math.Clamp(dragPosition.X,Rim,Rim+spanX),Math.Clamp(dragPosition.Y,Rim,Rim+spanY));
            if(sizing==null)avoiding=false;
            if(sizing==null&&CanSee)AvoidComposer(ref outerW,ref outerH,ref videoHeight);
            FloatLayer.Width=outerW;FloatLayer.Height=outerH;
            FloatLayer.Margin=new Thickness(Math.Round(position.X),Math.Round(position.Y),0,0);
            MiniFrame.Width=Browser.Width=displayWidth;
            MiniFrame.Height=Browser.Height=videoHeight;
            ResizeArea.Width=outerW;ResizeArea.Height=videoHeight+18;
            Browser.Margin=new Thickness(10,34,10,18);
            StylePlayer();
        }else{
            FloatLayer.Width=FloatLayer.Height=Browser.Width=Browser.Height=double.NaN;
            FloatLayer.Margin=new Thickness(Rail.Width.Value+1,47,PaneWidth.Width.Value,
                1+(DockBox.Visibility==Yes?DockBox.Height+DockBox.Margin.Top+DockBox.Margin.Bottom:0));
            Browser.Margin=new Thickness(0);
        }
        if(web!=null&&!closed){
            double zoom=floating?Math.Clamp(displayWidth/660d,.25,1.5):1;
            if(Math.Abs(Browser.ZoomFactor-zoom)>.001)Browser.ZoomFactor=zoom;
        }
    }
    void CancelGesture(){
        var thumb=sizing;
        sizing=null;
        if(thumb?.IsDragging==true)thumb.CancelDrag();
    }
    void StartSizing(object sender,DragStartedEventArgs e){
        if(e.OriginalSource is not Thumb thumb||!CompactPlayer||!CanSee||closed)return;
        if(thumb!=MoveHandle&&!ResizeArea.IsVisible)return;
        sizing=thumb;startedAvoiding=avoiding;
        startPointer=Mouse.GetPosition(this);
        startWidth=dragWidth=displayWidth;
        startPosition=dragPosition=position;
        e.Handled=true;
    }
    void ContinueSizing(object sender,DragDeltaEventArgs e){
        if(sizing==null||sizing!=e.OriginalSource||!CompactPlayer||!CanSee||closed)return;
        Vector delta=Mouse.GetPosition(this)-startPointer;
        if(sizing==MoveHandle)dragPosition=startPosition+delta;
        else ResizeFromPointer(delta);
        PlacePlayer();
        e.Handled=true;
    }
    void ResizeFromPointer(Vector movement){
        bool left=sizing==LeftEdge||sizing==BottomLeft;
        double change=left?-movement.X:movement.X;
        double dy=movement.Y*VideoRatio;
        if(sizing==BottomEdge)change=dy;
        else if(sizing==BottomLeft||sizing==BottomRight){
            if(change*dy<0)change+=dy;
            else if(Math.Abs(dy)>=Math.Abs(change))change=dy;
        }
        dragWidth=(int)Math.Clamp(Math.Round(startWidth+change),MinPreviewWidth,maximumWidth);
        int grow=dragWidth-startWidth;
        dragPosition=new(startPosition.X-(left?grow:sizing==BottomEdge?grow/2d:0),startPosition.Y);
    }
    void FinishSizing(object sender,DragCompletedEventArgs e){
        if(sizing==null||sizing!=e.OriginalSource)return;
        bool move=sizing==MoveHandle;
        sizing=null;
        e.Handled=true;
        if(closed)return;
        bool changed=move?(position-startPosition).Length>=.5:displayWidth!=startWidth;
        if(!e.Canceled&&CompactPlayer&&CanSee&&changed){
            if(!move)previewWidth=displayWidth;
            if(move||!startedAvoiding)anchor=new(spanX>.5?(position.X-Rim)/spanX:anchor.X,spanY>.5?(position.Y-Rim)/spanY:anchor.Y);
            anchor=new(Math.Clamp(anchor.X,0,1),Math.Clamp(anchor.Y,0,1));
            SavePreview();
        }else PlacePlayer();
    }
    void ResetSize(object sender,MouseButtonEventArgs e){
        if(e.ChangedButton!=MouseButton.Left||e.ClickCount!=2||!CompactPlayer||!CanSee||closed)return;
        e.Handled=true;
        previewWidth=288;
        SavePreview();
    }
}
