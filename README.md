# 七钟 / Seven Bells

一个风格化的第三人称奇幻冒险原型：王国骑士团覆灭，最后一名侍从要在七座钟楼敲响钟声，召集残部。

## 技术栈

- **引擎**：Unity 6.6（URP 17.6）
- **角色**：KayKit Adventurers（CC0，已绑骨 + 76 个动画）
- **场景**：Unity 官方 Fantasy Kingdom 3D Sample（教育用途授权，不入库）
- **输入**：Input System（New）
- **相机**：自写第三人称跟随（鼠标转视角 / 滚轮缩放 / 防穿墙）

## 目录结构

```
Assets/
├─ Scenes/          场景（Loader / Demo）
├─ Scripts/         玩法脚本
│   ├─ SimplePlayerController.cs   移动 + 跳跃 + 驱动动画
│   └─ ThirdPersonCamera.cs        第三人称相机
├─ Editor/          编辑器工具（一键生成动画控制器）
└─ 导入Unity-骑士/  KayKit 骑士 FBX + 动画控制器
```

## 操作

| 按键 | 行为 |
|---|---|
| W A S D | 移动 |
| Shift | 奔跑 |
| Space | 跳跃 |
| 鼠标 | 转动视角 |
| 滚轮 | 拉近/拉远 |
| Esc | 解锁光标（右键重新锁定） |

## 关于资源

本仓库**不包含** `Assets/Art`、`Assets/Audio`、`Assets/Terrain`——这些来自 Unity 官方的 Fantasy Kingdom 示例，授权为 Non-standard EULA（仅限学习/教育，禁止再分发）。

clone 后如需完整场景，请自行在 Unity Asset Store 获取该示例并放回对应目录：
`Fantasy Kingdom | 3D Sample Project`

## 进度

- [x] 角色导入与动画绑定
- [x] 第三人称相机
- [x] 基础移动 / 跳跃
- [ ] 钟楼交互与任务系统
- [ ] 存档点（蜡封）
- [ ] 音效与 BGM
