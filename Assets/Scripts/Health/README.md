# 玩家生命系统

运行 Demo 时，现有 SimplePlayerController 自动安装 PlayerHealth 和 PlayerHealthHUD；支持附加场景、动态玩家和关闭 Domain/Scene Reload 的编辑器模式。

- 沿用背包存档的 100 点生命上限，HUD 和背包读取同一数值，不把参考图中的示例数字当成玩家配置。
- E 使用一瓶未锁定的 Healing Potion，回复 40 HP；满血、死亡、无药、冷却或打开菜单时不消耗。快捷治疗冷却 1.5 秒。
- HP ≤ 25% 时显示低血量警示和脉动红晕；受伤显示红晕、伤害数字和延迟追赶的浅色血条，恢复显示绿色数字。
- 受伤后 0.65 秒免疫连续伤害，死亡后禁止移动、攻击、开门和打开其他菜单，鼠标释放以操作复活按钮。
- 死亡后回到本场景初始位置或最近检查点，回满生命并获得 2 秒保护。普通治疗无法复活。跌落到检查点下方 60 米会死亡。
- 按本次腾空最高点到落地点的实际高度计算摔落伤害：5 米以内安全，之后以缓和的平方曲线增加，6 米约扣 1 HP，10 米约扣 12 HP，20 米及以上扣 100 HP。普通跳跃不会扣血。PlayerHealth 的 safeFallHeight、lethalFallHeight 可在 Inspector 调整。
- 摔落在实际碰撞落地时结算一次，使用同一生命值并触发 HUD 反馈；战斗无敌和复活保护不会免除新的摔落伤害。复活和外部传送会清除之前的下落记录；脚本传送后也可主动调用 SimplePlayerController.ResetFallTracking()。
- 生命和药水沿用 InventorySystem 的 PlayerPrefs 存档；检查点仅保留在当前场景玩家实例，重进场景回到初始点。

## 接入世界

通过玩家组件 PlayerHealth.TakeDamage(amount) 造成伤害；返回实际扣除值。该接口处理暂停、死亡和无敌，负数伤害无效。旧 InventorySystem.ApplyDamage 也会转发到当前玩家。Heal(amount) 返回实际恢复量。

持续危险区域添加 HealthHazard，将 Collider 设为 Is Trigger，配置 damage 和 interval。Unity 触发器需要至少一侧有 Rigidbody；静态危险区域请添加运动学 Rigidbody（关闭 Use Gravity）。不自动向 Demo 放置危险物。

检查点添加 HealthCheckpoint，把 Collider 设为 Is Trigger，配置位于安全地面的 respawnPoint。同样满足触发器 Rigidbody 要求。敌人攻击命中逻辑调用 TakeDamage；本模块不提供敌人 AI。

Play 时可在 PlayerHealth 组件右键菜单 Debug 中执行 Damage 20、Set Low Health、Kill、Respawn。调试入口不占用玩家快捷键。

## 验证

Validation/HealthProbe 是独立小工程，使用相同的生命、背包、玩家移动脚本和正式 HUD 素材，隔离实际玩家存档。HealthProbe.Run 检查伤害边界、无敌、治疗、冷却、药水锁定、死亡互斥、检查点复活和存档恢复，并生成 docs/validation/health 下的结果和截图。世界门交互和 EventSystem 在测试工程内有桩实现；此测试不等同于完整 Demo 场景验收。

FallDamageProbe.Run 使用真实 CharacterController 和地面碰撞验证安全高度、按高度扣血、长帧、致死、普通跳跃、菜单暂停、传送和复活后的下落记录，结果写入 docs/validation/health/fall-results.txt。
