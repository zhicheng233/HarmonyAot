<p align="center">
  <a href="../../README.md">🏠 Home</a> ·
  <a href="getting-started.md">🚀 Getting Started</a> ·
  <strong>📘 User Guide</strong> ·
  <a href="developer-guide.md">🛠️ Developer Guide</a> ·
  <a href="../zh-CN/user-guide.md">简体中文</a>
</p>

# 📘 Patch Authoring & API Guide

This guide covers everything you need to write reliable, AOT-safe Harmony patches with **HarmonyAot**—from targeting methods and injecting parameters to runtime toggling, AOT-only IL replacements, helper APIs, and troubleshooting.

---

## 🎯 Targeting Methods

HarmonyAot supports the standard Harmony 2.x targeting attributes so your patch classes work identically on Editor/Desktop and IL2CPP.

### `[HarmonyPatch]` & `MethodType`

Place `[HarmonyPatch]` on a class, a method, or split across both (class defines the type, method defines the member). You can reference types by `typeof(MyType)` or by full string name `"Namespace.Outer+Nested"` (handy for internal or inaccessible types).

```csharp
using HarmonyAot;
using HarmonyLib;

[HarmonyPatch(typeof(PlayerController), nameof(PlayerController.TakeDamage))]
internal static class TakeDamagePatch
{
	[HarmonyPrefix]
	private static bool Prefix(PlayerController __instance, ref int amount)
	{
		amount = amount < 0 ? 0 : amount; // Clamp negative damage
		return true;
	}
}
```

Use **`MethodType`** to target special members:

| `MethodType` | Target member | Example |
| :--- | :--- | :--- |
| `MethodType.Normal` *(default)* | Regular static or instance method | `[HarmonyPatch(typeof(Foo), "Bar")]` |
| `MethodType.Getter` | Property getter (`get_Prop`) | `[HarmonyPatch(typeof(Foo), "Health", MethodType.Getter)]` |
| `MethodType.Setter` | Property setter (`set_Prop`) | `[HarmonyPatch(typeof(Foo), "Health", MethodType.Setter)]` |
| `MethodType.Constructor` | Instance constructor (`.ctor`) | `[HarmonyPatch(typeof(Foo), MethodType.Constructor, new[] { typeof(int) })]` |
| `MethodType.StaticConstructor` | Static constructor (`.cctor`) | `[HarmonyPatch(typeof(Foo), MethodType.StaticConstructor)]` |
| `MethodType.Enumerator` | Iterator state machine `MoveNext()` | `[HarmonyPatch(typeof(Foo), "LoadRoutine", MethodType.Enumerator)]` |
| `MethodType.Async` | `async` state machine `MoveNext()` | `[HarmonyPatch(typeof(Foo), "FetchAsync", MethodType.Async)]` |

### Disambiguating Overloads

You can disambiguate overloaded methods in two ways:
- **Standard Harmony:** `[HarmonyPatch(typeof(Calculator), "Add", new[] { typeof(int), typeof(int) })]` (with optional `ArgumentType[]` for `Ref`, `Out`, or `Pointer`).
- **String-based (great for non-public parameter types):** `[HarmonyAotTargetParameterTypes("System.Int32", "Game.InternalState&")]` on the patch method.

### `[HarmonyPatchAll]`

Applies every patch method in the class to **all** declared methods on the target type:

```csharp
[HarmonyPatchAll(typeof(AudioService))] // or [HarmonyPatchAll("Game.AudioService")]
internal static class AudioAuditPatch
{
	[HarmonyPrefix]
	private static void Prefix(System.Reflection.MethodBase __originalMethod)
	{
		// Runs before every declared method on AudioService
	}
}
```

> [!WARNING]
> `[HarmonyPatchAll]` cannot be combined with individual `[HarmonyPatch]` targets, `[HarmonyAotTargetParameterTypes]`, or `[HarmonyTargetMethod]`/`[HarmonyTargetMethods]` on the same class.

### `[HarmonyTargetMethod]` & `[HarmonyTargetMethods]`

Need to compute targets dynamically? Define a static `[HarmonyTargetMethod]` (returning `MethodBase`) or `[HarmonyTargetMethods]` (returning `IEnumerable<MethodBase>`). On IL2CPP, HarmonyAot executes these **at build time** inside an isolated pure-managed sandbox.

```csharp
[HarmonyPatch]
internal static class AllHandlersPatch
{
	[HarmonyTargetMethods]
	private static IEnumerable<MethodBase> TargetMethods()
	{
		// Pure managed reflection only — no UnityEngine/P/Invoke calls!
		return AccessTools.GetDeclaredMethods(typeof(PacketRouter))
			.FindAll(m => m.Name.StartsWith("Handle"));
	}

	[HarmonyPrefix]
	private static void Prefix(MethodBase __originalMethod) { }
}
```

### `[HarmonyDelegate]`

Target a method via a delegate type (`[HarmonyDelegate(typeof(MyDelegate), MethodDispatchType.VirtualCall)]`), or inject a delegate to another accessible method directly as a patch parameter (see the parameter injection table below).

---

## 🧩 The 5 Patch Types in Practice

All patch methods must be **`static`** and **non-generic**.

### 1. Prefix (`[HarmonyPrefix]`)

Runs **before** the original method. Return `void` (always runs original) or `bool` (`false` skips the original method).

```csharp
[HarmonyPatch(typeof(Shop), nameof(Shop.Buy))]
internal static class ShopPrefixPatch
{
	[HarmonyPrefix]
	private static bool Prefix(ref int price, ref bool __result, out int __state)
	{
		__state = price; // Pass data to Postfix or Finalizer in the same class
		if (price == 0)
		{
			__result = true;
			return false; // Skip original Buy()
		}
		price = price / 2; // 50% discount
		return true;
	}
}
```

> [!NOTE]
> If an earlier Prefix returns `false` (`__runOriginal == false`), HarmonyAot skips subsequent Prefixes that return `bool` or take `ref`/`out`/reference-type parameters (other than `__state`, `__instance`, and `__originalMethod`)—matching Harmony 2.x semantics.

### 2. Postfix (`[HarmonyPostfix]`)

Runs **after** the original method (even if a Prefix returned `false`, unless you check `__runOriginal`). Return `void`, or use **pass-through** style by returning the target's return type with parameter 0 matching that type.

```csharp
[HarmonyPatch(typeof(ScoreCalculator), nameof(ScoreCalculator.Compute))]
internal static class ScorePostfixPatch
{
	// Pass-through Postfix: parameter 0 receives the return value and the return value replaces it
	[HarmonyPostfix]
	private static int Postfix(int value, bool __runOriginal)
	{
		return __runOriginal ? value + 100 : value;
	}
}
```

### 3. Finalizer (`[HarmonyFinalizer]`)

Wraps the entire invocation (Prefixes + Original + Postfixes) in a `try/catch` and **always runs**, whether the method returned normally or threw an exception. Return `void` or `Exception` (return `null` to swallow the exception, or return a replacement exception).

```csharp
[HarmonyPatch(typeof(SaveSystem), nameof(SaveSystem.Load))]
internal static class SaveFinalizerPatch
{
	[HarmonyFinalizer]
	private static Exception Finalizer(Exception __exception, ref SaveData __result)
	{
		if (__exception != null)
		{
			__result = SaveData.CreateDefault();
			return null; // Suppress the exception and return default data
		}
		return null;
	}
}
```

### 4. Transpiler (`[HarmonyTranspiler]`)

Rewrites the target method's IL instructions **at build time** using `IEnumerable<CodeInstruction>` (optionally accepting `ILGenerator` and `MethodBase`). Because it runs in the .NET 8 worker during build, the shipped IL2CPP binary has zero runtime IL generation overhead.

```csharp
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

[HarmonyPatch(typeof(PhysicsTuning), nameof(PhysicsTuning.GetGravity))]
internal static class GravityTranspilerPatch
{
	[HarmonyTranspiler]
	private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		return new CodeMatcher(instructions)
			.MatchForward(false, new CodeMatch(OpCodes.Ldc_R4, 9.81f))
			.SetOperandAndAdvance(1.62f) // Moon gravity!
			.InstructionEnumeration();
	}
}
```

### 5. ReversePatch (`[HarmonyReversePatch]`)

Copies a target method's IL into your own static stub method so you can call the original implementation directly (even if it's private or patched elsewhere). You can also attach a nested/sibling transpiler method named `<StubName>*` to customize the copied IL.

```csharp
[HarmonyPatch(typeof(LegacyMath), "InternalHash")]
internal static class LegacyMathReversePatch
{
	[HarmonyReversePatch(HarmonyReversePatchType.Original)]
	public static int CallOriginalHash(object instance, string input)
	{
		// Stub body is replaced at build time with a direct call to the frozen original IL
		throw new System.NotImplementedException("Replaced by HarmonyAot");
	}
}
```

> [!TIP]
> By default, reverse patches capture clean **Original** IL before other patches run. To capture a **Snapshot** that includes prior transpilers, use `HarmonyReversePatchType.Snapshot` and list the patch ID in `HARMONYAOT_REVERSE_SNAPSHOTS` (or `--reverse-snapshot`).
> Non-generic targets also support ordinary writable `ref` returns with matching signatures; pointer, readonly or modified ref returns and generic targets are not supported.

---

## 💉 Parameter Injection Cheat Sheet

HarmonyAot resolves special parameter names and attributes at build time and emits direct IL loads/stores:

| Parameter | Allowed In | Type / Ref Rules | What It Injects |
| :--- | :--- | :--- | :--- |
| `__instance` | Prefix, Postfix, Finalizer | On instance targets: declaring type or assignable (`ref` requires exact type or `object`). On static targets: `object` (`null`). | The `this` instance of the target method. |
| `__result` | Prefix, Postfix, Finalizer | Invalid on `void` targets. By-value: assignable from return type. `ref`/`out`: exact return type or `object`. | The method's return value. |
| `__resultRef` | Prefix, Postfix, Finalizer | `ref RefResult<T>` matching a `ref T` return target. | Mutable reference to a by-ref return value. |
| `__state` | Prefix (`ref`/`out`), Postfix, Finalizer | Any type; must match across Prefix and Postfix/Finalizer in the **same patch class**. | Per-invocation state shared between Prefix and Postfix/Finalizer. |
| `__args` | Prefix, Postfix, Finalizer | `object[]` by-value only. | Array of all target arguments; edits are written back to parameters after the patch call. |
| `__runOriginal` | Prefix, Postfix, Finalizer | `bool` by-value only. | `true` if the original method will run / ran; `false` if skipped by a Prefix. |
| `__originalMethod` | Prefix, Postfix, Finalizer | `MethodBase`, `MethodInfo` (not on `.ctor`), or `object`, by-value only. | Reflection handle to the target method (via AOT-safe `ldtoken`). |
| `__exception` | **Finalizer only** | By-value: `Exception` or `object`. By-ref: exact `ref System.Exception`. | Exception thrown by Prefixes, Original, or Postfixes (`null` if none). |
| `___fieldName` | Prefix, Postfix, Finalizer | Exact field type (by-value or `ref`/`out`). Walks base types. Instance fields disallowed on static targets. | Reads/writes a private or public field by name. |
| `___<index>` | Prefix, Postfix, Finalizer | Exact field type (by-value or `ref`/`out`). | Reads/writes a declared field by 0-based declaration index. |
| `__0`, `__1`, ... | Prefix, Postfix, Finalizer | Target parameter type (`ref`/`out` requires exact type; by-value allows assignable). | Target argument by 0-based position. |
| *Named parameter* | Prefix, Postfix, Finalizer | Matches target parameter name (`ref`/`out` requires exact type). | Target argument by name. |
| `[HarmonyArgument]` | Parameter, Method, or Class | Maps index or original name to a custom parameter name; parameter-level takes precedence. | Aliases renamed or obfuscated target parameters. |
| `[HarmonyDelegate]` | Parameter | Delegate type bound to an accessible method on a non-generic type. | Emits `ldftn`/`ldvirtftn` + `newobj` directly—zero runtime reflection. |

---

## 🧭 Ordering, Lifecycle & Resilience

### Ordering (`Priority`, `Before`, `After`)

Control execution order when multiple patches target the same method:

```csharp
[HarmonyPatch(typeof(Combat), nameof(Combat.RollHit))]
internal static class CombatOrderPatch
{
	[HarmonyPrefix]
	[HarmonyPriority(Priority.High)]         // Last=0 .. Normal=400 (default) .. First=800
	[HarmonyBefore("com.other.mod")]
	[HarmonyAfter("com.core.mod")]
	private static void Prefix() { }
}
```

Patches are topologically sorted by `Priority` (descending), registration order (ascending), and `Before`/`After` constraints. If a cycle exists, HarmonyAot logs a warning and breaks it deterministically.

### Lifecycle Hooks (`[HarmonyPrepare]` & `[HarmonyCleanup]`)

- **`[HarmonyPrepare]`**: Return `bool` (`false` skips the patch). Runs once at the class level (`MethodBase == null`) and again per resolved target method.
- **`[HarmonyCleanup]`**: Runs after weaving (or when a patch is skipped/fails). Can accept `MethodBase`, `Harmony`, and `Exception`.
- **Transactional rollback**: If a patch class defines `Cleanup` and weaving fails for a target, HarmonyAot rolls back the target method's IL and invokes `Cleanup` with the exception. Returning `null` from `Cleanup` suppresses the build error while leaving the original IL untouched.

> [!WARNING]
> On IL2CPP builds, `Prepare`, `Cleanup`, `TargetMethod(s)`, and `Transpiler` run **at build time** inside a pure-managed sandbox. They must **not** reference `UnityEngine*`, `UnityEditor*`, `Assembly-CSharp`, `MelonLoader`, or P/Invoke methods.

### Categories (`[HarmonyPatchCategory]`)

Tag a patch class or method with `[HarmonyPatchCategory("Debug")]`. At build time, set `HARMONYAOT_PATCH_CATEGORY=Debug` (or `--category Debug`) to weave only that category, or `@uncategorized` (`--category ""`) for uncategorized patches only.

### Optional Patches (`[HarmonyAotOptional]`)

By default, a missing target type/method fails the IL2CPP build so broken patches never slip into a release silently. Mark a class or method with **`[HarmonyAotOptional]`** when targeting optional plugins or version-dependent APIs—missing targets downgrade from build errors to warnings (`status: "skipped"` in the JSON report).

---

## ⚙️ AOT-Specific Extensions

When standard method-entry patching isn't enough (for example, intercepting a call site inside a specific assembly or catching direct field writes without a setter), HarmonyAot provides two module-wide IL rewrite attributes:

### `[HarmonyAotReplaceCall]`

Rewrites every matching `call` / `callvirt` instruction across `scopeAssembly` into a direct `call` to your static replacement method.

```csharp
using HarmonyAot;

internal static class TimeInterceptor
{
	// Signature must match the exact evaluation stack:
	// - Instance target: (DeclaringType instance, arg0, arg1, ...) -> ReturnType
	// - Static target:   (arg0, arg1, ...) -> ReturnType
	[HarmonyAotReplaceCall("Assembly-CSharp", "UnityEngine.Time", "get_deltaTime")]
	public static float ReplaceDeltaTime()
	{
		return 1f / 60f; // Fixed timestep inside Assembly-CSharp
	}
}
```

Overloaded targets can specify parameter type full names as trailing `params string[]` arguments: `[HarmonyAotReplaceCall("Assembly-CSharp", "System.IO.File", "ReadAllText", "System.String")]`.

### `[HarmonyAotReplaceFieldStore]`

Rewrites every matching `stfld` / `stsfld` instruction across `scopeAssembly` into a `call` to your `static void` replacement method.

```csharp
using HarmonyAot;

internal static class HealthGuard
{
	// Instance field: static void Handler(DeclaringType instance, FieldType value)
	// Static field:   static void Handler(FieldType value)
	[HarmonyAotReplaceFieldStore("Assembly-CSharp", "Game.Player", "_hp")]
	public static void OnSetHp(Game.Player instance, int value)
	{
		// Clamp or log before writing (avoid writing the same field inside the same scoped assembly!)
	}
}
```

> [!NOTE]
> Both attributes can be applied multiple times (`AllowMultiple = true`) and skip frozen reverse-patch helpers (`__HarmonyAotReverseFrozen_*`) automatically. They are AOT build-time rewrites—they are **not** executed by desktop `0Harmony.dll`.

---

## 🛠️ Runtime APIs & Helpers

### Runtime Toggling on IL2CPP (`HARMONYAOT_SWITCHABLE_PATCHES`)

Normally, woven patches are **build-time-fixed** for zero runtime overhead. If you need to enable or disable a patch at runtime on IL2CPP:

1. Declare its patch ID in `HARMONYAOT_SWITCHABLE_PATCHES` (or `--switchable-patch`) during the build.
2. At runtime, toggle it using familiar `Harmony` APIs (`PatchAll`, `PatchCategory`, `PatchAllUncategorized`, `UnpatchAll`, `UnpatchSelf`, `Unpatch`, `UnpatchCategory`, `PatchClassProcessor.Patch/Unpatch`, `CreateAndPatchAll`)—under the hood they call `PlayerPatchRegistry.Set(...)`.

```csharp
// Works on IL2CPP when "com.example.debug" was listed in HARMONYAOT_SWITCHABLE_PATCHES
var harmony = new Harmony("com.example.debug");
harmony.UnpatchSelf();   // Disables the woven guards atomically
harmony.PatchAll();      // Re-enables them
```

`PlayerPatchRegistry.Capture()` takes a lock-free `bool[]` snapshot once per method invocation, preventing mid-call tearing between Prefix, Postfix, and Finalizer. Metadata queries (`Harmony.HasAnyPatches`, `GetPatchInfo`, `GetPatchedMethods`, `GetAllPatchedMethods`, `GetOriginalMethod`, `GetMethodFromStackframe`, `VersionInfo`) also work on IL2CPP via generated `[PlayerPatchManifest]` registrations.

> [!WARNING]
> Calling `Unpatch`/`PatchAll` on a patch ID that was **not** declared in `HARMONYAOT_SWITCHABLE_PATCHES` throws `NotSupportedException` at runtime. Also, at most **one** switchable Transpiler is allowed per target method, and it cannot share a target with switchable Prefix/Postfix/Finalizer patches.

### `Traverse` & `AccessTools`

- **`Traverse` / `Traverse<T>`**: Fluent reflection access, provided target members and reflection metadata are preserved.
- **`AccessTools`, `AccessToolsExtensions`, `SymbolExtensions`, `IteratorBodyLookup`**: Reflection lookup utilities; support varies by method.
- **`AccessTools.MethodDelegate<TDelegate>`**: Uses `Delegate.CreateDelegate` on IL2CPP (rejects non-virtual calls to virtual methods and non-null `delegateArgs`).

### Build-Time Rewritten FieldRef Accessors

On AOT, nine statically resolvable forms are rewritten to real `ldflda`/`ldsflda` field addresses:

- `FieldRefAccess<T,F>(string)` and `StructFieldRefAccess<T,F>(string)` return delegates; `StaticFieldRefAccess<T,F>(string)` returns `ref F`.
- `FieldRefAccess<T,F>(T,string)` and `StructFieldRefAccess<T,F>(ref T,string)` return `ref F` directly.
- `FieldRefAccess<F>(Type,string)` and `FieldRefAccess<F>(string)` return `FieldRef<object,F>`; `StaticFieldRefAccess<F>(Type,string)` and `StaticFieldRefAccess<F>(string)` return `ref F`.

```csharp
// Rewritten at build time into direct field-address IL
static readonly AccessTools.FieldRef<Player, int> HpRef =
	AccessTools.FieldRefAccess<Player, int>("_hp");

void Heal(Player player) => HpRef(player) += 25;
```

> [!WARNING]
> Field names must be immediate string literals. `Type` forms require `typeof(T)` directly at the call; single-string forms require the unique full reflection name `Namespace.Type:field` (`+` for nested types). All `FieldInfo` overloads are unsupported. Fields must have the exact `F` type, be writable and non-constant, and be declared by an accessible non-generic type in a writable input assembly. Inherited class fields are supported; lookup stops at the first matching declaration. Struct fields must be declared on the struct itself. Scanned calls that cannot be rewritten fail the build; only an actual call reaching an unreplaced facade stub throws `NotSupportedException` at runtime.

### `FastAccess`, `MethodInvoker` & `DelegateTypeFactory`

Provided on IL2CPP as AOT-safe reflection-backed wrappers (`FastInvokeHandler`, `InstantiationHandler<T>`, `DelegateTypeFactory.RegisterDelegateType`). Unsupported AOT patterns (open generics, by-ref/pointer returns, struct instance methods, pointer/byref-like arguments, static/readonly/struct field setters, virtual/indexed properties) throw explicit exceptions instead of failing silently.

### Transpiler & Diagnostic Helpers

`CodeInstruction`, `CodeMatch`, `CodeMatcher`, `Code` (static opcode builders + `Code.Operand`), `Transpilers` (`NoOp`, `MethodReplacer`, `Manipulator`, `DebugLogger`), `FileLog`, and `HarmonyException` (`GetInstructions`, `GetErrorOffset`, `GetErrorIndex`) are all available under `HarmonyLib`.

---

## 🚩 AOT Limitations & Troubleshooting

| Symptom / Error | Likely Cause | How to Fix |
| :--- | :--- | :--- |
| Build fails: *"Runtime Harmony.Patch / ReversePatch / CreateReversePatcher calls are not supported"* | Patch code calls `harmony.Patch(...)` or `CreateReversePatcher(...)` directly. | Replace dynamic calls with declarative `[HarmonyPatch]` / `[HarmonyReversePatch]` attributes. |
| Build fails: *"Target type or method not found"* | Typo in type/method name, wrong overload, or optional dependency absent. | Check full type name (use `+` for nested types), add `[HarmonyAotTargetParameterTypes]`, or mark with `[HarmonyAotOptional]`. |
| Build fails inside `Prepare`, `Cleanup`, `TargetMethod`, or `Transpiler` | Build-time hook references `UnityEngine*`, `UnityEditor*`, `Assembly-CSharp`, `MelonLoader`, or a P/Invoke method. | Keep build-time hooks pure managed C# using only BCL + `HarmonyLib` reflection APIs. |
| Build fails: *"rebuild from clean managed assemblies"* | Assemblies were already woven with a different `HARMONYAOT_*` configuration stamp. | Clean `Library/Bee/PlayerScriptAssemblies` (or do a clean Unity build) before changing env vars. |
| Build fails on `.ctor` patch | Constructor has multiple `this`/`base` calls, or a branch / `try-catch` crosses the initializer call. | Patch a post-initialization helper method instead, or use a Transpiler. |
| Build fails on closed generic target | `TargetMethod(s)` returned a constructed generic type or method (e.g., `List<int>.Add`). | Target non-generic methods or use `[HarmonyAotReplaceCall]` at the call site. |
| Build fails on Transpiler `CallClosure` | Closure captures local variables or instance state. | Make the delegate stateless (no captured variables) or extract a `static` helper method. |
| Runtime `NotSupportedException` on `Unpatch` / `PatchAll` (IL2CPP) | Patch ID was woven as build-time-fixed, or you tried to partially toggle a shared switch group. | Add the patch ID to `HARMONYAOT_SWITCHABLE_PATCHES` (`--switchable-patch`) and toggle the whole group. |
| Field accessor build error or runtime `NotSupportedException` | A scanned call cannot be safely rewritten, or an unscanned call reached the facade stub. | Use the supported literal forms and exact writable field types above; inspect the build diagnostic. Reflection helpers do not provide a writable field address. |
| Build fails: *"HarmonyAot needs the .NET 8 SDK"* | `dotnet` CLI / .NET 8 SDK is missing or not on `PATH` on the build host. | Install the .NET 8 SDK and restart Unity so it picks up the updated `PATH`. |

---

## ➡️ Next Steps

- Haven't set up your project or CLI workflow yet? See **[Getting Started](getting-started.md)**.
- Curious how the Cecil IL weaver, manifests, and build sandbox work under the hood? Read the **[Developer Guide](developer-guide.md)**.
