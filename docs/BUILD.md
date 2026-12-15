# 构建 Petit Chef

本仓库提供 Android 和 Windows 客户端源码。两端使用同一个[离线示例生成器](../tools/prepare_demo.py)。你可以用它验证配方计算、界面和识别逻辑，无需下载游戏资源。

**示例的范围**　包含 4 道演示配方、8 种奇迹盛宴和 7 种食材。示例使用几何图标和测试配方，不能直接识别真实游戏画面。

## 准备数据

先克隆或解压仓库。在仓库根目录打开 PowerShell，使用 Python 3 和 Pillow 运行以下命令。已装好 Pillow 时可以跳过第一条。

```powershell
python -m pip install Pillow
python tools/prepare_demo.py
```

看到 `Demo catalogue ready` 后，按需选择下面任一平台。生成器会先检查目标文件，遇到不同内容时停止，以免覆盖已有资料。

## Android

准备 JDK 17、Android SDK Platform 36 和 Build Tools 36.1.0，设置 `JAVA_HOME` 和 `ANDROID_HOME`。使用项目自带的 Gradle Wrapper。首次构建需要下载 Gradle 和依赖。

在仓库根目录执行以下命令。

```powershell
.\android\gradlew.bat -p android testDebugUnitTest assembleRelease
```

- **测试**　示例环境可运行 8 项测试。另有 5 项回放测试依赖未随仓库分发的游戏截图，缺少时会跳过。结果见 `android/app/build/reports/tests/testDebugUnitTest/index.html`。
- **产物**　`android/app/build/outputs/apk/release/app-release-unsigned.apk` 未签名。要在测试设备上试用，运行 `.\android\gradlew.bat -p android assembleDebug`，调试包包含测试回放页。
- **应用标识**　源码版包名为 `io.github.criiispy.petitchef`，与完整安装版分开。仓库不提供签名密钥。

## Windows

准备 64 位 Windows 10 或 11、.NET Framework 4.8、Visual Studio 2022 x64 C++ 工具、Windows SDK 10.0.26100 和 WebP 解码支持。在仓库根目录执行以下命令。

```powershell
powershell -NoProfile -File tools\build.ps1 -Stage -Test
```

出现 `PASS demo window, reverse lookup and shared ingredients` 表示示例窗口、食材反查和备料测试通过。测试使用独立的临时记录。

打开 `.work\PetitKitchen.next.exe`，在「菜谱」里搜索「苹果汁」。示例应显示榨汁机和 2 份苹果。源码版将个人设置保存在 `%LOCALAPPDATA%\PetitChefSource`。

## 使用自己的资料

另取一份未运行过示例生成器的源码，按[数据说明](../data/README.md)放入有权使用的资料，跳过示例生成步骤。两个客户端读取相同的输入。替换整套资源后请重新构建，Windows 加 `-Repack`。

`tools/package.ps1` 和 `android/verify_apk.py` 针对完整资料快照（165 道菜、463 种食材），不用于上述示例。请勿提交含账号、通知或桌面信息的截图。
