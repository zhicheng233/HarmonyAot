[← 返回首页](../../README.zh-CN.md) · **上手与集成指南** · [补丁编写与 API 参考](./user-guide.md) · [开发者与架构指南](./developer-guide.md) · [English](../en/getting-started.md)

# ⚡ 上手与集成指南

这篇指南会带你从零把 **HarmonyAot** 接到你的 Unity 项目里，写出第一个**同时兼容 Editor/桌面端与 IL2CPP（Android/iOS）**的补丁，并掌握自动织入与独立 CLI 工具的用法。

> [!TIP]
> 如果你已经跑通了第一个补丁，想直接查补丁语法、参数注入、Transpiler 或排错方案，可以直接跳转到 [补丁编写与 API 参考](./user-guide.md)。

---

## 📋 环境要求

在开始之前，请确认你的开发环境满足下面几项条件：

| 组件 | 要求 | 用途说明 |
| :--- | :--- | :--- |
| **Unity** | 支持 IL2CPP 的 Unity 版本（推荐 2022.3+ / Unity 6） | 运行 Editor 回调与 IL2CPP 打包管线 |
| **.NET 8 SDK** | 构建机安装 `dotnet` 8.0+ | 编译并运行外部织入工具 `HarmonyAot.Worker` |
| **`0Harmony.dll`** | Harmony 2.3.6.0（仅 Editor 与桌面端 Mono） | 供 `HarmonyAot.Runtime` 在支持 JIT 的平台直接加载补丁 |

> [!NOTE]
> 目标设备（如 Android / iOS 手机）**不需要**安装 .NET SDK，也不会打包 `0Harmony.dll` —— 所有 IL 改写都在构建机上提前完成，最终产物是纯静态 IL。

---

## 📦 安装步骤

按以下 5 步即可把 **HarmonyAot** 接入你的 Unity 项目：

### 1. 复制插件目录到 `Assets/Plugins/HarmonyAot/`

将完整的 `HarmonyAot` 目录复制到你的 Unity 项目的 `Assets/Plugins/HarmonyAot/` 下。

> [!IMPORTANT]
> 请务必**完整保留所有 `.asmdef` 与 `.meta` 文件**。`HarmonyAot.Runtime.asmdef` 通过 GUID 引用 `HarmonyAot.Annotations`，保留 `.meta` 文件可以确保平台过滤与程序集依赖开箱即用。

### 2. 添加 `0Harmony.dll`（Harmony 2.3.6.0）并配置平台

1. 将 **`0Harmony.dll`（Harmony 2.3.6.0）** 放入 `Assets/Plugins/`（例如 `Assets/Plugins/0Harmony.dll`）。
2. 在 Unity 的 **Project** 窗口中选中 `0Harmony.dll`，打开 **Plugin Inspector**：
   - 取消勾选 **Any Platform**。
   - **仅勾选 Editor 与桌面端平台**（`Editor`、`Standalone`：Windows / macOS / Linux）。
   - **禁用 Android 与 iOS**（确保不要勾选 Android / iOS），然后点击 **Apply**。

> [!TIP]
> 在 Android / iOS 下，`HarmonyAot.Annotations` 会自动提供 AOT 兼容的 `HarmonyLib` 门面；如果 `0Harmony.dll` 没有排除移动端，Unity 会报 `HarmonyLib` 类型重复定义错误。

### 3. 安装 .NET 8 SDK 并放置 `HarmonyAot.Worker`

1. 在构建机上安装 **.NET 8 SDK**，并在终端确认 `dotnet` 已加入 `PATH`：
   ```bash
   dotnet --version
   ```
2. 将独立的织入 Worker 项目放置在 `HarmonyAotBuildProcessor` 默认调用的精确路径下：
   ```text
   <UnityProjectRoot>/Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj
   ```
3. 在 `<UnityProjectRoot>` 目录执行以下命令，确认 Worker 可以正常编译：
   ```bash
   dotnet build Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj
   ```

### 4. 配置你的补丁 `.asmdef`

在存放补丁代码的程序集定义文件（例如 `MyGame.Patches.asmdef`）中配置引用：
- **所有平台**：引用 **`HarmonyAot.Annotations`**，确保 `[HarmonyPatch]`、`[HarmonyAotPatchAssembly]` 等特性在 Editor、桌面端与移动端均可用。
- **Editor / 桌面端**：引用 **`0Harmony.dll`**（或在 `0Harmony.dll` 的 Inspector 中保持 *Auto Referenced* 开启），让补丁在桌面端编译到真正的 `HarmonyLib`，在 Android / iOS 下自动无缝切换到 `HarmonyAot.Annotations` 门面。
- **自定义启动/控制代码（可选）**：如果你在 Editor / 桌面端需要手动调用 `HarmonyAotRuntime` 的安装或卸载 API，在该桌面端引导程序集中额外引用 **`HarmonyAot.Runtime`**。

### 5. 快速自检清单

完成上述步骤后，花一分钟确认以下三项：
- [ ] Unity 刷新并编译通过，Console 中**没有**缺少引用报错（包括 `HarmonyAot.Runtime` 能正常解析 `0Harmony.dll`）。
- [ ] 在 **Editor / 桌面端** 与 **Android / iOS** 构建目标之间切换时，**没有**出现重复的 `HarmonyLib` 类型冲突报错。
- [ ] `dotnet --version` 正常输出 `8.x`（或更高版本），且 `dotnet build Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj` 成功通过。

---

## 📁 目录与程序集结构

`Assets/Plugins/HarmonyAot` 下的四个程序集按职责和平台做了严格隔离，确保 `0Harmony.dll` 和 Cecil 织入代码不会泄漏到 AOT 播放器里：

| 程序集（`.asmdef`） | 生效平台 | 依赖项 | 职责说明 |
| :--- | :--- | :--- | :--- |
| **`HarmonyAot.Annotations`** | 全平台（Editor / Android / iOS / Windows / macOS / Linux） | 无（`noEngineReferences: true`） | 提供 `[HarmonyAotPatchAssembly]` 等 AOT 特性；在 Android/iOS（或定义了 `HARMONYAOT_STANDALONE_FACADE`）下自动编入 `HarmonyLib` 兼容门面与 `PlayerPatchRegistry` |
| **`HarmonyAot.Runtime`** | 仅 Editor 与桌面端（**排除** Android / iOS） | `HarmonyAot.Annotations`、`0Harmony.dll` | 在 Editor 与桌面端自动扫描并应用补丁（`HarmonyAotRuntime`） |
| **`HarmonyAot.Editor`** | 仅 Editor | `HarmonyAot.Runtime` | 接入 Unity IL2CPP 构建回调（`HarmonyAotBuildProcessor`）与 Play Mode / Domain Reload 清理（`HarmonyAotEditorLifecycle`） |
| **`HarmonyAot.CodeGen`** | 仅 Editor（Unity 内空编译） | `Unity.Cecil.dll`（`noEngineReferences: true`） | 核心 Cecil 织入引擎，所有源码受 `#if HARMONYAOT_WORKER` 保护，由外部 .NET 8 项目 `Tools/HarmonyAot.Worker` 引用并执行 |

---

## ✍️ 编写第一个双端兼容补丁

你可以直接参考插件自带的模板文件 `Assets/Plugins/HarmonyAot/Templates/HarmonyAotPatchTemplate.cs.txt` 来起手。

### 1. 标记补丁程序集

在补丁程序集的任意 `.cs` 文件顶部（通常是 `AssemblyInfo.cs` 或补丁文件开头），加上程序集级别的标记特性，声明一个全局唯一的补丁 ID：

```csharp
using HarmonyAot;
using HarmonyLib;

// 必须声明：告诉 Editor 运行时与构建期织入器，这个程序集包含需要扫描的补丁
[assembly: HarmonyAotPatchAssembly("com.example.mod")]
```

### 2. 编写补丁类

下面是一个可以直接复制修改的双端兼容补丁（与 `HarmonyAotPatchTemplate.cs.txt` 保持一致）：

```csharp
using HarmonyAot;
using HarmonyLib;

[assembly: HarmonyAotPatchAssembly("com.example.mod")]

namespace Example.Mod
{
	// 使用字符串定位目标类型与方法，避免强耦合或访问 internal 类型受限
	[HarmonyPatch("Game.Namespace.TargetType", "TargetMethod")]
	internal static class TargetMethodPatch
	{
		// 当目标方法存在重载时，用 [HarmonyAotTargetParameterTypes] 精确指定参数完整类型名
		[HarmonyPrefix]
		[HarmonyAotTargetParameterTypes("System.Int32")]
		private static bool Prefix(object __instance, ref int value, ref int __result)
		{
			// 修改入参示例：把传入的 value 翻倍
			value *= 2;
			// 返回 true 继续执行原方法；返回 false 则跳过原方法并直接返回 __result
			return true;
		}

		[HarmonyPostfix]
		private static void Postfix(ref int __result)
		{
			// 在原方法执行完毕后修正返回值
			__result += 1;
		}
	}
}
```

> [!WARNING]
> **不要在补丁类里手动调用 `Harmony.Patch()`、`Harmony.ReversePatch()` 或 `CreateReversePatcher()`！**
> 构建期织入器会直接报错拦截这些动态打补丁调用。所有补丁都应通过特性声明，交由两套后端（桌面端 `HarmonyAot.Runtime` / IL2CPP 构建期 Worker）分别处理。

---

## 🖥️ Unity Editor 与桌面端运行

在 Unity Editor 和桌面端 Mono 构建下，**无需任何手动初始化代码**，补丁会自动生效并在切换状态时自动清理：

1. **自动安装（`HarmonyAotRuntime`）**
   - 通过 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`，在场景加载前自动扫描当前 `AppDomain` 中所有带有 `[HarmonyAotPatchAssembly("id")]` 的程序集。
   - 同时订阅 `AppDomain.CurrentDomain.AssemblyLoad`，后续动态加载的补丁程序集也会自动应用。
   - 底层调用 `new Harmony(id).PatchAll(assembly)`，若中途抛异常会自动通过 `UnpatchAll(id)` 回滚。
   - 如果需要手动控制，也可以直接调用 `HarmonyAotRuntime.InstallAllMarkedAssemblies()`、`InstallMarkedAssembly(Assembly)` 或 `UninstallAllMarkedAssemblies()`。

2. **自动清理（`HarmonyAotEditorLifecycle`）**
   - 这是一个 `[InitializeOnLoad]` 内部监听器，专门解决 Unity Editor 里重复进出 Play Mode 导致的补丁残留或叠加问题。
   - 它会在以下时机自动调用 `HarmonyAotRuntime.UninstallAllMarkedAssemblies()`：
     - `AssemblyReloadEvents.beforeAssemblyReload`（脚本重新编译 / Domain Reload 前）
     - `EditorApplication.playModeStateChanged`（`ExitingEditMode` 与 `ExitingPlayMode`）
     - `EditorApplication.quitting`（关闭编辑器前）

> [!WARNING]
> **避免多个补丁程序集共用同一个 `HarmonyAotPatchAssembly` ID**：如果某个程序集在 Editor 安装失败触发回滚，`UnpatchAll(id)` 会一并卸载共享同一个 ID 的其他程序集的补丁。请为每个补丁程序集分配独立 ID。

---

## 📱 IL2CPP 打包自动织入

当你使用 **IL2CPP** 脚本后端打包时，`HarmonyAotBuildProcessor`（`callbackOrder = -975`）会自动接管，无需手动点击任何菜单。

### 自动触发时机与诊断报告

| 构建回调阶段 | 扫描/改写目录 | 输出的 JSON 诊断报告 | 说明 |
| :--- | :--- | :--- | :--- |
| `OnPreprocessBuild` | — | 创建 `Library/HarmonyAot/` 目录 | 打包前准备报告目录 |
| `OnPostBuildPlayerScriptDLLs` | `Library/Bee/PlayerScriptAssemblies` | `Library/HarmonyAot/player-script.json` | 玩家脚本程序集编译完成后立即织入 |
| `GenerateAdditionalLinkXmlFile`（`IUnityLinkerProcessor`） | `data.inputDirectory`（存在 DLL 时） | `Library/HarmonyAot/unity-linker.json` | 在 UnityLinker 裁剪前对最终输入目录兜底织入（返回 `null`，不额外注入 link.xml） |

每次触发都会在后台调用 `dotnet run --project Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj`（单次超时 10 分钟）。打包完成后，你可以打开 `Library/HarmonyAot/*.json` 查看每一条补丁的详细状态：
- `entries`：每条补丁的 `patchId`、`kind`、`source`、`target`、`status`（如 `applied` / `skipped`）、`matchCount`、`configuration`（`pre-registered` 或 `build-time-fixed`）与 `enabled`。
- `changedAssemblies`：实际被改写并写回磁盘的程序集列表。
- `warnings` / `errors`：所有告警与阻断打包的错误信息。

> [!NOTE]
> `HarmonyAot` 会在参与织入的程序集里写入一个配置指纹资源（`HarmonyAot.Build.Configuration.v1`）。如果同一份托管目录在相同参数下被再次扫描（例如经过两阶段回调），织入器会直接跳过并安全返回；若检测到配置参数漂移，则会立刻报错提示清理后重新构建，防止静默混入过时 IL。

### 构建期环境变量

如果你需要在打包时按分类过滤补丁、开启 `ReversePatch` 快照，或者允许某些补丁在运行时热开关，可以在启动 Unity 打包前设置以下环境变量：

| 环境变量 | 格式与示例 | 行为说明 |
| :--- | :--- | :--- |
| `HARMONYAOT_PATCH_CATEGORY` | 分类名，例如 `gameplay`；传 `@uncategorized` 表示仅织入未分类补丁 | 仅织入匹配 `[HarmonyPatchCategory("...")]` 的补丁；不设置则织入全部补丁 |
| `HARMONYAOT_REVERSE_SNAPSHOTS` | 分号分隔的补丁 ID，例如 `com.example.mod;com.example.ui` | 允许指定补丁的 `[HarmonyReversePatch(HarmonyReversePatchType.Snapshot)]` 捕获先前已注册 Transpiler 的快照状态 |
| `HARMONYAOT_SWITCHABLE_PATCHES` | 分号分隔的补丁 ID，例如 `com.example.mod;com.example.debug` | 为指定补丁生成运行时开关桩代码，使其能在 IL2CPP 播放器中通过 `Harmony.Unpatch*` / `Patch*` 动态启停（未声明的补丁为编译期固定，运行时不可切换） |

---

## 🔧 独立 CLI 工具（`HarmonyAot.Worker`）

除了 Unity 自动打包，你也可以在 CI、自定义构建脚本或离线测试中直接调用 `HarmonyAot.Worker` 对任意托管 DLL 目录执行织入。

### 基本用法

```bash
dotnet run --project Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj -- \
  --managed path/to/Managed \
  --report path/to/weave-report.json \
  --patch path/to/MyPatches.dll \
  --search path/to/UnityManagedRefs \
  --switchable-patch com.example.mod
```

### 参数速查表

| 参数 | 必填 | 可重复 | 说明 |
| :--- | :---: | :---: | :--- |
| `--managed <directory>` | 是 | 否 | 目标托管程序集目录，所有位于该目录下的非只读 `.dll` 都可被改写 |
| `--report <json-path>` | 是 | 否 | 织入结果 JSON 报告的输出路径 |
| `--patch <Patch.dll>` | 否 | 是 | 指定外部补丁程序集。若它不在 `--managed` 目录下，Worker 会自动将其复制到 `--managed` 中（通过 SHA-256 校验，内容不同且程序集名一致时刷新，同名冲突不同程序集则报错） |
| `--search <directory>` | 否 | 是 | 额外的程序集解析搜索目录（例如引擎或系统引用目录） |
| `--reverse-snapshot <PatchId>` | 否 | 是 | 等效于 `HARMONYAOT_REVERSE_SNAPSHOTS`，启用指定补丁 ID 的 ReversePatch 快照 |
| `--switchable-patch <PatchId>` | 否 | 是 | 等效于 `HARMONYAOT_SWITCHABLE_PATCHES`，为指定补丁 ID 生成运行时开关 |
| `--category <name-or-empty>` | 否 | 否 | 等效于 `HARMONYAOT_PATCH_CATEGORY`，仅织入指定分类（传空字符串 `""` 仅织入未分类补丁） |

### 退出码说明

- **`0`**：织入成功（可能包含警告，详情见 JSON 报告或标准错误输出）。
- **`1`**：织入过程中产生错误（例如目标方法缺失、签名不匹配、违反 AOT 限制），已自动回滚未破坏原文件。
- **`2`**：命令行参数错误、补丁文件不存在或发生未捕获异常。

---

## ⚠️ 桌面端 IL2CPP 与非 Android 平台注意事项

目前插件开箱即用的默认配置主要面向 **Editor/桌面端 Mono** 与 **Android/iOS IL2CPP**。如果你需要打 **Windows / macOS / Linux 的桌面端 IL2CPP** 包，或者遇到 **iOS / 桌面端依赖解析失败**，请留意以下两点：

1. **桌面端 IL2CPP 的门面与 `0Harmony.dll` 冲突**
   - `HarmonyAot.Annotations` 中的 `HarmonyLib` 兼容门面默认只在 `#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE` 下编译。
   - 同时，`HarmonyAot.Runtime.asmdef` 默认勾选了桌面端平台并引用 `0Harmony.dll`。
   - 如果你要构建**桌面端 IL2CPP**，需要：
     1. 在 `Player Settings -> Scripting Define Symbols` 中添加 **`HARMONYAOT_STANDALONE_FACADE`**；
     2. 在桌面端 IL2CPP 构建中排除 `0Harmony.dll` 与 `HarmonyAot.Runtime`（避免运行时符号冲突与 JIT 依赖）。

2. **非 Android 平台的托管程序集搜索路径**
   - `HarmonyAotBuildProcessor` 默认只会自动追加 Android 的 IL2CPP 托管目录：
     `PlaybackEngines/AndroidPlayer/Variations/il2cpp/Managed`
   - 在 iOS 或桌面端 IL2CPP 打包时，如果 Cecil 报找不到引擎或 BCL 引用程序集，请确认 `data.inputDirectory` 已包含所需依赖，或在独立 CLI 模式中通过 `--search` 显式补充对应平台的 `Managed` 目录。

---

下一步：前往 [补丁编写与 API 参考](./user-guide.md) 深入学习五大补丁类型、参数注入速查表与常见问题排查！
