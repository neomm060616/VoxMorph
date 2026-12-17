# 0.8.6 专业调音台

## 操作

1. 在「通道与总线」选输入设备。系统声和虚拟输入共用第三条，伴奏和第二硬件输入共用第四条。
2. 选择 A 组监听设备及 B 组外发目标。独听仅影响 A 组。原麦与第二硬件输入无法直接送入内置 B1/B2。确认目标后再开启内置外发。
3. 电平条长度表示 RMS，细线和读数表示保持约 0.95 秒的峰值。悬停查看两项 dBFS 数值。达到满刻度时提示削波约两秒。输入变声源为单声道，声像处理后可形成不同的左右输出。
4. 上下拖动人声增强旋钮，双击关闭。增强值为 x 时，临时启用该通道效果，门限为 −80 + 4.5x dB，压缩比为 (1 + 0.5x)∶1。手动参数保留，切回手动后可编辑。此算法与官方 Audibility 分开。
5. 在「外部 Remote」点击「连接控制」。先看控制对象和版本，再选官方通道。带星号的滑杆值需点击「写入」，Color 面板松开时提交。Standard 的 A、B 路由对应 Strip[i].A1、Strip[i].B1，输出电平从第 0、8 通道开始。选择输出设备请点「打开官方面板」。官方路由可能传送未变声的声音。
6. 重启前停止录音并确认音频空闲。内置重启会关闭监听和发送。官方重启后重新读取设备与参数，若连接中断需手动重连。急停 Ctrl+F12 只保护内置发送。

## 实现与来源

基于 [VoxMorph v0.8.5](https://github.com/neomm060616/VoxMorph/tree/v0.8.5)。沿用 ConsolePage.cs、ConsoleState.cs、Remote.cs、rack.hpp 和 buses.hpp。新增 meter086.hpp 与 matrixStereo086，保留 matrixRead 的 43 项布局。内置滤波、混响、延迟、门限和压缩仍走现有处理链。

使用已安装的 VoicemeeterRemote64.dll。沿用单工作线程，读取参数和电平，处理明确的用户操作，随后重新读取参数并对照目标值。未嵌入官方混音引擎或 DLL。

- [Voicemeeter SDK 授权](https://github.com/vburel2018/Voicemeeter-SDK/blob/63578cc576380f139bc08c541087a42d1c9ebe38/README.md) · Copyright (c) 2021 Vincent Burel
- [example0/vmr_client.c](https://github.com/vburel2018/Voicemeeter-SDK/blob/63578cc576380f139bc08c541087a42d1c9ebe38/example0/vmr_client.c#L1562) · V.Burel (c) 2015–2026。参考 SetParameterFloat 调用 Command.Restart，值为 1。
- [Remote API X.1.2.9](https://github.com/vburel2018/Voicemeeter-SDK/blob/63578cc576380f139bc08c541087a42d1c9ebe38/VoicemeeterRemoteAPI.pdf) 与 [GetLevel 通道表](https://github.com/vburel2018/Voicemeeter-SDK/blob/63578cc576380f139bc08c541087a42d1c9ebe38/VoicemeeterRemote.h#L242)。

## 本轮验证

- Windows x64 游客版、原生核心和安装器编译通过。使用隔离档案打开实际 WPF 窗口，内置引擎未启动，外发关闭。
- Standard 1.0.8.8 只读连接成功。切换通道、效果器、设备与录音、场景和 Remote 后，内置混音配置与官方可读浮点参数一致。已主动断开 Remote 会话。
- tests/meter086.cpp 用左右交替的 1 kHz 合成信号检测电平。活动侧峰值 0.5、RMS 约 0.353553，另一侧为零。验证满刻度峰值保留和读取后清零。
- tests/send_gate.cpp 使用真实混音代码离线验证原麦、第二硬件输入不能直达 B1/B2，监听独听不切断变声发送，急停及故障保护通过。
- 未实际写入官方参数，未执行两种引擎重启、意外断连、硬件回放、通话送麦、安装卸载或 Banana、Potato 实机验证。未开展压力测试。
