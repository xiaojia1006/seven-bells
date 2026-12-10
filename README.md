# 七钟 / Seven Bells

基于 **Unity 6.6 + URP** 的风格化第三人称奇幻冒险原型，包含玩家控制、角色动画、第三人称相机、编辑器工具和场景配置。

> **当前阶段：角色、动画和画面验证原型，不是已完成的冒险游戏。** 仓库缺少部分外部场景资源；首次运行须恢复依赖并检查玩家场景绑定。

## 场景展示

以下为 Unity 编辑器 Scene 视图截图，展示基于 Fantasy Kingdom 示例资源的场景效果，不代表最终游戏画面或已实现完整玩法。

### 王国全景

![王国全景：群山、城堡、城镇与河流](docs/images/kingdom-panorama.png)

### 城堡与城镇

![城堡与城镇：山顶城堡、城墙及河谷建筑](docs/images/castle-overview.png)

## 1. 项目设定

王国骑士团覆灭后，最后一名侍从穿行于王国，在七座钟楼敲响钟声、召集残部。这是故事与玩法方向；现阶段主要验证第三人称探索操作、角色动作和场景画面。

**七座钟楼任务、完整战斗和发布级流程尚未实现。** 已加入可用的蜡封多槽存档原型；Fantasy Kingdom 原有的雾效、RTS 相机和性能演示 UI 也不等于本项目已完成的新玩法。

## 2. 当前功能与边界

| 模块 | 已实现 | 尚未实现 / 注意事项 |
| --- | --- | --- |
| 移动 | 相机相对移动、平滑转向、行走、奔跑、重力与地面跳跃 | 无完整攀爬、翻滚等特殊移动 |
| 移动动画 | Humanoid，Idle / Walking_A / Running_A 混合 | 没有独立跳跃、落地、受击状态 |
| 攻击 | 横斩→斜斩→下劈三段动画，缓存下一段输入，结束返回移动 | **无命中检测、伤害、血量、敌人 AI** |
| 动作增强 | 三个独立增强攻击片段，放大肩臂与躯干动作 | 不修改原始 FBX，不代表完整打击反馈 |
| 相机 | 鼠标环绕、缩放、跟随平滑、障碍物检测与回弹 | 无完整战斗锁定系统 |
| 画面 | 桌面渲染比例调整、保留后处理、SMAA | 未覆盖所有硬件和平台验收 |
| 存档 | 三槽 JSON 封存、读取、覆盖确认与删除确认；记录位置、生命、魔力、背包、装备、任务、金币、商店库存和游戏时长 | 首次按玩家位置生成临时封存台；当前只能读取同一场景的记录，钟楼进度需由实际钟楼交互登记 |
| 开发工具 | 控制器生成、绑定修复、骨骼播放诊断 | 不是完整游戏自动化测试或 CI |

## 3. 开发环境

| 组件 | 工程记录版本 |
| --- | --- |
| Unity Editor | **6000.6.7f1**（Unity 6.6） |
| URP / Render Pipelines Core | **17.6.0** |
| Input System | **1.20.1** |
| Cinemachine | **6.6.0** |
| AI Navigation | **2.0.16** |
| Unity Test Framework | **1.8.0** |

版本来自 ProjectSettings/ProjectVersion.txt 与 Packages/manifest.json。优先使用对应 Editor，不建议未经验证直接升级。包依赖由 Packages/manifest.json 与 Packages/packages-lock.json 管理，首次打开需等待恢复、导入与编译。

## 4. 获取工程与资源准备

克隆地址：https://github.com/xiaojia1006/seven-bells.git

克隆后在 Unity Hub 添加仓库根目录（包含 Assets、Packages、ProjectSettings），它本身就是 Unity 工程，不要另外创建空工程。

### 仓库包含

- 玩家、相机、示例相关脚本与编辑器工具。
- Loader / Demo 场景、URP、工程和包配置。
- 骑士 FBX、贴图、Animator Controller、三段增强版攻击动画。
- 已跟踪的烘焙等辅助数据；它们不能代替缺失的源资源。

### 需要另外恢复

以下目录被 .gitignore 排除，本地存在不代表已上传：

- Assets/Art/
- Assets/Audio/
- Assets/Terrain/

这些目录主要来自 **Fantasy Kingdom | 3D Sample Project**。请通过原始官方渠道按适用许可获取。建议先在单独参考工程中准备匹配版本，再恢复缺失目录：

1. 保留原始文件夹结构与 **.meta 文件**，以维持 GUID 引用。
2. 不要整体覆盖本工程 Scripts、Editor、URP、角色目录与 ProjectSettings。
3. 检查 Demo 的地形、材质、Prefab、光照与 Volume。不同资源版本可能还有额外依赖，不能保证仅复制三个目录就全部恢复。
4. 不要为补齐场景直接强制提交未入库的第三方资源。

仅克隆仓库时可能出现 Missing Prefab、材质缺失或场景不完整。Library、Temp、日志、IDE 文件和构建产物也不上传，由本机生成。

## 5. 运行与构建

### Editor 运行

1. 使用 Unity **6000.6.7f1** 打开工程，恢复资源。
2. 等待包恢复和编译完成，先处理 Console 错误。
3. **直接打开 Assets/Scenes/Demo.unity**，不要仅打开 Loader 后按 Play。
4. 检查下面的玩家 / 相机绑定；必要时执行 **Tools → 修复玩家动画与绑定**。
5. 在编辑模式 Ctrl+S 保存，Play 后点击 Game 窗口获得输入焦点。

RuntimeLoader 在编辑器内只执行面板淡出，不会自动加载 Demo；构建版才会附加加载后续启用场景。

### 首次检查玩家与相机

本次检查时，已保存的 Demo 场景与 Assets/Prefabs 中未检出 SimplePlayerController、ThirdPersonCamera 的脚本 GUID 引用。**脚本入库不等于场景已配置玩家；编辑器未保存状态不会随 Git 上传。**

如果没有玩家，请在编辑模式配置并保存：

1. 创建 Player 根对象，添加 CharacterController 和 SimplePlayerController，按模型尺寸调整胶囊体与落点，避免悬空或卡入地形。
2. 将 Assets/导入Unity-骑士/Knight.fbx 作为子对象，调整脚底位置和朝向。Animator 使用有效 Humanoid Avatar，Controller 指向 Knight_Animator.controller。
3. 绑定玩家 animator，关闭 Apply Root Motion。如有 Rigidbody，设为运动学模式，避免与 CharacterController 冲突。
4. 游戏 Camera 添加 ThirdPersonCamera，target 指向 Player；玩家 cameraTransform 指向该相机 Transform。
5. 确认目标相机实际输出游戏视角，关闭非必要相机、竞争的原示例镜头控制器与重复 Audio Listener。
6. 执行修复菜单并保存。工具只修复已有组件和资源，**不会从零创建完整玩家或关卡**。

### 构建入口

启用场景按顺序为 **0：Assets/Scenes/Loader.unity；1：Assets/Scenes/Demo.unity**。

构建版由 Loader 附加加载 Demo。RuntimeLoader 会加载构建列表中索引 1 起的所有启用场景，不要把不应启动加载的测试场景留在列表中。构建前保存场景、解决依赖并安装对应平台 Build Support。本文不宣称已完成发布构建或跨平台验收。

## 6. 操作说明

| 输入 | 功能 |
| --- | --- |
| WASD / 方向键 | 相对于相机方向移动 |
| 左 / 右 Shift | 奔跑 |
| Space | 地面起跳 |
| 鼠标移动 | 光标锁定时环绕视角 |
| 滚轮 | 光标锁定时调整镜头距离 |
| 鼠标左键 / J | 地面攻击；攻击中再次输入缓存下一段 |
| Esc | 解锁光标 |
| 鼠标右键 | 重新锁定光标，**不是重攻击** |
| E | 靠近封存台时打开封存记录；在封存页再次按 E 可封存选中槽位 |
| F6 | 随时打开记录页查看或读取已有记录（封存仍须在封存台附近） |

左键要求光标锁定且未被 UI 拦截；排查时可先按 J。攻击中暂停移动和跳跃，目前没有空中攻击或独立重攻击键。

## 7. 工程结构与职责

| 路径 | 职责 |
| --- | --- |
| Assets/Scenes/Loader.unity | 构建加载入口 |
| Assets/Scenes/Demo.unity | 主场景 / 编辑器预览入口 |
| Assets/Scripts/Camera/SimplePlayerController.cs | 移动、跳跃、动画驱动与连击输入 |
| Assets/Scripts/Camera/ThirdPersonCamera.cs | 第三人称环绕、缩放与碰撞 |
| Assets/Scripts/Camera/RTSCameraController.cs | 原示例 RTS 相机 |
| Assets/Scripts/Camera/CameraControllerSettings.cs | 相机配置 |
| Assets/Scripts/RuntimeLoader.cs | 场景加载与淡出 |
| Assets/Scripts/StatsCanvasController.cs | 示例性能 / 渲染对比 UI |
| Assets/Scripts/VerifyProject.cs | 工程配置检查 |
| Assets/Scripts/Fog/ | 雾效逻辑 |
| Assets/Scripts/InputProviders/、Interfaces/ | 示例输入适配和接口 |
| Assets/Editor/KnightAnimatorSetup.cs | 动画控制器生成 |
| Assets/Editor/KnightAnimationRepair.cs | 动画、绑定修复与诊断 |
| Assets/导入Unity-骑士/ | 模型、贴图、控制器与增强攻击片段 |
| Assets/URP/Settings/ | 渲染管线与画质配置 |
| Assets/URP/VolumeProfiles/ | 后处理配置 |
| Assets/Data/、Assets/Prefabs/ | 配置数据、已跟踪预制体 |
| Packages/、ProjectSettings/ | 包依赖与 Unity 工程配置 |

## 8. 玩家与动画实现

### 移动

SimplePlayerController 使用 CharacterController 驱动根对象，按相机水平朝向计算移动方向；Animator 的 Speed 来自实际水平速度，减少被墙挡住时仍按输入速度跑步的问题。Blend Tree 的 0 / 3.5 / 7 对应待机、行走、奔跑。

跳跃和重力由脚本计算；能跳起来不代表存在跳跃动画。Root Motion 关闭，避免模型位移与控制器移动叠加。

### 攻击与幅度增强

- 状态为 Base Layer.Attack_1、Attack_2、Attack_3，使用 Attack Tag。
- 源动作依次为 1H_Melee_Attack_Slice_Horizontal、1H_Melee_Attack_Slice_Diagonal、1H_Melee_Attack_Chop。
- 通过 CrossFade 切换，不要求另加 Attack Trigger；一次只缓存下一段输入。
- 默认在当前动作归一化时间 **0.65 ≤ t < 0.95** 且未过渡时续接；未续接则返回 Locomotion。
- 三段增强 .anim 围绕原起始姿势放大肩臂肌肉曲线变化 **22%**、脊柱 / 胸部 **15%**。这不等于武器末端距离精确增加同比例。保持原始时长、腿部与根运动逻辑，不修改原 FBX。

攻击目前仅负责动画与衔接；命中窗口、目标筛选、伤害和反馈需独立实现。

### 编辑器工具

- **Tools → 修复玩家动画与绑定**：修复移动片段循环和引用、配置攻击状态及增强片段、检查现有 Animator 与相机后处理；部分编辑器生命周期也会自动执行。
- **Tools → 生成角色动画控制器**：选中角色 FBX 后生成新控制器，适合初始搭建，不必每次重复生成；注意新文件与场景实际引用的区别。
- 修复造成的场景修改需在编辑模式保存，不能依赖 Play 模式临时更改。

## 9. 相机与画面

ThirdPersonCamera 在 LateUpdate 跟随，使用球形检测避障并平滑恢复距离，过滤玩家自身碰撞体。脚本默认距离 4、范围 1.2–8、FOV 60°，场景序列化值可能不同。接管时暂停同对象的 CinemachineBrain，释放时恢复其原启用状态，减少竞争控制。

当前画面处理：

- Desktop.asset 与 Desktop Default.asset 的 Render Scale 为 **1.0**，避免低比例渲染再放大导致明显模糊。
- 玩家镜头保留 URP 后处理并启用 SMAA。HDR 光照依赖曝光与色调映射，不能为了清晰直接关闭整条后处理链。
- 性能 UI 可切换 STP / 低比例渲染对比；排查模糊时确认没有停在对比设置。
- Scene 与 Game 的机位、视场角、显示缩放和 Volume 可以不同。修复渲染链不代表截图会自动像素一致。

### 常见问题

| 现象 | 优先检查 |
| --- | --- |
| Game 很糊 | Game 分辨率 / 缩放、当前质量档 URP Asset、Render Scale、STP 对比开关 |
| Game 发白或色彩差异大 | 实际输出相机、Post Processing、Volume Layer Mask、曝光和 Tonemapping 资源 |
| 移动但没有动画 | Animator 启用、Speed 变化、Avatar、Controller / Motion 引用；执行修复菜单 |
| 左键没有攻击 | Game 焦点、光标锁定、UI 拦截、角色落地；先用 J 测试 |
| 有脚本和模型但没人 | 玩家是否真正配置并保存到场景 |
| 相机不跟随或被拉回 | target、cameraTransform、其他镜头控制器是否竞争 |
| 克隆后引用缺失 | 外部资源、原 .meta、资源版本和 GUID；不要批量重建 .meta |

## 10. 验证与诊断

编辑模式执行修复菜单后，会生成 **Temp/CodexValidation/player-camera-report.txt**，包含 Animator、Avatar、Clip、骨骼运动、三段攻击播放与退出，以及现有玩家 / 相机绑定信息。Temp 不入库，请在本机重新生成。

开发机 2026-12-02 的已有诊断中，Idle、Walk、Run 和三段攻击均检测到骨骼变化，三个攻击均可返回 Locomotion。这只是局部动画诊断，**不代表干净克隆直接运行、完整玩法、发布构建或全部硬件已经验证**。

建议人工检查顺序：恢复依赖 → 绑定玩家 / 相机 → 走跑跳跃 → 单击与三连击 → 返回待机 → 靠墙缩放镜头 → 画面与 Console → 在编辑模式保存需要持久化的更改。

## 11. 开发路线

- [x] 骑士导入、Humanoid 与移动动画修复
- [x] 第三人称移动、跳跃与相机脚本
- [x] 三段攻击动画、缓存与幅度增强
- [x] 桌面渲染比例与相机后处理调整
- [ ] 完善可复现的已保存玩家场景 / Prefab 与首次运行流程
- [ ] 命中、伤害、受击、敌人 AI 与战斗反馈
- [ ] 七座钟楼交互与任务推进
- [ ] 蜡封存档点与存读档
- [x] 三槽蜡封存档原型与参考界面
- [ ] 音效、BGM 和完整 UI 流程
- [ ] 构建验证、性能测试和发布版本

以上是开发方向，不代表承诺交付日期。

## 12. 来源与许可说明

本项目使用的 Fantasy Kingdom 示例由 Unity Technologies 发布，包含 Synty Studios 美术资源。官方标注 Non standard EULA，并说明用于教育目的、采用非商业许可。免费下载不等于开源或可自由再分发。相关素材权利归原权利人所有，截图不代表本项目原创美术，也不构成素材再授权。商业使用须另行取得覆盖实际资源的适当许可。

详细来源、许可范围及尚需核验的公开分发内容见 [第三方素材与许可说明](THIRD_PARTY_NOTICES.md)。署名或写明仅供学习不能代替授权。

角色来源为 **KayKit Adventurers**；场景和部分基础系统来源为 **Unity Fantasy Kingdom** 示例工程。本项目在此基础上增加 / 调整第三人称控制、角色动画与镜头实现。

模型、贴图、音频、地形和示例代码应分别遵守原始来源与随附许可。保留已有许可文件，不要把整个仓库视为统一 CC0 或 MIT 授权项目；使用、商业发布或再分发前核对相应资源的适用条款。未入库资源不要直接强制上传。

---

文档更新：2026-12-02。描述以仓库代码和已检查配置为依据，编辑器未保存状态不属于仓库内容。

