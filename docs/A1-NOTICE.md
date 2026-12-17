# 0.8.4 Alpha 1 · 本地开发构建
仅供本地评估，未完成再分发或商业许可审核。原有第三方声明及其许可原文与本附录同时保留。程序不包含用户个人录音，测试探针使用数学合成信号。

本地底层采用 MinGW-w64 工具链。以下运行库原文供逐成员核验，实际成员以该次构建产生的 build/VoiceCore.map 为准。列出条款不表示完成所有静态链接义务审核。原有 All F 权重训练和声音权利、ContentVec 权重覆盖、DirectML 条件及自有权属仍待确认。

WPF、System.IO.Compression、System.Drawing、WinForms 与性能计数器来自 Windows/.NET Framework 环境。无新增随程序打包的 Python 环境。Python、Pillow 仅供测试或图标生成，使用已提交图标可直接构建。

可视化热区使用 Windows 系统目录的 Direct3D 9Ex 和 .NET Framework 的 D3DImage，预算查询使用系统 DXGI。未复制系统图形运行库，未随包引入 SkiaSharp、OpenTK 或 GLWpfControl。系统图形不可用时保留 WPF 曲线。
