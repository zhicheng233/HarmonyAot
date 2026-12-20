<h1 align="center">HarmonyAot</h1>

<h4 align="center">Write familiar Harmony 2.x patches once — run live in Unity Editor & Desktop, and weave statically for IL2CPP at build time.</h4>

<p align="center">
  <a href="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml"><img src="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <img src="https://img.shields.io/badge/Harmony-2.3.6.0-blue" alt="Harmony 2.3.6.0" />
  <img src="https://img.shields.io/badge/Unity-IL2CPP%20%26%20Mono-black?logo=unity" alt="Unity IL2CPP & Mono" />
  <img src="https://img.shields.io/badge/.NET-8.0%20Worker-512BD4?logo=dotnet" alt=".NET 8 Worker" />
  <img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="License: MIT" />
</p>

<p align="center">
  <strong>English</strong> | <a href="README.zh-CN.md">简体中文</a>
</p>

---

## ✨ Features

- **Familiar Harmony 2.x syntax on IL2CPP** — Keep using `[HarmonyPatch]`, Prefix, Postfix, Transpiler, Finalizer, and ReversePatch annotations. HarmonyAot rewrites Player assemblies with `Mono.Cecil` at build time, so shipped builds require **zero runtime JIT or `Reflection.Emit`**.
- **One codebase for Editor, Desktop, and Mobile** — Iterate live in Unity Editor and Desktop builds using the bundled `0Harmony.dll`, while Android/iOS IL2CPP builds automatically weave the exact same patch source into static IL.
- **Fail-fast safety & clear JSON diagnostics** — Missing targets, ambiguous overloads, and signature mismatches stop the build early with detailed reports in `Library/HarmonyAot/*.json`. Mark genuinely version-dependent hooks with `[HarmonyAotOptional]`.
- **Deterministic AOT extensions & optional runtime toggles** — Go beyond standard Harmony with module-wide call-site replacement (`[HarmonyAotReplaceCall]`), field-store replacement (`[HarmonyAotReplaceFieldStore]`), compile-time `AccessTools.*FieldRefAccess` rewrites, and lock-free runtime toggles for pre-registered patches.
- **Standalone CLI for pre-built Unity games** — Need to patch an already-compiled Unity game outside this project? Run the `.NET 8` worker directly against a copy of its `Managed/` folder and your external patch DLLs.

---

## 📦 Installation

1. **Copy the plugin into Unity**
   Place the `HarmonyAot` folder under `Assets/Plugins/HarmonyAot/` in your Unity project, keeping all `.asmdef` and `.meta` files intact.
2. **Add `0Harmony.dll` (Editor & Desktop)**
   Ensure `0Harmony.dll` (Harmony **2.3.6.0**) is present in your Unity project with **Editor + Desktop** platforms enabled (`Editor`, `WindowsStandalone32/64`, `OSXStandalone`, `LinuxStandalone64`) and **excluded from Android / iOS** — matching `HarmonyAot.Runtime.asmdef`.
3. **Set up the build-time IL weaver (IL2CPP / Mobile builds)**
   Place `Tools/HarmonyAot.Worker/` at `<UnityProjectRoot>/Tools/HarmonyAot.Worker/` and install the **.NET 8 SDK** (verify with `dotnet --version`) so `HarmonyAotBuildProcessor` can invoke the weaver automatically during IL2CPP builds.
4. **Reference HarmonyAot from your patch `.asmdef`**
   Add **`HarmonyAot.Annotations`** to your patch assembly's `.asmdef` references (and **`HarmonyAot.Runtime`** if you call `HarmonyAotRuntime` directly on Editor/Desktop).

> [!TIP]
> For detailed per-platform plugin settings and `.asmdef` examples, see the [Getting Started](docs/en/getting-started.md) guide.

---

## ⚡ Quick Start

### 1. Write your first patch

Mark your assembly with `[assembly: HarmonyAotPatchAssembly("...")]` and write standard Harmony annotations (do **not** call `Harmony.Patch()` directly):

```csharp
using HarmonyAot;
using HarmonyLib;

// 1. Register this assembly with a unique mod/patch ID so both backends discover it
[assembly: HarmonyAotPatchAssembly("com.example.my-mod")]

namespace Example.Mod
{
    // 2. Use string type names to avoid a hard compile-time reference to Assembly-CSharp
    //    (Nested types use Outer+Inner or Outer/Inner)
    [HarmonyPatch("Game.Namespace.TargetType", "Calculate")]
    internal static class CalculatePatch
    {
        // 3. Disambiguate overloaded methods explicitly with full parameter type names
        [HarmonyPrefix]
        [HarmonyAotTargetParameterTypes("System.Int32")]
        private static bool Prefix(ref int value, ref int __result)
        {
            if (value >= 0)
                return true; // Continue to the original method

            __result = 0;    // Override the return value
            return false;    // Skip the original method
        }

        // 4. Postfix runs after the original (or skipped Prefix) and can adjust __result
        [HarmonyPostfix]
        private static void Postfix(ref int __result)
        {
            __result += 1;
        }
    }
}
```

### 2. Run in Editor or build for IL2CPP

- **Unity Editor & Desktop**: Just press **Play** (or build Desktop). `HarmonyAot.Runtime` automatically discovers all `[HarmonyAotPatchAssembly]` assemblies and installs them via `0Harmony.dll`. `HarmonyAot.Editor` automatically cleans up installed patches across Play Mode transitions and Domain Reloads.
- **Android / iOS IL2CPP**: Build your Player normally. `HarmonyAotBuildProcessor` automatically invokes `Tools/HarmonyAot.Worker` after script compilation and before UnityLinker/IL2CPP, writing reports to `Library/HarmonyAot/player-script.json` and `Library/HarmonyAot/unity-linker.json`.

### 3. Optional: Patch a pre-built Unity game via Standalone CLI

You can also run the worker directly against an already-compiled game's `Managed/` directory:

```powershell
dotnet run --project Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj -- `
  --managed C:\Games\Example\Game_Data\Managed `
  --patch C:\Mods\Example.Patches.dll `
  --report C:\Games\Example\harmony-aot-report.json
```

> [!WARNING]
> Always point `--managed` at a **copy** of the game's `Managed/` directory and keep a backup. External `--patch` DLLs are copied into `--managed` (your original patch files are never modified), and the target + copied patch DLLs inside `--managed` are rewritten atomically.

Enjoy!

---

## 🏗️ How It Works

HarmonyAot keeps one shared annotation surface (`HarmonyAot.Annotations`) and routes it to the right backend for each target platform:

```mermaid
flowchart LR
    Src["Patch C# Source\nHarmony Annotations"] --> Comp["Unity C# Compiler"]

    Comp -->|"Editor / Desktop"| Rt["HarmonyAot.Runtime"]
    Rt --> Dyn["0Harmony.dll\nRuntime Detours"]

    Comp -->|"IL2CPP Player"| Dll["PlayerScript DLL Copies"]
    Dll --> Worker["HarmonyAot.Worker\n.NET 8 + Mono.Cecil"]
    Worker --> Linker["UnityLinker &\nIdempotent Pass"]
    Linker --> Il2cpp["IL2CPP C++ Codegen"]
    Il2cpp --> Player["Native IL2CPP Player\n(Android / iOS)"]

    Worker --> R1["Library/HarmonyAot/\nplayer-script.json"]
    Linker --> R2["Library/HarmonyAot/\nunity-linker.json"]
```

| Aspect | Editor / Desktop (Mono) | IL2CPP Player (Android / iOS) |
| :--- | :--- | :--- |
| **Backend** | Bundled `0Harmony.dll` via `HarmonyAot.Runtime` | Build-time `Mono.Cecil` weaving via `HarmonyAot.Worker` |
| **Patch Timing** | Installed at runtime on startup / Play Mode | Woven statically into Player DLLs before IL2CPP |
| **Runtime `Harmony.Patch()`** | Supported by `0Harmony.dll` (avoid in shared code) | Rejected at build time (no runtime JIT / codegen) |
| **`Prepare()` / `Transpiler`** | Runs in Unity runtime | Runs in `.NET 8` build host (pure managed code only) |
| **Runtime Toggling** | Unrestricted via Harmony | Pre-registered IDs via `HARMONYAOT_SWITCHABLE_PATCHES` |
| **Diagnostics** | Unity Console / Harmony logs | Build errors + `Library/HarmonyAot/*.json` reports |

---

## 📚 Documentation

Looking for full API references, parameter injection rules, CLI options, or internal weaver architecture? Dive into the docs:

| Document | What's Inside |
| :--- | :--- |
| [**Getting Started**](docs/en/getting-started.md) | Installation, `asmdef` setup, cross-platform configuration, Editor Play Mode / Domain Reload behavior, and standalone CLI walkthrough. |
| [**User Guide**](docs/en/user-guide.md) | Full Harmony 2.x syntax coverage, parameter injections (`__instance`, `__result`, `___field`, `__state`, etc.), Transpilers, ReversePatches, AOT extensions, runtime toggling, and environment variables. |
| [**Developer Guide**](docs/en/developer-guide.md) | End-to-end Cecil weaving pipeline, `MethodWeaver` / `TranspilerWeaver` / `AccessorGenerator` internals, idempotency stamps, extension points, and verification test suites. |

---

## 🧩 Harmony 2.x Compatibility Matrix

> **Legend:** `✅ Full` supported on both Editor/Desktop & IL2CPP AOT · `⚠️ Partial` supported with AOT/build-time constraints · `❌ Unsupported` unavailable on AOT by design

### Patch Roles

| Feature | AOT Support | CI Coverage | Notes & Constraints |
| :--- | :---: | :---: | :--- |
| `[HarmonyPrefix]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Void / `bool` skip, `ref` write-back, priority ordering. Instance `.ctor` prefixes run after `base`/`this` init. |
| `[HarmonyPostfix]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Void & pass-through return replacement, mixed chains, priority ordering. |
| `[HarmonyFinalizer]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Inspect, replace, or suppress `__exception`; shares `__state` with Prefix. |
| `[HarmonyTranspiler]` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity | Executes at build time (**pure managed code only**; no `UnityEngine*`/`Assembly-CSharp`/P/Invoke). Switchable transpilers are limited to **1 per target**, non-generic & non-constructor, and cannot mix with switchable Prefix/Postfix/Finalizer. |
| `[HarmonyReversePatch]` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity | Supports `Original` & `Snapshot` (via `HARMONYAOT_REVERSE_SNAPSHOTS`) plus local transpilers. Non-generic targets only; no `ref` or pointer returns. |

### Targeting & `MethodType`

| Feature | AOT Support | CI Coverage | Notes & Constraints |
| :--- | :---: | :---: | :--- |
| `[HarmonyPatch]` (`Normal`, `Getter`, `Constructor`) | ✅ Full | ✅ 0Harmony ↔ AOT Parity (`Normal`)<br>✅ CodeGen Smoke (`Getter`, `Constructor`) | Instance `.ctor` requires a single direct `base`/`this` call with no branches or EH blocks crossing it. |
| `[HarmonyPatch]` (`Setter`, `StaticConstructor`, `Enumerator`, `Async`) | ✅ Full | 🚧 Pending | Implemented in weaver (`MethodType` 2, 4, 5, 6); `EnumeratorMoveNext`/`AsyncMoveNext` helpers are parity-tested, end-to-end patch tests pending. |
| `[HarmonyPatchAll]` | ✅ Full | ✅ CodeGen Smoke | Patches all methods on a target type; cannot combine with individual targets, `[HarmonyAotTargetParameterTypes]`, or `TargetMethod(s)`. |
| `[HarmonyTargetMethod]` / `[HarmonyTargetMethods]` | ⚠️ Partial | ✅ CodeGen Smoke | Executes at build time (pure managed only); rejects closed (constructed) generic targets. |
| `[HarmonyDelegate]` | ⚠️ Partial | 🚧 Pending | Binds parameters to accessible non-generic target methods; end-to-end tests pending. |
| `ArgumentType[]` (`Ref` / `Out` / `Pointer`) | ✅ Full | 🚧 Pending | Supported for overload disambiguation; end-to-end tests pending. |
| Open vs. Closed Generic Targets | ⚠️ Partial | ✅ CodeGen Smoke (open) | Open generic types & methods are supported; **closed (constructed) generic targets are unsupported**. |

### Parameter Injection

| Feature | AOT Support | CI Coverage | Notes & Constraints |
| :--- | :---: | :---: | :--- |
| `__instance` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | `object` (`null`) on static targets; assignable type or exact `ref` on instance targets. |
| `__result` / `__resultRef` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Value, `ref`/`out`, boxed `ref object`, and `ref RefResult<T>` for by-ref return targets. |
| `__state` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Declared `ref`/`out` in Prefix; shared with Postfix & Finalizer in the same patch class. |
| `__args`, `__runOriginal`, `__exception` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | `object[]` by-val (`__args`), `bool` by-val (`__runOriginal`), Finalizer `Exception` by-val or exact `ref`. |
| `__originalMethod` | ✅ Full | 🚧 Pending | `MethodBase`, `MethodInfo` (non-`.ctor`), or `object` by-val; end-to-end test pending. |
| `___field` / `___<index>` | ✅ Full | ✅ 0Harmony ↔ AOT Parity (`___<index>`)<br>✅ CodeGen Smoke (`___field`) | Binds private/inherited fields by name or declared index (exact field type required). |
| Positional `__0..__N` & `[HarmonyArgument]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity (`__0..__N`)<br>✅ CodeGen Smoke (`[HarmonyArgument]`) | 0-based positional binding and class/method/parameter `[HarmonyArgument]` remapping. |

### Ordering, Lifecycle & Filtering

| Feature | AOT Support | CI Coverage | Notes & Constraints |
| :--- | :---: | :---: | :--- |
| `[HarmonyPriority]`, `[HarmonyBefore]`, `[HarmonyAfter]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity (`Priority`)<br>✅ CodeGen Smoke (`Before`/`After`) | Topological sort (priority desc, registration asc, before/after; cycles warn and break deterministically). |
| `[HarmonyPrepare]` / `[HarmonyCleanup]` | ⚠️ Partial | ✅ CodeGen Smoke | Executes at build time (pure managed only); supports `MethodBase`, `Harmony`, and `Exception` (`Cleanup` can suppress errors & roll back). |
| `[HarmonyPatchCategory]` | ✅ Full | ✅ CodeGen Smoke | Filters active patches at build time via `HARMONYAOT_PATCH_CATEGORY` (`--category`). |
| `[HarmonyDebug]` | ⚠️ Partial | 🚧 Pending | Present in facade for source compatibility; does not emit runtime Harmony debug logs on AOT. |

### Runtime & Helper APIs

| Feature | AOT Support | CI Coverage | Notes & Constraints |
| :--- | :---: | :---: | :--- |
| Runtime Toggle (`Patch`/`Unpatch` via `PlayerPatchRegistry`) | ⚠️ Partial | ✅ CodeGen Smoke | Lock-free per-call toggle for IDs pre-registered in `HARMONYAOT_SWITCHABLE_PATCHES` (`--switchable-patch`). Toggling fixed patches throws `NotSupportedException`. |
| `AccessTools.*FieldRefAccess` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity | Rewritten at build time to static `ldflda`/`ldsflda` (2-generic-arg overload + string literal, public non-generic declaring type, exact non-`readonly`/non-`const` declared field). Unrewritten calls throw `NotSupportedException`. |
| `Traverse` / `AccessTools` / `FastAccess` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity (`AccessTools`, `Traverse.Field`)<br>🚧 Pending (`FastAccess`) | Reflection-based AOT-safe helpers; `FastAccess` & `MethodDelegate` reject dynamic-codegen-only patterns (open generics, struct instance methods, byref/pointer returns, etc.). |
| `CodeMatcher` / `Code` / `Transpilers` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Build-time IL editing (`CodeInstruction`, `CodeMatcher`, `Code`, `Transpilers.MethodReplacer`, etc.). |
| Dynamic `Harmony.Patch()` / `CreateReversePatcher()` / `ReversePatch()` | ❌ Unsupported | ✅ CodeGen Smoke (rejected) | Rejected at build time by design — IL2CPP/AOT has no runtime JIT or `Reflection.Emit`. |

### HarmonyAot Extensions

| Feature | AOT Support | CI Coverage | Notes & Constraints |
| :--- | :---: | :---: | :--- |
| `[HarmonyAotReplaceCall]` | ✅ Full | ✅ CodeGen Smoke | Deterministic module-wide IL replacement of matching call sites. |
| `[HarmonyAotReplaceFieldStore]` | ✅ Full | ✅ CodeGen Smoke | Deterministic module-wide IL replacement of matching `stfld`/`stsfld` field stores. |
| `[HarmonyAotOptional]` | ✅ Full | ✅ CodeGen Smoke | Downgrades missing targets or dynamic-target errors into warnings (`skipped`). |
| `[HarmonyAotTargetParameterTypes]` | ✅ Full | ✅ CodeGen Smoke | Explicit full-name parameter list to disambiguate overloaded target methods. |

> [!TIP]
> Build-time behavior can be customized with three environment variables (or matching CLI flags on `HarmonyAot.Worker`): `HARMONYAOT_PATCH_CATEGORY` (`--category`), `HARMONYAOT_REVERSE_SNAPSHOTS` (`--reverse-snapshot`), and `HARMONYAOT_SWITCHABLE_PATCHES` (`--switchable-patch`). See the [User Guide](docs/en/user-guide.md) for details.

---

## 🧪 Latest CI Test Results

[![CI](https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml/badge.svg)](https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml) — View workflow runs on [GitHub Actions](https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml) (`windows-latest`, .NET 8.0 + .NET Framework 4.8).

| Check | Scope | Result |
| :--- | :--- | :---: |
| **Worker Build** (`dotnet build Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj`) | Compiles the standalone `.NET 8` Cecil weaver CLI against `Mono.Cecil 0.11.6`. | ✅ Pass |
| **CodeGen Smoke** (`Tests/HarmonyAot.CodeGen.Smoke`) | Build-time Cecil weaving (**80** patches applied / **2** skipped), idempotent re-weave, metadata stripping, atomic commit rollback, switchable toggles, and negative diagnostics. | ✅ Pass |
| **Runtime Smoke** (`Tests/HarmonyAot.Runtime.Smoke`) | Real `0Harmony.dll 2.3.6.0` runtime install, parity execution, cleanup, reinstall, and idempotence. | ✅ Pass |
| **Behavioral Parity** (`Tests/HarmonyAot.Compatibility/Compare.ps1`) | Runs the exact same patch suite under real `0Harmony.dll` vs. HarmonyAot static weaving — **59 / 59** cases identical (**0** diffs). | ✅ Pass |

> [!NOTE]
> **Coverage Transparency:** Core patch roles, parameter injections, transpilers, reverse patches, and `AccessTools` helpers are verified with 1:1 `0Harmony ↔ AOT` behavioral parity (**59/59** cases). Lifecycle hooks (`Prepare`/`Cleanup`), categories, switchable toggles, open generics, metadata stripping, and HarmonyAot extensions are currently verified in `CodeGen.Smoke` only. End-to-end automated tests for `MethodType.Setter` / `StaticConstructor` / `Enumerator` / `Async`, `[HarmonyDelegate]`, `ArgumentType[]`, `__originalMethod`, and `FastAccess` are marked `🚧 Pending` and welcome contributions.

---

## 🚩 FAQ

**Q: My IL2CPP build failed because a target method was not found or matched multiple overloads.**
> **A:** Check `Library/HarmonyAot/player-script.json` (or `unity-linker.json`) for the exact failure reason.
> - For overloaded methods, add `[HarmonyAotTargetParameterTypes("System.Int32", ...)]` to disambiguate.
> - For nested types, use `Outer+Inner` or `Outer/Inner`.
> - If a target legitimately exists only in certain game versions, mark the patch class or method with `[HarmonyAotOptional]` to downgrade missing-target errors into warnings.

**Q: Why did my `Prepare()`, `TargetMethod()`, or `Transpiler` fail with a rejected assembly error?**
> **A:** Build-time hooks execute inside the external `.NET 8` worker, not inside the Unity Player. They must be `static` and use **pure managed code only** — references to `UnityEngine*`, `UnityEditor*`, `Assembly-CSharp`, `MelonLoader`, or P/Invoke are rejected during build-time execution.

**Q: My `[HarmonyPrefix]` on a constructor (`MethodType.Constructor`) failed to weave.**
> **A:** Instance constructor Prefixes always run *after* the required `base(...)` / `this(...)` initializer call so `this` is initialized. The target constructor must contain a single direct `base`/`this` `.ctor` call with no branches or exception-handling blocks crossing that boundary.

**Q: Why does calling `Harmony.Patch()` or `Unpatch()` fail on IL2CPP?**
> **A:** IL2CPP does not allow runtime IL generation or dynamic detours, so direct calls to `Harmony.Patch`, `ReversePatch`, or `CreateReversePatcher` fail the build. If you need to enable/disable a patch at runtime, declare its patch ID in `HARMONYAOT_SWITCHABLE_PATCHES` (or `--switchable-patch`) at build time, then toggle it via `PlayerPatchRegistry` / the facade `Harmony` API.

**Q: `AccessTools.FieldRefAccess` threw `NotSupportedException` at runtime on IL2CPP.**
> **A:** On AOT targets, `FieldRefAccess` / `StructFieldRefAccess` / `StaticFieldRefAccess` only work when rewritten at build time. Ensure you call the 2-generic-argument overload with a string literal immediately preceding the call, targeting a non-generic public declaring type and an exact-type, non-`readonly`, non-`const` declared field.

**Q: Re-running the standalone worker reports a configuration mismatch / drift error.**
> **A:** HarmonyAot embeds a configuration stamp (`HarmonyAot.Build.Configuration.v1`) in woven assemblies. Re-weaving the exact same inputs and options is a safe no-op, but changing patch assemblies, categories, or switchable IDs requires starting from a clean, unwoven copy of `Managed/`.

Have another question or hit an edge case? Feel free to open an Issue and attach your `Library/HarmonyAot/*.json` report!

---

## 🤝 Contributing

Contributions, bug reports, and compatibility test cases are always welcome! Check the [Developer Guide](docs/en/developer-guide.md) for architecture details and verification commands.

1. **Fork** the repository.
2. **Create a branch** for your feature or fix (`git checkout -b feat/your-feature`).
3. **Commit** your changes with clear, imperative messages (`git commit -m "Add support for ..."`).
4. **Push** to your fork (`git push origin feat/your-feature`).
5. **Open a Pull Request** describing the change and the verification tests you ran.

---

## 📘 License

HarmonyAot follows [Harmony](https://github.com/pardeike/Harmony)'s [**MIT License**](LICENSE).
