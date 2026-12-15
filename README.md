# Endfield Manager

《明日方舟：终末地》国服 Windows 启动器管理工具。支持官服和哔哩哔哩服，界面为简体中文。非官方项目，与鹰角网络及哔哩哔哩无隶属关系。

**[下载 Windows 试用版](https://github.com/OCgRavEN1011/Endfield-Manager/releases/tag/v0.1.0-beta.2)** · [报告问题](https://github.com/OCgRavEN1011/Endfield-Manager/issues)

![两个启动器，一个游戏目录](preview.png)

## 开始使用

面向 Windows 10 / 11 x64，需 .NET Framework 4.8。下载 Release 中的 EndfieldManager.exe，放在可写的本地目录运行。试用版未签名，不需要安装 Git 或 PowerShell 模块。

1. 准备一份已安装的游戏本体。切换双服还需本机已有两服渠道文件，详见下文。打开管理器，点“自动识别”。程序检查当前目录、上级目录、固定盘根目录下的 Endfield 文件夹和部分鹰角卸载记录，不扫描全盘。
2. 界面只有三项：官服启动器、B 服启动器、游戏目录。游戏本体只需选择一次。启动器应选包含 Launcher.exe 的文件夹；游戏目录应选包含 Endfield.exe 和 Endfield_Data 的文件夹。可点“选择”或粘贴路径。只用一个渠道时，另一个启动器留空。
3. 点击“检查并保存”。配置仅写入本机 %LOCALAPPDATA%\EndfieldManager\paths.txt。换电脑后重新识别。删除此文件即可重置。
4. 退出正在运行的游戏和启动器，再点“启动官服”或“启动 B 服”。工具打开原版启动器，登录和开始游戏仍由原版启动器处理。

**原版启动器显示“下载游戏”怎么办？** 本工具检查本地文件，不会修改原版启动器的安装数据库。如果原版启动器提供定位已有游戏的功能，请在其中指定对应的游戏目录。无法识别时先停止，不要覆盖已有安装。请反馈渠道、版本和错误信息，务必遮挡账号和个人路径。

## 功能边界

- 普通安装只启动游戏目录实际对应的渠道。仅有一服的程序加两个启动器，不能直接切换另一服。软件不提供或下载渠道文件、游戏资源，不支持国际服。旧版设置的两个游戏目录相同会自动合并，不同则需重新选择一个。
- “关闭全部启动器”会检查已选目录中的进程，先尝试正常关闭，必要时结束对应后台。请勿在下载、修复、更新或游戏运行时使用。权限不足时从托盘退出。
- 试用版只在一台 Windows 电脑做过本地路径检查和模拟目录测试。真实双服登录、不同启动器版本和其他电脑尚未完整验证。若文件标记或安装结构改变，可能识别失败。

## 已有共享布局（实验功能）

只兼容预先配置好两渠道程序的共享布局，该模式只需一套大型资源，渠道程序分别保留。程序不会替你建立共享布局。目录结构如下，方括号代表非当前渠道。

    Endfield/
      Game/                         当前渠道，含 Endfield_Data/StreamingAssets
      Channels/[Official 或 Bilibili]/  非当前渠道，不含 StreamingAssets
      Manager/active.txt            当前渠道名 Official 或 Bilibili
      Manager/Official.sha256       官服 Endfield.exe 的 SHA-256
      Manager/Bilibili.sha256       B 服 Endfield.exe 的 SHA-256

游戏目录选择 Game 一次即可。切换会在同一卷内移动渠道目录，保留当前 StreamingAssets。切换前请自行备份。文件版本不匹配、出现 pending.log 或 Transit 时会停止。切换失败会尝试原路回退，突然断电时不保证自动恢复。请保留日志与全部目录，勿手动删除、卸载或强行更新共享安装。

## 构建与测试

在装有 .NET Framework 4.8 的 Windows x64 电脑上运行 PowerShell 脚本：

    .\build.ps1

输出为 bin\EndfieldManager.exe。测试使用单独的模拟目录，覆盖中文和空格路径、手动选择、渠道错误、共享切换、四步故障回退及版本变化。可选的 bin\Tests.exe --inspect 只读检查本机识别到的两套安装。

本仓库不包含游戏、官方启动器、用户配置或登录数据。英文图标为项目自行排版设计。
