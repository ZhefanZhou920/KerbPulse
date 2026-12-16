# KerbPulse · 弯道脉搏

**Assetto Corsa Competizione 的 Windows 实时遥测浮窗**
把转向、松刹、开油和电子辅助介入放在同一条时间轴上。出弯时可以对照上一圈同一位置的车速。支持手柄和方向盘玩家，界面为简体中文。

[下载 Windows x64 版](https://github.com/ZhefanZhou920/KerbPulse/releases/latest) · [使用说明](docs/使用说明.txt) · [开发路线图](ROADMAP.md) · [开发任务](https://github.com/ZhefanZhou920/KerbPulse/issues)

<p align="center">
  <img src="docs/preview.png" width="410" alt="KerbPulse 模拟演示，踏板曲线与四轮胎芯温度和悬挂行程">
</p>

<p align="center"><sub>KerbPulse 1.2.0 · Ferrari 296 GT3 · 模拟演示</sub></p>

## 开始驾驶

1. 解压发行包，双击 `KerbPulse.exe`。需要 Windows 10 或 11 x64 和 .NET Framework 4.8。
2. 左键拖动面板，右键选择缩放、背景和布局。想先看效果，选择「模拟演示」。
3. 用窗口或无边框模式进入 ACC 驾驶。读到游戏数据后，面板自动退出演示。
4. 锁定后面板允许鼠标穿透。想挪位置时，点右上角绿色「解锁」。

**从旧版升级**　先退出旧版，再将新版 `KerbPulse.exe` 放到原文件夹。程序优先读取同目录的 `KerbPulse.ini`，也能沿用旧版 `Apex-HUD.ini`。改动只写入 `KerbPulse.ini`。

## 读懂面板

| 显示 | 练习时可以观察什么 |
| --- | --- |
| 油门、刹车、离合 | 最近 5 秒的输入曲线。留意松刹最后一段是否突然掉到零，以及出弯开始给油的时机。 |
| 方向盘和黄色转向曲线 | 向上为右转，向下为左转。与上方踏板曲线共用时间轴，可以看出开始转向时还剩多少刹车。 |
| TC 与 ABS | 数字显示设定档位。实际介入时，TC 亮绿灯，ABS 亮红灯。上方绿条和下方红条分别标出历史介入时段。 |
| 当前车速和上圈同位置车速 | 在同一个出弯点对比两圈的速度。没有可比车速时显示横线。 |
| 四轮状态 | 胎芯温度和刹车盘温度均为 °C。胎压以 psi 显示，保留一位小数。 |
| 四轮悬挂行程 | 观察重刹或压路肩时前后轮行程的变化。蓝色数字以毫米显示，保留负值。 |

读数来自 ACC 共享内存。离合松开显示 0%，踩到底显示 100%。启用自动离合时，游戏也可能改变读数。悬挂原始单位按连续多帧的数量级推断，可在右键菜单手动指定。

### GT3 转向

面板读取 ACC 的 `carModel`，自动匹配 [31 款 GT3](src/Gt3Catalog.cs)。方向盘和度数按游戏转向输入乘以车型的单侧行程计算。Ferrari 296 GT3 总行程为 800°，右打 25% 对应右转 100°。Ferrari 488 GT3 总行程为 480°，相同输入对应 60°。数值参考 [TinyPedal 标注经 MoTeC 验证的车型表](https://github.com/TinyPedal/pyACCSharedMemory/blob/cb0ac3c69c7b2a55221003f4d1d8ee106d25cc22/acc_enum.py#L654-L709)。这里的度数是估算的驾驶舱方向盘角度，前轮转角还受转向比影响。没有参考行程的车型保留输入曲线与百分比，方向盘置灰。

右键打开面板或托盘菜单，可以调整三项设置。

- **转向曲线**　默认「小角度增强」会放大回正附近的细微动作。10% 输入占单侧图高约 26%，50% 占约 75%。金色虚线标出左右 50%。可选线性或更强的增强。设置只影响曲线高度，方向盘、数字和游戏手感保持原样。
- **方向盘总转角**　若百分比正常，驾驶舱与面板的旋转幅度仍有差异，填入从左到右的总行程，再选「仅应用到这款车」。换车后自动使用对应设置。选择「按车型自动设置」可清除当前车型的自定义值。
- **转向校准**　默认原始满舵值为 1。若左右相反，勾选「反转左右方向」。若满舵输入达不到 100%，停车后清空峰值，再向两侧打满，重新打开菜单应用双向峰值。两侧差距过大时无法应用。方向和原始满舵值对所有车型生效。

**上圈对比**　面板按 ACC 提供的赛道进度，匹配同一场次、同一车型与赛道的上一圈车速。需要持续采集有效路段并跨过计时线。进站、暂停、断线、无效圈或位置突变会中断对比。取消勾选「显示当前与上圈同位置车速」可隐藏整行并清空对比数据。

| 快捷键 | 操作 |
| --- | --- |
| Ctrl + Shift + F8 | 显示或隐藏 |
| Ctrl + Shift + F9 | 锁定或解锁 |
| Ctrl + Shift + F10 | 切换完整、踏板与转向、四轮布局 |
| Ctrl + Shift + F11 | 退出 |

快捷键冲突时，双击 Windows 托盘图标即可显示并解锁面板。

## 构建与验证

使用系统自带的 .NET Framework 64 位 C# 编译器。仓库根目录下运行以下命令即可构建和测试，无需下载 NuGet 包。

```powershell
.\build.cmd
.\test.cmd
```

程序生成在 `build/KerbPulse.exe`。默认测试使用隔离的模拟共享内存，检查踏板方向、四轮顺序、行程单位、断线重连、旧配置迁移和六种渲染状态。运行 `.\test.cmd ui` 还会短暂显示测试窗口，验证按钮、穿透和快捷键处理。

**验证范围**　1.2.0 的测试覆盖模拟共享内存切换车型、方向盘标记位置、三档转向曲线、车型设置、同路段插值和 Windows 浮窗。离线 MoTeC 回放另行核对曲线和读数。共享内存转向方向与量程、驾驶舱画面同步和电子辅助介入时机仍待游戏内复核。赛道图与最快圈教练见[开发计划](ROADMAP.md)。

## 数据与实现

程序只读本机 ACC 共享内存。五秒曲线和上圈对比数据仅在内存中处理，退出即清空。程序不写游戏文件、不上传数据、不把跑圈记录写入磁盘。通道定义参考 [ACC Shared Memory Documentation v1.8.12](https://github.com/rrennoir/PyAccSharedMemory/blob/main/ACCSharedMemoryDocumentationV1.8.12.pdf)。

- [HudFeed.cs](src/HudFeed.cs) 负责采样、有效性检查、单位转换和历史曲线。
- [AssistWindow.cs](src/AssistWindow.cs) 按赛道位置插值对比上圈车速。
- [HudSteering.cs](src/HudSteering.cs) 绘制方向盘、回正标记和刻度。
- [Gt3Catalog.cs](src/Gt3Catalog.cs) 和 [SteeringMap.cs](src/SteeringMap.cs) 分别负责车型查找和显示换算。
- [HudPaint.cs](src/HudPaint.cs) 与 [HudCar.cs](src/HudCar.cs) 绘制数据和车辆俯视图。
- [HudWindow.cs](src/HudWindow.cs) 管理浮窗、独立解锁按钮、托盘和设置。
