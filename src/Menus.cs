using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Text.RegularExpressions;

namespace ThreadView;
public partial class Shell
{
    ContextMenu? activeMenu;
    ContextMenu Surface(object owner,PlacementMode placement=PlacementMode.Bottom){
        var target=owner as FrameworkElement;
        if(target?.IsVisible!=true)target=PinControl.IsVisible?PinControl:ViewButton;
        var menu=new ContextMenu{
            PlacementTarget=target,Placement=placement,Style=(Style)Resources["SurfaceMenu"],
            VerticalOffset=placement==PlacementMode.Top?-5:5,
            MaxHeight=Math.Max(220,Math.Min(570,SystemParameters.WorkArea.Height-45))
        };
        foreach(var key in new[]{"Ink","Muted","Link","Soft","SurfaceBg","SurfaceLine","SurfaceHover","Danger"})
            menu.Resources[key]=Resources[key];
        return menu;
    }
    void AddCommand(ContextMenu menu,string text,Action action,string? glyph=null,string shortcut="",bool active=false,bool danger=false){
        var item=new MenuItem{
            Style=(Style)Resources["SurfaceItem"],Header=text,Icon=glyph,
            InputGestureText=Shortcut(shortcut),Tag=danger?"danger":active?"current":null
        };
        item.Click+=(_,_)=>Dispatcher.InvokeAsync(()=>{if(!closed&&!covered)action();});
        menu.Items.Add(item);
    }
    void Divide(ContextMenu menu)=>menu.Items.Add(new Separator{Style=(Style)Resources["SurfaceRule"]});
    void ShowSurface(ContextMenu menu){
        if(covered||closed)return;
        if(activeMenu!=null)activeMenu.IsOpen=false;
        activeMenu=menu;
        menu.Closed+=(_,_)=>{if(activeMenu==menu)activeMenu=null;};
        menu.IsOpen=true;
    }
    void MenuAt(object owner,params (string label,Action run)[] options){
        var menu=Surface(owner);
        foreach(var (label,run) in options){
            var parts=Regex.Match(label,@"^(.+?)\s{2,}((?:Ctrl\+|Alt\+|F\d|Esc).*)$");
            if(parts.Success)AddCommand(menu,parts.Groups[1].Value.Trim(),run,null,parts.Groups[2].Value);
            else AddCommand(menu,label,run);
        }
        ShowSurface(menu);
    }
    ContextMenu AccountMenu(){
        var menu=Surface(Account,PlacementMode.Top);
        AddCommand(menu,"打开原站账号菜单",()=>Popup(Site.Home),"\uE8A7");
        AddCommand(menu,"重新登录 / 切换账号",SignIn,"\uE748");
        Divide(menu);
        AddCommand(menu,"退出登录并清除本机站点数据…",Logout,"\uE7E8",danger:true);
        return menu;
    }
}
