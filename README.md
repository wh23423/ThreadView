[![播放 ThreadView 功能演示，约 25 秒。上班摸鱼看 B 站](docs/demo.jpg)](https://wh23423.github.io/ThreadView/)

# ThreadView

**把 B 站视频藏进一行代码。** ThreadView 是一款 Codex 风格的非官方哔哩哔哩 Windows 客户端。鼠标移到代码行上，片名和 UP 主就会出现。点一下，视频在右侧小窗播放，列表留在原位。

[**下载 Windows 安装包**](https://github.com/wh23423/ThreadView/releases/latest) · [看 25 秒演示](https://wh23423.github.io/ThreadView/) · [使用指南](docs/guide.md) · [版本记录](https://github.com/wh23423/ThreadView/releases)

## 第一次使用

1. **安装。** 在最新版 Release 的 Assets 中下载 `ThreadView-Setup-版本号.exe`。支持 Windows 10 2004 及以上版本和 Windows 11，均需 x64 及 [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。安装包暂无 Windows 代码签名，系统可能提示未知发布者。
2. **登录。** 点左下角头像，在 B 站官方窗口扫码，确认后点「完成并返回」。关注动态、收藏夹和观看历史都在左栏 `dot` 下。
3. **找视频。** 按 `Ctrl + K` 输入关键词、BV 号或视频链接，点击结果行播放。首次播放默认静音，按 `Ctrl + Shift + M` 开启声音。

## 想看一眼，还是接着看？

| 操作 | 效果 |
| --- | --- |
| 点击视频行 | 正常播放。切到其他窗口、翻页或打开设置时，视频继续播放。 |
| 打开视频后按住 `F8` | 临时预览。松手或切到其他窗口，视频立即暂停、静音并隐藏。 |
| 按 `Esc` | 收起工作区并静音。按 `Ctrl + Shift + H` 恢复工作区。 |

快捷键在应用内生效。点左下角齿轮可以改键，也可以绑定鼠标侧键。收起画面不会清除 B 站观看历史。

## 小窗里能做什么？

- **随手摆放。** 拖住左上角点阵，把小窗从右栏拉出来。宽高可以单独调，拖回右侧就能停靠。两套布局分别记住位置和尺寸。
- **追 UP 主。** 用昵称、UID 或空间链接找人，按时间或播放量浏览投稿。展开动态和评论里的图片，按方向键翻看。
- **边看边聊。** `Ctrl + D` 切换弹幕，`Ctrl + J` 展开评论和楼中楼。点播放器下方的文件名，可以查看视频统计、播放进度和当前分 P。
- **留到下次。** `Ctrl + Shift + B` 记下当前分 P 和秒数，之后从「书签与队列」跳回。右键视频行可加入本次会话的待播队列。

[查看完整快捷键和操作说明 →](docs/guide.md)

## 关于项目

ThreadView 使用 WPF、.NET 10 和 Microsoft Edge WebView2。界面中的 TypeScript 代码只用来展示内容索引，程序不会执行这些代码、读取你的项目或调用 AI。设计灵感来自 [BiliShu](https://github.com/Jack-Cherish/BiliShu)。

## 更新与隐私

在「设置 → 版本更新」中可手动检查、启动时检查，也可选择自动下载并在正常退出时安装已下载的正式版。默认只自动检查。下载源限定为本仓库 Releases。更新前使用应用内置公钥核验安装包的 RSA-PSS 签名与文件版本，并在 GitHub 返回 SHA-256 时核对摘要。验签失败不启动安装程序。发布页另有 `.sig` 和 `.sha256` 文件供核对。应用内更新签名与 Windows 代码签名相互独立。

「设置 → 版本更新」还可清理旧安装包，保留当前版本、待安装版本和最近一个旧版本。

登录数据由本机 WebView2 管理。配置位于 `%LOCALAPPDATA%\ThreadView`，其中 `settings.json` 保存快捷键、声音和更新偏好，`layouts.json` 保存布局。`bookmarks.json` 保存本机书签，不同 B 站账号共用。覆盖安装与卸载保留该目录。共享设备请先从账号菜单退出并清除站点数据。隐藏画面不会清除账号观看历史、系统记录或网络记录。

客户端依赖站点实际展示的内容和登录权限。站点改版、登录过期、验证或播放权限限制可能影响功能。评论发布需要在官方编辑器内手动确认。ThreadView 与哔哩哔哩、OpenAI 均无官方关联。

## 构建

在 Windows x64 上安装 .NET 10 SDK、PowerShell 7.2 以上版本和 NSIS 3 Unicode。在仓库根目录执行以下命令。

```powershell
./scripts/Build.ps1 -Makensis 'C:\Program Files (x86)\NSIS\makensis.exe'
```

`dist/app/ThreadView.exe` 为独立应用，`dist/ThreadView-Setup-版本号.exe` 为安装包。发布者更新项目版本号后在原签名账户使用 `-Sign` 生成分离签名，再将同一版本的 Setup、签名和校验文件发布至对应的 vX.Y.Z 正式 Release。签名使用发布者 Windows 账户的 CNG 密钥，仓库只含公钥。自行分发的分支请设置自己的更新地址和密钥，或禁用更新。

第三方组件声明见 [Notices](Notices)。
