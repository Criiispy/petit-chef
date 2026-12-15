# 资料与许可

[非商业使用许可](../LICENSE)适用于 Criiispy 的原创代码、示例和文档。第三方内容保留各自的权利及许可。

- **游戏与攻略**　《星布谷地》名称、画面和美术归原权利人所有。文档中的应用截图与界面预览只用于展示功能，不授予单独提取其中素材的权利。完整资料版参考了[木木攻略](https://mumu-petitplanet.com/zh-cn/about/)、星布谷星笺、Starcove 等，完整清单见[来源与声明](../docs/NOTICE.txt)。
- **文字**　完整资料中由 BWIKI 贡献者编写、木木攻略整理的配花资料，经分类和精简后仍按 [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) 共享。此仓库不附该资料库。
- **字体**　资源圆体 CN 子集保留 [SIL OFL 1.1](fonts/OFL.txt) 和[修改说明](fonts/README.md)。
- **构建工具**　Gradle Wrapper 保留 [Apache 2.0](../android/gradle/Apache-2.0.txt)。可对照 [Gradle 9.3.1 官方校验值](https://gradle.org/release-checksums/)检查 Wrapper JAR 和发行包。

## 输入结构

先查看[示例生成器](../tools/prepare_demo.py)中的字段与测试数据。仓库不包含独立的游戏原图、完整数据快照或玩家游戏截图。用自备且有权使用的资料构建时，需提供以下输入。

| 位置 | 内容 |
| --- | --- |
| `data/recipes.json` | 菜品列表。编号以 d 开头，名称为 1 至 8 个汉字。重复用料按份数重复填写。特殊菜按八个类别关联。 |
| `data/ingredients.json`、`data/groups.json` | 食材列表与可替代食材分组。 |
| `data/asset-index.json` | `checked` 是资料复核日期，格式为 YYYY-MM-DD。 |
| `data/icons/` | 菜品和食材图。工具栏与空状态还需 `dishes_d580.png` 和 `dishes_d470.png`。 |
| `data/cookware/` | 三件厨具，使用 `starcove-2000021.webp` 到 `starcove-2000023.webp` 作为文件名。 |
| `src/kitchen.png` | Windows 方形图标，至少 256 × 256。 |
| `android/app/src/main/res/drawable-nodpi/` | Android 首页与关于页插图，分别为 `feast_picnic.webp` 和 `secret_recipe.webp`。 |

扩充数据时检查内置字体是否覆盖新菜名，并更新相应的来源与许可。不要把个人签名文件放在仓库中。
