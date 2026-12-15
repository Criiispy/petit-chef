# 挂件字体

Petit Kitchen Round SC 是从 [Resource Han Rounded CN 0.990（资源圆体）](https://github.com/CyanoHao/Resource-Han-Rounded/releases/tag/v0.990) 提取的简体中文字体子集。原作者为 Cyano Hao，保留 Adobe 和原作者署名以及 [SIL Open Font License 1.1](OFL.txt)。字体和许可嵌入程序，无需安装到系统。

- 正文使用 Medium，标题和强调使用 Bold。为了让 WPF 按同一个字体族匹配两种样式，嵌入时分别登记为 Regular 和 Bold。字形来自 CN 版，保留「菜、草、莓、蔬、蘑、菇、茶」连贯的草字头。
- 子集覆盖界面、食材、菜谱、离线来源与许可页和常用符号。改动这些文字后，运行下方脚本更新两份字体。构建时重命名字体族，统一两种字重的排版度量，移除无用布局表。搜索框中未嵌入的汉字回退到微软雅黑。
- 维护时取发布页的 `RHR-CN-0.990.7z`，将 `ResourceHanRoundedCN-Medium.ttf` 与 `ResourceHanRoundedCN-Bold.ttf` 放入 `.work/look`。将同版 [LICENSE.txt](https://github.com/CyanoHao/Resource-Han-Rounded/blob/v0.990/LICENSE.txt) 保存为 `.work/look/RHR-OFL.txt`。
- 在项目根目录使用装有 fontTools 的 Python 运行 `python -X utf8 tools/font_subset.py`，再构建挂件。脚本会检查三份来源文件的 SHA-256、所需字符覆盖和两份子集的草字头轮廓。
