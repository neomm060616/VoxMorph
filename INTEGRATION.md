# VoxMorph 0.8.4 构建与接入

### 构建

使用 Windows x64、PowerShell 7、.NET Framework 4.8 WPF 与 x86_64 MinGW-w64 gcc、g++。保持 vendor/mobile-rvc/synth_modules.py 原始字节。build.ps1 只构建，不下载、不安装、不启动。

1. 已有本机工程可直接使用原 vendor 账号资源及 build 下的运行文件。游客构建无需账号。可选账号构建用 pwsh -File init-account.ps1 在本地创建账号，或通过 -CredentialRoot 指向已初始化的私有目录。不得发布 username.txt、account.dat、登录会话、音色特征、个人配置或带账号的成品。
2. 在项目根目录运行以下命令。纯源码副本的 -RuntimeRoot 改为已配套的 0.8 免安装版路径。此目录应包含 onnxruntime.dll、DirectML.dll 和六个 ONNX 文件。仅调试编译时可分别运行 -Stage Native 与 -Stage App，无需下载模型。

```powershell
pwsh -NoProfile -File .\build.ps1 -Stage All -RuntimeRoot .\build -OutputRoot .\release -CredentialRoot .\build\guest-empty -WindowHint ""
```

3. 额外的 .pth 和 .index 转换通过用户确认后启动现有 RVC 环境的 python.exe，使用 -I -B、torch.load(weights_only=True) 及固定哈希的 MobileSynth。具体依赖见第三方来源。程序可从本机 RvcWindow.local.txt 读取已配置的运行目录，或从设备与路由配置该目录。不要把该文件上传。运行内置引擎不需要 Python 或 RVC GUI。
4. 在构建完整的本机工程执行 pwsh -NoProfile -File tests/modules080.ps1 验证三页渲染。加入两个本地 WAV 路径和 render 可验证声纹提取、预设重开与两次离线转换。测试程序需在 build 旁有匹配的 DLL 和模型。live 会打开实际 Realtek 设备、播放传入的样句并向 VB-CABLE 发送，需先关闭正在通话的应用并确认测试环境。all 扩展为三档，profile 单独比较 RVC 后端内部耗时。勿把测试程序分发给用户。

### 可选配音环境

通过「音色与素材库 → 资源目录」选择可信本地目录。其下的 `QwenTTS/env/Scripts/python.exe` 会运行 `tools/read_voice.py`，需安装 qwen-tts、PyTorch、NumPy、SoundFile 和 soxr。将 [Qwen3-TTS 0.6B Base](https://huggingface.co/Qwen/Qwen3-TTS-12Hz-0.6B-Base) 的完整模型（含 speech_tokenizer）放在 `QwenTTS/model`。本地 RVC 快捷入口使用 `本地模型/Mp226` 和 `本地模型/Fp231` 下各自的 content.onnx、voice.onnx。构建脚本不会下载这些资源。

### 维护位置

- Workspace、Tuning、Dubbing、VoiceValidation 管理工作台、同段试听、配音项目和离线验证。

- App、Pages、Entry、Session 负责单窗口导航、设备生命周期和旧配置迁移。Modules、MaskTools、Catalog、Reference、Studio 绑定参数、音色、按住试听与清单导入。ConsolePage、ConsoleState、Scenes 管理混音、录音和预设。
- audio.cpp、endpoints、sources、buses、rack、local_preview、preview 负责 WASAPI、通道、输出和试听。matrixSet080 需要 115 个 float，旧 DLL 不可混用。ai_worker 仅随 AI 模式创建，reference 与 rvc 保持分离。短时推理缺口输出静音，恢复后只接收新的模型输出。持续欠载或模型异常锁定外发，不回退干声。
- 追加集成时优先检查所用手机构建及仓库模型签名、参考音色长时间欠载、多设备时钟偏移和真实对端。历史 0.7 独立窗口仅作为可选兼容工具。不要用历史版本测试替代本版结论。
