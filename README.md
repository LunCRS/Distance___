# 远方 · Distance

[中文注释导读](#中文注释导读) · [GPL-3.0-only](LICENSE)

一款用双耳空间声音寻找地理方向的手机应用。把一句话和一个地方关联起来，戴上耳机，手持手机慢慢转身。方向对准时，旋律和话语逐渐清晰。两位朋友还可以选择开启共同聆听。

这是课堂展示 1.0 的独立源码版。保留转身、选城、聆听、区域分享和共同聆听。使用项目早期的 64 条话语，未收录后来选自 LCCC 的 240 条外部对话，因此开场台词和后续接话与展览版有差异。Android 包名独立，请使用新存档。仓库不包含演示服务器配置、设备身份、安装包和第三方插件二进制。

## 先体验单人模式

1. 使用 Unity Hub 安装 Unity 6000.0.61f1。如需导出 APK，同时安装 Android Build Support、SDK、NDK 和 OpenJDK。
2. 从 [Steam Audio 4.8.1 官方发布页](https://github.com/ValveSoftware/steam-audio/releases/tag/v4.8.1) 获取 Unity 插件。先把插件导入同版本的空白项目，再把整个 `Assets/Plugins/SteamAudio` 目录连同其中的 .meta 文件复制到本项目相同位置。保留原始 GUID，场景才能找到脚本。
3. 在 Unity Hub 添加仓库根目录，等依赖安装与导入结束。检查 Edit → Project Settings → Audio 中 Spatializer Plugin 为 Steam Audio Spatializer。
4. 打开 `Assets/Scenes/Walk.unity`，选择 Distance → Walk → Verify。通过后 Console 应有 `WALK PASS`。点击 Play，使用竖屏比例、戴耳机，用左右方向键或拖动模拟转身。用固定城市即可离线体验。
5. Android 真机体验时，在 Build Profiles 切换到 Android，使用菜单 Distance → Walk → Build Android APK。输出为 `Builds/Distance-Walk-1.0.0.apk`。这个菜单会启用 Android 传感器构建步骤。保持手机与身体朝向一致，转身时一起移动。

## 配置两台手机

1. 在自己的 Supabase 项目开启匿名登录。对新数据库，在 SQL Editor 按顺序逐个运行 [001 至 005](Tools/Distance/Supabase/) 五个 SQL 文件。已经部署过 005 的项目无需重复安装。
2. 复制根目录的 [配置示例](DistanceSupabase.example.json) 至 `Assets/DistanceWalk/Resources/DistanceSupabase.json`。将 url 改为自己的 https://项目编号.supabase.co，末尾不加斜杠。publishableKey 填客户端发布密钥。不要将管理员密钥、数据库密码或个人令牌放入应用。[Supabase 密钥说明](https://supabase.com/docs/guides/api/api-keys)
3. 用同一配置构建两台设备。打开「手记 → ＋」，一方邀请，另一方输入邀请码。分别点对方名字，打开「共同聆听」。同一教室测试可将两人的起点与各自分享的固定城市分别设成上海和太原。
4. 先一人转向对方，再让另一人转过来。停留几秒，应听到本机加入第二声部。出现「轻触回应」后点一下，另一端会听到短音。一人离开后，第二声部逐渐消退。没有共享方向时可从朋友页进入「去聆听」。
5. 共同聆听只同步短时状态和回应事件，双方各自在本地生成声音。位置分享另行授权。切换服务器时请使用新测试身份。

## 中文注释导读

建议从「我向左转了九十度，为什么声音到了右边」开始读。下表的链接直接定位到对应注释。

| 体验 | 代码与设计理由 |
| --- | --- |
| 向左转身，声音留在原地 | [按方位摆放声源](Assets/DistanceWalk/WalkRoom.cs#L213-L215)，再[只旋转听者](Assets/DistanceWalk/WalkRoom.cs#L310-L311)。如果一起旋转，相对方向就不会改变。 |
| 面朝北方附近时，方向连续变化 | [校正磁北与真北的差异](Assets/DistanceNorth/PhoneNorth.cs#L195-L196)，再[计算最短转角](Assets/DistanceNorth/NorthModel.cs#L21-L22)。从 350° 到 10° 只需右转 20°。 |
| 拉近光点时声音变清楚 | [用距离调节响度和低通滤波](Assets/DistanceNorth/NorthModel.cs#L36-L45)。近处的距离变化也能听出差异。 |
| 转身扫过时不会同时响起几句话 | [连续对准后才触发话语](Assets/DistanceWalk/WalkRoom.cs#L358-L370)。离开范围后重新计时。 |
| 同时聆听时多出一件乐器 | [本地逐帧淡入淡出](Assets/DistanceWalk/WalkMutual.cs#L70-L76)，让听感不随网络轮询跳变。 |
| 一人突然断网后恢复独听 | [客户端忽略过期答复](Assets/DistanceWalk/WalkMutual.cs#L53-L55)，[服务端只检查最近四秒](Tools/Distance/Supabase/005_mutual.sql#L32-L35)。 |

手机传感器的 Android 入口见 [NorthSensor.java](Tools/Distance/NorthSensor.java)，各音轨的空间混音见 [JourneyVoice.cs](Assets/DistanceMusic/JourneyVoice.cs)。

## 本地数据库回归

安装 Node.js，在仓库根目录执行以下命令。测试使用内存数据库和虚构用户，无需连接实际项目。

```powershell
npm install --no-save --package-lock=false @electric-sql/pglite@0.6.4
node Tools/Distance/Supabase/test-areas.cjs
node Tools/Distance/Supabase/test-mutual.cjs
```

## 代码许可

Copyright © 2026 LunCRS

本仓库中由 LunCRS 编写的《远方》源代码采用 [GNU 通用公共许可证第 3 版](LICENSE)（SPDX 标识符 `GPL-3.0-only`）。你可以依照该许可证使用、修改和再分发代码。本程序按原样提供，不附带任何担保。

此声明适用于作者自有代码。Unity 编辑器与运行时、外部插件、字体、地理数据及其他第三方材料仍遵循各自的授权条款。

## 素材和依赖

资源圆体 CN Regular 和 Light 保留了 [SIL OFL 1.1 许可](Assets/StreamingAssets/ResourceHanRounded-OFL.txt)。城市参考点来自 GeoNames，详见[署名和改动说明](Assets/StreamingAssets/DistanceNorth/GeoNames.txt)。音色库存放在 `Assets/DistanceMusic/Instruments.bytes`，由项目的音色合成工具生成。Steam Audio 由使用者另行安装。第三方内容适用各自的许可。
