# 0.8.7 默认音源

退出旧版后，将音频包中的“默认音源”文件夹放在 VoxMorph.exe 旁。目录内的参考人声、伴奏、音效各自存放 WAV。软件只在用户选择后载入，试听需先停止实时变声并选择独立监听设备。第四路被第二硬件输入占用时需先释放。

## 音频出处

- 8 段中文合成参考音由 [Kokoro-82M](https://huggingface.co/hexgrad/Kokoro-82M) 的 [ONNX 版本](https://github.com/thewh1teagle/kokoro-onnx/releases/tag/model-files-v1.0) 本地生成，使用 zf 与 zm 中文预设。选取完整录音时对应原文为“清晨的阳光照进窗户，我们沿着河边的小路散步，听见远处传来清脆的鸟鸣。”调整选段后请同步修订原文。
- 3 段循环伴奏和 12 段音效由 [Earshot](https://github.com/Leonxlnx/earshot/tree/7a7f7c5c70d4a763a1eca4b3666af7c77e313f97) 本地渲染，使用该项目允许自由使用的生成音频。音频包不含生成器代码或模型。

## 可选模型

本机如有经授权转换的 [百灵女声](https://huggingface.co/maotianchen/maobailing_rvc) RVC v2 40 kHz 模型，可将兼容的 voice.onnx 和 content.onnx 放在“默认音源/百灵女声”中。模型不随公开音频包提供。QwenTTS 环境及权重仍需单独配置。仅使用本人或获授权的声音。

本次仅验证编译、文件解码及资源结构，不代表已完成实际通话和不同设备的听感测试。
