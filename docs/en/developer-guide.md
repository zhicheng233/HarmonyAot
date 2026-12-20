[🏠 README](../../README.md) · [⚡ Getting Started](getting-started.md) · [📖 User Guide](user-guide.md) · **🛠️ Developer Guide** | [简体中文](../zh-CN/developer-guide.md)

# 🛠️ HarmonyAot Developer Guide

This guide explains how HarmonyAot works under the hood—from Unity build hooks and the .NET 8 Cecil weaving worker to IL generation, AOT-safe runtime manifests, contributor extension points, and verification suites.

---

## 🏗️ Architecture Overview & Module Map

HarmonyAot uses a **dual-backend architecture** so the same patch source compiles and behaves consistently across JIT and AOT targets:

- **Unity Editor & Desktop (Mono / JIT):** Patch assemblies compile against the real bundled `0Harmony.dll`. `HarmonyAotRuntime` discovers assemblies marked with `[HarmonyAotPatchAssembly("id")]` at startup and applies them via `Harmony.PatchAll(assembly)`.
- **IL2CPP Players (Android / iOS / Standalone AOT):** Patch assemblies compile against HarmonyAot's zero-dependency `HarmonyLib` facade in `Annotations/`. At build time, `HarmonyAotBuildProcessor` invokes an out-of-process **.NET 8 Worker** (`Tools/HarmonyAot.Worker`) that weaves IL directly with `Mono.Cecil` before IL2CPP converts managed assemblies to C++. At runtime, zero JIT or `Reflection.Emit` is used.

### Module Map

| Module / Directory | Assembly / Project | Target Platforms | Responsibility |
| :--- | :--- | :--- | :--- |
| `Assets/Plugins/HarmonyAot/Annotations/` | `HarmonyAot.Annotations.asmdef` (`noEngineReferences: true`) | Editor, Android, iOS, Desktop | Always-compiled `HarmonyAot.*` marker/rewrite attributes; conditionally compiled `HarmonyLib` 2.x facade, `Traverse`, `FastAccess`, `AdvancedAccess`, IL helpers (`CodeMatcher`, `Code`), and `PlayerPatchRegistry`. |
| `Assets/Plugins/HarmonyAot/Runtime/` | `HarmonyAot.Runtime.asmdef` (refs `Annotations` + `0Harmony.dll`) | Editor, Desktop (excluded on Android/iOS) | `HarmonyAotRuntime` (`[RuntimeInitializeOnLoadMethod(BeforeSceneLoad)]`) auto-installs/rolls back marked patch assemblies on JIT backends. |
| `Assets/Plugins/HarmonyAot/Editor/` | `HarmonyAot.Editor.asmdef` (refs `Runtime`) | Editor only | `HarmonyAotBuildProcessor` (`IPreprocessBuildWithReport`, `IPostBuildPlayerScriptDLLs`, `IUnityLinkerProcessor`, `callbackOrder = -975`) and `HarmonyAotEditorLifecycle` (Domain Reload / Play Mode cleanup). |
| `Assets/Plugins/HarmonyAot/CodeGen/` | `HarmonyAot.CodeGen.asmdef` (`noEngineReferences: true`, `autoReferenced: false`) | Editor (empty in Unity unless `HARMONYAOT_WORKER`) | All 10 build-time IL weaving, reflection sandbox, lifecycle, accessor, and manifest generator files. Compiled by `Tools/HarmonyAot.Worker`. |
| `Assets/Plugins/HarmonyAot/Templates/` | *(template text)* | N/A | `HarmonyAotPatchTemplate.cs.txt` dual-backend starter template. |
| `Tools/HarmonyAot.Worker/` | `HarmonyAot.Worker.csproj` (`net8.0`, defines `HARMONYAOT_WORKER`) | Host build machine (.NET 8 SDK) | CLI wrapper (`Program.cs`) that links `CodeGen/*.cs` and `Unity.Cecil.dll`, stages `--patch` DLLs, runs `HarmonyAotDirectoryWeaver.Weave()`, and emits JSON reports. |
| `Tests/HarmonyAot.*` | `Compatibility`, `CodeGen.Smoke`, `Runtime.Smoke` | Host (.NET 8 + PowerShell) | Behavioral parity suite against real `0Harmony.dll`, end-to-end CodeGen smoke fixtures, and runtime bootstrap smoke tests. |

### Assembly & Backend Dependency Graph

```mermaid
flowchart LR
    subgraph UserMod["Patch Assembly (User Code)"]
        PatchCode["Patch Classes"]
    end

    subgraph UnityAsm["Unity Assemblies"]
        Annotations["HarmonyAot.Annotations\n(Always: HarmonyAot.*\nFacade: HarmonyLib.*)"]
        Runtime["HarmonyAot.Runtime\n(Editor + Desktop only)"]
        ZeroHarmony["0Harmony.dll\n(Editor + Desktop only)"]
        EditorAsm["HarmonyAot.Editor\n(BuildProcessor + Lifecycle)"]
    end

    subgraph BuildHost["External .NET 8 Host"]
        Worker["Tools/HarmonyAot.Worker\n(HARMONYAOT_WORKER)"]
        CodeGen["CodeGen/*.cs + Unity.Cecil"]
    end

    PatchCode --> Annotations
    PatchCode -. "Editor / Desktop" .-> ZeroHarmony
    Runtime --> Annotations
    Runtime --> ZeroHarmony
    EditorAsm --> Runtime
    EditorAsm -- "IL2CPP Build\n(dotnet run)" --> Worker
    Worker --> CodeGen
```

### Dual-Backend Conditional Compilation

HarmonyAot relies on two preprocessor guards to cleanly separate JIT, AOT facade, and build-time worker compilation:

| Preprocessor Condition | Scope | Effect |
| :--- | :--- | :--- |
| `#if UNITY_ANDROID \|\| UNITY_IOS \|\| HARMONYAOT_STANDALONE_FACADE` | `Annotations/` (`HarmonyAttributes.cs`, `HarmonyMetadata.cs`, `AdvancedAccess.cs`, `FastAccess.cs`, `Traverse.cs`, `ReflectionExtras.cs`, `HarmonyException.cs`, `Code.cs`, `PlayerPatchRegistry.cs`) | Exposes the `HarmonyLib` 2.x-compatible API facade and `HarmonyAot.PlayerPatchRegistry` on AOT targets. On Editor/Desktop (where this guard is false), `0Harmony.dll` provides `HarmonyLib` instead. |
| `#if HARMONYAOT_WORKER` | All 10 `.cs` files under `CodeGen/` | Compiles empty inside Unity's Editor compiler (avoiding Unity/Mono API mismatches), while `Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj` defines `HARMONYAOT_WORKER` on `net8.0` to gain full `AssemblyLoadContext` and `DynamicMethod` support. |

> [!NOTE]
> `HarmonyAot.Annotations` sets `noEngineReferences: true`. Even its internal `[Preserve]` attribute (`HarmonyAot.PreserveAttribute`) is declared locally—UnityLinker honors any attribute named `PreserveAttribute` regardless of namespace, keeping `Annotations` free of `UnityEngine` references.

---

## ⚙️ Build-Time IL Weaving Pipeline

During an IL2CPP build, `HarmonyAotBuildProcessor` runs the worker at two hooks:
1. **`OnPostBuildPlayerScriptDLLs`**: weaves `Library/Bee/PlayerScriptAssemblies` and writes `Library/HarmonyAot/player-script.json`.
2. **`GenerateAdditionalLinkXmlFile` (`IUnityLinkerProcessor`)**: weaves `data.inputDirectory` (when DLLs are present) and writes `Library/HarmonyAot/unity-linker.json`, returning `null` for additional link XML.

Both hooks invoke `HarmonyAotDirectoryWeaver.Weave(HarmonyAotWeaveOptions)`, which executes a deterministic **12-stage pipeline**:

```mermaid
flowchart TD
    S0["Load AssemblyCatalog\n& Verify WeaveStamp"] --> S1["1. ScanPatchAssemblies\n(Attributes, Categories, Priority)"]
    S1 --> S2["2. RejectRuntimeHarmonyCalls\n(Forbid Harmony.Patch / ReversePatch)"]
    S2 --> S3["3. PlanLifecycle\n(Class Prepare, Target Resolution, MethodType 1-6)"]
    S3 --> S4["4. ConfigureSwitches\n(Sort SwitchablePatches -> SwitchIndex 0..N-1)"]
    S4 --> S5["5. ApplyReversePatches\n(Snapshot Clean Original IL First)"]
    S5 --> S6["6. ApplyMethodPatches\n(Per-Target Prepare -> Topo Sort -> Transpiler -> Prefix/Postfix/Finalizer -> Cleanup)"]
    S6 --> S7["7. ApplyCallReplacements &\nApplyFieldStoreReplacements"]
    S7 --> S8["8. Final Class-Level Cleanup Pass"]
    S8 --> S9["9. PatchRegistryGenerator.Emit()\n(AOT-Safe ldtoken Manifests)"]
    S9 --> S10["10. AccessorGenerator.Apply()\n(Compile-Time FieldRefAccess Rewrites)"]
    S10 --> S11["11. StripPatchMetadata\n(Remove Harmony* Attrs & Unused Annotations Ref)"]
    S11 --> S12["12. Write WeaveStamp &\nAtomic Two-Phase catalog.Commit()"]
```

### The 12 Pipeline Stages

1. **`ScanPatchAssemblies`**: Finds assemblies carrying `[HarmonyAotPatchAssembly(id)]`; scans types and methods with `[HarmonyPatch]`, `[HarmonyPatchAll]`, `[HarmonyAotReplaceCall]`, or `[HarmonyAotReplaceFieldStore]`; filters by `PatchCategory` (`[HarmonyPatchCategory]`); extracts target specs, `Priority` (default `400`), `Before`/`After`, `[HarmonyAotOptional]`, and auxiliary lifecycle/target providers (`Prepare`, `Cleanup`, `TargetMethod`, `TargetMethods`).
2. **`RejectRuntimeHarmonyCalls`**: Fails the build if non-facade patch code calls `Harmony.Patch`, `CreateReversePatcher`, or `ReversePatch`.
3. **`PlanLifecycle`**: Runs class-level `Prepare(null)`, resolves targets (including `MethodType` 1–6: `Getter`, `Setter`, `.ctor`, `.cctor`, `Enumerator` `MoveNext`, `Async` `MoveNext`, `[HarmonyPatchAll]`, and build-time `TargetMethod`/`TargetMethods`), and triggers class-level `Cleanup` on skip or error.
4. **`ConfigureSwitches`**: Deduplicates and ordinal-sorts `SwitchablePatches`, assigns `SwitchIndex = 0..N-1`, and locates `HarmonyAot.PlayerPatchRegistry.Capture()`.
5. **`ApplyReversePatches`**: Runs **before** ordinary patches so reverse patches always capture clean, unpatched original IL.
6. **`ApplyMethodPatches`**: Groups ordinary patches by target method; invokes per-target `Prepare`; topologically sorts patches (`Priority` descending, `RegistrationIndex` ascending, `Before`/`After` constraints, breaking cycles with a warning); clones the original body for rollback if any patch has `Cleanup`; runs `TranspilerVariantWeaver` (if switchable) or `TranspilerWeaver.Pipeline`, followed by `MethodWeaver.WeaveConstructor` or `WeaveMethod`; runs per-target `Cleanup` (which can suppress/replace errors and roll back the body); records metadata in `PatchRegistryGenerator`.
7. **`ApplyCallReplacements` & `ApplyFieldStoreReplacements`**: Rewrites matching `call`/`callvirt` and `stfld`/`stsfld` instructions across the scoped module (skipping `__HarmonyAotReverseFrozen_*` helpers).
8. **Final Class-Level `Cleanup` Pass**: Invokes remaining class-level `Cleanup` hooks after all targets are processed.
9. **`registry.Emit()`**: Emits runtime patch manifest types and assembly attributes for all applied patches.
10. **`AccessorGenerator.Apply`**: Rewrites `AccessTools.*FieldRefAccess` calls across all writable (non-`PatchOnly`) assemblies.
11. **`StripPatchMetadata`**: When `StripPatchMetadata` is `true` (default), strips `HarmonyLib.Harmony*` and `HarmonyAot.HarmonyAot*` custom attributes from non-`PatchOnly` patch assemblies and removes the `HarmonyAot.Annotations` assembly reference if no signatures or IL still reference it (emitting a warning if retained).
12. **Stamp & `catalog.Commit`**: Embeds `HarmonyAot.Build.Configuration.v1` into every non-`PatchOnly` participating assembly and commits changed assemblies atomically.

### `AssemblyCatalog`: Cecil In-Memory I/O & PDB Handling

- **Discovery & Resolution**: Seeds Cecil's `DefaultAssemblyResolver` with `ManagedDirectory`, `AdditionalSearchDirectories`, and the parent directories of explicit `PatchAssemblies`. Loads all top-level `*.dll` files in `ManagedDirectory` (`PatchOnly = false`, ordinal-sorted) plus any explicit `PatchAssemblies` located outside `ManagedDirectory` (`PatchOnly = true`).
- **In-Memory Reading**: Uses `AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = _resolver, InMemory = true, ReadSymbols = false })`. Native/non-CLI DLLs throwing `BadImageFormatException` are silently skipped; other read failures emit warnings.
- **Symbols / PDBs**: Cecil reads and writes with `ReadSymbols = false` / `WriteSymbols = false` (PDBs are not rewritten by Cecil). However, when `BuildTimeLoadContext` loads assemblies for reflection-based build-time hooks, it reads adjacent `.pdb` streams (`FileShare.ReadWrite | FileShare.Delete`) so stack traces from `Prepare`, `Cleanup`, `TargetMethod(s)`, and `Transpiler` retain line numbers.
- **Atomic Two-Phase Commit**: Changed non-`PatchOnly` assemblies are written to `*.harmonyaot.<guid>.tmp`, then swapped into place with `File.Replace(temp, path, backup)`. If any replacement fails, all `.bak` files are restored in reverse order; `.bak` files are deleted on success and `.tmp` files are cleaned up on failure.

### `BuildTimeLoadContext`: Reflection Isolation Sandbox

`BuildTimeLoadContext` is a collectible `AssemblyLoadContext` that loads managed assemblies from memory streams (preventing OS file locks on `Library/Bee/PlayerScriptAssemblies`). Before executing any build-time reflection hook (`Prepare`, `Cleanup`, `TargetMethod`, `TargetMethods`, `Transpiler`), `ValidatePureManaged` and `ValidateExecutionMethod` enforce a strict sandbox:

- Rejects assemblies referencing `Assembly-CSharp`, `MelonLoader`, `UnityEngine*`, or `UnityEditor*`.
- Recursively inspects same-assembly call graphs and rejects calls to `IsPInvokeImpl` methods.

### Idempotency & Configuration Stamp (`HarmonyAot.Build.Configuration.v1`)

To make repeated Unity build passes safe without double-weaving, HarmonyAot writes a private `EmbeddedResource` named `HarmonyAot.Build.Configuration.v1` into every non-`PatchOnly` participating assembly (changed assemblies and `[HarmonyAotPatchAssembly]` assemblies).

The stamp payload format is:

```text
<Base64(PatchCategory)>|<sorted SwitchablePatches>|<sorted ReverseSnapshots>|<StripPatchMetadata>
<sorted participant assembly FullNames>
```

On re-weave:
- If **any** loaded assembly carries the stamp, HarmonyAot verifies that **every** stamped assembly matches the expected payload byte-for-byte and that **no** new unstamped patch assembly has been introduced.
- **Exact match**: returns immediately as a clean no-op (`Success = true`).
- **Drift detected**: fails the build with an error instructing you to `"rebuild from clean managed assemblies"`.

---

## 🔬 Inside the Weavers

### 1. `MethodWeaver` (Prefix, Postfix & Finalizer)

Before emitting calls, `PreparePatchVisibility` promotes patch methods and their declaring/enclosing types to `Public`/`NestedPublic` so target assemblies can emit direct `call` instructions across assembly boundaries.

#### Ordinary Methods vs. Instance Constructors

- **Ordinary methods (`WeaveMethod`)**: Moves the original method body into a private sibling helper named `__HarmonyAotOriginal_<SanitizedName>_<FNV1aHash>` (remapping generic parameters, locals, branch targets, and exception handlers), then replaces the target method body with a generated wrapper.
- **Instance constructors (`WeaveConstructor`)**: Because the CLR/IL2CPP requires `readonly` field assignments to remain inside the constructor and requires `this`/`base` `.ctor` initialization before `this` is valid, `WeaveConstructor` keeps the `this`/`base` `.ctor` call and all preceding instructions intact. It verifies that **no branch or exception handler crosses** that initializer call, emits an empty marker `__HarmonyAotOriginal_.ctor_<hash>_ctor_<hash>`, and weaves the post-initializer tail in-place (rewriting internal `ret` instructions to `br postfixStart`).

#### Generated Wrapper Flow

```mermaid
flowchart TD
    A["1. Capture Switch Snapshot\n(PlayerPatchRegistry.Capture() if switchable)"] --> B["2. Init Locals\n(__result, runOriginal=true, __state, __exception, __args)"]
    B --> C["3. Enter try Block\n(if Finalizers present)"]
    C --> D["4. Run Prefixes\n(Switch-guarded; skip bool/ref/out/ref-type prefixes if runOriginal==false)"]
    D --> E{"runOriginal == true?"}
    E -- Yes --> F["5. Call __HarmonyAotOriginal_*\n(or run .ctor tail)"]
    E -- No --> G["6. Run Postfixes\n(Void postfixes first, then Pass-through postfixes)"]
    F --> G
    G --> H["7. Run Finalizers\n(Normal exit -> leave finish;\ncatch Exception -> inner try/catch per finalizer,\nrethrow if unchanged)"]
    H --> I["8. Rethrow non-null __exception\nor Return __result (with null-ref guard for ref returns)"]
```

#### Parameter Binding Summary

| Special Parameter / Convention | Binding Behavior & Rules |
| :--- | :--- |
| `__instance` | On static targets: must be `object` (`null`). On instance targets: `object` or assignable from declaring type; `ref`/`out` requires exact declaring type or `object` (box/unbox round-trip). |
| `__result` | Disallowed on `void` targets. By-value allows assignable types; `ref`/`out` requires exact return type or `object` (boxed round-trip). |
| `__resultRef` | Must be `ref RefResult<T>` matching a by-ref (`ref T`) return target. |
| `__args` | `object[]` by-value only; `EmitWriteBackArgs` copies modified elements back to target arguments after each patch call. |
| `__state` | Shared per patch declaring type across Prefix/Postfix/Finalizer. Prefix must declare `ref` or `out`; Postfix/Finalizer require a Prefix in the same class declaring `__state` with the same type. |
| `__runOriginal` | `bool` by-value only. |
| `__originalMethod` | `MethodBase`, `MethodInfo` (disallowed on `.ctor`), or `object` (by-value only), loaded via `ldtoken` + `MethodBase.GetMethodFromHandle`. |
| `__exception` | Finalizer only. `ref` must be exact `ref System.Exception`; by-value allows `Exception` or `object`. |
| `___fieldName` / `___<index>` | Resolves field by name (walking base types) or declared index (`ldfld`/`ldflda`/`ldsfld`/`ldsflda`). Exact field type required; instance fields disallowed on static targets. |
| `__0`, `__1`, ... & `[HarmonyArgument]` | Positional or remapped target parameters (param-level `[HarmonyArgument]` overrides method/class-level). `ref`/`out` requires exact type. |
| `[HarmonyDelegate]` | Emits `ldftn`/`ldvirtftn` + `newobj` delegate directly for accessible methods on non-generic declaring types. |

> [!TIP]
> **Transactional Rollback**: When any patch class targeting a method defines a `Cleanup` hook, `ApplyMethodPatches` clones the target's original `MethodBody` beforehand. If weaving fails, `Cleanup` receives the exception; if `Cleanup` suppresses it (returns `null`), the target method is rolled back cleanly to its original IL.

---

### 2. `TranspilerWeaver` & `TranspilerVariantWeaver`

#### Build-Time Transpilers (`TranspilerWeaver`)

`TranspilerWeaver.Pipeline` bridges Cecil IL and standard Harmony 2.x transpilers at build time:
1. `ReflectionInstructionStream` translates Cecil instructions, locals (allocated through a dummy `DynamicMethod.GetILGenerator()`), branch labels, and exception blocks (`BeginExceptionBlock`, `BeginExceptFilterBlock`, `BeginCatchBlock`, `BeginFinallyBlock`, `BeginFaultBlock`, `EndExceptionBlock`) into `HarmonyLib.CodeInstruction` instances.
2. Invokes each static transpiler inside `BuildTimeLoadContext`.
3. Translates the returned `IEnumerable<CodeInstruction>` back into Cecil IL, expands short branches (`*.s`) to long forms, rebuilds the exception handler table, validates the resulting body (`ValidateMethodBody`), and emits a private marker `__HarmonyAotTranspiler_<FNV1aHash>`.

- **`CallClosure` support**: `Delegate` operands are supported only for stateless compiler-generated nested display-class singletons, lowered to a `__HarmonyAotClosure_<token>` bridge.
- **Hard limits**: Cannot represent open generic types, exception handler clauses with gaps, or unused `DeclareLocal` gaps before an emitted local.

#### Runtime-Switchable Transpilers (`TranspilerVariantWeaver`)

Because IL cannot be rewritten at runtime on IL2CPP, a switchable transpiler (assigned `SwitchIndex >= 0`) is implemented via **two-variant code generation**:
1. Clones the target method into two private helpers:
   - `__HarmonyAotTranspilerVariant_<targetHash>_<idHash>_disabled`: woven with all *other* fixed transpilers only.
   - `__HarmonyAotTranspilerVariant_<targetHash>_<idHash>_enabled`: woven with *all* transpilers including the switchable one.
2. Replaces the target body with a lightweight dispatcher that calls `PlayerPatchRegistry.Capture()`, checks `snapshot[SwitchIndex]` (defaulting to enabled if `snapshot == null` or out of bounds), and dispatches to the enabled or disabled helper.

> [!WARNING]
> **Switchable Transpiler Constraints**: At most **1** switchable transpiler is allowed per target; it cannot share a target with a switchable Prefix, Postfix, or Finalizer; and the target must be **non-constructor** and **non-generic** (neither the method nor any enclosing type may be generic).

---

### 3. `ReversePatchWeaver`

`ReversePatchWeaver.Apply` runs in Stage 5—strictly before ordinary patches—so reverse patches can snapshot clean original IL:
1. Clones the clean target body into a private helper on the target type: `__HarmonyAotReverseFrozen_<hash>_Original` (for `HarmonyReversePatchType.Original`) or `__HarmonyAotReverseFrozen_<hash>_Snapshot_<hash>` (when the patch ID is listed in `ReverseSnapshots`).
2. Runs any prior-registered transpilers (for `Snapshot` mode) plus an optional local transpiler method (`<StubName>*` returning `IEnumerable<CodeInstruction>`).
3. Emits a `public static` bridge `__HarmonyAotReverseBridge_*` on the target type (promoting the target type to public) so the patch assembly can call private/internal target internals legally.
4. Replaces the `[HarmonyReversePatch]` stub body with a direct `call` to the bridge.

**Constraints**: Target and declaring type must be non-generic. Matching ordinary writable `ref` returns are supported; pointer, readonly or modified ref returns are rejected. The bridge forwards the original address.

---

### 4. `AccessorGenerator`

Stage 10 scans writable (`!PatchOnly`) inputs for the nine literal `*FieldRefAccess` forms listed in the [user guide](user-guide.md#build-time-rewritten-fieldref-accessors). It validates the facade call, argument-producing instructions and control-flow boundaries before rewriting. `FieldInfo` forms and unsafe or unresolved scanned calls fail the build; an unreplaced facade stub throws only if actually reached at runtime.

Field lookup follows the input type through its base classes and stops at the first declaration. The exact field type must match, the declaration and enclosing types must be accessible and non-generic, and the declaring assembly must be writable. Readonly and constant fields are rejected; struct fields must be declared on the struct. A bridge on the actual declaring type emits `ldflda` or `ldsflda`; caller-side adapters preserve delegate receiver types and direct class access checks null. No reflective value copy substitutes for the address.

---

### 5. `PatchLifecycle` & `PatchRegistryGenerator` (Why Zero Runtime JIT Is Needed)

#### `PatchLifecycle`
- Caches **one** `BuildTimeLoadContext` per patch assembly for the entire `Weave()` run, preserving static fields between `Prepare` and `Cleanup`.
- Injects `MethodBase`, `HarmonyLib.Harmony(ownerId)`, and `Exception` (`Cleanup` only), and unwraps `TargetInvocationException` via `ExceptionDispatchInfo.Capture(...).Throw()`.

#### `PatchRegistryGenerator` & `PlayerPatchRegistry`
- Emits `internal static sealed class HarmonyAot.Generated.<HarmonyAotPatchManifest>` containing `public static void Register()`—both tagged with `[HarmonyAot.Preserve]` so IL2CPP Managed Stripping keeps them—and adds `[assembly: PlayerPatchManifest(typeof(HarmonyAot.Generated.<HarmonyAotPatchManifest>))]`.
- Inside `Register()`, loads target, patch, and replacement `MethodBase` handles using AOT-safe `ldtoken method` + `ldtoken declaringType` + `MethodBase.GetMethodFromHandle` (resolved against `module.TypeSystem.CoreLibrary`, never the worker's .NET 8 runtime!) and calls `PlayerPatchRegistry.Register(...)`.
- At runtime, `PlayerPatchRegistry` lazily discovers `[PlayerPatchManifest]` attributes across loaded assemblies.
- **`PlayerPatchRegistry.Capture()`** performs a lock-free `Volatile.Read(ref snapshot)` returning an immutable `bool[]` read **once** at method entry—preventing mid-call tearing between Prefix, Postfix, and Finalizer. Runtime toggling (`Set(...)`) uses copy-on-write array swaps and throws `NotSupportedException` if asked to toggle a fixed patch (`SwitchIndex < 0`) or partially toggle a shared switch group.

**Why zero runtime JIT / `Reflection.Emit` is needed on IL2CPP:**
Every dynamic reflection or IL-generation step (`Prepare`, `Cleanup`, `TargetMethod(s)`, `Transpiler`, `DynamicMethod` label allocation) executes strictly at build time in the .NET 8 worker. The shipped IL contains only static `call`, `ldtoken`, `ldftn`/`ldvirtftn`, `ldflda`/`ldsflda`, and `bool[]` array loads—all natively supported by IL2CPP.

---

## 🛠️ Extension Cookbook

Use these concrete entry points when extending HarmonyAot:

### 1. Adding a New Patch or IL Rewrite Attribute
1. **Declare the attribute** in `Assets/Plugins/HarmonyAot/Annotations/HarmonyAttributes.cs`:
   - Put HarmonyAot-specific attributes in `namespace HarmonyAot` (outside the facade `#if` guard so Desktop and AOT both see them).
   - Put Harmony 2.x-compatible attributes inside `#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE` under `namespace HarmonyLib`.
2. **Parse it during scanning** in `Assets/Plugins/HarmonyAot/CodeGen/HarmonyAotDirectoryWeaver.cs` inside `ScanPatchAssemblies(AssemblyCatalog, HarmonyAotWeaveResult, string)`.
3. **Wire a weaving stage** in `HarmonyAotDirectoryWeaver.Weave(HarmonyAotWeaveOptions)` (respecting ordering relative to `ApplyReversePatches`, `ApplyMethodPatches`, and `registry.Emit()`).
4. **Update metadata stripping** in `HarmonyAotDirectoryWeaver.IsPatchMetadata(string)` if the attribute should be stripped when `StripPatchMetadata` is enabled.

### 2. Adding a New Parameter Injection Binding
1. **Validate the binding** in `Assets/Plugins/HarmonyAot/CodeGen/MethodWeaver.cs` inside `ValidateBinding(MethodDefinition target, PatchMethod patch, ParameterDefinition parameter, bool finalizer)` (check target compatibility, `ref`/`out` legality, and exact vs. assignable types).
2. **Emit the IL load/store** in `MethodWeaver.cs` inside `EmitBinding(...)` (and initialize any required wrapper locals inside `WeaveMethod` / `WeaveConstructor`).
3. **Add parity tests** in `Tests/HarmonyAot.Compatibility/Cases.cs` or `AdvancedCases.cs` and `Tests/HarmonyAot.CodeGen.Smoke/`.

### 3. Adding a New Compile-Time `AccessTools` Rewrite
1. **Add the runtime stub** in `Assets/Plugins/HarmonyAot/Annotations/AdvancedAccess.cs` (inside `partial class AccessTools`) throwing `NotSupportedException` with a clear message if called without build-time rewriting.
2. **Add the rewrite dispatch** in `Assets/Plugins/HarmonyAot/CodeGen/AccessorGenerator.cs` inside `Apply(...)` and `Rewrite(...)` (validate instruction pattern, emit helper on target declaring type, and patch the caller's IL).
3. **Verify `PatchOnly` safety**: ensure the declaring type's assembly is writable (`!PatchOnly`) before emitting helpers.

### 4. Extending `Prepare` / `Cleanup` Lifecycle Injection
1. **Extend parameter binding** in `Assets/Plugins/HarmonyAot/CodeGen/PatchLifecycle.cs` inside `PatchLifecycle.Invoke(PatchMethod representative, string provider, MethodDefinition target, string targetPath, Exception failure, LifecycleRole role)`.
2. **Pass any new context** from `HarmonyAotDirectoryWeaver.PlanLifecycle`, `ApplyMethodPatches`, and `Cleanup` into `lifecycle.Invoke(...)`.
3. **Keep `BuildTimeLoadContext` pure managed**: any injected type must resolve cleanly inside the .NET 8 worker without requiring `UnityEngine`.

### 5. Updating the Weave Configuration Stamp Safely
Whenever you add a new `HarmonyAotWeaveOptions` flag or change generated IL shapes in a way that makes previously woven assemblies incompatible:
1. **Bump the resource name** in `Assets/Plugins/HarmonyAot/CodeGen/HarmonyAotDirectoryWeaver.cs`: change `WeaveStamp` from `"HarmonyAot.Build.Configuration.v1"` to `"HarmonyAot.Build.Configuration.v2"` (and increment on future schema changes).
2. **Include new options** in `BuildConfigurationStamp(HarmonyAotWeaveOptions)` (canonicalized and ordinal-sorted so equivalent option sets produce identical bytes).
3. **Verify idempotency**: run `Tests/HarmonyAot.CodeGen.Smoke` to confirm identical re-weaves remain no-ops and option drift fails fast.

---

## 🧪 Testing, Debugging & Known Sharp Edges

### Running the Build & Test Suites

Run all commands from the Unity project root:

```powershell
# 1. Build the .NET 8 build-time weaving worker
dotnet build Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj

# 2. Run the CodeGen smoke suite (weaving, rollback, sandboxing, invalid fixtures)
dotnet run --project Tests/HarmonyAot.CodeGen.Smoke/HarmonyAot.CodeGen.Smoke.csproj

# 3. Run the Runtime bootstrap smoke suite (Desktop/Editor auto-install & rollback)
dotnet run --project Tests/HarmonyAot.Runtime.Smoke/HarmonyAot.Runtime.Smoke.csproj

# 4. Run the Harmony 2.x behavioral & API parity comparison against 0Harmony.dll
powershell -NoProfile -File Tests/HarmonyAot.Compatibility/Compare.ps1
```

> [!NOTE]
> `Compare.ps1` compiles and executes the same fixture suite (`Cases.cs`, `AdvancedCases.cs`, `TranspilerCases.cs`, `ApiSurface.cs`) against real `0Harmony.dll` and against HarmonyAot-woven assemblies. Any behavioral difference fails the script; public API signature diffs are reported separately. Standalone .NET tests do not replace Unity Editor, UnityLinker, IL2CPP, or target-device verification.

#### Running the Standalone Worker CLI Directly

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

Exit codes: `0` = weave succeeded, `1` = weave completed with errors in the report, `2` = CLI argument or unhandled worker failure.

### Inspecting JSON Weave Reports

Unity IL2CPP builds write diagnostic reports to:
- `Library/HarmonyAot/player-script.json` (`OnPostBuildPlayerScriptDLLs`)
- `Library/HarmonyAot/unity-linker.json` (`IUnityLinkerProcessor`)

Key top-level JSON fields emitted by `HarmonyAotWeaveResult.WriteJson()`:
- **`success`**: `true` only when `errors` is empty.
- **`changedAssemblies`**: list of assemblies modified and committed on disk.
- **`entries`**: per-patch diagnostics containing `patchId`, `kind`, `source`, `target`, `status` (`applied`, `skipped`, `failed`, etc.), `matchCount`, `message`, `configuration` (`"pre-registered"` for switchable patches vs. `"build-time-fixed"`), and `enabled`.
- **`warnings` / `errors`**: actionable build messages (e.g., dropped ordering-cycle constraints, `[HarmonyAotOptional]` skips, or retained `HarmonyAot.Annotations` references).

### Known Architectural Sharp Edges

| Sharp Edge | Root Cause | Practical Guidance |
| :--- | :--- | :--- |
| **`PatchOnly` assembly boundaries** | Patch DLLs passed from outside `ManagedDirectory` are loaded with `PatchOnly = true` (never written back). `PatchRegistryGenerator`, `AccessorGenerator`, and `StripPatchMetadata` require writable (`!PatchOnly`) assemblies. | Use `Tools/HarmonyAot.Worker` CLI (`--patch`), which stages external patch DLLs into `ManagedDirectory` first so they become writable, or keep patch assemblies inside `ManagedDirectory`. |
| **Desktop IL2CPP conditional mismatch** | The `HarmonyLib` facade is gated on `UNITY_ANDROID \|\| UNITY_IOS \|\| HARMONYAOT_STANDALONE_FACADE`, and `HarmonyAot.Runtime.asmdef` includes Desktop platforms. | Standalone Desktop IL2CPP builds require defining `HARMONYAOT_STANDALONE_FACADE` and excluding `0Harmony.dll` / `HarmonyAot.Runtime`. |
| **Hardcoded Android Managed search path** | `HarmonyAotBuildProcessor.GetDefaultSearchDirectories` currently appends only `PlaybackEngines/AndroidPlayer/Variations/il2cpp/Managed`. | For iOS or Desktop IL2CPP builds where base class libraries live elsewhere, pass additional `--search` directories or extend `GetDefaultSearchDirectories`. |
| **Shared `marker.Id` rollback on Desktop/Editor** | `HarmonyAotRuntime.InstallMarkedAssembly` rolls back failed installs via `UnpatchAll(marker.Id)`. | Give every `[HarmonyAotPatchAssembly("...")]` assembly a **unique** ID; sharing one ID across two assemblies causes a failure in one to unpatch both. |
| **`HarmonyPatchAll` Cecil-driven metadata** | `HarmonyPatchAll(Type)` and `HarmonyPatchAll(string)` constructors in `Annotations/HarmonyAttributes.cs` have empty bodies—they do not populate `info.declaringType` at runtime. | Build-time weaving reads the attribute's Cecil constructor arguments directly. Do not rely on `HarmonyMethodExtensions` inspecting `HarmonyPatchAll.info` on the AOT facade. |
| **Build-time-only accessors & switches** | `AccessTools.*FieldRefAccess` stubs throw `NotSupportedException` if not rewritten; `Harmony.Patch`/`Unpatch` on AOT throws unless the patch ID is pre-registered in `HARMONYAOT_SWITCHABLE_PATCHES`. | Always declare runtime-toggleable patch IDs in `HARMONYAOT_SWITCHABLE_PATCHES`, and ensure field accessor call sites use literal string names on supported non-generic types. |
