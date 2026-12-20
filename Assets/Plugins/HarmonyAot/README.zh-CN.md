<h1 align="center">HarmonyAot</h1>

<h4 align="center">沿用熟悉的 Harmony 2.x 注解写法 —— Editor 与桌面端实时运行，IL2CPP 构建期自动静态织入。</h4>

<p align="center">
  <a href="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml"><img src="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <img src="https://img.shields.io/badge/Harmony-2.3.6.0-blue" alt="Harmony 2.3.6.0" />
  <img src="https://img.shields.io/badge/Unity-IL2CPP%20%26%20Mono-black?logo=unity" alt="Unity IL2CPP & Mono" />
  <img src="https://img.shields.io/badge/.NET-8.0%20Worker-512BD4?logo=dotnet" alt=".NET 8 Worker" />
  <a href="https://github.com/zhicheng233/HarmonyAot/blob/main/LICENSE"><img src="https://img.shields.io/badge/License-MITNC--1.0-red.svg" alt="License: MITNC-1.0" /></a>
</p>

<p align="center">
  <a href="README.md">English</a> | <strong>简体中文</strong>
</p>

---

## 💡 为什么做这个项目？（解决什么痛点）

这个项目最初源于我自己做 **Unity 游戏移植与平台适配** 时攒出来的自用工具。

做 Unity 移植时，一个非常现实的痛点是：**如果直接修改原游戏导出后的源码来做适配，每当原游戏发布新版本更新，你就得重新 diff、把所有改动再手工改一遍** —— 不仅枯燥耗时，还极容易漏改或改错。

- **在桌面端 / Editor（Mono）上**，[Harmony 2.x](https://github.com/pardeike/Harmony) 已经很优雅地解决了这个问题：把所有适配逻辑写进解耦的补丁类里，不动原游戏源码；原游戏更新后，大部分补丁几乎不用改就能继续跑。
- **但一到移动端 / IL2CPP（AOT）上**，运行时没有 JIT，也无法用 `Reflection.Emit` 动态打 Hook，`0Harmony.dll` 直接跑不起来 —— 大家往往只能回头继续硬改源码，或者维护两套完全不同的适配代码。

**HarmonyAot 就是为了填平这道鸿沟而生的**：只写一套解耦的 Harmony 2.x 补丁代码，Editor / 桌面端照常走 `0Harmony.dll` 实时调试，打 IL2CPP 包时在构建期通过 `Mono.Cecil` 自动静态织入进目标 DLL。原游戏更新时只需替换新版工程，无需再一遍遍手工魔改源码，就能快速完成新一轮移植适配。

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

## 🧩 Harmony 2.x 语法支持度对比

> **图例：** `✅ 完整支持` Editor/桌面端与 IL2CPP AOT 均可用 · `⚠️ 部分支持` 可用但有打包期/AOT 注意事项 · `❌ 不支持` IL2CPP 架构限制，无法使用

### 补丁角色

| 语法 / 能力 | AOT 支持度 | 测试覆盖 | 说明与注意事项 |
| :--- | :---: | :---: | :--- |
| `[HarmonyPrefix]` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | 原方法执行前跑；返回 `false` 就能直接拦掉原方法，也支持 `ref` 改参数和优先级排序。给构造函数加 Prefix 时，会在 `base`/`this` 初始化之后跑。 |
| `[HarmonyPostfix]` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | 原方法执行后跑，可以直接拿返回值改完再传出去，支持多个 Postfix 串联和优先级排序。 |
| `[HarmonyFinalizer]` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | 兜底捕获异常，可以把异常改掉或者直接吞掉；也能和同一个补丁类里的 Prefix 共享 `__state`。 |
| `[HarmonyTranspiler]` | ⚠️ 部分支持 | ✅ 0Harmony ↔ AOT 对比 | 固定 Transpiler 在纯托管构建宿主按顺序执行。可切换目标仅生成开/关两份：最多一个可切换 Transpiler，不支持泛型目标或构造函数，也不能与可切换 Prefix/Postfix/Finalizer 混用。 |
| `[HarmonyReversePatch]` | ⚠️ 部分支持 | ✅ 0Harmony ↔ AOT 对比 | 非泛型目标支持普通可写 `ref` 返回和值返回；保留 `Original`、显式配置的 `Snapshot` 与局部 Transpiler 的冻结边界。不支持泛型目标、指针、只读或带修饰的引用返回。 |

### 目标定位与 `MethodType`

| 语法 / 能力 | AOT 支持度 | 测试覆盖 | 说明与注意事项 |
| :--- | :---: | :---: | :--- |
| `[HarmonyPatch]`（`Normal`、`Getter`、`Constructor`） | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比（`Normal`）<br>✅ CodeGen 冒烟（`Getter`、`Constructor`） | 普通方法、属性 Getter、构造函数都支持。注意：实例构造函数里只能有一次直接的 `base`/`this` 调用，且中间不能有跳转或 `try/catch` 跨过去。 |
| `[HarmonyPatch]`（`Setter`、`StaticConstructor`、`Enumerator`、`Async`） | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | 属性 Setter、静态构造函数、协程（`IEnumerator`）和 `async` 方法均已完整支持，并与真实 `0Harmony.dll` 完成端到端行为对比测试。 |
| `[HarmonyPatchAll]` | ✅ 完整支持 | ✅ CodeGen 冒烟 | 一口气给目标类里的所有方法都打上补丁；不能和单独目标写法、`[HarmonyAotTargetParameterTypes]` 或 `TargetMethod(s)` 混用。 |
| `[HarmonyTargetMethod]` / `[HarmonyTargetMethods]` | ⚠️ 部分支持 | ✅ CodeGen 冒烟 | 无参静态 provider 在纯托管构建宿主返回 `MethodBase` 或其序列；不能读取运行中游戏状态，且拒绝已构造的泛型方法或声明类型。 |
| `[HarmonyDelegate]` | ⚠️ 部分支持 | ✅ 0Harmony ↔ AOT 对比 | 可访问、非泛型、签名唯一且接收者可绑定时支持 Call/VirtualCall 与参数变体；跨程序集非公开访问、结构体实例及签名适配受限，不等同于运行时 `MethodDelegate`。 |
| `ArgumentType[]`（`Ref` / `Out` / `Pointer`） | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比（`Ref`/`Out`） | 目标方法有同名重载时，按 `ref` / `out` / 指针区分到底补丁哪一个。 |
| 开放泛型 vs. 封闭泛型目标 | ⚠️ 部分支持 | ✅ CodeGen 冒烟（开放泛型） | 普通补丁可织入泛型定义，影响其各实例；不支持只选择某个闭合实例。ReversePatch 另有泛型限制。 |

### 参数注入

| 语法 / 能力 | AOT 支持度 | 测试覆盖 | 说明与注意事项 |
| :--- | :---: | :---: | :--- |
| `__instance` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | 拿到当前对象（`this`）。静态方法上要写成 `object`（值为 `null`）；实例方法支持父类/接口类型，或者用精确类型的 `ref`。 |
| `__result` / `__resultRef` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | 读取或修改返回值。支持普通值、`ref`/`out`、`ref object`，遇到按 `ref` 返回的方法也能用 `ref RefResult<T>`。 |
| `__state` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | 在 Prefix 和同一个补丁类里的 Postfix / Finalizer 之间传临时数据；Prefix 里要声明成 `ref` 或 `out`。 |
| `__args`、`__runOriginal`、`__exception` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | `__args` 以 `object[]` 拿全部实参；`__runOriginal`（`bool`）告诉你原方法有没有真的跑；`__exception` 在 Finalizer 里拿或改异常（值传或精确 `ref Exception`）。 |
| `__originalMethod` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | 拿到被补丁的原方法信息，参数类型可写 `MethodBase`、`MethodInfo`（非构造函数）或 `object`。 |
| `___field` / `___<index>` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比（`___<index>`）<br>✅ CodeGen 冒烟（`___field`） | 直接读写目标对象里的私有字段（连基类字段也能找），可按字段名或序号绑定，字段类型必须完全一致。 |
| 位置参数 `__0..__N` 与 `[HarmonyArgument]` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比（`__0..__N`）<br>✅ CodeGen 冒烟（`[HarmonyArgument]`） | 按第 0、1、2… 个参数的位置绑定，也可以用 `[HarmonyArgument]` 把参数重新映射到你想叫的名字。 |

### 排序、生命周期与过滤

| 语法 / 能力 | AOT 支持度 | 测试覆盖 | 说明与注意事项 |
| :--- | :---: | :---: | :--- |
| `[HarmonyPriority]`、`[HarmonyBefore]`、`[HarmonyAfter]` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比（`Priority`）<br>✅ CodeGen 冒烟（`Before`/`After`） | 控制多个补丁谁先跑谁后跑：优先级高的先跑，再按前后依赖排；真不小心写成循环依赖了，会报个警告并按固定规则拆开。 |
| `[HarmonyPrepare]` / `[HarmonyCleanup]` | ⚠️ 部分支持 | ✅ CodeGen 冒烟 | 构建期钩子可接收 `MethodBase`、owner 对应的 `Harmony`，Cleanup 还可接收 `Exception`；纯托管宿主无法复现 Player 安装时场景、对象或设备状态。 |
| `[HarmonyPatchCategory]` | ✅ 完整支持 | ✅ CodeGen 冒烟 | 给补丁贴分类标签，打包时通过 `HARMONYAOT_PATCH_CATEGORY`（或 `--category`）决定只打哪几类。 |
| `[HarmonyDebug]` | ⚠️ 部分支持 | ✅ 0Harmony ↔ AOT 对比 | 保留注解与 debug 元数据供构建诊断，但不等同于复现 Harmony 运行时安装和生成 IL 的日志。 |

### 运行时与辅助 API

| 语法 / 能力 | AOT 支持度 | 测试覆盖 | 说明与注意事项 |
| :--- | :---: | :---: | :--- |
| 运行时开关（`PlayerPatchRegistry` / `Patch` / `Unpatch`） | ⚠️ 部分支持 | ✅ CodeGen 冒烟 | 只有已织入、登记且标为可切换的补丁能启停；固定补丁无法禁用，登记本身不会生成新方法体。 |
| `AccessTools.*FieldRefAccess` | ⚠️ 部分支持 | ✅ 0Harmony ↔ AOT 对比 | 九种可静态解析的形式生成真实字段地址，支持符合条件的继承字段；字段类型须精确匹配，声明须可访问、非泛型且可写。已扫描但无法安全重写的调用在构建时报错；只有实际进入未重写门面存根才在运行时抛异常。详见[用户手册](docs/zh-CN/user-guide.md)。 |
| `Traverse` / `Traverse<T>` | ✅ 保留元数据时支持 | ✅ 0Harmony ↔ AOT 对比 | 保留目标成员与反射元数据时，公开遍历 API 对齐已观察到的 Harmony 行为。 |
| `AccessTools` / `FastAccess` / `MethodInvoker` | ⚠️ 部分支持 | ✅ 0Harmony ↔ AOT 对比 | 普通查询需逐方法判断；`FastAccess` 对静态字段、虚/索引属性和结构体 setter 有限制；`MethodInvoker` 限制引用/指针返回和结构体接收者；`MethodDelegate` 限制虚方法的非虚调用及 `delegateArgs`。 |
| `CodeMatcher` / `Code` / `Transpilers` | ✅ 完整支持 | ✅ 0Harmony ↔ AOT 对比 | 构建期 Transpiler 工具箱包括 `CodeInstruction`、`CodeMatcher`、`Code` 和 `Transpilers.MethodReplacer`。 |
| 动态 `Harmony.Patch()` / `CreateReversePatcher()` / `ReversePatch()` | ❌ 不支持 | ✅ CodeGen 冒烟（构建拦截） | 标记补丁程序集内的直接调用会被扫描并拒绝；即使间接调用漏过扫描，也不表示支持。请使用特性声明。 |

### HarmonyAot 专属扩展

| 语法 / 能力 | AOT 支持度 | 测试覆盖 | 说明与注意事项 |
| :--- | :---: | :---: | :--- |
| `[HarmonyAotReplaceCall]` | ✅ 完整支持 | ✅ CodeGen 冒烟 | 把指定范围内所有对某个方法的调用，直接替换成你的方法。 |
| `[HarmonyAotReplaceFieldStore]` | ✅ 完整支持 | ✅ CodeGen 冒烟 | 把指定范围内所有给某个字段赋值的操作，直接替换成你的逻辑。 |
| `[HarmonyAotOptional]` | ✅ 完整支持 | ✅ CodeGen 冒烟 | 给多版本兼容用：目标方法找不到或解析失败时，只报警告并跳过，不会把整个打包直接搞挂。 |
| `[HarmonyAotTargetParameterTypes]` | ✅ 完整支持 | ✅ CodeGen 冒烟 | 目标方法有好几个同名重载时，直接把完整参数类型列出来，精确告诉工具你要补丁哪一个。 |

> [!TIP]
> 想在打包时按分类挑补丁、开 ReversePatch 快照，或者指定哪些补丁支持运行时开关？可以通过三个环境变量（或 `HarmonyAot.Worker` 同名 CLI 参数）控制：`HARMONYAOT_PATCH_CATEGORY`（`--category`）、`HARMONYAOT_REVERSE_SNAPSHOTS`（`--reverse-snapshot`）和 `HARMONYAOT_SWITCHABLE_PATCHES`（`--switchable-patch`）。详细用法见 [用户手册](docs/zh-CN/user-guide.md)。

---

## 🧪 最新 CI 测试结果

[![CI](https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml/badge.svg)](https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml) — 前往 [GitHub Actions](https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml) 查看实时运行记录（运行环境：`windows-latest`，.NET 8.0 + .NET Framework 4.8）。

| 检查项 | 验证范围 | 结果 |
| :--- | :--- | :---: |
| **Worker 构建**（`dotnet build Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj`） | 把独立的 `.NET 8` 打包期织入工具（基于 `Mono.Cecil 0.11.6`）编译通过。 | See CI |
| **CodeGen 冒烟测试**（`Tests/HarmonyAot.CodeGen.Smoke`） | 实测打包期织入（**100** 个补丁生效 / **2** 个跳过）、重复跑不出错、清理多余标记、出错自动回滚、运行时开关、`[HarmonyBefore]`/`[HarmonyAfter]` 排序以及违规写法/多角色拦截。 | See CI |
| **Runtime 冒烟测试**（`Tests/HarmonyAot.Runtime.Smoke`） | 用真实的 `0Harmony.dll 2.3.6.0` 跑一遍完整流程：安装补丁、执行验证、卸载清理、重新安装。 | See CI |
| **行为一致性对比**（`Tests/HarmonyAot.Compatibility/Compare.ps1`） | 同一套补丁分别跑在真实 `0Harmony.dll` 和 HarmonyAot 静态织入下，逐个对比结果 —— **91 / 91** 用例一模一样（**0** 差异）。 | See CI |

> [!NOTE]
> **测试覆盖总览：** 所有日常补丁角色、`MethodType` 目标（`Normal`、`Setter`、`StaticConstructor`、`Enumerator`、`Async`）、`[HarmonyDelegate]`、`ArgumentType[]`（`Ref`/`Out`）、参数注入（含 `__originalMethod`）、`[HarmonyDebug]`、Transpiler、ReversePatch 以及 `AccessTools` / `Traverse` / `FastAccess` / `MethodInvoker` 辅助方法，均已与真实 `0Harmony.dll` 完成 1:1 行为对比（**91/91** 零差异）。`Prepare`/`Cleanup`、`[HarmonyBefore]`/`[HarmonyAfter]`、分类过滤、运行时开关、开放泛型和 HarmonyAot 专属扩展均在 `CodeGen.Smoke` 中完成端到端自动化验证。

> 以上仅为托管夹具结果，不代表所有 API 完全等价。本次未验证 Unity Editor、UnityLinker、IL2CPP 或 Android/iOS 设备；夹具的元数据剥除不是 UnityLinker。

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
> **A：** 已扫描但无法安全重写的调用会在构建时报出具体诊断；运行时异常表示实际进入了未重写的门面存根。请使用[用户手册](docs/zh-CN/user-guide.md)中的字面量形式；符合类型身份、可访问和可写条件的继承字段也受支持。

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

HarmonyAot 采用 [**MIT + NO CLAUDE 许可证（MITNC-1.0）**](https://github.com/zhicheng233/HarmonyAot/blob/main/LICENSE)（`LicenseRef-MITNC-1.0`，源自 [the-shop/mitnc](https://github.com/the-shop/mitnc)）。

除被排除方外，所有人均享有标准 **MIT 协议**的全部权利（包括使用、修改、分发及**商业用途**）；**唯一例外**是明确排除 Anthropic, PBC、其关联方及其模型/产品/爬虫（包括 Claude、Claude Code、ClaudeBot 等），不向其授予任何使用、抓取、训练或评估许可。

*HarmonyAot 为 [Harmony 2.x](https://github.com/pardeike/Harmony) API 提供构建期 AOT 兼容层（Harmony 本身由 Andreas Pardeike 基于 MIT 协议开源）。*
