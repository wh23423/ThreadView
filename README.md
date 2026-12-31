# ThreadView

一个面向 Windows 的非官方哔哩哔哩桌面客户端。使用 WPF、.NET 10 和 Microsoft Edge WebView2。界面参考 Codex，代码行是内容索引，不会执行，也不会读取本机代码或调用 AI。项目灵感来自 [BiliShu](https://github.com/Jack-Cherish/BiliShu)。

[下载最新版安装包](https://github.com/wh23423/ThreadView/releases/latest) · [版本记录](https://github.com/wh23423/ThreadView/releases)

## 安装

在 Releases 中选择 `ThreadView-Setup-版本号.exe`。需要 Windows 10/11 x64 和 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。安装到当前用户的程序目录，创建桌面及开始菜单快捷方式。安装前请退出旧版，之前的便携版用户可直接安装。安装包没有 Windows Authenticode 证书，Windows 可能提示未知发布者。

## 使用

1. 从左下角头像进入官方扫码登录，确认后点「完成并返回」。左栏依次为推荐、热门、关注动态、收藏夹。
2. 鼠标悬停在代码行上查看标题，点击播放。按 Ctrl + K 可搜索或粘贴 BV 号、站内视频链接。浮窗盖住输入框时会临时避让。
3. 拖顶部手柄调整浮窗位置，拉两侧或底边缩放。两套布局各自记住名称、尺寸和相对位置。按 F6 修改布局。小尺寸下评论与关闭等操作放在更多菜单。
4. 点左下角齿轮打开设置。点击快捷键右侧的键位后按新组合，再点保存。冲突时请先修改占用该键的操作。每个按键只在应用内生效，部分键盘需要配合 Fn。
5. 在「播放与声音」设置静音和音量。初次默认静音。浮窗声音按钮与音量偏好会保留。开启声音后按住临时预览键也会有声音，松开即暂停、临时静音并隐藏，重新主动播放时恢复之前的选择。切换应用后也需主动恢复。

| 默认按键 | 功能 |
| --- | --- |
| F8 | 按住临时预览，松开暂停并隐藏 |
| F7 | 固定或隐藏浮窗 |
| Ctrl + Shift + M | 切换静音 |
| F6 | 布局和预览选项 |
| F9，Ctrl + 1，Ctrl + 2 | 切换或指定布局 |
| Ctrl + J | 显示或收起评论 |
| Ctrl + K | 搜索 |
| Ctrl + B，F4 | 切换左右侧栏 |
| Ctrl + M，Ctrl + L | 显示标题或切换列表 |
| Ctrl + N | 新聊天 |
| Alt + 左右方向键 | 返回或前进 |
| Esc，Ctrl + Shift + H | 收起、收起或恢复 |

## 更新与隐私

在「设置 → 版本更新」中可手动检查、启动时检查，也可选择自动下载并在正常退出时安装已下载的正式版。默认只自动检查。下载源限定为本仓库 Releases。更新前使用应用内置公钥核验安装包的 RSA-PSS 签名与文件版本，并在 GitHub 返回 SHA-256 时核对摘要。验签失败不启动安装程序。发布页另有 `.sig` 和 `.sha256` 文件供核对。应用内更新签名与 Windows 代码签名相互独立。

登录数据由本机 WebView2 管理。配置位于 `%LOCALAPPDATA%\ThreadView`，其中 `settings.json` 保存快捷键、声音和更新偏好，`layouts.json` 保存布局。覆盖安装与卸载保留该目录。共享设备请先从账号菜单退出并清除站点数据。隐藏画面不会清除账号观看历史、系统记录或网络记录。

客户端依赖站点实际展示的内容和登录权限。站点改版、登录过期、验证或播放权限限制可能影响功能。评论发布需要在官方编辑器内手动确认。ThreadView 与哔哩哔哩、OpenAI 均无官方关联。

## 构建

在 Windows x64 上安装 .NET 10 SDK、PowerShell 7.2 以上版本和 NSIS 3 Unicode。在仓库根目录执行以下命令。

```powershell
./scripts/Build.ps1 -Makensis 'C:\Program Files (x86)\NSIS\makensis.exe'
```

`dist/app/ThreadView.exe` 为独立应用，`dist/ThreadView-Setup-版本号.exe` 为安装包。发布者更新项目版本号后在原签名账户使用 `-Sign` 生成分离签名，再将同一版本的 Setup、签名和校验文件发布至对应的 vX.Y.Z 正式 Release。签名使用发布者 Windows 账户的 CNG 密钥，仓库只含公钥。自行分发的分支请设置自己的更新地址和密钥，或禁用更新。

第三方组件声明见 [Notices](Notices)。
