# VoxMorph 0.9.0 · DSP Match Windows x64

基线为 v0.8.7（ae6bff27ac2e374985d05592a2670c46a4c862e4）。本版隔离访客配置，未迁移原档案。先退出旧版，双击 VoxMorph.exe，进入「智能音色匹配」。录制或导入 1–15 秒人声。批量同句分析前请照读屏幕台词并选中「同台词」，其他内容选「不同句」。生成后逐项试听并保存需要的预设。应用后外发默认关闭。切换档案请重新匹配。使用本人或获授权的素材。

## 缓冲和延迟

DSP Match 默认极速，预填 2 块。均衡、高音质、录音棚分别为 3、4、6 块。可在停机时切换。主机输出按每块 240 帧、48 kHz 计算，预填 2 块约 10 ms。发生欠载后每次增加 1 块，最多多加 2 块，总计不超过 10 块。重开音频流恢复所选档位。极速和均衡优先在共享模式请求两个周期，协商失败时重试原参数。保留设备选择和独占设置，不改系统默认设备或安装驱动。

|回环路径|第 1 轮中位数 / P95|第 2 轮中位数 / P95|
|---|---|---|
|虚拟线缆直通|83.70 / 84.04 ms|88.96 / 89.41 ms|
|匹配，4 块预填|125.11 / 126.40 ms|139.99 / 140.84 ms|
|匹配，2 块预填|114.52 / 115.16 ms|125.66 / 126.45 ms|

测试使用 i5-13500H、VB-Audio Virtual Cable 3.5.2.0、WASAPI 共享模式、48 kHz，实际播放周期 240 帧、采集周期 480 帧。主机输出播放器与输入回调在同一测试进程内运行，记录合成脉冲注入到虚拟线缆采集回调首次越过阈值的时间。每组 16 个脉冲全部收到，P95 取最近秩，匹配组未记录到欠载、丢块或引擎故障。第二轮包含欠载分支补零修正。测试未覆盖实际跨进程调度和物理麦克风。两次极速结果均高于 50 ms，Stretch 自身的 30 ms 仅为算法延迟。设备差异、调度和其他音频应用都会影响实际值。

离线和实时回调在中性设置下补偿延迟后逐样本一致，220 Hz 升 12 半音测得 440.5 Hz。通过预填、模拟欠载恢复、急停和协议测试。尚未对真人新录台词做盲听评分，也未做物理设备热拔插的双总线长录测试。

## 新增依赖和声明
|项目|上游和提交|许可与源码位置|
|---|---|---|
|WORLD|https://github.com/mmorise/World/tree/c794856b537758a3d300757db2e5e31685a822c2 |BSD 修改版，vendor/World|
|Signalsmith Stretch|https://github.com/Signalsmith-Audio/signalsmith-stretch/tree/88061fd4eda56a2353c5d65c74aa3f4ccf76f9da |MIT，vendor/Stretch|
|Signalsmith Linear，Stretch 的传递依赖|https://github.com/Signalsmith-Audio/linear/tree/7bb1c8f36794d6980080ce817c91f8da8fe56a66 |MIT，vendor/Stretch/signalsmith-linear|

对应目录附 LICENSE.txt，二进制版另附三个 LICENSE 文件。原有 miniaudio、VST3、ONNX Runtime、DirectML、MeanVC2、RVC 等沿用基线，详见 docs/第三方来源.md 和各依赖许可文件。合成参考来源见 默认音源/来源.md。DSP Match 本身不需要 Python、联网或 GPU。AI 模型不随源码分发。

## 从源码构建
Windows x64、PowerShell 7、MinGW-w64 GCC/G++ 16.2.0、系统 .NET Framework 4.8 x64 WPF 编译器。解压后在含 build.ps1 的目录运行以下命令。补丁适用于干净的基线检出，完整源码包已经合入补丁。

~~~powershell
.\build.ps1 -Stage Native
.\build.ps1 -Stage App
~~~

得到 release/免安装版 下的 VoiceCore.dll 和 VoxMorph.exe。将发布包的 默认音源 文件夹复制到该目录。使用原有 AI 引擎时还需复制对应的原版运行库和权重。交付使用免安装构建，勿覆盖旧目录。

## 复核
在源码根目录运行以下命令。脚本在 build 下输出独立测试配置、截图和预设。最后一项分析脚本需要 Python 3、NumPy、SciPy。

~~~powershell
.\tests\ui90.ps1
.\tests\match90.ps1
python -X utf8 tests/measure90.py release/免安装版/默认音源/参考人声 build
~~~

可选回环测试须先退出其他虚拟线缆使用者。测试会向 VB-CABLE 发送低电平合成脉冲，请先断开直播、会议和监听转发。进入 build 依次运行 .\matchTest.exe baseline 2、.\matchTest.exe loop 4 host 和 .\matchTest.exe loop 2 host。统计末行依次为输入和输出延迟帧数、处理帧数、峰值毫秒、超时块数、调用次数。
