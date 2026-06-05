# Software_qa —— 联机测试 Harness

通过 junction 引用 `Software_client` 的 `Assets/Automation`，经真实 `NetworkManager` 连接 WSL 五端口 C++ 服务端。

**日常联调：** PowerShell（`scripts/orchestrator.ps1`）+ 长生命周期 Unity Worker，支持 **REPL** 或 **脚本** 两种入口。  

**CI 冒烟：** one-shot Unity CLI（`game-flow` / `full-run`），每次命令启新进程、跑完即退出。

路径占位符见文末 [路径占位符说明](#路径占位符说明)。

---

## 1. 目录布局

```
<Workspace>/
├── Software_client/       # 游戏客户端 + Automation
├── Software_qa/           # 本仓库
│   ├── Assets/Scripts/   # Harness（Cli / Worker / Scenarios）
│   ├── scripts/           # orchestrator.ps1、start_server_wsl.ps1 等
│   └── scenarios/         # 测试控制台脚本（*.harness）
└── server/                # WSL：<WslServerRoot>
```

**示例：**

```
Desktop/
├── Software_client/
├── Software_qa/
└── server/                # WSL：/home/pluto559/workspace/server
```

---

## 2. 首次配置

### 2.1 创建 junction

```powershell
cd <Software_qa>
.\setup.ps1
```

**示例：**

```powershell
cd E:\Desktop\Software_qa
.\setup.ps1
```

会挂载 `Assets/_LinkScripts`、`Assets/_LinkAutomation` 到 `Software_client`。移动客户端仓库后需重新执行。

### 2.2 设置环境变量

```powershell
$env:UNITY_EDITOR = "<Unity.exe>" # 必做
$env:HARNESS_PROJECT_PATH = "<Software_qa>" # 可选
```

**示例：**

```powershell
$env:UNITY_EDITOR = "E:\Program Files\Unity 2022.3.28f1c1\Editor\Unity.exe"
$env:HARNESS_PROJECT_PATH = "E:\Desktop\Software_qa"
```

---

## 3. 启动服务端（WSL）

在运行测试控制台或 one-shot 前，先启动 WSL 服务端并确认五端口就绪。

```powershell
cd <Software_qa>
.\scripts\start_server_wsl.ps1
.\scripts\wait_ports.ps1
```

**示例：**

```powershell
cd E:\Desktop\Software_qa
.\scripts\start_server_wsl.ps1
.\scripts\wait_ports.ps1
```

可选：指定战斗时长（秒）。

```powershell
.\scripts\start_server_wsl.ps1 -DurationSeconds 15
```

| 参数 | 默认 | 说明 |
|------|------|------|
| `-Distro` | `Ubuntu-24.04` | WSL 发行版 |
| `-ServerRoot` | `<WslServerRoot>` | 服务端仓库路径（示例：`/home/pluto559/workspace/server`） |
| `-DurationSeconds` | `5` | 转发 `--duration-seconds` |
| `-ConfigPath` | （空） | 经 `CONFIG_PATH` 传给 `run_test_server.sh` |
| `-BattleConfig` | （空） | 转发 `--battle-config` |

服务端 `--duration-seconds` 决定战斗何时结束；客户端 `--battle-timeout` 为等待 `BATTLE_END` 的上限，建议「服务端时长 + 10～25 秒」。

---

## 4. 运行测试

测试控制台维护 `ClientRegistry`，每个客户端对应一个长驻 Unity Worker（一进程一 uid）。

**REPL 与脚本二选一**：

| 模式 | 适用 |
|------|------|
| [REPL 模式](#41-repl-模式交互) | 手动逐条调试 |
| [脚本模式](#42-脚本模式批量) | 一键/重复执行 `*.harness` |

**注意：** Worker 首次冷启动约 **30–90 秒**；测试控制台对 IPC `ping` 最多等待 **120 秒**。

### 4.1 REPL 模式（交互）

```powershell
cd <Software_qa>
.\scripts\orchestrator.ps1

harness> client-create
harness> status
harness> client-destroy 1
harness> exit
```

**示例：**

```powershell
cd E:\Desktop\Software_qa
.\scripts\orchestrator.ps1

harness> client-create
harness> status
harness> client-destroy 1
harness> exit
```

`client-create` / `client-destroy` 执行后会自动再打印一次 `status` 表。退出 REPL 前请先 `client-destroy` 所有 Worker。

**两名客户端（REPL 扩展示例）：**

```powershell
cd <Software_qa>
.\scripts\orchestrator.ps1

harness> client-create
harness> client-create
harness> status
harness> client-destroy 2
harness> client-destroy 1
harness> exit
```

**示例：**

```powershell
cd E:\Desktop\Software_qa
.\scripts\orchestrator.ps1

harness> client-create
harness> client-create
harness> status
harness> client-destroy 2
harness> client-destroy 1
harness> exit
```

### 4.2 脚本模式（批量）

```powershell
cd <Software_qa>
.\scripts\orchestrator.ps1 -ScriptPath .\scenarios\smoke.harness
```

**示例：**

```powershell
cd E:\Desktop\Software_qa
.\scripts\orchestrator.ps1 -ScriptPath .\scenarios\smoke.harness
```

`scenarios/smoke.harness` 示例：

```text
# create → status → destroy
client-create
status
client-destroy 1
```

脚本内 `#` 开头为注释；空行忽略。命令与 REPL 相同。

### 4.3 REPL / 脚本命令

**生命周期（无 clientId）：**

| 命令 | 说明 |
|------|------|
| `client-create` | 启动 Worker 并 `register` 得 uid |
| `status` | 刷新并打印活跃客户端表 |
| `client-destroy <clientId>` | `shutdown` + 结束 Worker |
| `help` / `exit` / `quit` | 帮助 / 退出 REPL |

**按客户端（`<id>` 为 clientId）：**

| 命令 | 说明 |
|------|------|
| `login <id> --uid <uid>` | 指定 uid 登录 |
| `lobby-connect <id>` | 建立 8766 长连接 |
| `list-rooms <id>` | 刷新大厅列表 |
| `create-room <id> [--max N]` | 创建房间 → 写入 `$ROOM_ID_<id>` |
| `join-room <id> --room-id N` | 加入房间（可用 `$ROOM_ID_1`） |
| `leave-room <id>` | 离开房间 |
| `ready-on <id>` / `ready-off <id>` | 设置准备状态 |
| `shop-init <id>` / `shop-buy-first <id>` | 商店（可选） |
| `map-init <id>` | MAP_INIT（SHOP→MAP） |
| `map-select <id> --select-id N` | MAP_MOVE |
| `map-select-default <id>` | 选默认地图根节点 |
| `wait-all-ready <id>` | 等待 ALL_READY push |
| `wait-room-phase <id> [--phase shop\|map\|battle]` | 轮询直到 roomPhase 达到目标 |
| `wait-map-commit <id>` | 等待 MAP_SYNC commit |
| `battle-ready <id>` | PLAYER_READY + 等待 BATTLE_START |
| `battle-idle <id> [--timeout N]` | 周期性 POSITION_SYNC 直至 BATTLE_END |

### 4.4 预制脚本

| 脚本                                    | 说明                                 |
| --------------------------------------- | ------------------------------------ |
| `scenarios/smoke.harness`               | 单客户端 create → status → destroy   |
| `scenarios/two-player-map-exit.harness` | 两人：建房 → ready → 地图 → 先后离房 |
| `scenarios/two-player-battle.harness`   | 两人：完整流程至战斗结束             |

```powershell
cd <Software_qa>
.\scripts\orchestrator.ps1 -ScriptPath .\scenarios\<HarnessName>
```

**本机示例：**

```powershell
cd E:\Desktop\Software_qa
.\scripts\orchestrator.ps1 -ScriptPath .\scenarios\two-player-map-exit.harness
```

### 4.5 测试控制台参数

| 参数                | 默认        | 说明                                       |
| ------------------- | ----------- | ------------------------------------------ |
| `-ServerHost`       | `127.0.0.1` | 传给 Worker 的 `--host`                    |
| `-ScriptPath`       | （空）      | 非空时跑脚本并退出，不进入 REPL            |
| `-BaseIpcPort`      | `19000`     | Worker IPC 端口 = `BaseIpcPort + clientId` |
| `-BattleTimeoutSec` | `30`        | `battle-idle` 默认等待上限（秒）           |

除 `status` / `help` / `exit` 外，每条命令执行后会**自动**再打印一次 `status` 表。

### 4.6 脚本变量

动作成功后会自动注入变量，供后续行使用：

| 变量 | 来源 |
|------|------|
| `$ROOM_ID_<clientId>` / `$ROOM_ID` | `create-room` / `join-room` |
| `$UID_<clientId>` / `$UID` | `register` / `login` |
| `$SELECT_ID_<clientId>` / `$SELECT_ID` | `map-select` / `map-select-default` |

示例：`join-room 2 --room-id $ROOM_ID_1`

---

## 5. 运行冒烟测试（one-shot）

每次命令启动**新 Unity 进程**，执行完即退出；**无法**跨命令保持大厅长连接。适合 CI 一键回归，与第 4 节测试控制台**独立**，按需选用。

### 5.1 单人完整流程（game-flow）

```powershell
& "<Unity.exe>" -batchmode -nographics `
  -projectPath "<Software_qa>" `
  -executeMethod Harness.Cli.CliEntry.Main `
  --host 127.0.0.1 --cmd game-flow --max 1 --battle-timeout 30
```

**示例：**

```powershell
& $env:UNITY_EDITOR -batchmode -nographics `
  -projectPath E:\Desktop\Software_qa `
  -executeMethod Harness.Cli.CliEntry.Main `
  --host 127.0.0.1 --cmd game-flow --max 1 --battle-timeout 30
```

### 5.2 多人自动编排（full-run）

```powershell
& "<Unity.exe>" -batchmode -nographics `
  -projectPath "<Software_qa>" `
  -executeMethod Harness.Cli.CliEntry.Main `
  --host 127.0.0.1 --cmd full-run --players 3 --max 3 --battle-timeout 30
```

**示例：**

```powershell
& $env:UNITY_EDITOR -batchmode -nographics `
  -projectPath E:\Desktop\Software_qa `
  -executeMethod Harness.Cli.CliEntry.Main `
  --host 127.0.0.1 --cmd full-run --players 3 --max 3 --battle-timeout 30
```

### 5.3 多人手动并行（player-slot）

```powershell
$coord = "<Software_qa>\coord\manual_3p"
New-Item -ItemType Directory -Force -Path $coord | Out-Null

& "<Unity.exe>" -batchmode -nographics `
  -projectPath "<Software_qa>" `
  -executeMethod Harness.Cli.CliEntry.Main `
  --host 127.0.0.1 --cmd player-slot `
  --role host --slot 0 --players 3 --max 3 `
  --coord-dir $coord --battle-timeout 30
# 另开终端：--role guest --slot 1 / 2
```

**示例：**

```powershell
$coord = "E:\Desktop\Software_qa\coord\manual_3p"
New-Item -ItemType Directory -Force -Path $coord | Out-Null

& $env:UNITY_EDITOR -batchmode -nographics `
  -projectPath E:\Desktop\Software_qa `
  -executeMethod Harness.Cli.CliEntry.Main `
  --host 127.0.0.1 --cmd player-slot `
  --role host --slot 0 --players 3 --max 3 `
  --coord-dir $coord --battle-timeout 30
# 另开终端：--role guest --slot 1 / 2
```

### 5.4 one-shot 参数摘要

| 参数 | 默认 | 说明 |
|------|------|------|
| `--host` | `127.0.0.1` | 服务端地址 |
| `--cmd` | — | `register`、`game-flow`、`full-run`、`player-slot` 等 |
| `--battle-timeout` | `30` | 战斗等待上限（秒） |
| `--players` / `--max` | `2` / `4` | 多人编排 |
| `--coord-dir` | — | `player-slot` 协调目录 |

完整列表见 `Assets/Scripts/Cli/CommandParser.cs`。

---

## 6. 协议说明：Worker 与 IPC

测试控制台内部启动 Worker，一般无需手敲；以下为协议说明。

**Worker 命令行：**

```powershell
<Unity.exe> -batchmode -nographics -projectPath <Software_qa> `
  -executeMethod Harness.Cli.CliEntry.Main `
  --mode worker --client-id 1 --ipc-port 19001 --host 127.0.0.1
```

**示例：**

```powershell
& $env:UNITY_EDITOR -batchmode -nographics -projectPath E:\Desktop\Software_qa `
  -executeMethod Harness.Cli.CliEntry.Main `
  --mode worker --client-id 1 --ipc-port 19001 --host 127.0.0.1
```

**IPC 行协议：**

```text
请求： <action> [<json>]\n
成功： OK <json>\n
失败： ERR <message>\n
```

| IPC 动作 | 载荷 | 行为 |
|----------|------|------|
| `ping` | — | 健康检查 |
| `register` / `login` | `{"uid":"..."}` | 注册 / 登录 |
| `logout` / `shutdown` | — | 登出 / 安全退出 Worker |
| `status` | — | 状态快照 |
| `lobby-connect` | — | 8766 长连接 |
| `list-rooms` | — | 大厅列表 |
| `create-room` | `{"maxPeople":N}` | 创建房间 |
| `join-room` | `{"roomId":N}` | 加入房间 |
| `leave-room` | — | 离房 |
| `ready-on` / `ready-off` | — | SET_READY |
| `shop-init` / `shop-buy-first` | — | 商店 |
| `map-init` / `map-select` / `map-select-default` | `{"selectId":N}` | 地图 |
| `wait-all-ready` / `wait-room-phase` / `wait-map-commit` | 见 Worker | 同步等待 |
| `battle-ready` / `battle-idle` | `{"timeoutSeconds":N}` | 战斗 |

`status` 主要字段：`uid`、`phase`、`inRoom`、`roomId`、`source`（`server` = `GET_STATE_STATUS`）、`roomPhase`、`mapNodeId`、`battleTick`。

---

## 路径占位符说明

| 占位符 | 含义 |
|--------|------|
| `<CoordDir>` | `player-slot` 协调目录 |
| `<HarnessName>` | 预制脚本名称 |
| `<Software_qa>` | 本仓库根目录 |
| `<Unity.exe>` | Unity Editor 可执行文件 |
| `<WslServerRoot>` | WSL 内服务端仓库路径 |

---

## 注意事项

- 阶段顺序：**LOBBY → SHOP → MAP → BATTLE**；进地图靠 **MAP_INIT**（`Shop.Skip()` 无操作）。
- 登出前必须先离房（`shutdown` / `LogoutSafely` 已处理）。
- 测试控制台：每 Worker 一 uid，可跨 REPL/脚本步骤保持长连接。
- one-shot：进程结束即断连；多人完整流程用 `full-run` / `player-slot`。
