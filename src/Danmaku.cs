using System.Windows;

namespace ThreadView;

public partial class Shell
{
    void ToggleDanmaku(object sender,RoutedEventArgs e){
        if(!playing||native||covered||held)return;
        preferences.Danmaku=!preferences.Danmaku;
        if(!preferences.Save())Info("未能保存弹幕设置");
        ArrangePreview();ApplyDanmaku();
    }
    async void ApplyDanmaku(){
        if(web==null||closed||native||!CanSee||!mediaReady||!Site.IsContent(web.Source))return;
        int epoch=previewEpoch;
        var args=System.Text.Json.JsonSerializer.Serialize(new {enabled=preferences.Danmaku,
            opacity=preferences.DanmakuOpacity,area=preferences.DanmakuArea});
        try{
            string result=await web.ExecuteScriptAsync(PageScripts.Danmaku+"("+args+")");
            if(result!="true"&&epoch==previewEpoch&&preferences.Danmaku&&!closed)
                Info("未找到弹幕控件，当前视频可能不支持弹幕。");
        }catch(Exception ex) when(ex is InvalidOperationException or System.Runtime.InteropServices.COMException){}
    }
}
