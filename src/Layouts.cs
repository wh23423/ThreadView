using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ThreadView;

public partial class Shell
{
    sealed record LayoutSlot(string Name,int Width,double X,double Y,int Height=0,int DockWidth=0,int DockHeight=0){
        public int VideoHeight()=>Height>0?Height:(int)Math.Round(Width/VideoRatio);
    }
    sealed record LayoutSettings(int Current, LayoutSlot[] Slots, bool Dim,bool Hold,bool Avoid,bool RememberDim=false);
    LayoutSlot[] slots=[new("浏览",224,0,.09),new("专注",640,.5,.5)];
    int currentSlot;
    LayoutSlot ActiveSlot=>slots[currentSlot];
    int previewWidth{
        get=>ActiveSlot.Width;
        set=>slots[currentSlot]=ActiveSlot with {Width=value};
    }
    Point anchor{
        get=>new(ActiveSlot.X,ActiveSlot.Y);
        set=>slots[currentSlot]=ActiveSlot with {X=value.X,Y=value.Y};
    }
    string LayoutFile=>Path.Combine(Site.Root,"layouts.json");
    static bool ValidName(string? name)=>!string.IsNullOrWhiteSpace(name)&&name.Length<=16&&!name.Any(char.IsControl);
    static bool ValidSlot(LayoutSlot? slot)=>slot!=null&&ValidName(slot.Name)&&slot.Width is >= MinPreviewWidth and <=16384&&slot.Height is >=0 and <=16384&&slot.DockWidth is >=0 and <=16384&&slot.DockHeight is >=0 and <=16384&&slot.X is >=0 and <=1&&slot.Y is >=0 and <=1;
    void ReadLayouts(){
        if(File.Exists(LayoutFile)){
            try{
                var data=JsonSerializer.Deserialize<LayoutSettings>(File.ReadAllText(LayoutFile));
                if(data is {Current:0 or 1,Slots.Length:2}&&data.Slots.All(ValidSlot)){
                    slots=data.Slots;currentSlot=data.Current;dim=data.RememberDim&&data.Dim;holdDefault=data.Hold;avoidInput=data.Avoid;return;
                }
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
        }
        try{
            var settings=File.ReadAllLines(File.Exists(PreviewFile)?PreviewFile:Path.Combine(Site.Root,"preview.txt"));
            if(settings.Length<3)return;
            if(int.TryParse(settings[0],out var w)&&w is >= MinPreviewWidth and <=16384)previewWidth=w;
            dim=false;holdDefault=settings[2]=="hold";
            if(settings.Length>=5&&ReadFraction(settings[3],out var x)&&ReadFraction(settings[4],out var y))anchor=new(x,y);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
    }
    void SavePreview(){
        try{
            Directory.CreateDirectory(Site.Root);
            var temp=LayoutFile+".tmp";
            File.WriteAllText(temp,JsonSerializer.Serialize(new LayoutSettings(currentSlot,slots,dim,holdDefault,avoidInput,true)));
            File.Move(temp,LayoutFile,true);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){Info("无法保存布局，当前设置仅在本次运行有效");}
        WindowLayout();
    }
    void SelectSlot(int index){
        if(covered||closed||writing||index is <0 or >1)return;
        CancelGesture();
        currentSlot=index;
        bool fromFull=playing&&!native&&!mini;
        if(fromFull)Small();
        Header();SavePreview();
        if(fromFull&&CompactPlayer&&CanSee&&mediaReady&&Browser.IsVisible)ApplyMedia(false);
    }
    void RenameSlot(){
        if(covered||closed)return;
        LayoutEdit.Text=ActiveSlot.Name;
        RenameHint.Text="最多 16 个字符，回车保存";
        RenamePopup.PlacementTarget=PinControl.IsVisible?PinControl:ViewButton;
        RenamePopup.IsOpen=true;
        Dispatcher.InvokeAsync(()=>{if(RenamePopup.IsOpen){LayoutEdit.Focus();Keyboard.Focus(LayoutEdit);LayoutEdit.SelectAll();}});
    }
    void SaveName(object sender,RoutedEventArgs e){
        var name=LayoutEdit.Text.Trim();
        if(!ValidName(name)||name.Equals(slots[1-currentSlot].Name,StringComparison.OrdinalIgnoreCase)){
            RenameHint.Text="请输入非空且不同的布局名称。";LayoutEdit.Focus();return;
        }
        slots[currentSlot]=ActiveSlot with {Name=name};
        RenamePopup.IsOpen=false;SavePreview();
    }
    void CancelName(object sender,RoutedEventArgs e)=>RenamePopup.IsOpen=false;
    void RenameKey(object sender,KeyEventArgs e){
        if(e.Key==Key.Enter){e.Handled=true;SaveName(sender,e);}
        if(e.Key==Key.Escape){e.Handled=true;CancelName(sender,e);}
    }

    void SwapClick(object sender,RoutedEventArgs e)=>SelectSlot(1-currentSlot);
    bool Minimal=>displayWidth<=240;
    void StylePlayer(){
        DockToggle.Visibility=displayWidth>=268?Yes:No;
        DockToggle.Content=Docked?"\uE8A7":"\uE8A9";
        DockToggle.ToolTip=Docked?"移出右栏，恢复浮窗":"停靠在右栏";
        SwapSlots.Visibility=displayWidth>=330?Yes:No;
        SwapSlots.ToolTip="切到「"+slots[1-currentSlot].Name+"」  "+Shortcut("F9");
        MiniPin.Visibility=displayWidth>=310?Yes:No;
        MiniChat.Visibility=MiniClose.Visibility=Minimal?No:Yes;
        MiniMore.Width=MiniSound.Width=Minimal?32:27;
        MiniMore.ToolTip="更多操作与布局  "+Shortcut("F6");
        MoveHandle.ToolTip=Docked?"拖出右栏变为浮窗":"拖动移动，拖到右栏松开即可停靠";
        MiniLabel.Text=snapPending?"松开停靠":sizing==MoveHandle?"移动中":sizing!=null?$"{displayWidth} × {displayHeight}":held?"松开隐藏":ActiveSlot.Name;
    }
    void MiniOptions(object sender,RoutedEventArgs e){
        if(!Minimal){PreviewOptions(sender,e);return;}
        var other=1-currentSlot;
        var menu=Surface(sender);
        AddCommand(menu,Docked?"移出右栏":"停靠在右栏",()=>ToggleDock(sender,e),"\uE8A9");
        AddCommand(menu,"切到「"+slots[other].Name+"」",()=>SelectSlot(other),"\uE8AB","F9");
        AddCommand(menu,"布局与预览选项",()=>PreviewOptions(sender,e),"\uE713","F6");
        Divide(menu);
        if(mediaReady&&!held)AddCommand(menu,threadOpen?"收起评论":"查看评论",()=>ToggleComments(sender,e),"\uE8BD","Ctrl+J");
        AddCommand(menu,"声音与弹幕设置…",()=>OpenSettings(1),"\uE713");
        AddCommand(menu,"隐藏浮窗",Conceal,"\uE890","F7");
        AddCommand(menu,"关闭视频",()=>GoBack(),"\uE8BB","Alt+←");
        ShowSurface(menu);
    }
    void PreviewOptions(object s,RoutedEventArgs e){
        var menu=Surface(s);
        for(int n=0;n<2;n++){
            int slot=n;
            var info=slots[n];
            string size=Docked
                ? (info.DockWidth>0?(info.DockWidth-DockPadding).ToString():"自动")+" × "+(info.DockHeight>0?info.DockHeight.ToString():"自动")
                : info.Width+" × "+info.VideoHeight();
            AddCommand(menu,info.Name+"   ·   "+size,()=>SelectSlot(slot),
                n==currentSlot?"\uE73E":"\uE8A9","Ctrl+"+(n+1),active:n==currentSlot);
        }
        if(CompactPlayer&&CanSee)AddCommand(menu,Docked?"移出右栏":"停靠在右栏",()=>ToggleDock(s,e),"\uE8A9");
        AddCommand(menu,"重命名当前布局…",RenameSlot,"\uE70F");
        AddCommand(menu,"浮窗大小与位置",()=>GeometryMenu(s),"\uE740","›");
        Divide(menu);
        AddCommand(menu,"声音与弹幕设置…",()=>OpenSettings(1),"\uE713");
        if(playing&&!native&&mediaReady)AddCommand(menu,preferences.Danmaku?"关闭弹幕":"开启弹幕",()=>ToggleDanmaku(s,e),preferences.Danmaku?"\uE73E":null,"Ctrl+D");
        AddCommand(menu,"拉伸画面填满小窗",()=>{
            preferences.StretchVideo=!preferences.StretchVideo;
            if(!preferences.Save())Info("无法保存画面设置");
            if(CompactPlayer)ApplyMedia(false);
        },preferences.StretchVideo?"\uE73E":"\uE740");
        AddCommand(menu,"搜索时自动避让",()=>{avoidInput=!avoidInput;SavePreview();},avoidInput?"\uE73E":"\uE721");
        AddCommand(menu,"打开时隐藏画面",()=>{holdDefault=!holdDefault;SavePreview();if(CompactPlayer&&holdDefault)Conceal();},holdDefault?"\uE73E":"\uE890");
        AddCommand(menu,"降低亮度与饱和度",()=>{dim=!dim;SavePreview();if(CompactPlayer)ApplyMedia(false);},dim?"\uE73E":"\uE793");
        if(playing&&!native&&!writing){
            Divide(menu);
            AddCommand(menu,CompactPlayer?hiddenPreview?"固定浮窗":"隐藏浮窗":"返回浮窗",()=>PinClick(s,e),"\uE718","F7");
            if(CompactPlayer&&mediaReady)AddCommand(menu,"在中间展开画面",()=>FullClick(s,e),"\uE740");
            if(CompactPlayer&&Minimal&&CanSee){
                if(mediaReady&&!held)AddCommand(menu,threadOpen?"收起评论":"查看评论",()=>ToggleComments(s,e),"\uE8BD","Ctrl+J");
                AddCommand(menu,"关闭视频",()=>GoBack(),"\uE8BB","Alt+←");
            }
        }
        ShowSurface(menu);
    }
    void GeometryMenu(object owner){
        var menu=Surface(owner);
        AddCommand(menu,"布局与预览选项",()=>PreviewOptions(owner,new()),"\uE72B","F6");
        Divide(menu);
        foreach(int width in new[]{160,224,288,380,640}.Append(previewWidth).Distinct().Order()){
            bool selected=previewWidth==width&&ActiveSlot.VideoHeight()==Math.Round(width/VideoRatio);
            AddCommand(menu,width+" × "+Math.Round(width/VideoRatio),()=>{slots[currentSlot]=ActiveSlot with{Width=width,Height=0};docked=false;SavePreview();},
                selected?"\uE73E":"\uE8B9",active:selected);
        }
        Divide(menu);
        AddCommand(menu,"浮窗居中",()=>{docked=false;anchor=new(.5,.5);SavePreview();},"\uE81D");
        AddCommand(menu,"移到右上角",()=>{docked=false;anchor=HomePosition;SavePreview();},"\uE8A7");
        ShowSurface(menu);
    }
}
