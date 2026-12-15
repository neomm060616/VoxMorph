# 0.3 · Windows GPU 与实机送麦测试

2026-12-16，Windows 11 x64，i5-13500H，RTX 4060 Laptop 8 GB，驱动 581.42。DXGI 适配器 0 经名称和厂商核对为 RTX 4060。ONNX Runtime DirectML 1.22.1 与 Microsoft.AI.DirectML 1.15.4。ContentVec 和 RVC 合成图均注册 DirectML，PM 基频、重采样、SOLA 在 CPU 执行，运行库可将不支持的算子留在 CPU。模型、精度、解码时长和重叠长度未裁减。GPU 每 90 ms 推理一次，保留 40 ms 未来上下文，预热 4 块，预填充 160 ms。无 NVIDIA 的机器保留 140 ms 步长与 400 ms CPU 预填充。AI 故障静音。

## 测量

测试机已单独安装 VB-CABLE Pack 46，驱动 3.5.2.0，48 kHz。Realtek 物理麦克风共享采集 → VoiceCore → CABLE Input 独占写入（设备拒绝时回退共享）→ 独立 WASAPI 客户端从 CABLE Output 共享读回。耳返关闭。请求 240 帧周期。驱动控制面板 Current Latency 最终恢复默认 7168 smp。两档播放相同 LibriSpeech 测试音，麦克风同时可能录到环境声。原始记录仅存本机，不上传。

| 档位 | 匹配窗 | P50 | P95 | 相关系数中位数 | 引擎故障 / 应用输出欠载 |
|---|---:|---:|---:|---:|---:|
| DSP 默认自然男声 | 314 | 99.0 ms | 104.4 ms | 0.997 | 0 / 0 |
| RVC All F · DirectML | 313 | 291.3 ms | 292.0 ms | 0.998 | 0 / 0 |

这是短时同机帧交付延迟估计。DSP 未满足 25 ms 目标，AI 本次中位数低于 300 ms。单轮每档约 8.7 秒，匹配窗重叠，不是独立长跑样本。没有测网络、对端、游戏高负载或盲听。零应用欠载并不证明所有环境下绝无掉音。1536 smp 实验读回全零，已弃用。早期 100 ms 步长和 205 ms 预填充时 AI 中位数约 345 ms。

原理为测试构建从物理麦采集回调取得 PTS 与单调时钟，用同一时基标记变声块，再把处理后参考波形与实际读回的 CABLE Output 做 50 ms 窗归一化互相关，每 25 ms 取样。丢弃静音、相关系数低于 0.65 及启动收尾区间。终点为匹配起始样本所在读回回调到达时间。AI 以声码器所用输入帧加 SOLA 偏移映射，DSP 用处理块的输入时间戳。包含调度、预缓冲和真实虚拟声卡，不包括 ADC 前端时间。DSP 干湿混合的内部频变群延迟未单独计量，AI 帧对应也有窗级误差。故与严格语音起音测量可能相差若干毫秒至数十毫秒。没有将推理耗时当作端到端读数。

## 复测

构建 -Test 后从项目根目录运行 build\acoustic.exe DSP build\runD 文件.wav 和 build\acoustic.exe AI build\runA 文件.wav。输入文件必须是已授权的 48k 单声道 PCM16 标准 44 字节头。工具会播放音频并录制本地麦克风与 CABLE Output，需使用全新前缀。运行 python tests/measure.py build/runD build/runA（NumPy、SciPy）输出 P5、P50、P95 和逐窗数据。跟踪接口仅编入 TraceCore.dll 测试构建，不在发布应用中。
