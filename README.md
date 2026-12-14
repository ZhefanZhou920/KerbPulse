# KerbPulse · 弯道脉搏

**Assetto Corsa Competizione 的 Windows 实时遥测浮窗**
在同一个画面里看清松刹、开油和四轮悬挂的变化。支持手柄和方向盘玩家，界面为简体中文。

[下载 Windows x64 版](https://github.com/ZhefanZhou920/KerbPulse/releases/latest) · [使用说明](docs/使用说明.txt) · [开发路线图](ROADMAP.md) · [开发任务](https://github.com/ZhefanZhou920/KerbPulse/issues)

<p align="center">
  <img src="docs/preview.png" width="410" alt="KerbPulse 模拟演示，踏板曲线与四轮胎芯温度和悬挂行程">
</p>

<p align="center"><sub>Ferrari 296 GT3 · 演示数据</sub></p>

## 开始驾驶

1. 解压发行包，双击 `KerbPulse.exe`。需要 Windows 10 或 11 x64 和 .NET Framework 4.8。
2. 左键拖动面板，右键选择缩放、背景和布局。想先看效果，选择「模拟演示」。
3. 用窗口或无边框模式进入 ACC 驾驶。读到游戏数据后，面板自动退出演示。
4. 锁定后面板允许鼠标穿透。想挪位置时，点右上角绿色「解锁」。

**从 Apex ACC HUD 升级**　先退出旧版。把 `KerbPulse.exe` 放在旧版 `Apex-HUD.ini` 旁边即可沿用原布局。新设置写到 `KerbPulse.ini`，保留旧文件。

## 读懂面板

| 显示 | 练习时可以观察什么 |
| --- | --- |
| 油门、刹车、离合 | 最近 5 秒的输入曲线。留意松刹最后一段是否突然掉到零，以及出弯开始给油的时机。 |
| 四轮胎芯温度 | 对照同一弯前后的左右轮温差。橙色用来识别温度通道。 |
| 四轮悬挂行程 | 观察重刹或压路肩时前后轮行程的变化。蓝色数字以毫米显示，保留负值。 |

读数来自 ACC 共享内存。离合松开显示 0%，踩到底显示 100%。启用自动离合时，游戏也可能改变读数。悬挂原始单位按连续多帧的数量级推断，可在右键菜单手动指定。

| 快捷键 | 操作 |
| --- | --- |
| Ctrl + Shift + F8 | 显示或隐藏 |
| Ctrl + Shift + F9 | 锁定或解锁 |
| Ctrl + Shift + F10 | 切换完整、踏板、四轮布局 |
| Ctrl + Shift + F11 | 退出 |

快捷键冲突时，双击 Windows 托盘图标即可显示并解锁面板。

## 构建与验证

使用系统自带的 .NET Framework 64 位 C# 编译器。仓库根目录下运行以下命令即可构建和测试，无需下载 NuGet 包。

```powershell
.\build.cmd
.\test.cmd
```

程序生成在 `build/KerbPulse.exe`。默认测试使用隔离的模拟共享内存，检查踏板方向、四轮顺序、行程单位、断线重连、旧配置迁移和六种渲染状态。运行 `.\test.cmd ui` 还会短暂显示测试窗口，验证按钮、穿透和快捷键处理。

**验证范围**　1.0.2 已通过模拟数据和 Windows 窗口测试，仍需在实际 ACC 驾驶中复核离合和悬挂读数。方向盘图、赛道图和最快圈教练均在[开发计划](ROADMAP.md)中。

## 数据与实现

程序只读本机 ACC 共享内存，保留短时曲线供绘图，不写游戏文件、不上传或保存跑圈记录。通道定义参考 [ACC Shared Memory Documentation v1.8.12](https://github.com/rrennoir/PyAccSharedMemory/blob/main/ACCSharedMemoryDocumentationV1.8.12.pdf)。

- [HudFeed.cs](src/HudFeed.cs) 负责采样、有效性检查、单位转换和历史曲线。
- [HudPaint.cs](src/HudPaint.cs) 与 [HudCar.cs](src/HudCar.cs) 绘制数据和车辆俯视图。
- [HudWindow.cs](src/HudWindow.cs) 管理浮窗、独立解锁按钮、托盘和设置。
