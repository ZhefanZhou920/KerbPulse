# ACC 共享内存速查

PC 版 Assetto Corsa Competizione · 共享内存 v1.8.12 · KerbPulse 1.7.0

**直接读取**指 ACC 已经把数值写入共享内存，包括游戏自己算出的估计值。下表列出接口能力，KerbPulse 只读取其中一部分。字段名采用文档里的常见拼法，封装库可能改名。部分字段仅在特定车辆、赛制、服务器或驾驶状态下更新。

## 01　物理与驾驶输入 · Physics

`Local\acpmf_physics` · 以玩家车辆为主。四轮数组的顺序通常为左前、右前、左后、右后。

| 项目 | 字段 | 含义与限制 |
| --- | --- | --- |
| 踏板与转向 | gas brake clutch steerAngle | 油门、刹车、离合、转向输入。松离合时原值可为 1，HUD 已换成踩下百分比。 |
| 加速度 | accG[3] | 三轴 G 值。HUD 按 X 横向、Y 垂向、Z 纵向读取，保留原始符号。 |
| 速度 | speedKmh velocity[3] localVelocity[3] | 车速 km/h、世界坐标和车体坐标速度向量。 |
| 姿态 | heading pitch roll localAngularVel[3] | 航向、俯仰、侧倾和车体三轴角速度。 |
| 燃油 | fuel | 油箱剩余量。HUD 采用升，单位口径见下文。 |
| 传动 | gear rpm turboBoost autoshifterOn | 原始挡位 0 为倒挡、1 为空挡、2 为一挡。另有转速、增压和自动换挡状态。 |
| 车辆状态 | ignitionOn starterEngineOn isEngineRunning waterTemp | 点火、起动机、发动机运行状态和水温。 |
| 电子辅助 | tc abs pitLimiterOn isAIControlled | TC 与 ABS 介入信号、维修区限速器、AI 驾驶。设定档位在 Graphics 页。 |
| 轮胎 | wheelPressure[4] tyreCoreTemp[4] wheelAngularSpeed[4] | 胎压、胎芯温度和车轮角速度。 |
| 轮胎滑移 | wheelSlip[4] slipRatio[4] slipAngle[4] | 各轮滑移、滑移率和侧偏角。实际是否抱死还要结合车速与轮速判断。 |
| 接地 | tyreContactPoint tyreContactNormal tyreContactHeading | 各轮接地点、接触面法向与轮胎朝向，均为向量。 |
| 悬挂与损伤 | suspensionTravel[4] suspensionDamage[4] carDamage[5] | 各轮行程与悬挂损伤。车体损伤按前、后、左、右、中心分区。 |
| 制动 | brakeBias brakeTemp[4] brakePressure[4] | 制动力分配、四轮制动温度和压力。踏板输入另见 brake。 |
| 刹车耗材 | frontBrakeCompound rearBrakeCompound padLife[4] discLife[4] | 前后刹车片配方、各轮刹车片和刹车盘寿命读数，不能直接当百分比。 |
| 环境温度 | airTemp roadTemp | 气温和赛道表面温度。 |
| 力反馈 | finalFF kerbVibration slipVibrations gVibrations absVibrations | 最终力反馈、路肩、打滑、加速度及 ABS 振动信号。 |
| 采样 | packetId | 物理页更新序号，可用于识别重复帧。 |

## 02　圈速、比赛与策略 · Graphics

`Local\acpmf_graphics` · 此页包含计时和策略数据。只有部分车辆位置数据覆盖其他车手。

| 项目 | 字段 | 含义与限制 |
| --- | --- | --- |
| 会话 | packetId status session sessionIndex | 本页更新序号、游戏状态、场次类型与场次编号。 |
| 圈数与名次 | completedLaps numberOfLaps position sessionTimeLeft | 完成圈数、设定圈数、当前名次和场次剩余时间。 |
| 圈速 | currentTime lastTime bestTime iCurrentTime iLastTime iBestTime | 当前、上圈、最佳圈计时。带 i 的对应值按毫秒读取。 |
| 分段 | currentSectorIndex lastSectorTime split iSplit | 当前计时段、上段成绩与分段计时。 |
| 时间差与估计 | deltaLapTime iDeltaLapTime isDeltaPositive estimatedLapTime iEstimatedLapTime isValidLap | 游戏时间差、正负、预计圈速、当前圈计时有效性。与 HUD 的 km/h 车速差不同。 |
| 赛道进度 | normalizedCarPosition distanceTraveled | 沿赛道的归一化位置和已驶距离。前者可用于跨圈匹配。 |
| 场上车辆 | activeCars carCoordinates[60][3] carID[60] playerCarID | 活动车辆数量、最多 60 个车辆坐标槽位、对应 ID 和玩家 ID。用 ID 匹配，不能假设首位就是玩家。 |
| 前后车差距 | gapAhead gapBehind | 与前后车的时间差，单位毫秒。没有目标车时应检查有效性。 |
| 燃油策略 | fuelXLap usedFuel fuelEstimatedLaps | 平均每圈耗油量、上次加油后已用油量、按当前油量预计可跑圈数。 |
| 车内设置 | TC TCCUT ABS EngineMap | 牵引力控制、动力切断、ABS 设定档位和发动机图。 |
| 轮胎策略 | tyreCompound rainTyres currentTyreSet strategyTyreSet | 轮胎配方、是否使用雨胎、当前胎组及策略胎组。 |
| 进站状态 | isInPit isInPitLane mandatoryPitDone missingMandatoryPits | 在维修位或维修通道、强制停站是否完成及还差几次。 |
| 进站预设 | mfdTyreSet mfdFuelToAdd mfdTyrePressureLF mfdTyrePressureRF mfdTyrePressureLR mfdTyrePressureRR | 车内多功能菜单选定的胎组、计划加油量、四轮目标胎压。与当前油量和热胎压分开。 |
| 车手时限 | driverStintTotalTimeLeft driverStintTimeLeft | 车手累计及本驾驶段允许的剩余时间，单位毫秒。 |
| 天气 | rainIntensity rainIntensityIn10min rainIntensityIn30min | 当前及 10、30 分钟后预报的降雨等级。预报有不确定性。 |
| 风与赛道 | windSpeed windDirection trackGripStatus trackStatus Clock | 风速、风向、抓地状态、赛道状态和游戏内时刻。 |
| 罚时与旗语 | penalty penaltyTime flag | 处罚类型、罚时和当前旗语。 |
| 全场旗语 | GlobalYellow GlobalYellow1 GlobalYellow2 GlobalYellow3 GlobalWhite GlobalGreen GlobalChequered GlobalRed | 全场黄旗、三个分段黄旗、白旗、绿旗、方格旗、红旗。 |
| 灯光与雨刷 | rainLights flashingLights lightsStage directionLightsLeft directionLightsRight wiperLV | 雨灯、闪灯、车灯档位、左右转向灯和雨刷档位。 |
| 显示与菜单 | mainDisplayIndex secondaryDisplyIndex isSetupMenuVisible idealLineOn exhaustTemperature | 主副仪表页编号、设置菜单、辅助走线、排气温度。可用性与车辆有关。 |

## 03　车型、赛道与规则 · Static

`Local\acpmf_static` · 车辆、赛道或会话切换后需重新核对。KerbPulse 不采集车手姓名。

| 项目 | 字段 | 含义与限制 |
| --- | --- | --- |
| 车型与赛道 | carModel track sectorCount | 车辆型号、赛道标识、计时段数量。 |
| 车辆上限 | maxRpm maxFuel | 最高转速、油箱容量。转速条可单独设置满格值。缺少油箱容量时隐藏油量条。 |
| 轮胎名称 | dryTyresName wetTyresName | 干胎和雨胎名称。 |
| 赛制 | numberOfSessions numCars isOnline penaltiesEnabled | 场次数量、车辆数、是否联机、处罚是否启用。 |
| 进站窗口 | PitWindowStart PitWindowEnd | 可用进站窗口的起止设置，依赖赛制。 |
| 倍率与辅助 | aidFuelRate aidTireRate aidMechanicalDamage aidStability aidAutoclutch | 燃油、轮胎、机械损伤设置，稳定辅助与自动离合。 |
| 玩家资料 | playerName playerSurname playerNick | 本地玩家的姓名和昵称字段。 |
| 版本 | smVersion acVersion | 共享内存与游戏版本。 |

## 04　哪些数值需要自己计算

| 目标 | 可用输入 | 计算或限制 |
| --- | --- | --- |
| 平面合成 G | accG[0] accG[2] | 横向和纵向各自平方，相加再开方。不计垂向颠簸，不能据此直接判定抓地力百分比。 |
| 续航和完赛油量 | fuel fuelXLap fuelEstimatedLaps | 预计可跑圈数优先取 ACC。缺失且圈耗有效时用余油除以圈耗。完赛所需加油量还取决于剩余圈数和安全余量。 |
| 方向盘转角 | steerAngle carModel | 需要每台车的方向盘总行程和输入校准。 |
| 上圈同位置车速 | normalizedCarPosition speedKmh | 自己保存上一圈采样并按位置插值。弯前刹车点、最低弯速和出弯速度也要按圈处理。 |
| 赛道图与路线 | carCoordinates carID playerCarID | 可记录车辆轨迹。完整赛道边界、弯名、参考线需要另建地图或使用其他资料。 |
| 对手遥测 | carCoordinates gapAhead gapBehind | 这三页不提供全场每辆车的踏板、胎温、油量和完整驾驶记录。 |

## 05　结构中存在，但不宜直接当作有效读数

| 项目 | 相关字段 | 使用边界 |
| --- | --- | --- |
| 轮胎与底盘 | tyreWear tyreDirtyLevel wheelLoad camberRAD rideHeight cgHeight numberOfTyresOut | 旧结构保留了这些位置。不同实现和版本支持不一，不据此承诺实时磨损百分比、轮荷、车高或出界判定。 |
| 轮胎温度与受力 | tyreTempI tyreTempM tyreTempO mz fx fy | 不依赖共享内存取得内中外三段胎温、轮胎力或回正力矩。 |
| 重复字段 | tcinAction absInAction tyreTemp currentMaxRpm | 可能为空或与主字段重复。HUD 采用物理页 tc、abs、tyreCoreTemp 和静态页 maxRpm。 |
| 车辆参数 | maxPower maxTorque suspensionMaxTravel tyreRadius ballast maxTurboBoost airDensity | 结构保留项或需按车型实测，不能直接用于推算性能极限。 |
| 旧赛制与辅助 | trackSplineLength trackConfiguration isTimedRace hasExtraLap carSkin reversedGridPositions replayTimeMultiplier surfaceGrip AllowTyreBlankets aidAutoBlip | 部分未启用、固定或依赖版本。赛道长度和赛制不能只凭这些位置判断。 |
| 旧动力系统 | drs kersCharge ersPowerLevel P2PActivation engineBrake performanceMeter | 还保留 DRS、KERS、ERS、P2P 等旧接口，不作为 ACC GT3 的可用控制数据。 |

**单位说明**　v1.8.12 文档的 fuel 行标为 kg，但下列两个 ACC 读取项目均按升解释。KerbPulse 沿用升读值，未做燃油密度转换。横纵轴正负与余油读数还需在实际驾驶舱核对。

**参考资料**　[ACC 共享内存文档 v1.8.12](https://github.com/rrennoir/PyAccSharedMemory/blob/main/ACCSharedMemoryDocumentationV1.8.12.pdf) · [PyAccSharedMemory 可用字段](https://github.com/rrennoir/PyAccSharedMemory#acc_map) · [accshm 结构对照](https://github.com/ebnerdm/accshm/blob/main/FIELDS.md) · [三轴 G 值对应关系](https://github.com/Toshi2020/G-Feedback-Backrest-Examination)
