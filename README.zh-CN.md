<h1 align="center">HarmonyAot</h1>

<h4 align="center">沿用熟悉的 Harmony 2.x 注解写法 —— Editor 与桌面端实时运行，IL2CPP 构建期自动静态织入。</h4>

<p align="center">
  <a href="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml"><img src="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <img src="https://img.shields.io/badge/Harmony-2.3.6.0-blue" alt="Harmony 2.3.6.0" />
  <img src="https://img.shields.io/badge/Unity-IL2CPP%20%26%20Mono-black?logo=unity" alt="Unity IL2CPP & Mono" />
  <img src="https://img.shields.io/badge/.NET-8.0%20Worker-512BD4?logo=dotnet" alt=".NET 8 Worker" />
  <img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="License: MIT" />
</p>

<p align="center">
  <a href="README.md">English</a> | <strong>简体中文</strong>
</p>

---

## ✨ 特性

- **在 IL2CPP 上继续写熟悉的 Harmony 2.x 注解** —— 支持 `[HarmonyPatch]`、Prefix、Postfix、Transpiler、Finalizer 与 ReversePatch。HarmonyAot 在构建期使用 `Mono.Cecil` 将补丁直接织入为静态 IL，最终包体**完全不依赖运行时 JIT 或 `Reflection.Emit`**。
- **一套代码同时覆盖 Editor、桌面端与移动端** —— 在 Unity Editor 和桌面端通过内置 `0Harmony.dll` 实时调试，打包 Android / iOS IL2CPP 时自动走静态织入管线，无需维护两套补丁代码。
- **默认严格校验，构建期快速定位问题** —— 目标缺失、重载歧义或签名不匹配都会在构建期直接报错，并输出结构化 JSON 报告（`Library/HarmonyAot/*.json`）；确需兼容多版本的补丁可使用 `[HarmonyAotOptional]` 显式降级为警告。
- **确定性 AOT 扩展与按需运行时开关** —— 补齐标准 Harmony 无法覆盖的场景：支持全局调用点替换（`[HarmonyAotReplaceCall]`）、字段写入替换（`[HarmonyAotReplaceFieldStore]`）、编译期零反射 `AccessTools.*FieldRefAccess` 重写，以及对预注册补丁的无锁运行时开关。
- **独立 CLI，支持直接修补已编译的 Unity 游戏** —— 即使没有 Unity 工程源码，也能直接用 `.NET 8` Worker 对复制出来的 `Managed/` 目录与外部 Patch DLL 执行静态织入。

---

## 📦 安装指南

1. **复制插件到 Unity 工程**
   将 `HarmonyAot` 目录放入 Unity 工程的 `Assets/Plugins/HarmonyAot/` 下，并保留所有 `.asmdef` 与 `.meta` 文件。
2. **配置 `0Harmony.dll`（Editor 与桌面端）**
   确保工程中包含 `0Harmony.dll`（Harmony **2.3.6.0**），并在插件平台设置中仅勾选 **Editor 与桌面端**（`Editor`、`WindowsStandalone32/64`、`OSXStandalone`、`LinuxStandalone64`），**取消勾选 Android / iOS** —— 与 `HarmonyAot.Runtime.asmdef` 保持一致。
3. **部署构建期 IL 织入器（IL2CPP / 移动端构建）**
   将 `Tools/HarmonyAot.Worker/` 放置到 `<UnityProjectRoot>/Tools/HarmonyAot.Worker/`，并在构建机安装 **.NET 8 SDK**（可通过 `dotnet --version` 验证），以便 `HarmonyAotBuildProcessor` 在 IL2CPP 构建期间自动调用织入器。
4. **在补丁 `.asmdef` 中添加引用**
   在你的补丁程序集 `.asmdef` 中引用 **`HarmonyAot.Annotations`**（如果在 Editor / 桌面端直接调用 `HarmonyAotRuntime`，一并引用 **`HarmonyAot.Runtime`**）。

> [!TIP]
> 详细的分平台插件配置与 `.asmdef` 示例请参阅 [快速入门指南](docs/zh-CN/getting-started.md)。

---

## ⚡ 快速开始

### 1. 编写第一个补丁

在程序集上标记 `[assembly: HarmonyAotPatchAssembly("...")]`，并用标准 Harmony 注解编写补丁（**不要**手动调用 `Harmony.Patch()`）：

```csharp
using HarmonyAot;
using HarmonyLib;

// 1. 注册当前程序集与唯一补丁 ID，让桌面运行时和构建期织入器都能自动发现它
[assembly: HarmonyAotPatchAssembly("com.example.my-mod")]

namespace Example.Mod
{
    // 2. 使用字符串指定目标类型，避免对 Assembly-CSharp 产生硬编译引用
    //    （嵌套类支持 Outer+Inner 或 Outer/Inner 写法）
    [HarmonyPatch("Game.Namespace.TargetType", "Calculate")]
    internal static class CalculatePatch
    {
        // 3. 目标方法存在重载时，显式列出完整参数类型名以消除歧义
        [HarmonyPrefix]
        [HarmonyAotTargetParameterTypes("System.Int32")]
        private static bool Prefix(ref int value, ref int __result)
        {
            if (value >= 0)
                return true; // 继续执行原方法

            __result = 0;    // 覆盖返回值
            return false;    // 跳过原方法执行
        }

        // 4. Postfix 在原方法（或被跳过的 Prefix）之后执行，可修改 __result
        [HarmonyPostfix]
        private static void Postfix(ref int __result)
        {
            __result += 1;
        }
    }
}
```

### 2. 在 Editor 中运行或构建 IL2CPP

- **Unity Editor 与桌面端**：直接点击 **Play**（或构建桌面端）。`HarmonyAot.Runtime` 会自动扫描所有标记了 `[HarmonyAotPatchAssembly]` 的程序集并通过 `0Harmony.dll` 安装；`HarmonyAot.Editor` 会在进入/退出 Play Mode 与 Domain Reload 前自动清理，避免重复挂载。
- **Android / iOS IL2CPP**：正常执行 Unity 构建即可。`HarmonyAotBuildProcessor` 会在脚本编译完成后、UnityLinker / IL2CPP 之前自动调用 `Tools/HarmonyAot.Worker`，并将织入报告输出到 `Library/HarmonyAot/player-script.json` 与 `Library/HarmonyAot/unity-linker.json`。

### 3. 可选：使用独立 CLI 修补已编译的 Unity 游戏

你也可以直接对任意已编译 Unity 游戏的 `Managed/` 目录运行独立命令行工具：

```powershell
dotnet run --project Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj -- `
  --managed C:\Games\Example\Game_Data\Managed `
  --patch C:\Mods\Example.Patches.dll `
  --report C:\Games\Example\harmony-aot-report.json
```

> [!WARNING]
> 请务必将 `--managed` 指向游戏 `Managed/` 目录的**副本**并提前做好备份。外部 `--patch` DLL 会被复制到 `--managed` 中（原始补丁文件不会被修改），随后工具会原子性地重写 `--managed` 内的目标程序集与补丁副本。

开始使用吧！

---

## 🏗️ 工作原理

HarmonyAot 通过统一的注解层（`HarmonyAot.Annotations`）对外暴露一致的写法，并按目标平台自动分发到对应后端：

```mermaid
flowchart LR
    Src["Patch C# 源码\nHarmony 注解"] --> Comp["Unity C# 编译器"]

    Comp -->|"Editor / 桌面端"| Rt["HarmonyAot.Runtime"]
    Rt --> Dyn["0Harmony.dll\n运行时 Hook"]

    Comp -->|"IL2CPP Player"| Dll["PlayerScript DLL 副本"]
    Dll --> Worker["HarmonyAot.Worker\n.NET 8 + Mono.Cecil"]
    Worker --> Linker["UnityLinker 与\n幂等复核阶段"]
    Linker --> Il2cpp["IL2CPP C++ 代码生成"]
    Il2cpp --> Player["原生 IL2CPP Player\n(Android / iOS)"]

    Worker --> R1["Library/HarmonyAot/\nplayer-script.json"]
    Linker --> R2["Library/HarmonyAot/\nunity-linker.json"]
```

| 对比项 | Editor / 桌面端 (Mono) | IL2CPP Player (Android / iOS) |
| :--- | :--- | :--- |
| **底层后端** | `HarmonyAot.Runtime` + 内置 `0Harmony.dll` | `HarmonyAot.Worker` 构建期 `Mono.Cecil` 织入 |
| **补丁生效时机** | 启动或进入 Play Mode 时动态安装 | 构建期静态写入 Player DLL，再交由 IL2CPP 编译 |
| **运行时 `Harmony.Patch()`** | `0Harmony.dll` 支持（共享代码请勿调用） | 构建期直接拦截报错（AOT 无运行时代码生成） |
| **`Prepare()` / `Transpiler`** | 在 Unity 运行时执行 | 在 `.NET 8` 构建宿主执行（仅限纯托管代码） |
| **运行时开关** | Harmony 原生支持任意开关 | 通过 `HARMONYAOT_SWITCHABLE_PATCHES` 预注册开关 |
| **诊断输出** | Unity Console / Harmony 日志 | 构建报错 + `Library/HarmonyAot/*.json` 报告 |

---

## 📚 完整文档

想了解完整的 API 参考、参数注入规则、CLI 参数说明或内部织入架构？请查阅对应文档：

| 文档 | 内容概览 |
| :--- | :--- |
| [**快速入门指南**](docs/zh-CN/getting-started.md) | 安装配置、`asmdef` 组织方式、跨平台工程设置、Editor Play Mode / Domain Reload 行为以及独立 CLI 完整操作步骤。 |
| [**用户手册**](docs/zh-CN/user-guide.md) | Harmony 2.x 语法支持清单、参数注入规则（`__instance`、`__result`、`___field`、`__state` 等）、Transpiler、ReversePatch、AOT 扩展、运行时开关与环境变量。 |
| [**开发者指南**](docs/zh-CN/developer-guide.md) | 端到端 Cecil 织入管线、`MethodWeaver` / `TranspilerWeaver` / `AccessorGenerator` 实现原理、幂等配置印记、扩展点与验证测试套件。 |

---

## 🧩 能力速览

| 能力 | 状态 | 说明 |
| :--- | :--- | :--- |
| **Prefix / Postfix**（`[HarmonyPrefix]`、`[HarmonyPostfix]`） | 支持 | 完整参数注入（`__instance`、`__result`、`__resultRef`、`__args`、`__state`、`__runOriginal`、`__originalMethod`、`___field`、`__0..N`、`[HarmonyArgument]`）、`bool` 跳过原方法、透传修改返回值与 `ref` 回写。 |
| **Finalizer**（`[HarmonyFinalizer]`） | 支持 | 捕获、替换或吞掉 `__exception`；支持与同类中 Prefix 共享 `__state`。 |
| **Transpiler**（`[HarmonyTranspiler]`） | 支持 | 在构建期执行，支持 `CodeInstruction`、`CodeMatcher`、`Code`、局部变量声明、跳转标签与异常处理块。 |
| **ReversePatch**（`[HarmonyReversePatch]`） | 支持 | 支持 `Original`（原始未改写方法体）与通过 `HARMONYAOT_REVERSE_SNAPSHOTS` 显式指定的 `Snapshot`（包含快照点前的 Transpiler）；要求非泛型且非 by-ref / 指针返回值。 |
| **AOT 扩展**（`[HarmonyAotReplaceCall]`、`[HarmonyAotReplaceFieldStore]`） | 支持 | 确定性地在目标模块范围内替换匹配的调用点或 `stfld`/`stsfld` 字段写入。 |
| **运行时开关**（`PlayerPatchRegistry`） | 预注册支持 | 对 `HARMONYAOT_SWITCHABLE_PATCHES`（或 `--switchable-patch`）中声明的补丁 ID 提供无锁按调用快照开关；未声明的固定补丁不可在运行时关闭。 |
| **编译期字段访问器**（`AccessTools.*FieldRefAccess`） | 编译期重写 | 将两泛型参数 + 字符串字面量重载直接重写为静态 `ldflda`/`ldsflda` IL（零反射）。 |
| **生命周期与目标发现** | 支持 | `[HarmonyPrepare]`、`[HarmonyCleanup]`、`[HarmonyTargetMethod(s)]`、`[HarmonyPatchAll]`、`[HarmonyPriority]`、`[HarmonyBefore]`、`[HarmonyAfter]`、`[HarmonyPatchCategory]`。 |

> [!TIP]
> 构建期行为可通过三个环境变量（或 `HarmonyAot.Worker` 对应的 CLI 参数）控制：`HARMONYAOT_PATCH_CATEGORY`（`--category`）、`HARMONYAOT_REVERSE_SNAPSHOTS`（`--reverse-snapshot`）和 `HARMONYAOT_SWITCHABLE_PATCHES`（`--switchable-patch`）。完整用法见 [用户手册](docs/zh-CN/user-guide.md)。

---

## 🚩 常见问题

**Q：IL2CPP 构建失败，提示找不到目标方法或匹配到多个重载怎么办？**
> **A：** 先查看 `Library/HarmonyAot/player-script.json`（或 `unity-linker.json`）中的具体报错信息：
> - 方法存在重载时，使用 `[HarmonyAotTargetParameterTypes("System.Int32", ...)]` 显式指定参数类型。
> - 嵌套类请使用 `Outer+Inner` 或 `Outer/Inner` 格式。
> - 若某个目标确实只存在于特定游戏版本中，可在补丁类或方法上添加 `[HarmonyAotOptional]`，将目标缺失降级为警告。

**Q：为什么 `Prepare()`、`TargetMethod()` 或 `Transpiler` 报拒绝引用某些程序集的错误？**
> **A：** 这些钩子是在外部 `.NET 8` 构建宿主中执行的，而不是在 Unity Player 里运行。它们必须是 `static` 且**仅使用纯托管依赖**，任何对 `UnityEngine*`、`UnityEditor*`、`Assembly-CSharp`、`MelonLoader` 或 P/Invoke 的引用都会在构建期被拒绝。

**Q：给构造函数（`MethodType.Constructor`）加 `[HarmonyPrefix]` 时织入失败？**
> **A：** 实例构造函数的 Prefix 必须在 `base(...)` / `this(...)` 初始化调用**之后**执行，才能安全访问 `this`。目标构造函数必须且只能包含一次直接的 `base`/`this` `.ctor` 调用，并且不能有跳转分支或异常处理块跨越该边界。

**Q：为什么在 IL2CPP 上调用 `Harmony.Patch()` 或 `Unpatch()` 会报错？**
> **A：** IL2CPP 不允许运行时生成 IL 或动态安装 Hook，因此构建期会直接拦截 `Harmony.Patch`、`ReversePatch` 和 `CreateReversePatcher` 调用。如需在运行时动态启停补丁，请在构建时通过 `HARMONYAOT_SWITCHABLE_PATCHES`（或 `--switchable-patch`）预注册对应补丁 ID，再通过 `PlayerPatchRegistry` / 门面 `Harmony` API 切换。

**Q：在 IL2CPP 运行时调用 `AccessTools.FieldRefAccess` 抛出 `NotSupportedException`？**
> **A：** 在 AOT 平台上，`FieldRefAccess` / `StructFieldRefAccess` / `StaticFieldRefAccess` 依赖构建期静态重写。请确保使用的是两泛型参数重载、字段名直接传字符串字面量、目标声明类型为非泛型 `public` 类型，且目标字段类型为精确匹配的非 `readonly`、非 `const` 声明字段。

**Q：重复运行独立 CLI Worker 时提示配置不一致 / Drift 错误？**
> **A：** HarmonyAot 会在已织入的程序集中写入配置印记（`HarmonyAot.Build.Configuration.v1`）。输入与参数完全一致时重复运行会安全跳过；但如果修改了补丁程序集、分类或开关列表，请务必从干净的原始 `Managed/` 副本重新开始织入。

如果还有其他问题或遇到边界情况，欢迎附上 `Library/HarmonyAot/*.json` 报告提交 Issue！

---

## 🤝 贡献指南

欢迎提交 Issue、PR 或新的 Harmony 兼容性测试用例！开始开发前建议先阅读 [开发者指南](docs/zh-CN/developer-guide.md) 了解整体架构与验证命令。

1. **Fork** 本仓库。
2. **创建特性分支**（`git checkout -b feat/your-feature`）。
3. **提交改动**并写明清晰的提交信息（`git commit -m "Add support for ..."`）。
4. **推送分支**到你的 Fork（`git push origin feat/your-feature`）。
5. **发起 Pull Request**，说明改动内容及已执行的验证测试。

---

## 📘 许可证

HarmonyAot 遵循 [Harmony](https://github.com/pardeike/Harmony) 的 [**MIT License**](LICENSE)。
