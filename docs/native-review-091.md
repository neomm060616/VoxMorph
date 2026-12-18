# VoxMorph 0.9.1 · 原生端代码审查修复与验证

对应审查文档：VoxMorph 原生端代码审查总结与改善方案（H-01–H-05、M-01–M-10、L-01–L-05）。本版为缺陷修复与加固，不改变现有界面结构和档案格式，沿用 0.9.0 的配置与录音目录。

## 高危修复

| 编号 | 文件 | 修复 |
|---|---|---|
| H-01 | `src/verification.hpp` | 达到 `maxFrames` 时改为跳出解码循环，统一执行末尾重采样与写入；返回实际转换帧数，转换失败返回 -1。 |
| H-02 | `src/preview_play_host084.hpp` | 预览帧数限制为 120 秒；映射大小用 64 位高低位传入；子进程以 `VirtualQuery` 校验表头与帧数据容量；使用 `STARTUPINFOEXW` + `PROC_THREAD_ATTRIBUTE_HANDLE_LIST` 仅继承映射句柄。 |
| H-03 | `src/output_host084.hpp`、`capture_host084.hpp`、`endpoints.hpp` | `ppm` 改为 `std::atomic<int32_t>`，负向调节按有符号值导出。 |
| H-04 | `src/output_host084.hpp`、`capture_host084.hpp`、`buses.hpp`、`endpoints.hpp` | `activeMap` 改为原子指针，新增读者计数守卫；发布/撤回配对，卸载前等待在途读者归零。 |
| H-05 | `src/preview_host084.hpp`、`capture_host084.hpp` | `CaptureHost` 增加局部故障标志，离线试录关闭全局 `fault` 写入；试录失败返回空结果；直连回退前检查 `init`。 |

## 中危加固

| 编号 | 文件 | 修复 |
|---|---|---|
| M-01 | `src/capture_host084.hpp` | 统一映射与管道清理；握手校验 session/instance 与格式参数；心跳由音频回调及命令线程进度驱动；缓冲档位按总线保存；设备 ID 强制 NUL 结尾。 |
| M-02 | `src/endpoints.hpp` | 托管模式独占位读取子进程配置；分位统计使用 64 位累加并修正 bin 0 为 0.01；`endpoint()` 增加输出指针判空。 |
| M-03 | `src/mixer.hpp` | `mixSettings()` 判空并拒绝非有限值，整数转换前先做范围夹紧。 |
| M-04 | `src/inference084.hpp`、`src/rvc.hpp`、`src/channel.hpp` | `setLive()` 复验并夹紧 shift/gate/blend/chunk 与全部控制量；`blendMs` 限制到 0–20；rvc 交叉淡化前再夹紧到 800 采样。 |
| M-05 | `src/effect_controller084.hpp` | VST3 Message 的字符串/整数/浮点/二进制接口统一判空，空键返回失败，二进制长度为 0 时允许空指针。 |
| M-06 | `src/effect084.hpp` | `fxLaneStart084()` 以 CAS 抢占 `mode=9` 后再写入通道参数，完成后发布最终状态。 |
| M-07 | `src/local_preview.hpp` | `readerPid()` 内部用 RAII 初始化 MTA COM，并对 `RPC_E_CHANGED_MODE` 保持不反初始化外部套间。 |
| M-08 | `src/preview.hpp` | `convertClip()` 限制输入为 60 秒内，按模型 hop+future 校验并扩展缓冲区，每次开始前重置 `cancelRender`。 |
| M-09 | `src/retrieval.hpp` | 检索距离与权重改用双精度，过滤非有限值；总权重或混合结果非有限时回退原特征。 |
| M-10 | `src/world90.cpp` | 频带索引夹紧到 `[0,bins-1]`；CheapTrick 与 D4C 复用同一谱缓冲，峰值内存减半。 |

## 低危修复

| 编号 | 文件 | 修复 |
|---|---|---|
| L-01 | `src/rack.hpp` | 混响位置计数改为 64 位递增，不再按 4.8 亿取模。 |
| L-02 | `src/sources.hpp` | 播放器命令与 worker 状态更新共享互斥锁，停止命令不会被迟到状态覆盖。 |
| L-03 | `src/match90.cpp` | `safe90()` 将 p[2..6] 与 p[12..14] 换算为加权偏移，均衡、气声和相对音高变化不再被误判为干声。 |
| L-04 | `src/skin.xaml` | ComboBox 弹层设置 `StaysOpen="False"`，样式设置 `TextSearch.TextPath="."`，非字符串项可正确显示。 |
| L-05 | `src/preview_play_host084.hpp` | 子进程按实际输出缓冲计算等待时间（60–2000 ms），检查 `ma_context_get_devices`，所有退出路径显式关闭映射句柄。 |

## 回归验证

- `tests/review091.ps1`：新增自动化检查，覆盖 M-02/M-03/M-04/M-05/M-08/M-09/M-10、H-02 容量校验、H-03 负 ppm、H-04 并发守卫、H-05 故障隔离与 L-03 safe90，全部通过。
- `tests/host_protocol.ps1`：7 项协议校验通过。
- `tests/match90.ps1` 单元模式：回调分配、B1/B2 门控、急停、断连、主机预填充与门控复位通过。
- `tests/effect084.ps1`：四个隔离 worker、级联增益、崩溃/挂起/NaN 恢复、私有状态往返通过。
- `tests/inference084.ps1`：RVC CPU/GPU、MeanVC2、退出子进程拒绝、缺失模型拒绝与队列饥饿通过。
- `tests/ui90.ps1`：0.9.1 标题、八段批量匹配、粗匹配与锁定、取消、应用实时变声与导航通过。
- T-01 M4A：以 1.6 s、2.0 s、5.0 s（上限 2 s）及 44.1 kHz 样本测试，FFmpeg 基线与 `decodeM4a` 输出（取最佳对齐）相关系数 0.9939–0.9951，输出非零且能量一致。
- T-10 权重：按 `weights-index.txt` 逐卷读取 W01–W49 成员并计算 SHA-256，49/49 通过；按 `09-Model-Manifest.txt` 校验运行目录 16 条文件（含复用副本），16/16 通过。

说明：真实音频设备的独占协商、进程句柄外部审计与热插拔长时测试依赖本机设备环境，本版以上述代码与自动化测试覆盖为准。
