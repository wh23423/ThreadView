using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace ThreadView;
internal sealed record Clip(string Title,string Author,string Time,string Url,WatchMark? Watch=null);
internal sealed record Snapshot(bool? SignedIn,Clip[] Items,bool Check,bool Empty);

internal static partial class MediaLink
{
    [GeneratedRegex(@"^(BV[0-9a-zA-Z]{10}|av[0-9]{1,18})$", RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)]
    private static partial Regex Code();
    internal static int Part(string url){
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri))return 1;
        var part=uri.Query.TrimStart('?').Split('&').FirstOrDefault(a=>a.StartsWith("p="));
        return part!=null&&int.TryParse(part[2..],out int p)&&p is >0 and <=9999999?p:1;
    }
    internal static string PartKey(string url)=>Clean(url) is string normalized
        ?normalized.Split('?')[0]+"?p="+Part(normalized):url;
    internal static string At(string url,int page,int seconds=0){
        var path=(Clean(url)??throw new ArgumentException("Invalid video URL")).Split('?')[0];
        return path+"?p="+Math.Clamp(page,1,9999999)+(seconds>0?"&t="+Math.Min(seconds,9999999):"");
    }
    public static string? Clean(string text){
        string id=text, args="";
        if(Uri.TryCreate(text,UriKind.Absolute,out var url)){
            if(url.Scheme is not ("https" or "http")||url.Host is not ("bilibili.com" or "www.bilibili.com" or "m.bilibili.com"))return null;
            var seg=url.AbsolutePath.Split('/',StringSplitOptions.RemoveEmptyEntries);
            if(seg.Length!=2||seg[0]!="video")return null;
            id=seg[1];
            var keep=url.Query.TrimStart('?').Split('&').Where(s=>Regex.IsMatch(s,@"^(p|t)=[0-9]{1,7}(\.[0-9]{1,3})?$")).Take(2);
            args=string.Join('&',keep);
        }
        if(!Code().IsMatch(id))return null;
        id=(id.StartsWith("bv",StringComparison.OrdinalIgnoreCase)?"BV":"av")+id[2..];
        return Site.Home+"video/"+id+"/"+(args==""?"":"?"+args);
    }
}
internal static class App
{
    [STAThread] public static void Main(){
        using var mutex=new Mutex(true,@"Local\ThreadView.Desktop.Installed",out var first);
        if(!first){MessageBox.Show("ThreadView 已经打开，请从任务栏切换到正在使用的窗口。","ThreadView");return;}
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        app.DispatcherUnhandledException+=(_,e)=>{
            MessageBox.Show("窗口出现异常，请重新打开应用。错误类型："+e.Exception.GetType().Name,"ThreadView");
            e.Handled=true;app.Shutdown(1);
        };
        try{app.Run(new Shell());}
        catch(Exception ex){MessageBox.Show("无法启动，请检查 WebView2 Runtime。"+ex.GetBaseException().Message,"ThreadView");}
    }
}

