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
    sealed record LayoutSlot(string Name,int Width,double X,double Y);
    sealed record LayoutSettings(int Current, LayoutSlot[] Slots, bool Dim,bool Hold,bool Avoid);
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
    static bool ValidSlot(LayoutSlot? slot)=>slot!=null&&ValidName(slot.Name)&&slot.Width is >= MinPreviewWidth and <=16384&&slot.X is >=0 and <=1&&slot.Y is >=0 and <=1;
    void ReadLayouts(){
        if(File.Exists(LayoutFile)){
            try{
                var data=JsonSerializer.Deserialize<LayoutSettings>(File.ReadAllText(LayoutFile));
                if(data is {Current:0 or 1,Slots.Length:2}&&data.Slots.All(ValidSlot)){
                    slots=data.Slots;currentSlot=data.Current;dim=data.Dim;holdDefault=data.Hold;avoidInput=data.Avoid;return;
                }
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
        }
        try{
            var settings=File.ReadAllLines(File.Exists(PreviewFile)?PreviewFile:Path.Combine(Site.Root,"preview.txt"));
            if(settings.Length<3)return;
            if(int.TryParse(settings[0],out var w)&&w is >= MinPreviewWidth and <=16384)previewWidth=w;
            dim=settings[1]=="dim";holdDefault=settings[2]=="hold";
            if(settings.Length>=5&&ReadFraction(settings[3],out var x)&&ReadFraction(settings[4],out var y))anchor=new(x,y);
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
    }
    void SavePreview(){
        try{
            Directory.CreateDirectory(Site.Root);
            var temp=LayoutFile+".tmp";
            File.WriteAllText(temp,JsonSerializer.Serialize(new LayoutSettings(currentSlot,slots,dim,holdDefault,avoidInput)));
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
        SwapSlots.Visibility=displayWidth>=288?Yes:No;
        SwapSlots.ToolTip="切到「"+slots[1-currentSlot].Name+"」  "+Shortcut("F9");
        MiniPin.Visibility=MiniChat.Visibility=MiniClose.Visibility=Minimal?No:Yes;
        MiniMore.Width=MiniSound.Width=Minimal?32:27;
        MiniMore.ToolTip="更多操作与布局  "+Shortcut("F6");
        MoveHandle.ToolTip="拖动移动浮窗  ·  "+ActiveSlot.Name+"  ·  "+Shortcut("F9")+" 切换布局";
        MiniLabel.Text=sizing==MoveHandle?"移动中":sizing!=null?$"{displayWidth} × {Math.Round(displayWidth/VideoRatio)}":held?"松开隐藏":ActiveSlot.Name;
    }
    void MiniOptions(object sender,RoutedEventArgs e){
        if(!Minimal){PreviewOptions(sender,e);return;}
        var other=1-currentSlot;
        var menu=Surface(sender);
        AddCommand(menu,"切到「"+slots[other].Name+"」",()=>SelectSlot(other),"\uE8AB","F9");
        AddCommand(menu,"布局与预览选项",()=>PreviewOptions(sender,e),"\uE713","F6");
        Divide(menu);
        if(mediaReady&&!held)AddCommand(menu,threadOpen?"收起评论":"查看评论",()=>ToggleComments(sender,e),"\uE8BD","Ctrl+J");
        AddCommand(menu,"隐藏浮窗",Conceal,"\uE890","F7");
        AddCommand(menu,"关闭视频",()=>GoBack(),"\uE8BB","Alt+←");
        ShowSurface(menu);
    }
    void PreviewOptions(object s,RoutedEventArgs e){
        var menu=Surface(s);
        for(int n=0;n<2;n++){
            int slot=n;
            var info=slots[n];
            AddCommand(menu,info.Name+"   ·   "+info.Width+" × "+Math.Round(info.Width/VideoRatio),()=>SelectSlot(slot),
                n==currentSlot?"\uE73E":"\uE8A9","Ctrl+"+(n+1),active:n==currentSlot);
        }
        AddCommand(menu,"重命名当前布局…",RenameSlot,"\uE70F");
        AddCommand(menu,"大小与位置",()=>GeometryMenu(s),"\uE740","›");
        Divide(menu);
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
            bool selected=previewWidth==width;
            AddCommand(menu,width+" × "+Math.Round(width/VideoRatio),()=>{previewWidth=width;SavePreview();},
                selected?"\uE73E":"\uE8B9",active:selected);
        }
        Divide(menu);
        AddCommand(menu,"浮窗居中",()=>{anchor=new(.5,.5);SavePreview();},"\uE81D");
        AddCommand(menu,"移到右上角",()=>{anchor=HomePosition;SavePreview();},"\uE8A7");
        ShowSurface(menu);
    }
}
