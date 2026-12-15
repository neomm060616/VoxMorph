# VoxMorph 实时变声器 0.4.0 · Windows 11 x64 测试版

首次从源码构建，请先看下方「构建与实现」。构建后双击 release\VoiceChanger-Setup-x64.exe，确认后按当前用户安装，开始菜单搜索“实时变声器”。也可直接运行 build\VoiceChanger.exe，保留同目录的 VoiceCore.dll、DirectML.dll、onnxruntime.dll、content.onnx 和 voice.onnx。安装包未签名。无需安装开发工具，依赖 Windows 11 自带的 .NET Framework 4.8 或更高版本、WPF、UCRT 和 WASAPI。程序离线运行，默认低延迟 DSP。自然音色 AI 使用 RVC v2 和 ONNX Runtime DirectML（NVIDIA 显卡）或 CPU。使用方法见 [模型导入](docs/模型导入.md)、[第三方来源](docs/第三方来源.md)、[实机读回](docs/GPU读回.md) 和 [调音工作台与新版验收](docs/工作台.md)。

## 第一次使用

1. 用约定的账号和密码登录。程序保存当前 Windows 用户的 DPAPI 会话，退出登录后需要重新输入。登录失败不锁定。安装包含专属账号校验数据，请只在可信设备之间传递。
2. 本机优先选 Realtek 麦克风。输出请选已连接的耳机，佩戴后点“开始变声”，再开启“耳机监听”。初始监听关闭时可以只观察电平或录音。请避免用外放监听引起啸叫。按住原声对比只影响监听。
3. 选择低延迟 DSP 时，从三组预设开始，调节音高、共振峰和效果强度。高级参数包含高通、噪声门、增益和软限幅。强度为 0% 时会保留前处理后的干声。自定义预设同时保存设备。载入包含其他设备的预设前请先停止变声。
4. 开始录音后点停止录音，再打开文件夹。默认使用 Windows 文档目录下的 VoiceChanger\Recordings。设置页可更改路径和导出诊断。
5. 若需第三方通话，另行安装 VB-CABLE，并在设备与路由页重新检测。把本软件输出选为 CABLE Input，监听选耳机，目标应用的麦克风选 CABLE Output。由对端确认实际听感。缺少驱动时仅使用本机功能。
6. 设备中断后先检查连接和麦克风权限，停止后重新检测、选择设备并显式启动。设置和日志在 %LOCALAPPDATA%\VoiceChanger。通过 Windows 已安装的应用卸载，保留设置和录音。卸载后如需清理可手动移除相应目录。

## 构建与实现

账号和加盐哈希只在本地生成，已被 Git 忽略。编译出的程序和安装包内含本机登录校验数据，请勿公开上传。

使用 Windows 11 x64、PowerShell 7.7.0、MinGW-w64 x86_64-ucrt-posix-seh GCC/G++ 16.2.0 r3、系统 Framework64 v4.0.30319 的 csc.exe 4.8.9032.0。仓库包含 miniaudio 0.11.23 单头文件，来源 https://github.com/mackron/miniaudio/tree/0.11.23 ，许可证见文件末尾。构建后依赖哈希见 docs\SHA256.txt。确保 gcc 和 g++ 位于 PATH，进入工程根目录执行下列命令。

~~~powershell
pwsh -NoProfile -File .\init-account.ps1  # 只在首次构建前运行
 # 从已安装的 0.4.0 复制四项依赖到 build，或用以下两行重建（Python 3.13.9，初次需联网）
python -m pip install torch==2.8.0 onnx==1.19.1 numpy==2.3.4 onnxruntime==1.32.0
pwsh -NoProfile -File .\tools\prepare-ai.ps1
pwsh -NoProfile -File .\build.ps1 -Test
~~~

去掉 -Test 即只编译和打包。测试默认只枚举设备、处理合成音、渲染界面和验证安装载荷。在测试前将 $env:VOICE_TEST_MIC 设为 '1' 可额外对每个输入做约 3.2 秒无监听、不落盘的采集探测。按输出逐项检查 fault 和 pts，探测失败不会阻止打包。build 目录为生成文件。另需保留 tools、docs 和根目录脚本。开发期 Python ONNX Runtime 仅用于导出对照，Windows 客户端使用 1.22.1，编译时间戳可能影响哈希。

- src/App.cs、Pages.cs、Workbench.cs、Entry.cs、skin.xaml 实现本地登录和原生 WPF 控件。账号在 vendor/username.txt 中，vendor/account.dat 是 16 字节随机盐和 32 字节 PBKDF2-HMAC-SHA256 结果的十六进制串，迭代 600000 次。无明文密码。换凭据需更新校验数据后重新打包。
- src/ma.c、audio.cpp 和 mixer.hpp 实现 WASAPI 采集与混音，CABLE 优先独占写入，其他设备共享、48 kHz 单声道 float、请求周期 240 帧。内部以采集帧号作为 PTS，双读头延迟线移调，三段可移动谐振峰近似调整音色。噪声门仅压低弱信号。Processor 接口供后续处理器扩展。输出环形队列每端 16 块，水位反馈微调上限 ±800 ppm。录音队列 256 块，满时丢块并记录最近 gap 帧号，文件不会补齐缺失段。
- src/Setup.cs 生成按用户安装的 EXE。默认安装到 %LOCALAPPDATA%\Programs\VoiceChanger。可点击“浏览”选择最终安装目录，或输入完整路径，例如 E:\应用程序\实时变声器。请选有写入权限的独立目录。支持桌面快捷方式。已有安装时可用新版安装器更换目录，迁移会移除原安装目录内的程序文件，配置与录音位置保持不变。安装升级前关闭程序。docs\验收记录.md 列出已测范围与剩余工作。
