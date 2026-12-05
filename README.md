# 物品查看器

独立的物品查看器，界面为 Fluent 深色风格。侧栏固定展开，只有“物品列表”和底部的“设置”两个入口。当前版本号见 `version.txt`，同时显示在窗口标题、关于窗口与更新日志里。

## 功能

- **公告栏**：搜索框上方为 Element UI 风格的公告条（圆角浅色底 + 信息图标 + 横向滚动文字），循环滚动显示控制台命令提示：使用控制台命令：spawnitem [name/id] [数量？]添加物品。
- **物品列表**：页面顶部为搜索框，可按物品 ID、中文或英文名称实时检索；搜索框上方有“物品 / 其他 / 服饰 / 食物 / 药品 / 护甲 / 钥匙卡 / 种子 / 蓝图 / 书页 / 神器碎片”十一个分栏胶囊（带条数）。物品栏只保留可使用的物品与可合成材料，用途不明确的收藏、奖杯、躯体、货币等归入“其他”；种子单独成页；文件、邮件、剪报、笔记、教派标志、小说归入书页；三张钥匙卡单独成页。下方是物品 ID / 中文 / 英文三栏表格，364 条记录按 ID 升序排列（已排除原木与木板系列材料、应急背包与 Holoville 通知），表格与状态栏统一放在同一个圆角卡片内，文字全部居中。
- **设置**：仅保留软件界面语言、主窗口背景、退出到系统托盘、更新日志和关于。网络与代理、存储空间相关分类均不存在于本版。
- **侧栏**：不提供收起按钮，窗口变窄时也不会自动收起。
- **自定义排列**：搜索框右侧的“排列”按钮（Element UI rank 图标矢量版）开启排列模式，每行最左侧出现拖动按钮，直接拖动即可调整顺序；表格底部“保存排列”把当前顺序写入 `%LOCALAPPDATA%/ItemViewer/item-order.log`，每次保存追加一行带时间的记录，下次启动读取最后一行还原排列。
- **更新日志**：独立窗口，沿用卡片式可展开布局，当前版本为“物品查看器 v<版本号>”。

## 目录结构

```
assets/      MiSans 字体、items.csv 物品数据、AppIcon.ico 软件图标
bin/         构建产物 物品查看器.exe
lib/         内嵌的依赖库
licenses/    第三方依赖与字体声明
src/         全部 C# 与 XAML 源码
tools/roslyn Roslyn 编译器（本地离线编译）
work/        编译期生成的资源包
```

## 数据

物品数据来自 `SOTFEdit_物品中英对照_三栏` 的“物品对照”工作表，编译时嵌入 `assets/items.csv`（列 `id,cn,en`，UTF-8）。替换该文件后重新构建即可更新数据，无需改代码。

## 源码说明

- `src/App.cs`：窗口启动、导航、语言切换与自动验证。
- `src/ItemListPage.cs`：物品列表页（公告栏 + 分类分栏 + 搜索框 + 三栏表格 + 拖动排列 + 计数栏）。
- `src/ItemOrder.cs`：自定义排列记录（item-order.log 读写与还原）。
- `src/SettingsController.cs`：设置读写、背景图片、托盘、设置页滚动。
- `src/SettingsRendering.cs`：设置页的五张卡片。
- `src/ChangelogDialog.cs`：更新日志与关于窗口。
- `src/AnimatedNavigationSelectionIndicatorBehavior.cs`：侧栏选中指示条滑动动画。
- `src/MainWindow.xaml`、`src/Resources.xaml`、`src/Pages/CommonSettingsPage.xaml`：窗口、主题资源与设置页容器。

## 运行与交付

运行 `bin/物品查看器.exe`，或双击 `Run.cmd`。界面库、依赖和字体全部嵌入同一个 EXE，运行不需要同目录 DLL、配置、字体或源码。需要 Windows 自带的 .NET Framework 4.8。

设置保存在 `%LOCALAPPDATA%/ItemViewer/settings.xml`。背景图片保留在原路径，解码后释放文件。托盘默认关闭；启用后右键图标退出，双击恢复窗口。

## 构建

运行 `Build.cmd` 或 `Build.ps1`。所需 Roslyn 编译器和引用库都在本地 `tools/`、`lib/`，不需要联网。`Build.ps1 -Verify` 会加载真实窗口、切换页面、检查设置读写、语言、字体、背景文件释放、托盘初始化、侧栏固定展开、设置页滚动与滚轮、物品表格与搜索、更新日志窗口，并生成检查报告与预览图片到 `bin/`。

### 版本与打包

每次更新按以下顺序执行一条命令即可，版本号自动加一、包名自动带上版本：

```
Build.cmd -Bump -Verify -Package      # 或 pwsh -File Build.ps1 -Bump -Verify -Package
```

- `version.txt` 保存当前版本，`Build.ps1` 每次构建把它写入 `src/Version.g.cs`，程序集版本、窗口标题、关于与更新日志都读这个常量。
- `-Bump` 先递增版本号再构建；`-Package` 生成 `dist/物品查看器-v<版本>-源码.zip`。
- 可用环境变量 `ITEMVIEWER_PACKAGE_DIR` 指定打包输出目录。

验证模式使用独立临时配置，不更改用户现有设置。报告和预览不是交付文件。

## 许可

WPF-UI 及其依赖遵循各自的开源许可，声明见 `licenses/`。MiSans 字体版权归北京小米移动软件有限公司所有。
