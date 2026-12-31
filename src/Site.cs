using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.IO;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
namespace ThreadView;

internal static class Site
{
    public const string Home = "https://www.bilibili.com/";
    public const string Login = "https://passport.bilibili.com/login?gourl=https%3A%2F%2Fwww.bilibili.com%2F";
    public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ThreadView");
    public static Task<CoreWebView2Environment> Create(string? folder=null) =>
        CoreWebView2Environment.CreateAsync(null,folder??Path.Combine(Root,"WebView2"));
    public static bool Allowed(string? address) =>
        Uri.TryCreate(address,UriKind.Absolute,out var u) && u.Scheme=="https" && u.IsDefaultPort && u.UserInfo=="" &&
        (u.Host=="bilibili.com" || u.Host.EndsWith(".bilibili.com",StringComparison.OrdinalIgnoreCase) || u.Host=="b23.tv");
    public static bool IsContent(string address) => Allowed(address) && new Uri(address).Host is "www.bilibili.com" or "search.bilibili.com";
    public static async Task<CoreWebView2> Setup(IWebView2 view,CoreWebView2Environment env,Action<string> popup,Action blocked)
    {
        await view.EnsureCoreWebView2Async(env);
        var web=view.CoreWebView2;
        web.Settings.AreHostObjectsAllowed=false;
        web.Settings.IsWebMessageEnabled=false;
        web.Settings.IsPasswordAutosaveEnabled=false;
        web.Settings.IsGeneralAutofillEnabled=false;
        web.Settings.IsStatusBarEnabled=false;
        web.Settings.IsZoomControlEnabled=true;
        web.Settings.IsSwipeNavigationEnabled=false;
        web.IsMuted=true;
        web.NavigationStarting+=(_,e)=>{if(!Allowed(e.Uri) && e.Uri!="about:blank"){e.Cancel=true;blocked();}};
        web.NewWindowRequested+=(_,e)=>{e.Handled=true;if(Allowed(e.Uri))popup(e.Uri);else blocked();};
        web.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
        web.DownloadStarting+=(_,e)=>e.Cancel=true;
        web.LaunchingExternalUriScheme+=(_,e)=>e.Cancel=true;
        return web;
    }
}
internal sealed class Passport : Window
{
    readonly WebView2CompositionControl view=new();
    readonly TextBlock label=new(){VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,10,0)};
    bool closed;
    public Passport(CoreWebView2Environment environment,Shell shell)
    {
        Title="ThreadView  ·  哔哩哔哩官方登录";
        Width=Math.Min(1140,SystemParameters.WorkArea.Width*.94);
        Height=Math.Min(760,SystemParameters.WorkArea.Height*.92);
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var panel=new DockPanel();
        foreach(var key in new[]{"Ink","Hover","SideBg","Soft","SurfaceHover"})Resources[key]=shell.Resources[key];
        Background=(Brush)shell.Resources["SideBg"];Foreground=(Brush)shell.Resources["Ink"];
        var bar=new DockPanel{Height=50,Background=Background};
        void Add(string name, Action click){
            var b=new Button{Content=name,Padding=new Thickness(14,6,14,6),Margin=new Thickness(0,8,10,8),Style=(Style)shell.Resources[typeof(Button)],Background=(Brush)shell.Resources["SurfaceHover"]};
            b.Click+=(_,_)=>click();DockPanel.SetDock(b,Dock.Right);bar.Children.Add(b);
        }
        Add("完成并返回",Close);Add("刷新",()=>view.CoreWebView2?.Reload());Add("B 站首页",()=>view.CoreWebView2?.Navigate(Site.Home));
        bar.Children.Add(label);DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);
        panel.Children.Add(view);Content=panel;label.Text="正在打开 B 站官方登录页…";
        Closed+=(_,_)=>{closed=true;view.Dispose();};
        Loaded+=async (_,_)=>{
            try{
                var web=await Site.Setup(view,environment,url=>view.CoreWebView2.Navigate(url),()=>label.Text="已拦截外部跳转");
                if(closed)return;
                web.NavigationStarting+=(_,e)=>{if(Site.Allowed(e.Uri))label.Text="https://"+new Uri(e.Uri).Host+"   ·   请使用哔哩哔哩客户端扫码";};
                web.NavigationCompleted+=(_,e)=>{
                    if(closed)return;
                    if(!e.IsSuccess){label.Text="网页加载失败，请刷新或从首页登录";return;}
                    if(Site.IsContent(web.Source))label.Text="https://"+new Uri(web.Source).Host+"   ·   登录后请点右侧完成并返回";

                };
                web.Navigate(Site.Login);
            }catch{if(!closed) label.Text="加载失败，请关闭此窗口并重试。";}
        };
    }
}
