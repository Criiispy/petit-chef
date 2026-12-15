# 星布小厨 · Petit Chef

在《星布谷地》的烹饪台选一道菜，小厨就会在旁边列出厨具、食材、品质和份数。玩家自制，支持简体中文游戏界面。

[仅限非商业使用](LICENSE) · [从源码构建](docs/BUILD.md) · [资料与第三方许可](data/README.md)

## 怎么用

以下是完整资料版的用法。仓库自带可编译的离线示例，未附游戏原图和完整资料库，示例无法直接识别游戏画面。

- **[Windows 10 / 11（64 位）](GUIDE.md)**　解压安装包，打开 `星布小厨.exe`，点「识菜」。也可以按食材反查，把几道菜合成一张备料单。
- **[Android 9 及以上](android/README.md)**　安装 APK，先打开游戏，再到小厨点「开始识别」。允许悬浮窗，优先只共享游戏。浮条收起后仍在共享，做完菜记得点「停止识别」。

两端都在本机识别，不保存或上传画面。安卓若只能共享整个屏幕，其他应用的内容也可能进入识别范围。

## 实际效果

<p align="center">
  <img src="preview/prep.png" width="72%" alt="Windows 备料单，四道菜合计需要八份食材，还差三份">
  <img src="preview/android-home.png" width="25%" alt="Android 首页，点开始识别后选择要共享的游戏">
</p>

**菠萝烩饭**要用煮锅，准备一份紫色菠萝和一份谷物。

![Windows 识菜浮条上的菠萝烩饭配方](preview/lens.png)

## 怎么实现

两端共用一份菜谱。先定位烹饪界面，再用菜名字形和成品图交叉核对，确认后才显示配方。

- [Windows](src/) 用 C# / WPF 绘制浮条，[C++ 识别程序](native/) 只捕获游戏窗口。
- [Android](android/) 用 Kotlin 原生界面，通过 MediaProjection 读取用户授权的画面。
