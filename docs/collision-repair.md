# 场景碰撞修复

## 使用

1. 等待 Unity 编译完成，退出 Play / Prefab 模式，打开 `Assets/Scenes/Demo.unity`。
2. 保存当前场景，然后运行 **Tools → 碰撞 → 0. 修复当前场景碰撞（推荐）**。
3. 在门洞、城墙、桥面、地形接缝和楼梯处走跑验证。确认后 Ctrl+S 保存。
4. 单独补区域使用第 2 项；检查遗漏使用第 5 项；撤回整次修复使用 Undo。

## 修复内容

- 依据静态 MeshFilter 的原始网格生成非凸 MeshCollider，保留门洞、拱门、楼梯形状和物体旋转/缩放。
- 同一 LODGroup 只选一个可用网格级别；保留已有启用的非 Trigger 碰撞；不把任意父物体的碰撞当作完整覆盖。
- 包含小台阶与薄地面，排除草、花、水面、粒子、UI、角色、Animator 和 Rigidbody 层级。动态物体需要另设简单/凸碰撞。
- 生成对象挂在源模型下，携带 GeneratedSceneCollision 标记；重复运行复用，不重复创建。生成的环境碰撞使用 Ground 层（如果存在）。
- 生成与地形修复成功后，停用 `_GeneratedColliders`、`CollisionHolderCompA/B/C`，保留旧对象。资源缺失时拒绝全场景替换。
- TerrainCollider 重新绑定对应 TerrainData 并启用。
- 角色台阶上限设为 0.4 米（受胶囊高度限制）、坡度 50 度、Skin Width 按半径计算、Min Move Distance 设为 0。
- 角色移动按时间和胶囊半径分步，限制下落速度；只在原本着地且未跳跃时，向脚下可行走表面短距离贴地。

## 验收

- 正常走/跑靠墙停止；低帧率经过薄墙和薄地面仍能碰撞。
- 门洞中间可通过、两侧墙体阻挡；桥上可走，桥下通道不被大包围盒封死。
- 约 0.3 米单级台阶可上、下楼不持续悬空；高于配置的台阶仍应阻挡。
- 跳跃不会被贴地拉回；下落碰到地面停止，顶头取消向上速度。
- 重复修复不增加同一模型的碰撞数量；Undo 恢复旧碰撞组。

## 边界与本次验证

本次只修改脚本，未保存或重建已打开的 Demo 场景。运行修复菜单后才会补齐场景碰撞并修改角色序列化参数。
运行时与编辑器脚本使用本机 Unity 6000.6.7f1 的引用程序集编译检查。隔离 Unity 物理回归测试因 Licensing Client 连接失败未完成，不能视为已通过实机或场景验收。

原模型的缺面、反面、Terrain 洞口，以及已有手工碰撞形状错误，需要定位后单独处理。
非凸网格碰撞适用于静态环境；大场景请先按区域试修并观察性能，后续可为密集装饰制作简化碰撞代理。
第 3 项仅清除本工具标记的网格碰撞，不会自动重新启用旧碰撞组；要整体恢复请 Undo。

## 2026-12-03 场景清理

已在 Unity 编辑器对 Demo 执行“6. 仅保留新环境碰撞并删除旧碰撞”并保存场景。
删除 229 个旧静态环境碰撞，移除三个已清空的 CollisionHolderComp 容器；生成 6917 个带 GeneratedSceneCollision 标记的 MeshCollider。
保留 TerrainCollider、CharacterController、Trigger 以及角色/动态对象层级的碰撞。
清理前的场景快照位于 Temp/CollisionCleanup/Backup/Demo.before-cleanup.unity（临时目录，不入库）。
新增第 6 项支持 Undo；先生成和检查替代碰撞，成功后才删除旧静态碰撞。
尚未完成全场景走跑与性能验收，6917 个网格碰撞的运行性能需实测。

## 2026-12-03 植物碰撞补漏

第一轮按名字移除了 2520 个草/灌木碰撞，但遗漏了使用通用名字的 Village_Scatter 和合并网格。
第二轮以项目中的 Atlas_Foliage 材质资源为依据，移除 1062 个纯植物碰撞（含 132 个 Village_Scatter、930 个藤蔓/常春藤），并过滤 12 个合并网格的植物子网格。
4 个共享的实体碰撞网格保存在 Assets/Generated/CollisionMeshes；视觉网格与材质保持原样。今后生成、替换与检查碰撞均使用同一过滤规则。
2292 个树木碰撞的组件和网格引用逐项核对未变。合并网格保留的实体子网格索引数与源模型逐项核对一致（12 个实例合计 417249 个索引）。
编辑器核对：纯植物层级实体碰撞 0、植物子网格残留碰撞面 0、无效生成碰撞 0；Demo 已保存。此次未完成截图位置的 Play 模式行走复测。
备份：Temp/CollisionCleanup/Backup/Demo.before-material-foliage.unity。菜单 7 支持 Undo，菜单 8 导出诊断至 Temp/CollisionCleanup/diagnostics.txt。

## 2026-12-03 桥口空气墙修复

桥口通行测试定位到树木远景 billboard 网格：透明区域仍有完整网格面，被错误生成实体碰撞。此前 2292 个树木碰撞中，1146 个属于远景贴片，1146 个属于实体树木。
菜单 13 先确认每个贴片在同一父层级下有相同源资源的实体树木碰撞，再移除 1146 个贴片碰撞；保留 1146 个实体树木碰撞。后续生成候选按 billboard 网格/材质名排除贴片。
使用与 Player 相同的 CharacterController 参数和 SimplePlayerController.MoveWithCollisions，在编辑器原场景物理环境中测试 Composition_43/44 的 6 个桥实例、每座双向各走 28 米，12 项均完成 28 米，无桥口阻塞。修复前 Composition_44 的正向测试约 2.1 米被树木贴片挡住。
该测试是同步调用原生角色控制器的编辑器物理复测，未替代用户输入与摄像机的完整 Play 模式验收。长距离沿直线继续前进仍可能正常撞到远处实体树木，不应据此删除树干碰撞。
植物残留检查仍为 0，12 个过滤建筑网格保持有效。场景备份为 Temp/CollisionCleanup/Backup/Demo.before-billboard-fix.unity。
CollisionBridgeDiagnostics 的菜单 9–12 提供模型预览、桥面高度与通行探针，临时探针在 finally 中移除。
