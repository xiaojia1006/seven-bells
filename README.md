# 七钟 / Seven Bells

基于 **Unity 6.6 + URP** 的第三人称奇幻冒险原型。已接入探索移动、三段近战、玩家举盾、蛮族敌人 AI、生命与复活、背包装备、任务日志、商店、蜡封存档和木门交互。

> 当前为探索与战斗系统原型。七座钟楼的完整冒险流程仍在开发；首次运行需要恢复未入库的外部场景资源。局部验证报告不代表完整场景或发布版本已验收。

## 场景展示

以下为 Unity 编辑器 Scene 视图截图，展示基于 Fantasy Kingdom 示例资源的场景效果。

![王国全景：群山、城堡、城镇与河流](docs/images/kingdom-panorama.png)

![城堡与城镇：山顶城堡、城墙及河谷建筑](docs/images/castle-overview.png)

## 项目设定与当前进度

王国骑士团覆灭后，最后一名侍从穿行于王国，在七座钟楼敲响钟声、召集残部。目前围绕这个方向搭建探索、战斗、任务与存档基础，尚未形成完整关卡流程。

| 模块 | 已实现 | 当前边界 |
| --- | --- | --- |
| 移动与动画 | 相机相对移动、走跑、重力、跳跃、Humanoid 移动混合与三段攻击动画 | 没有完整攀爬、翻滚或空中攻击 |
| 近战 | 横斩→斜斩→下劈、连击输入缓存、命中窗口、距离与扇形检查、遮挡检查、单段命中去重、伤害反馈 | 没有独立重攻击键或完整战斗锁定系统 |
| 玩家防御 | 按住右键举盾，防御正面战斗攻击；举盾取消攻击 | 要求角色落地且未处于硬直、死亡或菜单状态 |
| 敌人 | 蛮族巡逻、感知、追击、攻击、受击、返回、死亡、盾防和破防，击杀金币与概率掉落 | 当前战斗配置以蛮族为主；法师与盗贼模型导入不等于对应 AI 已完成 |
| 生命 | 共用生命值、药水治疗、受伤保护、低血量 HUD、摔落伤害、死亡与检查点复活 | 检查点保留在当前场景玩家实例；危险区域需另行接入 |
| 背包与装备 | 40 格、物品叠加、搜索与分类、锁定、整理、拖拽装备、使用与确认丢弃 | 装备不替换三维角色外观；重量仅展示；初始不赠送演示物品 |
| 商店与任务 | 买卖共用背包、金币与库存；示例主线 / 支线 / 悬赏任务，接受、追踪、放弃确认与一次性领奖 | NPC、钟楼和任务目标需要由真实世界事件接入 |
| 蜡封存档 | 三槽 JSON，保存、读取、覆盖与删除确认 | 仅允许在对应场景内读取；缺少固定封存点时生成临时封存台；读档重置敌人遭遇 |
| 门与碰撞 | F 开关房屋门与升降城门、移动碰撞、建筑内侧面、室内地板与环境碰撞工具 | 部分室内地板检查仍未通过；全场景通行与性能待验收 |
| 相机与画面 | 鼠标环绕、缩放、避障与回弹，桌面渲染比例与后处理调整 | 尚未完成跨硬件、跨平台和发布构建验收 |

## 开发环境

| 组件 | 工程记录版本 |
| --- | --- |
| Unity Editor | **6000.6.7f1**（Unity 6.6） |
| URP / Render Pipelines Core | **17.6.0** |
| Input System | **1.20.1** |
| Cinemachine | **6.6.0** |
| AI Navigation | **2.0.17** |
| Unity Test Framework | **1.8.0** |

版本依据 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) 与 [manifest.json](Packages/manifest.json)，依赖锁定位于 Packages/packages-lock.json。优先使用对应 Editor。包中含通过 Git 获取的 MCP Unity 编辑器工具，首次恢复需要本机 Git 和可访问依赖仓库的网络。

## 获取工程与启动

```bash
git clone https://github.com/xiaojia1006/seven-bells.git
```

在 Unity Hub 添加克隆后的仓库根目录，其中直接包含 Assets、Packages、ProjectSettings。它本身就是 Unity 工程。

### 恢复外部资源

以下目录被 .gitignore 排除，本地存在不代表已上传：

- Assets/Art/
- Assets/Audio/
- Assets/Terrain/

这些目录主要来自 Unity Fantasy Kingdom 示例，请通过原始官方渠道按适用许可获取。恢复时保留原目录结构与 **.meta 文件**，维持 GUID 引用；不要整体覆盖本工程的 Scripts、Editor、URP、角色与 ProjectSettings。资源版本不同可能产生额外依赖，仅复制这三个目录不保证场景完全恢复。

仓库已包含玩家与系统脚本、Loader / Demo 场景、骑士与 KayKit 角色资源、UI 素材、门目录及生成网格。生成数据不能代替缺失的原始场景资源。未入库的第三方资源不要强制提交，来源见 [第三方素材说明](THIRD_PARTY_NOTICES.md)。

Library、Temp、IDE 文件、构建产物和本地 Validation 隔离工程不上传；已保留的验证报告与截图位于 docs/validation。

### Editor 运行

1. 使用 Unity **6000.6.7f1** 打开工程，等待恢复包、导入与编译，处理 Console 错误。
2. 恢复外部资源后，**直接打开 Assets/Scenes/Demo.unity**。
3. 检查 Player 的 CharacterController、SimplePlayerController、Animator，以及 ThirdPersonCamera 的 target 和玩家 cameraTransform。当前已保存的 Demo 包含玩家与第三人称相机脚本引用。
4. 如动画或绑定异常，执行 **Tools → 修复玩家动画与绑定**。工具修复现有组件，不负责从零创建完整玩家或关卡。
5. 在编辑模式 Ctrl+S 保存，进入 Play 后点击 Game 窗口获取输入焦点。

生命、玩家战斗与门交互组件会为已有玩家自动补齐，任务、背包、商店和存档服务也有自动启动入口。组件自动安装不代表所有世界交互已配置。

若需要手工配置玩家：Player 根对象添加 CharacterController 与 SimplePlayerController，骑士模型作为子对象；Animator 使用有效 Humanoid Avatar 与 Knight_Animator.controller，关闭 Apply Root Motion。Camera 添加 ThirdPersonCamera 并绑定 target，同时绑定玩家 cameraTransform。检查重复相机、镜头控制器和 Audio Listener。

### 构建入口

启用场景顺序为 **0：Loader.unity；1：Demo.unity**。RuntimeLoader 在编辑器内只执行面板淡出；构建版才附加加载索引 1 起的所有启用场景。构建前保存场景、恢复依赖、检查构建列表并安装对应平台 Build Support。目前没有发布构建或跨平台验收结论。

## 操作说明

| 输入 | 功能 |
| --- | --- |
| WASD / 方向键 | 相对于相机移动 |
| 左 / 右 Shift | 奔跑 |
| Space | 地面起跳 |
| 鼠标移动 / 滚轮 | 光标锁定时环绕 / 缩放镜头 |
| 鼠标左键 / **K** | 地面攻击，攻击中再次输入缓存下一段；第三段下劈可破蛮族盾防 |
| 鼠标右键（按住） | 光标锁定时举盾，松开结束防御 |
| **J** | 打开 / 关闭任务日志 |
| B / I | 打开 / 关闭背包 |
| F | 靠近支持的门时开门 / 关门 |
| E | 封存台附近打开记录；商人附近交易；也用于快捷喝治疗药水 |
| F6 | 打开记录页查看 / 读取；封存仍须靠近封存台 |
| Esc | 取消确认或关闭菜单；游戏中解锁光标 |

左键要求光标锁定且未被 UI 拦截，排查时可先按 **K**。J 已用于任务日志。举盾要求落地且未处于硬直、死亡或菜单状态。

E 同时由世界交互与快捷治疗读取，请留意交互提示和药水消耗；这些入口尚未统一为一个交互系统。在封存页再次按 E 可请求封存选中槽位。

背包内单击查看详情，双击或右键装备 / 使用，也可拖动物品到装备槽。打开任务、背包、商店与存档页时暂停世界并释放光标，关闭后恢复。

## 系统说明

### 战斗与生命

PlayerCombat 按三段攻击窗口检查目标、距离、扇形、楼层高度与墙体遮挡，同一段对同一敌人只结算一次。伤害读取背包攻击数值，反馈显示实际扣除的生命值。

蛮族使用单手斧与圆盾，正面盾防减伤，侧后方可绕过防御；第三段下劈或累计正面命中可破防。详见 [蛮族盾防](docs/enemy-shield-defense.md)。

玩家生命与背包共用数值。快捷治疗消耗未锁定的治疗药水，满血或不满足条件时不消耗；支持受伤保护、低血量反馈、按实际落差计算摔落伤害和检查点复活。参数以 PlayerHealth 组件为准，详见 [生命系统](Assets/Scripts/Health/README.md)。

### 背包、任务与商店

背包、装备、金币、任务奖励和商店库存使用共用服务，日常变更写入 PlayerPrefs。满包时购买不扣款，任务奖励保持未领取；装备、锁定物品与任务凭证按各自规则保护。

任务通过 QuestOffer、QuestObjectiveTrigger 或 QuestSystem 事件接口接入世界，示例任务不代表完整关卡已经接好。详见 [背包说明](docs/backpack.md) 与 [任务接入](Assets/Scripts/Quests/README.md)。

### 蜡封存档

三个 JSON 槽位存放于 **Application.persistentDataPath/SealedRecords/slot-1.json 至 slot-3.json**。记录玩家位置与朝向、生命 / 法力、背包 / 装备、任务、金币 / 经验、商店库存、钟楼登记和游戏时长。

封存需要靠近封存点；覆盖与删除需要确认。当前读档只支持玩家所在的对应场景，并会重置敌人遭遇，尚未完整持久化整个世界。钟楼登记接口已有，但七座钟楼的实际交互流程仍需接入。

### 木门与环境

房屋门绕轴旋转，城门垂直升降，关门时检测角色阻挡。门目录自动安装门板、门框和碰撞，兼容关闭 Domain / Scene Reload 的快速 Play 模式。Tools → Doors 下提供重新生成与独立门板配置工具。

已加入建筑内侧面与室内木地板生成。已有记录中 House_08 一处侧门的射线检查仍失败，主编辑器场景尚需逐处试玩；相关审计截图部分仅保存在本地 Validation 目录。详见 [木门交互与验证边界](docs/wooden-doors.md)、[环境碰撞修复](docs/collision-repair.md)。

## 工程结构

| 路径 | 职责 |
| --- | --- |
| Assets/Scenes/ | Loader 加载入口与 Demo 主场景 |
| Assets/Scripts/Camera/ | 玩家移动 / 动画 / 防御、第三人称相机、门交互与运行时安装 |
| Assets/Scripts/Combat/ | 玩家命中、敌人 AI / 攻击 / 盾防、伤害反馈与掉落 |
| Assets/Scripts/Health/ | 生命 HUD、治疗、摔落伤害与复活检查点 |
| Assets/Scripts/Quests/ | 任务日志、背包 / 装备、商店与共用物品接口 |
| Assets/Scripts/Saving/ | 三槽存读档、封存点与记录界面 |
| Assets/Editor/ | 动画修复、KayKit 角色导入、敌人配置、门与碰撞生成工具 |
| Assets/导入Unity-骑士/、Assets/KayKitAdventurers/ | 角色模型、贴图与动画资源 |
| Assets/Resources/ | 战斗配置、门目录与各系统 UI 素材 |
| Assets/Generated/ | 门板 / 门框、室内地板与过滤后的碰撞网格 |
| Assets/URP/ | 渲染管线、画质与后处理 |
| Packages/、ProjectSettings/ | 包依赖与 Unity 工程配置 |
| docs/、Tools/ | 功能文档、验证报告 / 截图与界面素材生成脚本 |

## 验证与排查

仓库保留以下局部验证证据，具体覆盖范围以报告为准：

- [玩家命中与蛮族盾防](docs/validation/enemy-shield-results.txt)：命中去重、遮挡、实际连击、伤害反馈、举盾与破防。
- [生命与复活](docs/validation/health/results.txt)、[摔落伤害](docs/validation/health/fall-results.txt)。
- [背包、交易与装备](docs/validation/inventory-results.txt)。
- [门结构 / 碰撞](docs/validation/door-real-tests.txt)、[内侧可见面](docs/validation/door-visual-tests.txt)、[城门运动](docs/validation/gate-motion.txt)。

隔离验证工程未入库，报告不代表克隆后直接具备同一测试环境。本次文档更新没有重新执行 Unity 测试，也没有完成干净克隆、全场景试玩、性能与发布构建验收。

动画修复工具还可在本机生成 Temp/CodexValidation/player-camera-report.txt。建议人工检查：恢复依赖 → 玩家 / 相机 → 走跑跳跃与摔落 → 三连击 / 举盾 / 敌人死亡 → 治疗与复活 → 背包 / 交易 → 任务事件 → 门洞通行 → 封存 / 读档 → Console 与性能。

| 现象 | 优先检查 |
| --- | --- |
| 克隆后模型或引用缺失 | 外部资源版本、原始 .meta 与 GUID；不要批量重建 .meta |
| Game 很糊 / 发白 | Game 分辨率和缩放、质量档 URP Render Scale、STP 对比开关、实际相机后处理与 Volume |
| 没有玩家 / 相机不跟随 | 已保存场景、target、cameraTransform、Animator 和重复镜头控制器 |
| 左键没有攻击 | Game 焦点、光标锁定、UI、落地、举盾状态；先用 K 测试 |
| 任务没有推进 | 目标是否接入真实交互、QuestObjectiveTrigger 或击杀事件 |
| 门开了仍挡路 / 地板异常 | 外部模型、门目录、生成网格与碰撞；查看木门文档未通过项 |
| 存档无法读取 | 当前是否进入记录对应场景、文件结构和版本是否有效 |

## 后续方向

- 完善干净克隆的首次运行流程，完成全场景通行、室内地板与碰撞性能验收。
- 将七座钟楼、任务 NPC、拾取和击杀事件接入实际关卡流程。
- 配置固定封存点，扩展跨场景读取与完整世界状态持久化。
- 完善角色动作、敌人类型、音效、BGM 和整体 UI 流程。
- 完成构建、性能、硬件与平台验证。

## 来源与许可

场景和部分基础系统来自 **Unity Fantasy Kingdom**，角色来自 **KayKit Adventurers**。本项目增加或调整第三人称控制、角色动画、镜头、战斗、生命、任务、背包、存档与门交互。

Fantasy Kingdom 示例包含 Synty Studios 美术资源，官方标注 Non standard EULA。许可说明见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。保留原始许可文件；模型、贴图、音频、地形与示例代码分别遵守来源条款，不将整个仓库统一视为 CC0 或 MIT 授权。截图不代表本项目原创美术，也不构成素材再授权。

---

文档更新：**2026-12-10**。依据已提交代码、场景引用与已有验证报告；编辑器未保存状态和本地后续修改不属于本次确认的远程版本。
