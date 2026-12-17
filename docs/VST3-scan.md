# Windows x64 工厂扫描
只对本人信任的本机 VST3 使用。作业对象限制进程生存期，不限制插件以当前用户权限访问文件和网络。不要扫描未知来源的二进制。

在开发目录通过 PowerShell 运行，管道用于等待 GUI 程序输出 JSON。
~~~powershell
& ".\release\免安装版\VoxMorph.exe" --scan-vst3 "C:\音效\名称.vst3" | Out-String
$LASTEXITCODE
~~~
支持本机固定盘绝对路径的单文件和 Contents/x86_64-win 同名包。每次请求使用独立进程，退出后返回类 ID 的内存字节十六进制、类别、名称。21 表示超过 8 秒，22 表示加载失败或子进程异常，23 表示响应超时，24 表示路径、隔离或协议错误。不要自动重试。当前只枚举工厂，不实例化、不处理音频。测试命令 pwsh -File tests/plugin084.ps1。

ABI 依据 https://github.com/steinbergmedia/vst3_pluginterfaces/tree/4f547e8e102b47de4a8b8aaf343c73b700786372 的 base/ipluginbase.h 和 base/funknown.h，自写 C# 绑定。未链接 SDK 或第三方插件。上游 LICENSE.txt 原文如下。

MIT License

Copyright (c) 2026, Steinberg Media Technologies GmbH

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.


## 0083 实时处理
设置 → 性能与故障恢复 → 选择 VST3。停机时选择可信 x64 文件，包目录请进入 Contents/x86_64-win 选择同名模块。仅当前会话保留。选用工厂首个 Audio Module Class 的初始参数。独立子进程处理变声后人声，插件只收到单声道人声，立体声插件双路复制输入，输出取均值。单输入总线和单输出总线、48 kHz、float32、每块 240 帧。额外固定 1440 帧缓冲，另计插件报告延迟。无插件时不进入处理队列。插件退出、迟到、非有限值或动态改变延迟会停机锁定，移除或重启后手动确认发送。未支持侧链、多个插件、原生编辑器、自动化、工程保存或离线插件渲染。处理进程不是安全沙箱。
使用上述提交中的 13 个必要接口头文件，位于 vendor/vst3/pluginterfaces，保留 MIT 原文。测试 pwsh -File tests/effect084.ps1 使用自编增益效果器，不依赖外部插件。
## 0086 控制器与第三方实测
新增接口头与原扫描器来自同一 Steinberg 提交和 MIT 许可。使用独立控制器、IHostApplication、消息属性、参数队列及 HWND 编辑器。音频线程独立于插件窗口消息循环。仅测试目录解压 https://github.com/DISTRHO/DPF-Plugins/releases/download/v1.7/DPF-Plugins-v1.7-win64.zip 中的 3BandEQ.vst3，源文件许可声明见 https://github.com/DISTRHO/DPF-Plugins/blob/v1.7/plugins/3BandEQ/DistrhoPluginInfo.h （LGPL），不捆绑插件。测试路径 build/DPF-Plugins-v1.7/3BandEQ.vst3，运行 tests/thirdparty084.ps1，脚本固定本机实测模块哈希。

## 0109 实时控制
在设置的性能与故障恢复区选择可信 VST3，启动内置引擎后点“参数与编辑器”。参数列表以控制器公开的 ID 为准，跳过隐藏和只读项，上限 1024。滑块为归一化百分比，星号表示请求尚未确认。默认值恢复所选参数，80 ms 合并拖动事件。原生界面由子进程管理，关闭参数窗口不会停止效果器。参数变动直接作用于实时音频，建议先关闭发送。控制器回读只确认参数值，插件处理结果另测。
本地验证用 tests/effect_ui084.ps1，在独立构件中增加合成信号入口，未修改生产音频回调。仅使用哈希锁定的 3BandEQ，不随包分发。

## 0111 档案内参数预设
在“参数与编辑器”输入名称，点“另存预设”。同名不覆盖，选择预设并关闭发送后点“应用预设”。只保存控制器公开的可写参数，不自动重新加载插件，不保存插件路径、录音或账号。档案下 EffectPresets084 按类 ID 和模块 SHA-256 分目录，文件 VMFX0001 包含类 ID、模块摘要、数量和 ID、步数、归一化数值。不同二进制不可混用。逐项核验后才发起写入，回读不完整尝试还原先前参数，无法确认时锁定发送直至重启引擎。
预设不含厂商私有状态、外部采样和自动化曲线。非音频块原子操作，耳返可能听到过渡。测试脚本通过测试 DLL 注入第二项写入拒绝，验证部分写入回退及再次拒绝后锁定。

## 0119 串行链

设置 → 性能与故障恢复。每次选择可信插件追加一个实例。停机时选择位置，用上下箭头排序或移除。启动后选择位置再打开参数，切换实例关闭原参数窗口。每个实例独立子进程，单路变声后串行，不提供并联或旁路。每个实例增加 30 ms 缓冲及插件报告的延迟。当前本地版本限制为 4 个实例以控制进程数和固定缓冲，故障锁定整条发送链。再次启动会核对选择时的文件摘要，不自动信任已替换的文件。

## 0120 插件私有状态

关闭发送后，在参数窗口使用“保存插件状态”。停机后点选同一链位置的“启动时恢复插件状态”，下次启动在插件激活前恢复。状态按当前 Windows 用户 DPAPI 加密，档案目录、模块摘要和链位置参与校验。组件和独立编辑器合计最多 2 MiB，超限或不支持时提示失败。替换、重排或切换档案不会自动恢复。厂商状态可能含路径与其他私有数据，禁止上传。未启用恢复时插件按原方式初始化。

使用已随项目提供的 Steinberg MIT IBStream。tests/effect084.ps1 用私有增益验证非默认状态往返和逐样本输出，tests/effect_ui084.ps1 用无参数测试插件验证界面保存、停机恢复与损坏拒绝。不同厂商插件的私有格式兼容性需逐件验证。

## 0121 参数自动化

关闭发送，在参数窗口选中一项，点“录制参数”，调节该项，再点“停止并保存”。每个档案、插件摘要、位置、类 ID、参数 ID 对应一条本地加密轨迹。重开同一插件后选同一项点“重放参数”。录制与回放期间不允许开启发送或切换插件。停止引擎会中止未保存的录制。一个位置一次录一个参数，保留初始值及后续变化，按 48 kHz、240 帧块起点写入，不保存原始音频。每条最多 8192 个变化点或一小时，未支持多轨曲线编排。控制器原生动作经 performEdit 进入同一队列，已实测 WPF 控制器操作路径，未实测第三方原生鼠标操作。
