using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ThreadView;

public partial class Shell
{
    void StyleTextMenus(){
        foreach(var box in new[]{Query,Filter,LayoutEdit}){
            var menu=Surface(box,System.Windows.Controls.Primitives.PlacementMode.MousePoint);
            menu.PlacementTarget=box;
            menu.VerticalOffset=0;
            AddCommand(menu,"剪切",box.Cut,"\uE8C6","Ctrl+X");
            AddCommand(menu,"复制",box.Copy,"\uE8C8","Ctrl+C");
            AddCommand(menu,"粘贴",box.Paste,"\uE77F","Ctrl+V");
            Divide(menu);
            AddCommand(menu,"全选",box.SelectAll,"\uE8B3","Ctrl+A");
            menu.Opened+=(_,_)=>{
                ((MenuItem)menu.Items[0]).IsEnabled=((MenuItem)menu.Items[1]).IsEnabled=box.SelectionLength>0;
                ((MenuItem)menu.Items[4]).IsEnabled=box.Text.Length>0;
            };
            box.ContextMenu=menu;
        }
    }
    // Owner-bound confirmation keeps the same surface and explicitly requires a click for logout.
    bool ShowPanelDialog(string title,string body,bool confirm=false){
        var box=new Window{
            Owner=this,Title=title,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.None,
            SizeToContent=SizeToContent.Height,Width=confirm?385:408,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,AllowsTransparency=true,
            Background=Brushes.Transparent,FontFamily=FontFamily,FontSize=13,Foreground=(Brush)Resources["Ink"]
        };
        foreach(var key in new[]{"Ink","Hover","Soft","SideBg","SurfaceHover"})box.Resources[key]=Resources[key];
        var content=new StackPanel();
        content.Children.Add(new TextBlock{Text=title,FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,13)});
        var text=new TextBlock{Text=body,TextWrapping=TextWrapping.Wrap,Foreground=(Brush)Resources["Soft"],LineHeight=23};
        content.Children.Add(new ScrollViewer{Content=text,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Min(460,ActualHeight-180)});
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};
        var cancel=new Button{Content=confirm?"取消":"知道了",IsCancel=true,Style=(Style)Resources[typeof(Button)],Background=(Brush)Resources["SurfaceHover"],Padding=new Thickness(16,7,16,7)};
        cancel.Click+=(_,_)=>box.DialogResult=false;
        actions.Children.Add(cancel);
        if(confirm){
            var accept=new Button{Content="退出并清除",Style=(Style)Resources[typeof(Button)],Foreground=(Brush)Resources["Danger"],Padding=new Thickness(14,7,14,7),Margin=new Thickness(6,0,0,0)};
            accept.Click+=(_,_)=>box.DialogResult=true;
            actions.Children.Add(accept);
        }
        content.Children.Add(actions);
        box.Content=new Border{Child=content,Padding=new Thickness(21,18,21,16),Background=(Brush)Resources["SurfaceBg"],BorderBrush=(Brush)Resources["SurfaceLine"],BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(13)};
        box.Loaded+=(_,_)=>cancel.Focus();
        return box.ShowDialog()==true;
    }
}
