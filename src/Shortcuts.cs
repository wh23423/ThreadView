using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ThreadView;

internal sealed class Preferences
{
    public Dictionary<string,string> Bindings{get;set;}=new();
    public bool Mute{get;set;}=true;
    public int Volume{get;set;}=60;
    public bool StartDocked{get;set;}=true;
    public bool StretchVideo{get;set;}
    public bool Danmaku{get;set;}
    public int DanmakuOpacity{get;set;}=80;
    public int DanmakuArea{get;set;}=100;
    public bool CheckUpdates{get;set;}=true;
    public bool AutoInstall{get;set;}
    internal static string FileName=>Path.Combine(Site.Root,"settings.json");
    internal static Preferences Load(){
        try{
            var p=JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FileName))??new();
            p.Volume=Math.Clamp(p.Volume,0,100);
            p.DanmakuOpacity=Math.Clamp(p.DanmakuOpacity,10,100);p.DanmakuArea=Math.Clamp(p.DanmakuArea,25,100);
            p.Bindings??=new();return p;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){return new();}
    }
    internal bool Save(){
        try{
            Directory.CreateDirectory(Site.Root);
            File.WriteAllText(FileName+".tmp",JsonSerializer.Serialize(this));
            File.Move(FileName+".tmp",FileName,true);return true;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){return false;}
    }
}

internal static class Shortcuts
{
    internal static readonly Dictionary<string,string> Actions=new(){
        ["F8"]="按住预览，松开暂停并隐藏",["F7"]="固定或隐藏浮窗",["Ctrl+Shift+M"]="切换声音",["Ctrl+D"]="开关弹幕",
        ["F6"]="布局与预览选项",["F9"]="切换布局",["Ctrl+1"]="第一套布局",["Ctrl+2"]="第二套布局",
        ["Ctrl+Shift+B"]="保存时间点书签",["Ctrl+J"]="开关评论",["Esc"]="收起并静音",["Ctrl+Shift+H"]="收起或恢复工作区",
        ["Ctrl+K"]="搜索",["Ctrl+N"]="新聊天",["Ctrl+M"]="显示或隐藏标题",["Ctrl+L"]="代码与列表",
        ["Ctrl+B"]="左栏",["F4"]="右栏",["Alt+←"]="返回",["Alt+→"]="前进"
    };
    internal static Key MainKey(KeyEventArgs e)=>e.Key==Key.System?e.SystemKey:e.Key;
    internal static bool Modifier(Key key)=>key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;
    internal static string Format(Key key,ModifierKeys mods){
        string label=key switch{
            Key.Escape=>"Esc",Key.Left=>"←",Key.Right=>"→",Key.Up=>"↑",Key.Down=>"↓",
            >=Key.D0 and <=Key.D9=>((int)key-(int)Key.D0).ToString(),
            >=Key.NumPad0 and <=Key.NumPad9=>((int)key-(int)Key.NumPad0).ToString(),
            _=>key.ToString()
        };
        return WithModifiers(label,mods);
    }
    internal static string? Side(MouseButton button,ModifierKeys mods){
        if(mods.HasFlag(ModifierKeys.Windows))return null;
        return button switch{
            MouseButton.XButton1=>WithModifiers("鼠标侧键 1",mods),
            MouseButton.XButton2=>WithModifiers("鼠标侧键 2",mods),
            _=>null
        };
    }
    static string WithModifiers(string label,ModifierKeys mods){
        return (mods.HasFlag(ModifierKeys.Control)?"Ctrl+":"")+(mods.HasFlag(ModifierKeys.Alt)?"Alt+":"")+(mods.HasFlag(ModifierKeys.Shift)?"Shift+":"")+label;
    }
    internal static bool Allowed(Key key,ModifierKeys mods){
        if(mods.HasFlag(ModifierKeys.Windows))return false;
        if(key==Key.Escape)return mods==ModifierKeys.None;
        if(key==Key.F4&&mods.HasFlag(ModifierKeys.Alt))return false;
        if(key is >=Key.F1 and <=Key.F24)return true;
        if((mods&(ModifierKeys.Control|ModifierKeys.Alt))==0)return false;
        if(mods==ModifierKeys.Control&&key is Key.C or Key.V or Key.X or Key.A or Key.Z or Key.Y)return false;
        return key is >=Key.A and <=Key.Z or >=Key.D0 and <=Key.D9 or >=Key.NumPad0 and <=Key.NumPad9 or Key.Left or Key.Right or Key.Up or Key.Down or Key.Space;
    }
    internal static Dictionary<string,string> Resolve(Preferences prefs){
        var map=Actions.Keys.ToDictionary(k=>k,k=>prefs.Bindings.GetValueOrDefault(k)??k);
        // Preserve existing custom shortcuts when adding an action in a newer version.
        foreach(var id in new[]{"Ctrl+D","Ctrl+Shift+B"})
            if(!prefs.Bindings.ContainsKey(id)&&map.Values.Count(k=>k==id)>1)
                map[id]=Enumerable.Range(1,24).Select(i=>"Ctrl+F"+i).First(k=>!map.ContainsValue(k));
        if(map.Values.Distinct().Count()!=map.Count||map.Values.Any(string.IsNullOrWhiteSpace))return Actions.Keys.ToDictionary(k=>k);
        return map;
    }
}

public partial class Shell
{
    readonly Preferences preferences=Preferences.Load();
    Dictionary<string,string> bindings=new();
    string Shortcut(string id)=>bindings.GetValueOrDefault(id)??id;
    string activeHold="";
    Key holdKey;
    MouseButton? holdSide;
    bool HoldStillDown()=>holdSide is MouseButton side
        ? (side==MouseButton.XButton1?Mouse.XButton1:Mouse.XButton2)==MouseButtonState.Pressed&&Shortcuts.Side(side,Keyboard.Modifiers)==activeHold
        : Keyboard.IsKeyDown(holdKey)&&Shortcuts.Format(holdKey,Keyboard.Modifiers)==activeHold;
    void HandleRelease(object sender,KeyEventArgs e){
        if(held&&!mouseHeld&&(Shortcuts.MainKey(e)==holdKey||!HoldStillDown())){
            e.Handled=true;Conceal();
        }
    }
    void SideButton(object sender,MouseButtonEventArgs e){
        if(RenamePopup.IsOpen||Shortcuts.Side(e.ChangedButton,Keyboard.Modifiers) is not string combo)return;
        if(e.RoutedEvent==Mouse.PreviewMouseUpEvent){
            if(held&&!mouseHeld&&holdSide==e.ChangedButton){e.Handled=true;Conceal();}
            else if(bindings.ContainsValue(combo)||Keyboard.Modifiers==ModifierKeys.None)e.Handled=true;
            return;
        }
        RunShortcut(combo,e,side:e.ChangedButton);
    }
    void Keys(object? sender,KeyEventArgs e){
        if(RenamePopup.IsOpen)return;
        var key=Shortcuts.MainKey(e);
        var combo=Shortcuts.Format(key,Keyboard.Modifiers);
        RunShortcut(combo,e,key,e.IsRepeat);
    }
    void RunShortcut(string combo,RoutedEventArgs e,Key key=Key.None,bool repeat=false,MouseButton? side=null){
        var id=bindings.FirstOrDefault(pair=>pair.Value==combo).Key;
        id??=combo switch {
            "鼠标侧键 1" or "BrowserBack"=>"Alt+←",
            "鼠标侧键 2" or "BrowserForward"=>"Alt+→",
            _=>null
        };
        if(ViewingPhotos&&id!="Ctrl+Shift+H"){
            if(key==Key.Escape||id is "Alt+←" or "Esc")ClosePhotos();
            else if(key==Key.Left)ShowPhoto(photoIndex-1);
            else if(key==Key.Right)ShowPhoto(photoIndex+1);
            else if(key is Key.Enter or Key.Space or Key.Tab)return;
            e.Handled=true;return;
        }
        if(id==null||covered&&id!="Ctrl+Shift+H")return;
        if(repeat){e.Handled=true;return;}
        if(held&&id is not ("Esc" or "Ctrl+Shift+H")){e.Handled=true;return;}
        switch(id){
            case "Esc":Cover();break;
            case "Ctrl+Shift+H":CoverClick(this,e);break;
            case "F8" when playing&&!native&&!writing:
                holdSide=side;holdKey=key;activeHold=combo;BeginHold(false);break;
            case "F7" when playing&&!native:PinClick(this,e);break;
            case "Ctrl+D" when playing&&!native&&mediaReady:ToggleDanmaku(this,e);break;
            case "Ctrl+Shift+M" when Browser.IsVisible:ToggleSound(this,e);break;
            case "F6":PreviewOptions(PinControl.IsVisible?PinControl:ViewButton,e);break;
            case "F9":SelectSlot(1-currentSlot);break;
            case "Ctrl+1":SelectSlot(0);break;
            case "Ctrl+2":SelectSlot(1);break;
            case "Ctrl+B":LeftClick(this,e);break;
            case "F4":RightClick(this,e);break;
            case "Ctrl+M":MaskClick(this,e);break;
            case "Ctrl+L":ToggleCode(this,e);break;
            case "Ctrl+Shift+B" when playing&&!native&&CanSee&&!writing:SaveMarkClick(this,e);break;
            case "Ctrl+J" when Talk.Visibility==Yes||CompactPlayer&&Browser.Visibility==Yes:ToggleComments(this,e);break;
            case "Ctrl+K":FocusBox(this,e);break;
            case "Ctrl+N":New();break;
            case "Alt+→":ForwardClick(this,e);break;
            case "Alt+←":Travel(false);break;
            default:return;
        }
        e.Handled=true;
    }
    void RefreshBindings(){
        bindings=Shortcuts.Resolve(preferences);
        foreach(var (element,label,id) in new (FrameworkElement,string,string)[]{
            (LeftSwitch,"切换侧栏","Ctrl+B"),(BackBtn,"返回","Alt+←"),(ForwardBtn,"前进","Alt+→"),
            (SideSearch,"搜索","Ctrl+K"),(NewChatButton,"新聊天","Ctrl+N"),(RightToggle,"切换右栏","F4"),
            (Talk,"评论","Ctrl+J"),(MaskButton,"显示或隐藏标题","Ctrl+M"),(SearchButton,"搜索","Ctrl+K"),
            (ViewButton,"切换代码或列表","Ctrl+L"),(CloseRight,"关闭右栏","F4"),
            (MiniChat,"评论","Ctrl+J"),(MiniPin,"固定或隐藏","F7"),(MiniSound,"切换静音","Ctrl+Shift+M")
        })element.ToolTip=label+"  "+Shortcut(id);
        PressBtn.ToolTip="按住此处或 "+Shortcut("F8")+" 预览，松开自动暂停、静音并隐藏";
    }
}
