[🏠 README](../../README.zh-CN.md) · [⚡ 快速开始](getting-started.md) · [📖 用户指南](user-guide.md) · **🛠️ 开发者指南** | [English](../en/developer-guide.md)

# 🛠️ HarmonyAot 开发者指南

本文面向插件维护者与贡献者，深入介绍 HarmonyAot 的底层架构：从 Unity 构建钩子与 .NET 8 Cecil 编织进程，到各类补丁的 IL 生成细节、AOT 安全的运行时清单、扩展开发配方以及测试调试方法。

---

## 🏗️ 架构总览与模块地图

HarmonyAot 采用 **双后端架构**，让同一份补丁源码在 JIT 与 AOT 目标平台上以一致的行为运行：

- **Unity Editor 与桌面端（Mono / JIT）**：补丁程序集直接针对内置的真实 `0Harmony.dll` 编译。`HarmonyAotRuntime` 会在启动时扫描带 `[HarmonyAotPatchAssembly("id")]` 的程序集并调用 `Harmony.PatchAll(assembly)`。
- **IL2CPP 播放器（Android / iOS / 独立 AOT）**：补丁程序集针对 `Annotations/` 中零引擎依赖的 `HarmonyLib` 外观层编译。构建期间，`HarmonyAotBuildProcessor` 会拉起外部 **.NET 8 Worker**（`Tools/HarmonyAot.Worker`），在 IL2CPP 将托管程序集转译为 C++ 之前，使用 `Mono.Cecil` 完成静态 IL 编织。运行时完全不依赖 JIT 或 `Reflection.Emit`。

### 模块地图

| 模块 / 目录 | 程序集 / 工程 | 目标平台 | 职责 |
| :--- | :--- | :--- | :--- |
| `Assets/Plugins/HarmonyAot/Annotations/` | `HarmonyAot.Annotations.asmdef`（`noEngineReferences: true`） | Editor, Android, iOS, Desktop | 始终编译的 `HarmonyAot.*` 标记与重写特性；按条件编译的 `HarmonyLib` 2.x 外观层、`Traverse`、`FastAccess`、`AdvancedAccess`、IL 辅助类（`CodeMatcher`、`Code`）以及 `PlayerPatchRegistry`。 |
| `Assets/Plugins/HarmonyAot/Runtime/` | `HarmonyAot.Runtime.asmdef`（引用 `Annotations` + `0Harmony.dll`） | 仅 Editor 与 Desktop（排除 Android/iOS） | `HarmonyAotRuntime`（`[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`），在 JIT 后端自动安装并在异常时回滚标记程序集。 |
| `Assets/Plugins/HarmonyAot/Editor/` | `HarmonyAot.Editor.asmdef`（引用 `Runtime`） | 仅 Editor | `HarmonyAotBuildProcessor`（`IPreprocessBuildWithReport`、`IPostBuildPlayerScriptDLLs`、`IUnityLinkerProcessor`，`callbackOrder = -975`）与 `HarmonyAotEditorLifecycle`（Domain Reload / Play Mode 清理）。 |
| `Assets/Plugins/HarmonyAot/CodeGen/` | `HarmonyAot.CodeGen.asmdef`（`noEngineReferences: true`，`autoReferenced: false`） | Editor（Unity 内默认空编译，除非定义 `HARMONYAOT_WORKER`） | 全部 10 个构建期 IL 编织、反射隔离沙箱、生命周期、访问器重写与清单生成源文件，由 `Tools/HarmonyAot.Worker` 链接编译。 |
| `Assets/Plugins/HarmonyAot/Templates/` | *（文本模板）* | 无 | `HarmonyAotPatchTemplate.cs.txt` 双后端补丁起步模板。 |
| `Tools/HarmonyAot.Worker/` | `HarmonyAot.Worker.csproj`（`net8.0`，定义 `HARMONYAOT_WORKER`） | 构建宿主机（需 .NET 8 SDK） | CLI 入口（`Program.cs`），链接 `CodeGen/*.cs` 与 `Unity.Cecil.dll`，暂存 `--patch` DLL，调用 `HarmonyAotDirectoryWeaver.Weave()` 并输出 JSON 报告。 |
| `Tests/HarmonyAot.*` | `Compatibility`、`CodeGen.Smoke`、`Runtime.Smoke` | 宿主机（.NET 8 + PowerShell） | 与真实 `0Harmony.dll` 对比的行为一致性套件、CodeGen 端到端冒烟用例及 Runtime 启动冒烟测试。 |

### 程序集与后端依赖关系

```mermaid
flowchart LR
    subgraph UserMod["补丁程序集（用户代码）"]
        PatchCode["补丁类"]
    end

    subgraph UnityAsm["Unity 程序集"]
        Annotations["HarmonyAot.Annotations\n（常驻：HarmonyAot.*\n外观层：HarmonyLib.*）"]
        Runtime["HarmonyAot.Runtime\n（仅 Editor + Desktop）"]
        ZeroHarmony["0Harmony.dll\n（仅 Editor + Desktop）"]
        EditorAsm["HarmonyAot.Editor\n（BuildProcessor + Lifecycle）"]
    end

    subgraph BuildHost["外部 .NET 8 宿主机"]
        Worker["Tools/HarmonyAot.Worker\n（HARMONYAOT_WORKER）"]
        CodeGen["CodeGen/*.cs + Unity.Cecil"]
    end

    PatchCode --> Annotations
    PatchCode -. "Editor / Desktop" .-> ZeroHarmony
    Runtime --> Annotations
    Runtime --> ZeroHarmony
    EditorAsm --> Runtime
    EditorAsm -- "IL2CPP 构建\n（dotnet run）" --> Worker
    Worker --> CodeGen
```

### 双后端条件编译策略

HarmonyAot 通过两个预处理器宏精确隔离 JIT、AOT 外观层与构建期 Worker 的编译边界：

| 预处理器条件 | 作用范围 | 行为效果 |
| :--- | :--- | :--- |
| `#if UNITY_ANDROID \|\| UNITY_IOS \|\| HARMONYAOT_STANDALONE_FACADE` | `Annotations/`（`HarmonyAttributes.cs`、`HarmonyMetadata.cs`、`AdvancedAccess.cs`、`FastAccess.cs`、`Traverse.cs`、`ReflectionExtras.cs`、`HarmonyException.cs`、`Code.cs`、`PlayerPatchRegistry.cs`） | 在 AOT 目标上启用 `HarmonyLib` 2.x 兼容外观层与 `HarmonyAot.PlayerPatchRegistry`。在 Editor/Desktop 上该条件为假，`HarmonyLib` 由真实 `0Harmony.dll` 提供。 |
| `#if HARMONYAOT_WORKER` | `CodeGen/` 下的全部 10 个 `.cs` 文件 | 在 Unity Editor 编译时为空文件（避免 Unity/Mono API 冲突）；在 `Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj` 中定义 `HARMONYAOT_WORKER`，使其在 `net8.0` 下完整编译并获得 `AssemblyLoadContext` 与 `DynamicMethod` 能力。 |

> [!NOTE]
> `HarmonyAot.Annotations` 开启了 `noEngineReferences: true`。其内部的 `[Preserve]` 特性（`HarmonyAot.PreserveAttribute`）也是独立声明的——UnityLinker 会按简单类型名识别任意命名空间下的 `PreserveAttribute`，因此无需引入 `UnityEngine` 引用即可防止裁剪。

---

## ⚙️ 构建期 IL 编织管线

在 IL2CPP 构建流程中，`HarmonyAotBuildProcessor` 会在两个阶段调用 Worker：
1. **`OnPostBuildPlayerScriptDLLs`**：编织 `Library/Bee/PlayerScriptAssemblies`，输出报告至 `Library/HarmonyAot/player-script.json`。
2. **`GenerateAdditionalLinkXmlFile`（`IUnityLinkerProcessor`）**：若 `data.inputDirectory` 存在托管 DLL，则对其进行编织并输出至 `Library/HarmonyAot/unity-linker.json`（返回 `null`）。

两个入口最终都会调用 `HarmonyAotDirectoryWeaver.Weave(HarmonyAotWeaveOptions)`，按确定性的 **12 阶段管线** 执行：

```mermaid
flowchart TD
    S0["加载 AssemblyCatalog\n并校验 WeaveStamp"] --> S1["1. ScanPatchAssemblies\n（扫描特性、分类、优先级）"]
    S1 --> S2["2. RejectRuntimeHarmonyCalls\n（禁止运行时 Harmony.Patch / ReversePatch）"]
    S2 --> S3["3. PlanLifecycle\n（类级 Prepare、目标解析、MethodType 1-6）"]
    S3 --> S4["4. ConfigureSwitches\n（排序 SwitchablePatches -> SwitchIndex 0..N-1）"]
    S4 --> S5["5. ApplyReversePatches\n（优先对干净原始 IL 做快照）"]
    S5 --> S6["6. ApplyMethodPatches\n（目标级 Prepare -> 拓扑排序 -> Transpiler -> Prefix/Postfix/Finalizer -> Cleanup）"]
    S6 --> S7["7. ApplyCallReplacements 与\nApplyFieldStoreReplacements"]
    S7 --> S8["8. 最终类级 Cleanup 阶段"]
    S8 --> S9["9. PatchRegistryGenerator.Emit()\n（生成 AOT 安全的 ldtoken 清单）"]
    S9 --> S10["10. AccessorGenerator.Apply()\n（编译期重写 FieldRefAccess）"]
    S10 --> S11["11. StripPatchMetadata\n（剥离 Harmony* 特性及无用的 Annotations 引用）"]
    S11 --> S12["12. 写入 WeaveStamp 与\n两阶段原子 catalog.Commit()"]
```

### 12 阶段执行顺序详解

1. **`ScanPatchAssemblies`**：查找带有 `[HarmonyAotPatchAssembly(id)]` 的程序集；扫描 `[HarmonyPatch]`、`[HarmonyPatchAll]`、`[HarmonyAotReplaceCall]`、`[HarmonyAotReplaceFieldStore]`；按 `PatchCategory`（`[HarmonyPatchCategory]`）过滤；解析目标描述、`Priority`（默认 `400`）、`Before`/`After`、`[HarmonyAotOptional]` 以及辅助方法（`Prepare`、`Cleanup`、`TargetMethod`、`TargetMethods`）。
2. **`RejectRuntimeHarmonyCalls`**：扫描非外观层补丁代码，若发现直接调用 `Harmony.Patch`、`CreateReversePatcher` 或 `ReversePatch`，直接使构建失败。
3. **`PlanLifecycle`**：逐个补丁类执行类级 `Prepare(null)`，解析目标方法（含 `MethodType` 1–6：`Getter`、`Setter`、`.ctor`、`.cctor`、`Enumerator` `MoveNext`、`Async` `MoveNext`、`[HarmonyPatchAll]` 以及构建期 `TargetMethod`/`TargetMethods`），跳过或出错时触发类级 `Cleanup`。
4. **`ConfigureSwitches`**：对 `SwitchablePatches` 去重并按序数排序，分配 `SwitchIndex = 0..N-1`，同时定位 `HarmonyAot.PlayerPatchRegistry.Capture()`。
5. **`ApplyReversePatches`**：在普通补丁**之前**运行，确保反向补丁永远捕获到未被污染的原始 IL。
6. **`ApplyMethodPatches`**：按目标方法分组；执行目标级 `Prepare`；拓扑排序（`Priority` 降序、`RegistrationIndex` 升序、`Before`/`After` 约束，遇到环时发警告并打破约束）；若存在 `Cleanup` 则先克隆原始方法体用于回滚；先运行 `TranspilerVariantWeaver`（可切换）或 `TranspilerWeaver.Pipeline`，再运行 `MethodWeaver.WeaveConstructor` / `WeaveMethod`；执行目标级 `Cleanup`（可吞掉/替换异常并触发回滚）；将记录写入 `PatchRegistryGenerator`。
7. **`ApplyCallReplacements` 与 `ApplyFieldStoreReplacements`**：在指定作用域模块内全局重写匹配的 `call`/`callvirt` 与 `stfld`/`stsfld`（自动跳过 `__HarmonyAotReverseFrozen_*` 辅助方法）。
8. **最终类级 `Cleanup` 阶段**：在所有目标处理完毕后收尾调用剩余类级 `Cleanup`。
9. **`registry.Emit()`**：为所有已生效补丁生成运行时清单类型与程序集特性。
10. **`AccessorGenerator.Apply`**：在所有可写（非 `PatchOnly`）程序集中重写 `AccessTools.*FieldRefAccess` 调用。
11. **`StripPatchMetadata`**：启用时（默认开启），剥离非 `PatchOnly` 补丁程序集上的 `HarmonyLib.Harmony*` 与 `HarmonyAot.HarmonyAot*` 特性；若签名与 IL 中不再引用 `HarmonyAot.Annotations`，则一并移除该程序集引用（否则给出警告）。
12. **写入配置印记与 `catalog.Commit`**：向所有非 `PatchOnly` 参与程序集写入 `HarmonyAot.Build.Configuration.v1`，并以原子两阶段提交落盘。

### `AssemblyCatalog`：Cecil 内存读写与 PDB 处理

- **程序集发现与解析**：使用 `DefaultAssemblyResolver`，并注入 `ManagedDirectory`、`AdditionalSearchDirectories` 以及显式 `PatchAssemblies` 的父目录。加载 `ManagedDirectory` 顶层所有 `*.dll`（按序数排序，`PatchOnly = false`），以及位于 `ManagedDirectory` 之外的显式 `PatchAssemblies`（`PatchOnly = true`）。
- **内存加载**：通过 `AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = _resolver, InMemory = true, ReadSymbols = false })` 读入内存。遇到原生/非 CLI DLL（`BadImageFormatException`）静默跳过，其余读取异常记录警告。
- **符号与 PDB**：Cecil 读写均使用 `ReadSymbols = false` / `WriteSymbols = false`（不重写 PDB）。但当 `BuildTimeLoadContext` 加载程序集以执行构建期反射钩子时，会以 `FileShare.ReadWrite | FileShare.Delete` 同步读入同目录 `.pdb` 流，使 `Prepare`/`Cleanup`/`TargetMethod(s)`/`Transpiler` 的报错堆栈保留准确行号。
- **两阶段原子提交**：已修改的非 `PatchOnly` 程序集先写出为 `*.harmonyaot.<guid>.tmp`，再通过 `File.Replace(temp, path, backup)` 原子替换。任一文件失败时按逆序恢复全部 `.bak` 备份；成功后清理 `.bak`，失败后清理 `.tmp`。

### `BuildTimeLoadContext`：反射隔离沙箱

`BuildTimeLoadContext` 是一个可回收（collectible）的 `AssemblyLoadContext`，通过内存流加载程序集以避免锁定 `Library/Bee/PlayerScriptAssemblies` 中的文件。在调用任何构建期反射钩子（`Prepare`、`Cleanup`、`TargetMethod`、`TargetMethods`、`Transpiler`）前，`ValidatePureManaged` 与 `ValidateExecutionMethod` 会强制校验纯托管边界：

- 拒绝引用 `Assembly-CSharp`、`MelonLoader`、`UnityEngine*` 或 `UnityEditor*` 的程序集。
- 递归检查同程序集调用图，拒绝调用任何 `IsPInvokeImpl` 方法。

### 幂等性与配置印记（`HarmonyAot.Build.Configuration.v1`）

为防止 Unity 多轮构建钩子造成重复编织，HarmonyAot 会向每个非 `PatchOnly` 参与程序集（发生变更的程序集或 `[HarmonyAotPatchAssembly]` 程序集）写入私有嵌入资源 `HarmonyAot.Build.Configuration.v1`。

印记内容格式如下：

```text
<Base64(PatchCategory)>|<sorted SwitchablePatches>|<sorted ReverseSnapshots>|<StripPatchMetadata>
<sorted participant assembly FullNames>
```

再次执行编织时：
- 若**任意**已加载程序集带有该印记，则校验**所有**带印记程序集的资源字节与预期完全一致，且没有新引入未带印记的补丁程序集。
- **完全匹配**：直接无操作返回（`Success = true`）。
- **配置或输入漂移**：立刻报错终止（提示 `"rebuild from clean managed assemblies"`），避免产出陈旧或不一致的 IL。

---

## 🔬 编织器内部实现

### 1. `MethodWeaver`（Prefix、Postfix 与 Finalizer）

生成调用前，`PreparePatchVisibility` 会将补丁方法及其声明/外层嵌套类型提升为 `Public`/`NestedPublic`，确保目标程序集可直接发出跨程序集 `call` 指令。

#### 普通方法与实例构造函数的差异

- **普通方法（`WeaveMethod`）**：将原方法体迁移到私有辅助方法 `__HarmonyAotOriginal_<SanitizedName>_<FNV1aHash>`（重映射泛型参数、局部变量、跳转目标和异常处理块），再将目标方法体替换为包装器。
- **实例构造函数（`WeaveConstructor`）**：CLR 与 IL2CPP 要求对 `readonly` 字段的赋值必须留在构造函数体内，且 `this`/`base` `.ctor` 调用之前不能访问未初始化的 `this`。因此 `WeaveConstructor` 保留 `this`/`base` `.ctor` 调用及其之前的所有指令，校验**没有任何跳转或异常处理块跨越该初始化调用**，生成空标记方法 `__HarmonyAotOriginal_.ctor_<hash>_ctor_<hash>`，并在初始化之后的尾部原地编织（将内部 `ret` 改写为 `br postfixStart`）。

#### 包装器执行流

```mermaid
flowchart TD
    A["1. 捕获开关快照\n（若含可切换补丁，调用 PlayerPatchRegistry.Capture()）"] --> B["2. 初始化局部变量\n（__result、runOriginal=true、__state、__exception、__args）"]
    B --> C["3. 进入 try 块\n（存在 Finalizer 时）"]
    C --> D["4. 执行 Prefixes\n（带开关守卫；若 runOriginal==false 则跳过返回 bool 或含 ref/out/引用参数的后续 Prefix）"]
    D --> E{"runOriginal == true?"}
    E -- 是 --> F["5. 调用 __HarmonyAotOriginal_*\n（或执行 .ctor 尾部）"]
    E -- 否 --> G["6. 执行 Postfixes\n（先执行 void Postfix，再执行透传 Postfix）"]
    F --> G
    G --> H["7. 执行 Finalizers\n（正常路径执行后 leave finish；\ncatch Exception 内为每个 Finalizer 套独立 try/catch，\n异常未变更则 rethrow 保留堆栈）"]
    H --> I["8. 若 __exception 非空则抛出\n否则返回 __result（ref 返回带非空引用校验）"]
```

#### 参数注入绑定规则速查

| 特殊参数 / 约定 | 绑定规则与行为 |
| :--- | :--- |
| `__instance` | 静态目标仅允许 `object`（传 `null`）；实例目标允许 `object` 或目标声明类型的可赋值类型，`ref`/`out` 需精确匹配声明类型或 `object`（装箱/拆箱回写）。 |
| `__result` | `void` 目标禁止使用；按值传递允许可赋值类型，`ref`/`out` 需精确匹配返回类型或 `object`（支持装箱回写）。 |
| `__resultRef` | 必须为 `ref RefResult<T>`，且目标方法返回 `ref T`。 |
| `__args` | 仅支持按值传递 `object[]`；每次补丁调用后通过 `EmitWriteBackArgs` 将修改后的元素回写到目标参数。 |
| `__state` | 按补丁声明类共享。Prefix 必须声明为 `ref` 或 `out`；Postfix/Finalizer 消费时要求同补丁类中存在同类型 `__state` 的 Prefix。 |
| `__runOriginal` | 仅支持按值传递 `bool`。 |
| `__originalMethod` | 支持 `MethodBase`、`MethodInfo`（`.ctor` 上禁用）或 `object`（仅按值），通过 `ldtoken` + `MethodBase.GetMethodFromHandle` 加载。 |
| `__exception` | 仅 Finalizer 可用；`ref` 必须精确为 `ref System.Exception`，按值支持 `Exception` 或 `object`。 |
| `___fieldName` / `___<index>` | 按字段名（沿基类查找）或声明索引绑定（`ldfld`/`ldflda`/`ldsfld`/`ldsflda`）；类型必须精确匹配；静态目标禁止绑定实例字段。 |
| `__0`、`__1`... 与 `[HarmonyArgument]` | 按 0 基位置或重映射名绑定目标参数（参数级 `[HarmonyArgument]` 优先于方法/类级）；`ref`/`out` 需精确类型匹配。 |
| `[HarmonyDelegate]` | 对非泛型声明类型上的可访问方法直接生成 `ldftn`/`ldvirtftn` + `newobj` 委托构造。 |

> [!TIP]
> **事务式回滚**：当目标方法上的任意补丁类定义了 `Cleanup` 钩子时，`ApplyMethodPatches` 会预先克隆目标的原始 `MethodBody`。若编织过程抛出异常，`Cleanup` 会收到该异常；若 `Cleanup` 返回 `null` 抑制错误，目标方法体将被完整回滚至原始 IL。

---

### 2. `TranspilerWeaver` 与 `TranspilerVariantWeaver`

#### 构建期 Transpiler（`TranspilerWeaver`）

`TranspilerWeaver.Pipeline` 在构建期桥接 Cecil IL 与标准 Harmony 2.x Transpiler：
1. `ReflectionInstructionStream` 将 Cecil 指令、局部变量（通过虚拟 `DynamicMethod.GetILGenerator()` 分配）、跳转标签及异常块（`BeginExceptionBlock`、`BeginExceptFilterBlock`、`BeginCatchBlock`、`BeginFinallyBlock`、`BeginFaultBlock`、`EndExceptionBlock`）转换为 `HarmonyLib.CodeInstruction` 序列。
2. 在 `BuildTimeLoadContext` 中调用静态 Transpiler 方法。
3. 将返回的 `IEnumerable<CodeInstruction>` 写回 Cecil IL，自动把短跳转（`*.s`）展开为长跳转，重建异常表，执行 `ValidateMethodBody` 校验，并生成私有标记方法 `__HarmonyAotTranspiler_<FNV1aHash>`。

- **`CallClosure` 支持**：`Delegate` 操作数仅支持无状态的编译器生成嵌套显示类单例，会被降级为 `__HarmonyAotClosure_<token>` 桥接方法。
- **硬性限制**：不支持开放泛型类型、带空洞的异常块，以及在已发出局部变量之前存在未使用的 `DeclareLocal` 空洞。

#### 运行时可切换 Transpiler（`TranspilerVariantWeaver`）

由于 IL2CPP 无法在运行时重写指令，可切换 Transpiler（`SwitchIndex >= 0`）采用 **双变体代码生成**：
1. 将目标方法克隆为两个私有辅助方法：
   - `__HarmonyAotTranspilerVariant_<targetHash>_<idHash>_disabled`：仅编织其他**固定** Transpiler。
   - `__HarmonyAotTranspilerVariant_<targetHash>_<idHash>_enabled`：编织包括该可切换补丁在内的**全部** Transpiler。
2. 将目标方法体替换为轻量分发器：调用 `PlayerPatchRegistry.Capture()`，检查 `snapshot[SwitchIndex]`（数组为 `null` 或越界时默认启用），再分发到 `enabled` 或 `disabled` 辅助方法。

> [!WARNING]
> **可切换 Transpiler 约束**：每个目标最多允许 **1** 个可切换 Transpiler；不能与可切换的 Prefix/Postfix/Finalizer 共用同一目标；目标必须为**非构造函数**且**非泛型**（方法本身及所有外层类型均不能是泛型）。

---

### 3. `ReversePatchWeaver`

`ReversePatchWeaver.Apply` 在第 5 阶段（所有普通补丁之前）执行，确保捕获干净原始 IL：
1. 将未修改的目标方法体克隆为目标类型上的私有方法：`__HarmonyAotReverseFrozen_<hash>_Original`（`Original` 模式）或 `__HarmonyAotReverseFrozen_<hash>_Snapshot_<hash>`（当补丁 ID 列入 `ReverseSnapshots` 时）。
2. 在 `Snapshot` 模式下先应用先前注册的 Transpiler，随后应用可选的本地 Transpiler（名为 `<StubName>*` 且返回 `IEnumerable<CodeInstruction>`）。
3. 在目标类型上生成 `public static` 桥接方法 `__HarmonyAotReverseBridge_*`（并将目标类型提升为 `public`），使补丁程序集能够合法调用目标私有/内部成员。
4. 将 `[HarmonyReversePatch]` 存根方法体替换为对桥接方法的直接 `call`。

**限制**：目标方法及声明类型必须非泛型，不支持 `ref` 返回或指针返回。

---

### 4. `AccessorGenerator`

在 AOT 环境下，`Annotations/AdvancedAccess.cs` 中的 `AccessTools.FieldRefAccess<T, F>(string)`、`StructFieldRefAccess<T, F>(string)` 与 `StaticFieldRefAccess<T, F>(string)` 只是运行时会抛出 `NotSupportedException` 的存根。

在第 10 阶段，`AccessorGenerator.Apply` 会扫描所有可写（非 `PatchOnly`）程序集，重写对这三个双泛型参数重载的调用：
1. 校验调用指令前紧邻一条提供字段名的字面量 `ldstr`。
2. 在字段声明类型上生成 `public static ref F <HarmonyAotFieldRef>N([ref] T instance)`，内部使用 `ldsflda`（静态）或 `ldflda`（实例）。
3. 将前一条 `ldstr` 替换为 `nop`，并将 `AccessTools` 调用重写为直接 `call`（`StaticFieldRefAccess`）或 `ldnull` + `ldftn` + `newobj` 委托构造（`FieldRefAccess` / `StructFieldRefAccess`）。

**限制**：声明类型必须是非泛型、公开且位于可写（`!PatchOnly`）程序集中；字段类型必须精确匹配；不支持继承字段、`readonly`（`IsInitOnly`）或 `const`（`IsLiteral`）字段。

---

### 5. `PatchLifecycle` 与 `PatchRegistryGenerator`（为何 IL2CPP 零运行时 JIT）

#### `PatchLifecycle`
- 在单次 `Weave()` 期间为每个补丁程序集缓存**同一个** `BuildTimeLoadContext`，从而在 `Prepare` 与 `Cleanup` 之间保留静态状态。
- 支持注入 `MethodBase`、`HarmonyLib.Harmony(ownerId)` 以及 `Exception`（仅 `Cleanup`），并通过 `ExceptionDispatchInfo.Capture(...).Throw()` 解包 `TargetInvocationException`。

#### `PatchRegistryGenerator` 与 `PlayerPatchRegistry`
- 在程序集内生成 `internal static sealed class HarmonyAot.Generated.<HarmonyAotPatchManifest>` 及其 `public static void Register()`——两者均标记 `[HarmonyAot.Preserve]` 以抵御 IL2CPP 托管代码裁剪——同时附加 `[assembly: PlayerPatchManifest(typeof(HarmonyAot.Generated.<HarmonyAotPatchManifest>))]`。
- `Register()` 内部使用 AOT 安全的 `ldtoken method` + `ldtoken declaringType` + `MethodBase.GetMethodFromHandle`（所有基础类型均通过 `module.TypeSystem.CoreLibrary` 解析，绝不混入 Worker 的 .NET 8 运行时类型），调用 `PlayerPatchRegistry.Register(...)`。
- 运行时 `PlayerPatchRegistry` 惰性扫描已加载程序集上的 `[PlayerPatchManifest]` 并执行注册。
- **`PlayerPatchRegistry.Capture()`** 通过无锁 `Volatile.Read(ref snapshot)` 返回不可变 `bool[]` 快照，每个方法调用入口仅读取**一次**，彻底避免单次调用中途发生 Prefix/Postfix/Finalizer 状态撕裂。运行时切换（`Set(...)`）采用写时复制（Copy-on-Write）替换数组；若试图切换固定补丁（`SwitchIndex < 0`）或局部切换共享开关组，会抛出 `NotSupportedException`。

**为何在 IL2CPP 上实现零运行时 JIT / `Reflection.Emit`：**
所有动态反射与代码生成（`Prepare`、`Cleanup`、`TargetMethod(s)`、`Transpiler`、`DynamicMethod` 标签分配）都严格发生在 .NET 8 Worker 构建期。最终随包发布的托管 IL 仅包含静态 `call`、`ldtoken`、`ldftn`/`ldvirtftn`、`ldflda`/`ldsflda` 和 `bool[]` 数组索引，全部由 IL2CPP 原生支持。

---

## 🛠️ 扩展开发手册

以下是常见扩展场景对应的精确文件与方法入口：

### 1. 新增补丁或 IL 重写特性
1. **声明特性**：编辑 `Assets/Plugins/HarmonyAot/Annotations/HarmonyAttributes.cs`。
   - HarmonyAot 专属特性放在 `namespace HarmonyAot`（置于外观层 `#if` 之外，保证双端可见）。
   - Harmony 2.x 兼容特性放在 `#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE` 内的 `namespace HarmonyLib`。
2. **扫描解析**：在 `Assets/Plugins/HarmonyAot/CodeGen/HarmonyAotDirectoryWeaver.cs` 的 `ScanPatchAssemblies(AssemblyCatalog, HarmonyAotWeaveResult, string)` 中识别该特性。
3. **接入编织管线**：在 `HarmonyAotDirectoryWeaver.Weave(HarmonyAotWeaveOptions)` 中接入对应执行阶段（注意与 `ApplyReversePatches`、`ApplyMethodPatches`、`registry.Emit()` 的先后顺序）。
4. **配置元数据剥离**：若开启 `StripPatchMetadata` 时需要剥离该特性，更新 `HarmonyAotDirectoryWeaver.IsPatchMetadata(string)`。

### 2. 新增参数注入绑定
1. **绑定校验**：在 `Assets/Plugins/HarmonyAot/CodeGen/MethodWeaver.cs` 的 `ValidateBinding(MethodDefinition target, PatchMethod patch, ParameterDefinition parameter, bool finalizer)` 中校验目标兼容性、`ref`/`out` 规则及类型匹配要求。
2. **IL 发射**：在 `MethodWeaver.cs` 的 `EmitBinding(...)` 中生成加载/回写指令（如涉及包装器局部变量，同步在 `WeaveMethod` / `WeaveConstructor` 中初始化）。
3. **补充测试**：在 `Tests/HarmonyAot.Compatibility/Cases.cs`（或 `AdvancedCases.cs`）与 `Tests/HarmonyAot.CodeGen.Smoke/` 中补充对照用例。

### 3. 新增编译期 `AccessTools` 重写
1. **添加运行时存根**：在 `Assets/Plugins/HarmonyAot/Annotations/AdvancedAccess.cs`（`partial class AccessTools`）中新增抛出 `NotSupportedException` 的存根方法。
2. **添加重写分发**：在 `Assets/Plugins/HarmonyAot/CodeGen/AccessorGenerator.cs` 的 `Apply(...)` 与 `Rewrite(...)` 中识别目标调用、校验前序指令模式、在声明类型上生成辅助方法并替换调用点 IL。
3. **检查 `PatchOnly` 边界**：生成辅助方法前务必确认声明类型所在程序集为可写（`!PatchOnly`）。

### 4. 扩展 `Prepare` / `Cleanup` 生命周期注入参数
1. **扩展参数绑定器**：编辑 `Assets/Plugins/HarmonyAot/CodeGen/PatchLifecycle.cs` 中的 `PatchLifecycle.Invoke(PatchMethod representative, string provider, MethodDefinition target, string targetPath, Exception failure, LifecycleRole role)`。
2. **透传上下文**：从 `HarmonyAotDirectoryWeaver.PlanLifecycle`、`ApplyMethodPatches` 与 `Cleanup` 传入所需上下文数据。
3. **保持纯托管**：注入的新参数类型必须能在 .NET 8 Worker 沙箱内独立解析，不得依赖 `UnityEngine`。

### 5. 安全升级编织配置印记
每当你新增 `HarmonyAotWeaveOptions` 配置项，或修改生成的 IL 结构导致旧编织产物不再兼容时：
1. **递增印记版本号**：在 `Assets/Plugins/HarmonyAot/CodeGen/HarmonyAotDirectoryWeaver.cs` 中将 `WeaveStamp` 从 `"HarmonyAot.Build.Configuration.v1"` 升级为 `"HarmonyAot.Build.Configuration.v2"`（后续变更依次递增）。
2. **更新序列化内容**：将新选项加入 `BuildConfigurationStamp(HarmonyAotWeaveOptions)`（做好规范化与序数排序，保证等价配置产出完全一致的字节序列）。
3. **验证幂等性**：运行 `Tests/HarmonyAot.CodeGen.Smoke`，确认相同输入重编仍为安全无操作，而配置变化能够快速报错。

---

## 🧪 测试、调试与已知边界

### 构建 Worker 与运行测试套件

在 Unity 项目根目录下执行：

```powershell
# 1. 构建 .NET 8 构建期编织 Worker
dotnet build Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj

# 2. 运行 CodeGen 冒烟测试（编织、回滚、沙箱限制、非法输入夹具）
dotnet run --project Tests/HarmonyAot.CodeGen.Smoke/HarmonyAot.CodeGen.Smoke.csproj

# 3. 运行 Runtime 启动冒烟测试（Desktop/Editor 自动安装与失败回滚）
dotnet run --project Tests/HarmonyAot.Runtime.Smoke/HarmonyAot.Runtime.Smoke.csproj

# 4. 运行与真实 0Harmony.dll 的行为及 API 表面一致性对比
powershell -NoProfile -File Tests/HarmonyAot.Compatibility/Compare.ps1
```

> [!NOTE]
> `Compare.ps1` 会将同一套夹具源码（`Cases.cs`、`AdvancedCases.cs`、`TranspilerCases.cs`、`ApiSurface.cs`）分别在真实 `0Harmony.dll` 与 HarmonyAot 编织产物下运行。任何行为差异都会使脚本失败，公开 API 签名差异会单独列出。独立 .NET 测试不能替代 Unity Editor、UnityLinker、IL2CPP 与真机验证。

#### 独立命令行调用 Worker

```powershell
dotnet run --project Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj -- `
  --managed path/to/Managed `
  --report path/to/weave-report.json `
  --patch path/to/MyPatches.dll `
  --search path/to/ExtraDeps `
  --switchable-patch com.example.mod.toggle `
  --reverse-snapshot com.example.mod.snapshot `
  --category gameplay
```

退出码含义：`0` = 编织成功，`1` = 编织完成但报告中存在错误，`2` = CLI 参数错误或未捕获异常。

### 查看 JSON 编织报告

Unity IL2CPP 构建会将诊断报告输出至：
- `Library/HarmonyAot/player-script.json`（`OnPostBuildPlayerScriptDLLs` 阶段）
- `Library/HarmonyAot/unity-linker.json`（`IUnityLinkerProcessor` 阶段）

`HarmonyAotWeaveResult.WriteJson()` 输出的顶层 JSON 关键字段说明：
- **`success`**：仅当 `errors` 为空时为 `true`。
- **`changedAssemblies`**：实际发生修改并原子落盘的程序集列表。
- **`entries`**：逐条补丁诊断，包含 `patchId`、`kind`、`source`、`target`、`status`（`applied`、`skipped`、`failed` 等）、`matchCount`、`message`、`configuration`（可切换补丁为 `"pre-registered"`，固定补丁为 `"build-time-fixed"`）以及 `enabled`。
- **`warnings` / `errors`**：可操作的构建诊断（如打破排序环所放弃的约束、`[HarmonyAotOptional]` 跳过原因，或未能移除 `HarmonyAot.Annotations` 引用的提示）。

### 已知架构边界与注意事项

| 边界 / 注意事项 | 根本原因 | 实践建议 |
| :--- | :--- | :--- |
| **`PatchOnly` 程序集边界** | 从 `ManagedDirectory` 之外传入的补丁 DLL 会以 `PatchOnly = true` 加载（不会写回磁盘）。`PatchRegistryGenerator`、`AccessorGenerator` 与 `StripPatchMetadata` 均要求目标/补丁程序集可写（`!PatchOnly`）。 | 通过 `Tools/HarmonyAot.Worker` CLI 的 `--patch` 传入（Worker 会先将其暂存复制到 `ManagedDirectory` 使其可写），或直接将补丁程序集放在 `ManagedDirectory` 内。 |
| **Desktop IL2CPP 条件编译不匹配** | `HarmonyLib` 外观层仅由 `UNITY_ANDROID \|\| UNITY_IOS \|\| HARMONYAOT_STANDALONE_FACADE` 启用，且 `HarmonyAot.Runtime.asmdef` 默认包含 Desktop 平台。 | 若构建独立桌面端 IL2CPP，需要手动定义 `HARMONYAOT_STANDALONE_FACADE` 并排除 `0Harmony.dll` 与 `HarmonyAot.Runtime`。 |
| **硬编码的 Android Managed 搜索路径** | `HarmonyAotBuildProcessor.GetDefaultSearchDirectories` 目前仅追加了 `PlaybackEngines/AndroidPlayer/Variations/il2cpp/Managed`。 | 针对 iOS 或桌面端 IL2CPP 构建，如基础类库位于其他路径，需额外传递 `--search` 目录或扩展 `GetDefaultSearchDirectories`。 |
| **Desktop/Editor 共享 `marker.Id` 回滚范围** | `HarmonyAotRuntime.InstallMarkedAssembly` 在安装失败时调用 `UnpatchAll(marker.Id)` 执行回滚。 | 请为每个 `[HarmonyAotPatchAssembly("...")]` 分配**全局唯一**的 ID；若两个程序集共用同一 ID，其中一个安装失败会连带卸载另一个的补丁。 |
| **`HarmonyPatchAll` 依赖 Cecil 元数据解析** | `Annotations/HarmonyAttributes.cs` 中的 `HarmonyPatchAll(Type)` 与 `HarmonyPatchAll(string)` 构造函数体为空，运行时不会填充 `info.declaringType`。 | 构建期编织器直接读取 Cecil 特性构造函数参数。在 AOT 外观层上不要依赖 `HarmonyMethodExtensions` 去反射读取 `HarmonyPatchAll.info`。 |
| **构建期专属访问器与开关限制** | 未经构建期重写的 `AccessTools.*FieldRefAccess` 存根会在运行时抛出 `NotSupportedException`；AOT 端 `Harmony.Patch`/`Unpatch` 仅对 `HARMONYAOT_SWITCHABLE_PATCHES` 中预注册的补丁 ID 生效。 | 所有需要运行时开关的补丁 ID 必须预先声明在 `HARMONYAOT_SWITCHABLE_PATCHES` 中，且字段访问器调用点必须使用字面量字段名并满足非泛型公开类型约束。 |
