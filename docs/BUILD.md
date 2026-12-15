# 构建 Petit Chef

公开仓库包含两端源码、字体和离线示例生成器。首页截图来自完整资料版。示例可验证窗口、配方计算和识别逻辑，不能用于识别实际游戏里的菜品。

## 准备示例

在新的检出目录中使用 Python 3 和 Pillow。已装好 Pillow 时可以跳过第一条命令。

```powershell
python -m pip install Pillow
python tools/prepare_demo.py
```

生成器使用 4 个演示配方、8 个特殊菜品和 7 种食材，图标为几何测试图。已有不同内容时会停止，不会替换本地资料。示例无需下载游戏资源。

## Windows

需要 64 位 Windows 10 或 11、.NET Framework 4.8、Visual Studio 2022 x64 C++ 工具、Windows SDK 10.0.26100 和 WebP 解码支持。在仓库根目录运行 Windows PowerShell。

```powershell
powershell -NoProfile -File tools\build.ps1 -Stage -Test
```

输出为 `.work\PetitKitchen.next.exe`。测试使用独立的临时记录。运行源码版时，个人设置保存在 `%LOCALAPPDATA%\PetitChefSource`。演示数据与完整资料不要混用。

## Android

安装 JDK 17、Android SDK 36 和 Build Tools 36.1.0，设置 `JAVA_HOME` 和 `ANDROID_HOME`。使用仓库中的 Gradle Wrapper。首次构建需要下载 Gradle 和构建依赖。

```powershell
cd android
.\gradlew.bat testDebugUnitTest assembleRelease
```

未签名 APK 位于 `app/build/outputs/apk/release/`。调试可用 `assembleDebug`，调试包包含测试回放页。公开源码使用独立包名 `io.github.criiispy.petitchef`。仓库不提供签名密钥。

## 使用自己的资料

在另一份全新检出中按[数据说明](../data/README.md)放入有权使用的资料，跳过示例生成步骤。两个客户端读取相同的输入。替换整套资源后请重新构建，Windows 加 `-Repack`。

完整快照测试针对 165 道菜和 463 种食材。Windows 的 `tools/package.ps1` 和 Android 的 `verify_apk.py` 用于该快照。Android 的五组画面回放需要本地测试截图，缺少时自动跳过。不要提交含账号、通知或桌面信息的截图。
