[← 返回首页](../../README.zh-CN.md) · [上手与集成指南](./getting-started.md) · **补丁编写与 API 参考** · [开发者与架构指南](./developer-guide.md) · [English](../en/user-guide.md)

# 📖 补丁编写与 API 参考指南

这篇指南覆盖你在日常开发中会用到的所有 **HarmonyAot** 语法、参数注入、AOT 专属扩展、运行时工具集，以及完整的限制清单与排错速查表。

---

## 🎯 目标定位

HarmonyAot 对齐 Harmony 2.3.6.0 的定位语法，并针对 AOT 构建期做了补充：

### 1. `[HarmonyPatch]` 与 `MethodType`

你可以在类上、方法上或混合使用 `[HarmonyPatch]` 来指定目标类型、方法名、方法种类与重载参数：

```csharp
// 方式 A：使用类型引用（推荐在同程序集或已引用程序集时使用）
[HarmonyPatch(typeof(PlayerStats), nameof(PlayerStats.AddScore))]

// 方式 B：使用完整类型名字符串（适合 internal 类型或避免硬依赖）
[HarmonyPatch("Game.Combat.DamageSystem", "Calculate", new[] { typeof(int), typeof(float) })]

// 方式 C：指定属性、构造函数或状态机方法
[HarmonyPatch(typeof(PlayerStats), nameof(PlayerStats.Health), MethodType.Getter)]
[HarmonyPatch(typeof(PlayerStats), MethodType.Constructor, new[] { typeof(int) })]
```

支持的 `MethodType` 枚举值：

| `MethodType` | 定位目标 |
| :--- | :--- |
| `MethodType.Normal` | 普通方法（默认） |
| `MethodType.Getter` / `Setter` | 属性的 `get_` / `set_` 访问器 |
| `MethodType.Constructor` | 实例构造函数（`.ctor`） |
| `MethodType.StaticConstructor` | 静态构造函数（`.cctor`） |
| `MethodType.Enumerator` | `IEnumerator` 迭代器状态机的 `MoveNext()` |
| `MethodType.Async` | `async` 异步状态机的 `MoveNext()` |

### 2. `[HarmonyAotTargetParameterTypes]`（字符串重载消歧）

当目标方法的参数类型是 `internal`、未直接引用，或是 `ref`/`out` 类型时，可以在补丁方法上用 `[HarmonyAotTargetParameterTypes]` 按完整类型名精确匹配重载：

```csharp
[HarmonyPatch("Game.Net.PacketHandler", "Handle")]
internal static class PacketHandlerPatch
{
	[HarmonyPrefix]
	// 支持标准类型名，以及 ref/out 对应的 & 后缀（如 "System.Int32&"）
	[HarmonyAotTargetParameterTypes("Game.Net.Packet", "System.Int32&")]
	private static void Prefix(object packet, ref int offset) { }
}
```

### 3. `[HarmonyPatchAll]`（批量补丁）

用于批量匹配目标类中的所有普通方法（支持 `[HarmonyPatchAll]`、`[HarmonyPatchAll(typeof(Target))]`、`[HarmonyPatchAll("Namespace.Target")]`）。

> [!WARNING]
> `[HarmonyPatchAll]` **不能**与单个方法定位、`[HarmonyAotTargetParameterTypes]` 或 `[HarmonyTargetMethod]` / `[HarmonyTargetMethods]` 混用。

### 4. `[HarmonyDelegate]`

继承自 `[HarmonyPatch]`，用于给委托参数绑定目标方法（支持 `MethodDispatchType.VirtualCall` 与 `MethodDispatchType.Call`），既可用于定位，也常作为补丁方法的参数注入特性。

### 5. `[HarmonyTargetMethod]` 与 `[HarmonyTargetMethods]`

当目标需要动态计算时，可以在补丁类中提供静态查找方法（返回 `MethodBase` 或 `IEnumerable<MethodBase>`）。它们会在**构建期**于独立沙箱中执行：

```csharp
[HarmonyPatch]
internal static class DynamicTargetPatch
{
	// 构建期执行：只允许纯托管代码，禁止访问 UnityEngine / UnityEditor / P/Invoke
	[HarmonyTargetMethods]
	private static IEnumerable<MethodBase> TargetMethods()
	{
		yield return AccessTools.Method(typeof(ScoreService), "Add");
		yield return AccessTools.Method(typeof(ScoreService), "Multiply");
	}

	[HarmonyPrefix]
	private static void Prefix(MethodBase __originalMethod) { }
}
```

> [!WARNING]
> `[HarmonyTargetMethod]` / `[HarmonyTargetMethods]` 返回的目标**不能**是已闭合的泛型类型或泛型方法（例如 `List<int>.Add`），构建期会直接报错拒绝。

---

## 🧩 五大补丁类型实战

> [!IMPORTANT]
> 所有补丁方法都必须是 **`static`** 且**非泛型**。

### 1. `Prefix`（前置补丁）

在原方法执行前运行。返回值只能是 `void` 或 `bool`：返回 `false` 时会跳过原方法。

```csharp
[HarmonyPatch(typeof(Wallet), nameof(Wallet.Spend))]
internal static class WalletSpendPatch
{
	[HarmonyPrefix]
	private static bool Prefix(Wallet __instance, ref int amount, ref bool __result)
	{
		if (amount <= 0)
		{
			__result = false; // 跳过原方法时手动指定返回值
			return false;     // 返回 false：不再执行原方法
		}
		amount = Math.Min(amount, 999); // 修改传入参数
		return true;
	}
}
```

- **短路规则**：当某个 Prefix 返回 `false` 把 `__runOriginal` 置为 `false` 后，后续同样返回 `bool` 或包含 `ref`/`out`/引用类型参数（`__state`、`__instance`、`__originalMethod` 除外）的 Prefix 会自动跳过。

### 2. `Postfix`（后置补丁）

在原方法执行后运行（即使原方法被 Prefix 跳过，Postfix 仍会执行）。返回值可以是 `void`，或者与原方法返回类型一致（**直通型 Pass-through Postfix**，此时第一个参数必须与返回类型一致）。

```csharp
[HarmonyPatch(typeof(Wallet), nameof(Wallet.GetBalance))]
internal static class WalletBalancePatch
{
	// 写法 A：void + ref __result（推荐，最直观）
	[HarmonyPostfix]
	private static void Postfix(ref int __result, bool __runOriginal)
	{
		if (__runOriginal)
			__result += 100;
	}

	// 写法 B：直通型 Postfix（首参接收上一个结果，返回值写回结果）
	[HarmonyPostfix]
	private static int PassThroughPostfix(int value) => Math.Max(0, value);
}
```

- **执行顺序**：同一目标上的 `void` Postfix 会先于直通型 Postfix 执行。

### 3. `Finalizer`（终结补丁）

类似 `try / catch / finally`，无论原方法正常返回还是抛出异常都会执行。返回值只能是 `void` 或 `System.Exception`。

```csharp
[HarmonyPatch(typeof(NetworkClient), nameof(NetworkClient.Send))]
internal static class NetworkSendFinalizer
{
	[HarmonyFinalizer]
	private static Exception Finalizer(Exception __exception)
	{
		if (__exception is TimeoutException)
		{
			// 返回 null 表示吞掉异常；返回新异常表示替换异常；原样返回则保留原堆栈重抛
			return null;
		}
		return __exception;
	}
}
```

### 4. `Transpiler`（IL 指令变换补丁）

在**构建期**接收原方法的 `IEnumerable<CodeInstruction>`，返回改写后的指令流，零运行时开销：

```csharp
[HarmonyPatch(typeof(ShopLogic), nameof(ShopLogic.CalculatePrice))]
internal static class ShopPriceTranspiler
{
	[HarmonyTranspiler]
	private static IEnumerable<CodeInstruction> Transpiler(
		IEnumerable<CodeInstruction> instructions,
		ILGenerator generator)
	{
		// 把代码里所有乘以 100 的常量改成 80
		return new CodeMatcher(instructions, generator)
			.MatchStartForward(new CodeMatch(OpCodes.Ldc_I4, 100))
			.SetOperandAndAdvance(80)
			.InstructionEnumeration();
	}
}
```

- 可选注入参数：`IEnumerable<CodeInstruction>`、`ILGenerator`、`MethodBase`。
- 构建期沙箱要求：Transpiler 所在代码必须为**纯托管代码**，不可引用 `UnityEngine*`、`UnityEditor*`、`Assembly-CSharp`、`MelonLoader` 或调用 P/Invoke。

### 5. `ReversePatch`（反向补丁）

把目标方法的原始 IL 复制到你自己的桩方法里，方便直接绕过后续补丁或调用私有逻辑：

```csharp
[HarmonyPatch(typeof(SecretEngine), "ComputeHash")]
internal static class SecretEngineReversePatch
{
	// Original（默认）：拷贝干净的原始 IL
	// Snapshot：配合 HARMONYAOT_REVERSE_SNAPSHOTS 捕获先前已注册 Transpiler 的结果
	[HarmonyReversePatch(HarmonyReversePatchType.Original)]
	public static int ComputeHashOriginal(object instance, string input)
	{
		// 可在内部定义局部 Transpiler（返回 IEnumerable<CodeInstruction>）做微调
		throw new NotImplementedException("由构建期织入器自动填充实现");
	}
}
```

- 限制：目标方法及声明类型不能是泛型；支持签名匹配的普通可写 `ref` 返回，不支持指针、只读或带修饰的引用返回。

---

## 💉 参数注入速查表

HarmonyAot 在构建期会严格校验每个注入参数的类型与修饰符，以下是完整速查表：

| 注入参数 | 适用补丁 | 类型与修饰符规则 | 说明 |
| :--- | :--- | :--- | :--- |
| `__instance` | Prefix / Postfix / Finalizer | 静态目标必须为 `object`（值为 `null`）；实例目标可为 `object` 或可赋值的基类/接口；`ref` 时必须为精确声明类型或 `object` | 当前调用的对象实例 |
| `__result` | Prefix / Postfix / Finalizer | `void` 目标禁止使用；按值需可赋值；`ref`/`out` 需为精确返回类型或 `object`（支持自动装箱/拆箱回写） | 目标方法的返回值 |
| `__resultRef` | Prefix / Postfix / Finalizer | 必须为 `ref RefResult<T>`，且目标为 `ref` 返回值方法 | 访问或替换 `ref` 返回值的引用 |
| `__state` | Prefix / Postfix / Finalizer | Prefix 中必须为 `ref` 或 `out`；Postfix / Finalizer 按值或 `ref` 消费，且同补丁类中必须有声明相同类型 `__state` 的 Prefix | 在同一次调用的 Prefix -> Postfix/Finalizer 间传递临时状态 |
| `__args` | Prefix / Postfix / Finalizer | 仅支持按值 `object[]`（每次补丁调用后会自动写回原参数） | 目标方法的全部实参数组 |
| `__runOriginal` | Prefix / Postfix / Finalizer | 仅支持按值 `bool` | 标记原方法是否执行（或将被执行） |
| `__originalMethod` | Prefix / Postfix / Finalizer | 仅支持按值 `MethodBase`、`MethodInfo`（`.ctor` 上禁用）或 `object` | 当前被补丁的原方法元数据 |
| `__exception` | **仅 Finalizer** | 按值可为 `Exception` / `object`；`ref` 必须为精确 `ref Exception` | 捕获到的异常对象（正常结束时为 `null`） |
| `___fieldName` / `___<index>` | Prefix / Postfix / Finalizer | 必须与字段类型**完全一致**；静态目标禁止绑定实例字段 | 直接读写目标实例/类的字段（按名自动沿继承链查找，或按声明序号） |
| `__0`, `__1`, ... | Prefix / Postfix / Finalizer | 按值需可赋值；`ref`/`out` 需与目标参数类型完全一致 | 按 0 起始位置绑定目标方法参数 |
| `[HarmonyArgument]` | Prefix / Postfix / Finalizer | 可标在参数、方法或类上（参数级优先级最高）；`ref`/`out` 需精确类型 | 重映射目标参数名或序号到自定义参数名 |
| `[HarmonyDelegate]` | Prefix / Postfix / Finalizer | 目标声明类型须非泛型且对目标程序集可访问 | 在构建期直接绑定为委托（`ldftn`/`ldvirtftn` + `newobj`），零反射开销 |

---

## 🧭 排序、生命周期与容错

### 1. 执行顺序：`Priority`、`Before`、`After`

当多个补丁命中同一个目标方法时，织入器按拓扑排序决定顺序：

- **`[HarmonyPriority(int)]`**：数值越大越先执行（默认 `Priority.Normal = 400`，范围 `Priority.Last = 0` 到 `Priority.First = 800`）。
- **`[HarmonyBefore("id1", "id2")]` / `[HarmonyAfter("id1")]`**：声明相对顺序约束。若检测到循环依赖，织入器会输出警告并自动打破环。
- 相同优先级且无显式依赖时，按注册顺序（`RegistrationIndex`）稳定排序。

### 2. 生命周期钩子：`[HarmonyPrepare]` 与 `[HarmonyCleanup]`

这两个静态方法在**构建期**运行，用于按条件跳过补丁或处理织入异常：

```csharp
[HarmonyPatch(typeof(ExperimentalFeature), "Run")]
internal static class ExperimentalPatch
{
	// 可选注入：MethodBase original, HarmonyLib.Harmony harmony
	// 返回 false 则跳过该补丁（类级传 null，目标级传具体 MethodBase）
	[HarmonyPrepare]
	private static bool Prepare(MethodBase original) => original != null || Environment.GetEnvironmentVariable("ENABLE_EXP") == "1";

	// 可选注入：MethodBase original, Exception exception, HarmonyLib.Harmony harmony
	// 返回 null 可吞掉本次目标织入异常并自动回滚该目标的 IL
	[HarmonyCleanup]
	private static Exception Cleanup(MethodBase original, Exception exception) => null;

	[HarmonyPrefix]
	private static void Prefix() { }
}
```

> [!NOTE]
> 同一个补丁程序集在一次织入过程中会复用同一个 `BuildTimeLoadContext`，因此你在 `Prepare` 里写入的静态字段，在随后的 `Cleanup` 中仍然可读。

### 3. 补丁分类：`[HarmonyPatchCategory("name")]`

给补丁类贴上分类标签后，你可以：
- 在构建期通过 `HARMONYAOT_PATCH_CATEGORY` 或 CLI `--category` 只织入特定分组（`@uncategorized` 表示仅织入无分类补丁）。
- 在运行时通过 `harmony.PatchCategory("name")` / `UnpatchCategory("name")` 批量开关（前提是已加入 `HARMONYAOT_SWITCHABLE_PATCHES`）。

### 4. 可选补丁：`[HarmonyAotOptional]`

默认情况下，HarmonyAot 采取**严格模式** —— 找不到目标方法或目标类型会直接让构建失败。如果你希望某个补丁在目标不存在时自动跳过（例如兼容多版本游戏代码），只需在类或方法上加上 `[HarmonyAotOptional]`：

```csharp
[HarmonyAotOptional]
[HarmonyPatch("Game.Legacy.RemovedType", "OldMethod")]
internal static class OptionalLegacyPatch
{
	[HarmonyPrefix]
	private static void Prefix() { }
}
```

加上后，缺失目标会从 `Error` 降级为 `Warning`，并在 JSON 报告中记录 `status: "skipped"`。

---

## 🛠️ AOT 专属扩展

当你需要拦截对第三方库/系统方法的调用点，或者监控某个字段的所有写入点，又不想（或不能）直接修改原方法本体时，可以使用 HarmonyAot 独有的模块级 IL 替换特性：

### 1. `[HarmonyAotReplaceCall]`

在指定 `scopeAssembly` 程序集内，把所有调用目标方法的 `call` / `callvirt` 指令替换为你的静态方法：

```csharp
// 参数：作用程序集名, 被替换调用的声明类型, 方法名, 参数类型列表
[HarmonyAotReplaceCall("Assembly-CSharp", "UnityEngine.Time", "get_deltaTime")]
internal static float ReplaceDeltaTime()
{
	return UnityEngine.Time.unscaledDeltaTime;
}
```

- **签名要求**：替换方法必须是 `static`，其参数列表和返回值必须与原调用点的栈签名完全一致（若原目标是实例方法，替换方法的第一个参数必须接收该实例）。
- 同一替换方法可重复标注多个 `[HarmonyAotReplaceCall]`。

### 2. `[HarmonyAotReplaceFieldStore]`

在指定 `scopeAssembly` 程序集内，把所有对目标字段的赋值指令（`stfld` / `stsfld`）替换为你的静态 `void` 方法：

```csharp
// 参数：作用程序集名, 字段声明类型, 字段名
[HarmonyAotReplaceFieldStore("Assembly-CSharp", "Game.Player", "_hp")]
internal static void OnWritePlayerHp(object instance, int newValue)
{
	// 拦截并自定义字段写入逻辑
}
```

- **签名要求**：替换方法必须为 `static void`；实例字段接收 `(DeclaringType/object instance, FieldType value)`，静态字段接收 `(FieldType value)`。
- 不会改写 `ReversePatch` 生成的冻结方法（`__HarmonyAotReverseFrozen_*`）。

---

## ⚙️ 运行时 API 与工具集

### 1. 运行时热开关（`HARMONYAOT_SWITCHABLE_PATCHES` + `Harmony` / `PlayerPatchRegistry`）

默认织入的补丁是**构建期固定**的（零额外判断开销）。如果你需要在 IL2CPP 运行时动态开关某个补丁：

1. 在构建前将其 ID 加入环境变量 `HARMONYAOT_SWITCHABLE_PATCHES=com.example.mod`（或 CLI `--switchable-patch`）。
2. 在运行时使用标准的 `Harmony` API 启停或查询状态：

```csharp
var harmony = new Harmony("com.example.mod");

// 动态关闭 / 重新开启（底层委托给 PlayerPatchRegistry.Set，线程安全且单次调用内状态一致）
harmony.UnpatchAll("com.example.mod");
harmony.PatchAll(typeof(MyPatch).Assembly);

// 查询补丁元数据（基于构建期生成的 [PlayerPatchManifest]）
bool hasPatches = Harmony.HasAnyPatches("com.example.mod");
Patches info = Harmony.GetPatchInfo(targetMethod);
```

> [!WARNING]
> 在 AOT 环境下，对未在 `HARMONYAOT_SWITCHABLE_PATCHES` 中声明的固定补丁调用 `Unpatch*` / `Patch*` 会抛出 `NotSupportedException`；同时禁止只切换共享同一个开关组的部分补丁。

### 2. 编译期高速字段引用（`AccessorGenerator` 自动重写）

在 AOT 平台，以下九种可静态解析的调用可重写为真实 `ldflda` / `ldsflda` 字段地址：

- `FieldRefAccess<T,F>(string)`、`StructFieldRefAccess<T,F>(string)` 返回委托；`StaticFieldRefAccess<T,F>(string)` 返回 `ref F`。
- `FieldRefAccess<T,F>(T,string)`、`StructFieldRefAccess<T,F>(ref T,string)` 直接返回 `ref F`。
- `FieldRefAccess<F>(Type,string)`、`FieldRefAccess<F>(string)` 返回 `FieldRef<object,F>`；`StaticFieldRefAccess<F>(Type,string)`、`StaticFieldRefAccess<F>(string)` 返回 `ref F`。

```csharp
// 以下形式要求字段名为紧邻调用的字符串字面量（ldstr）
var refGetter = AccessTools.FieldRefAccess<Player, int>("_hp");
var structRef = AccessTools.StructFieldRefAccess<HitInfo, float>("damage");
ref int globalSeed = ref AccessTools.StaticFieldRefAccess<GameConfig, int>("_seed");
```

- **使用限制**：字段名必须紧邻调用且为字面量；`Type` 形式必须直接使用 `typeof(T)`；单字符串形式须为唯一反射全名 `Namespace.Type:field`（嵌套类型用 `+`）。所有 `FieldInfo` 重载不支持。字段类型必须精确匹配、可写且非 `const`，声明类型及外层须可访问、非泛型并位于可写输入程序集。支持符合条件的类继承字段，查找在首个同名声明处停止；结构体字段须由该结构体自身声明。扫描到但无法安全重写的调用在构建时报错；只有实际进入未重写门面存根才在运行时抛 `NotSupportedException`。

### 3. 反射与辅助工具集

以下 Harmony 工具在 `HarmonyAot.Annotations` 的 AOT 门面中可用，具体限制如下：

| 工具类 | 常用能力 | AOT 注意事项 |
| :--- | :--- | :--- |
| **`Traverse` / `Traverse<T>`** | `Create`、`CreateWithType`、`Field`、`Property`、`Method`、`GetValue`/`SetValue`、`IterateFields`/`Properties`、`CopyFields` | 依赖目标成员及反射元数据被保留 |
| **`AccessTools` & `SymbolExtensions`** | `TypeByName`、`Method`、`DeclaredMethod`、`Field`、`Property`、`EnumeratorMoveNext`、`AsyncMoveNext`、`GetMethodInfo` | `MethodDelegate<TDelegate>` 不支持对虚方法传 `virtualCall: false` 或非空 `delegateArgs` |
| **`FastAccess` / `MethodInvoker` / `DelegateTypeFactory`** | `FastInvokeHandler`、`InstantiationHandler<T>`、`RegisterDelegateType(Type)`（内置支持最多 16 参数的 `Action`/`Func`） | 显式拒绝开放泛型、指针/byref 返回、`struct` 实例方法、静态/只读/`struct` 字段 setter、虚/索引属性 |
| **`CodeMatcher` / `Code` / `Transpilers`** | `CodeMatcher` 流式匹配改写、`Code` 全指令快捷构造器、`Transpilers.MethodReplacer` / `Manipulator` / `DebugLogger` | 仅在构建期 Transpiler 中使用 |

---

## 🚧 AOT 限制清单与常见报错排查

### AOT 限制清单

- **禁止运行时动态打补丁**：`Harmony.Patch`、`Harmony.ReversePatch`、`CreateReversePatcher` 在构建期会被直接报错拦截，在 AOT 运行时调用会抛出 `NotSupportedException`。
- **不支持闭合泛型目标**：`TargetMethod(s)` 不可返回已构造的泛型类型/方法；`ReversePatch` 和可切换 `Transpiler` 的目标及声明类型均不可为泛型。
- **不支持特殊签名目标**：无方法体的方法（`abstract`、`extern` / P/Invoke）或返回指针的方法不能被打补丁。
- **构造函数（`.ctor`）限制**：目标构造函数内必须且只能有一次直接调用 `this`/`base` 的 `.ctor`，且不能有分支或异常处理块跨越该初始化调用。
- **可切换 Transpiler 限制**：同一目标方法最多只允许 **1** 个可切换 Transpiler，且不能与可切换的 Prefix/Postfix/Finalizer 共存于同一个目标，目标也不能是构造函数或泛型。

### 常见报错排查表

| 现象 / 报错信息 | 常见原因 | 解决方式 |
| :--- | :--- | :--- |
| 构建报错：找不到目标类型或目标方法 | 类型名/方法名拼错、重载参数未消歧，或目标在当前版本已移除 | 检查完整命名空间；用 `[HarmonyAotTargetParameterTypes]` 指定重载；若目标本就可能缺失，添加 `[HarmonyAotOptional]` |
| 构建报错：禁止调用 `Harmony.Patch` / `ReversePatch` | 补丁程序集中直接写了运行时动态打补丁代码 | 改为特性声明（`[HarmonyPatch]` + `[HarmonyPrefix]` 等），由框架统一处理 |
| 构建报错：Build-time sandbox rejected assembly / P/Invoke | `Prepare`、`Cleanup`、`TargetMethod(s)` 或 `Transpiler` 引用了 `UnityEngine*`、`UnityEditor*`、`Assembly-CSharp` 或 P/Invoke | 把构建期钩子代码与游戏引擎逻辑解耦，确保钩子所在程序集只依赖纯托管类型 |
| 构建报错：Configuration stamp mismatch (`rebuild from clean managed assemblies`) | 同一批已织入的托管 DLL 在修改了 `HARMONYAOT_*` 环境变量或新增补丁后被重复织入 | 执行 Clean Build（清理 `Library/Bee/PlayerScriptAssemblies` 或临时目录后重新打包） |
| 运行时抛出 `NotSupportedException`（调用 `Unpatch` / `PatchAll`） | 该补丁在构建时未声明为可切换，或试图只切换共享开关组中的部分补丁 | 在打包前将该补丁 ID 加入 `HARMONYAOT_SWITCHABLE_PATCHES`，并按完整开关组启停 |
| 字段访问器构建报错或运行时 `NotSupportedException` | 扫描到的调用无法安全重写，或未扫描调用进入门面存根 | 按上述九种字面量形式和精确可写字段类型调整，并查看构建诊断；反射读写不能替代字段地址 |
| 桌面端 IL2CPP 打包报 `HarmonyLib` 重复定义或缺少类型 | 未定义 `HARMONYAOT_STANDALONE_FACADE`，或仍把 `0Harmony.dll` 编入了 IL2CPP | 添加 `HARMONYAOT_STANDALONE_FACADE` 宏，并在桌面端 IL2CPP 构建中排除 `0Harmony.dll` 与 `HarmonyAot.Runtime` |

---

想了解底层 Cecil 织入管线、IL 变换原理以及如何扩展 HarmonyAot？请继续阅读 [开发者与架构指南](./developer-guide.md)。
