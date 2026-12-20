<h1 align="center">HarmonyAot</h1>

<h4 align="center">Write familiar Harmony 2.x patches once — run live in Unity Editor & Desktop, and weave statically for IL2CPP at build time.</h4>

<p align="center">
  <a href="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml"><img src="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <img src="https://img.shields.io/badge/Harmony-2.3.6.0-blue" alt="Harmony 2.3.6.0" />
  <img src="https://img.shields.io/badge/Unity-IL2CPP%20%26%20Mono-black?logo=unity" alt="Unity IL2CPP & Mono" />
  <img src="https://img.shields.io/badge/.NET-8.0%20Worker-512BD4?logo=dotnet" alt=".NET 8 Worker" />
  <a href="https://github.com/zhicheng233/HarmonyAot/blob/main/LICENSE"><img src="https://img.shields.io/badge/License-MITNC--1.0-red.svg" alt="License: MITNC-1.0" /></a>
</p>

<p align="center">
  <strong>English</strong> | <a href="README.zh-CN.md">简体中文</a>
</p>

---

## 💡 Why HarmonyAot?

HarmonyAot started as a personal tool I built while doing **Unity game porting and platform adaptation**.

When adapting an exported Unity game for another platform, modifying the original game source code directly comes with a painful tax: **every time the original game ships an update, you have to re-diff and manually re-apply every single edit** — tedious, slow, and easy to get wrong.

- **On Desktop / Editor (Mono)**, [Harmony 2.x](https://github.com/pardeike/Harmony) solves this cleanly: keep all your adaptation logic in decoupled patch classes without touching the original source tree. When the game updates, your patches keep working with little to no changes.
- **On Mobile / IL2CPP (AOT)**, runtime JIT and `Reflection.Emit` aren't available, so `0Harmony.dll` simply can't run — forcing you back into hacking the original source tree by hand or maintaining two separate codebases.

**HarmonyAot bridges that exact gap**: write your decoupled Harmony 2.x patches once. Editor and Desktop run them live via `0Harmony.dll`, while IL2CPP builds statically weave the exact same patches at build time using `Mono.Cecil` — giving you fast, repeatable game-version updates without ever hand-patching the original source code again.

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

> **Legend:** `✅ Full` works on both Editor/Desktop & IL2CPP AOT · `⚠️ Partial` works with a few AOT / build-time caveats · `❌ Unsupported` not possible on IL2CPP by design

### Patch Roles

| Feature | AOT Support | CI Coverage | What It Does & What to Watch Out For |
| :--- | :---: | :---: | :--- |
| `[HarmonyPrefix]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Runs before the original method. Return `false` to skip the original, tweak params with `ref`, and control order with priorities. On constructors, runs after `base`/`this` finishes. |
| `[HarmonyPostfix]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Runs after the original method. Can inspect or replace the return value, chain multiple postfixes, and use priorities. |
| `[HarmonyFinalizer]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Safety net for exceptions — inspect, swap, or swallow `__exception`, and share `__state` with a Prefix in the same patch class. |
| `[HarmonyTranspiler]` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity | Fixed transpilers run in order at build time in the pure-managed sandbox. A toggleable target has only on/off variants: at most one toggleable transpiler, no generic targets or constructors, and no toggleable Prefix/Postfix/Finalizer on that target. |
| `[HarmonyReversePatch]` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity | Non-generic targets support ordinary writable `ref` returns as well as value returns. `Original`, explicitly configured `Snapshot`, and local transpilers retain their freezing boundaries; generic targets, pointers, readonly or modified ref returns are unsupported. |

### Targeting & `MethodType`

| Feature | AOT Support | CI Coverage | What It Does & What to Watch Out For |
| :--- | :---: | :---: | :--- |
| `[HarmonyPatch]` (`Normal`, `Getter`, `Constructor`) | ✅ Full | ✅ 0Harmony ↔ AOT Parity (`Normal`)<br>✅ CodeGen Smoke (`Getter`, `Constructor`) | Works on normal methods, property getters, and constructors. Heads-up: instance constructors must have a single direct `base`/`this` call with no branches or `try/catch` crossing it. |
| `[HarmonyPatch]` (`Setter`, `StaticConstructor`, `Enumerator`, `Async`) | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Property setters, static constructors, coroutines (`IEnumerator`), and `async` methods are all supported and parity-tested end-to-end against `0Harmony.dll`. |
| `[HarmonyPatchAll]` | ✅ Full | ✅ CodeGen Smoke | Patches every method on a target class in one shot. Don't mix it with single-method targets, `[HarmonyAotTargetParameterTypes]`, or `TargetMethod(s)`. |
| `[HarmonyTargetMethod]` / `[HarmonyTargetMethods]` | ⚠️ Partial | ✅ CodeGen Smoke | A parameterless static provider returns `MethodBase` or a sequence in the pure-managed build worker; it cannot inspect live game state and rejects constructed generic methods or declaring types. |
| `[HarmonyDelegate]` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity | Supports Call/VirtualCall and argument variants for accessible non-generic, uniquely matching targets with a bindable receiver. Cross-assembly non-public access, struct instances and signature adaptation are restricted; this is not runtime `MethodDelegate`. |
| `ArgumentType[]` (`Ref` / `Out` / `Pointer`) | ✅ Full | ✅ 0Harmony ↔ AOT Parity (`Ref`/`Out`) | Helps pick the right overload when methods differ by `ref`, `out`, or pointer parameters. |
| Open vs. Closed Generic Targets | ⚠️ Partial | ✅ CodeGen Smoke (open) | Ordinary patches can weave a generic definition, affecting its instantiations; selecting one closed instantiation is unsupported. Reverse patches have separate generic restrictions. |

### Parameter Injection

| Feature | AOT Support | CI Coverage | What It Does & What to Watch Out For |
| :--- | :---: | :---: | :--- |
| `__instance` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Grabs the current object (`this`). On static methods declare it as `object` (it'll be `null`); on instance methods use a compatible type or an exact `ref`. |
| `__result` / `__resultRef` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Read or overwrite the return value. Supports normal values, `ref`/`out`, `ref object`, and `ref RefResult<T>` for `ref`-returning methods. |
| `__state` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Passes temporary data from your Prefix to your Postfix or Finalizer in the same patch class. Declare it `ref` or `out` in the Prefix. |
| `__args`, `__runOriginal`, `__exception` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | `__args` gives all arguments as `object[]`; `__runOriginal` (`bool`) tells you if the original actually ran; `__exception` lets a Finalizer read or swap the thrown `Exception` (by value or exact `ref`). |
| `__originalMethod` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Gives you the target method's metadata as `MethodBase`, `MethodInfo` (for non-constructors), or `object`. |
| `___field` / `___<index>` | ✅ Full | ✅ 0Harmony ↔ AOT Parity (`___<index>`)<br>✅ CodeGen Smoke (`___field`) | Read or write private (and base-class) fields directly by name or index — just make sure the parameter type matches the field type exactly. |
| Positional `__0..__N` & `[HarmonyArgument]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity (`__0..__N`)<br>✅ CodeGen Smoke (`[HarmonyArgument]`) | Bind parameters by 0-based position (`__0`, `__1`, …), or use `[HarmonyArgument]` to rename/remap them. |

### Ordering, Lifecycle & Filtering

| Feature | AOT Support | CI Coverage | What It Does & What to Watch Out For |
| :--- | :---: | :---: | :--- |
| `[HarmonyPriority]`, `[HarmonyBefore]`, `[HarmonyAfter]` | ✅ Full | ✅ 0Harmony ↔ AOT Parity (`Priority`)<br>✅ CodeGen Smoke (`Before`/`After`) | Controls who runs first when multiple patches hit the same method (higher priority first, then before/after rules). If you accidentally create a cycle, it warns and breaks it deterministically. |
| `[HarmonyPrepare]` / `[HarmonyCleanup]` | ⚠️ Partial | ✅ CodeGen Smoke | Build-time hooks receive `MethodBase`, owner `Harmony`, and, for Cleanup, `Exception`; the pure-managed worker cannot reproduce Player installation-time scene, object or device state. |
| `[HarmonyPatchCategory]` | ✅ Full | ✅ CodeGen Smoke | Tag patches into groups and choose which categories to include at build time via `HARMONYAOT_PATCH_CATEGORY` (`--category`). |
| `[HarmonyDebug]` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity | Annotation and debug metadata are available for build diagnostics, but do not reproduce Harmony's runtime installation and generated-IL logs. |

### Runtime & Helper APIs

| Feature | AOT Support | CI Coverage | What It Does & What to Watch Out For |
| :--- | :---: | :---: | :--- |
| Runtime Toggle (`Patch`/`Unpatch` via `PlayerPatchRegistry`) | ⚠️ Partial | ✅ CodeGen Smoke | Only already woven, registered patches marked switchable can be toggled. Fixed patches cannot be disabled; registration does not generate new method bodies. |
| `AccessTools.*FieldRefAccess` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity | Nine statically resolvable forms produce real field addresses, including supported inherited fields; exact types and writable, accessible non-generic declarations are required. Unsupported scanned calls fail the build; only calls that reach an unreplaced facade stub throw at runtime. See the [user guide](docs/en/user-guide.md#build-time-rewritten-fieldref-accessors). |
| `Traverse` / `Traverse<T>` | ✅ Supported with metadata | ✅ 0Harmony ↔ AOT Parity | Public traversal APIs follow the observed Harmony behavior when target members and reflection metadata are retained. |
| `AccessTools` / `FastAccess` / `MethodInvoker` | ⚠️ Partial | ✅ 0Harmony ↔ AOT Parity | Assess ordinary lookups individually. `FastAccess` restricts static fields, virtual/indexed properties and struct setters; `MethodInvoker` restricts ref/pointer returns and value-type receivers; `MethodDelegate` restricts nonvirtual calls to virtual methods and `delegateArgs`. |
| `CodeMatcher` / `Code` / `Transpilers` | ✅ Full | ✅ 0Harmony ↔ AOT Parity | Your usual Transpiler toolkit (`CodeInstruction`, `CodeMatcher`, `Code`, `Transpilers.MethodReplacer`, etc.), ready to use at build time. |
| Dynamic `Harmony.Patch()` / `CreateReversePatcher()` / `ReversePatch()` | ❌ Unsupported | ✅ CodeGen Smoke (rejected) | Direct calls in marked patch assemblies are rejected during scanning; indirect calls missed by scanning are not supported either. Use attribute-based patches. |

### HarmonyAot Extensions

| Feature | AOT Support | CI Coverage | What It Does & What to Watch Out For |
| :--- | :---: | :---: | :--- |
| `[HarmonyAotReplaceCall]` | ✅ Full | ✅ CodeGen Smoke | Swaps out every call to a matching method across a chosen scope with your own method. |
| `[HarmonyAotReplaceFieldStore]` | ✅ Full | ✅ CodeGen Smoke | Intercepts and replaces every assignment to a matching field across a chosen scope. |
| `[HarmonyAotOptional]` | ✅ Full | ✅ CodeGen Smoke | Great for multi-version mods: if a target is missing or fails to resolve, it logs a warning and skips the patch instead of breaking the build. |
| `[HarmonyAotTargetParameterTypes]` | ✅ Full | ✅ CodeGen Smoke | When a target method has multiple overloads, list the full parameter type names here so there's zero guesswork. |

> [!TIP]
> Want to filter patches by category, enable ReversePatch snapshots, or choose which patches can be toggled at runtime? Control them with three env vars (or matching `HarmonyAot.Worker` CLI flags): `HARMONYAOT_PATCH_CATEGORY` (`--category`), `HARMONYAOT_REVERSE_SNAPSHOTS` (`--reverse-snapshot`), and `HARMONYAOT_SWITCHABLE_PATCHES` (`--switchable-patch`). See the [User Guide](docs/en/user-guide.md) for details.

---

## 🧪 Latest CI Test Results

[![CI](https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml/badge.svg)](https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml) — View workflow runs on [GitHub Actions](https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml) (`windows-latest`, .NET 8.0 + .NET Framework 4.8).

| Check | Scope | Result |
| :--- | :--- | :---: |
| **Worker Build** (`dotnet build Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj`) | Compiles the standalone `.NET 8` build-time weaver CLI (powered by `Mono.Cecil 0.11.6`). | See CI |
| **CodeGen Smoke** (`Tests/HarmonyAot.CodeGen.Smoke`) | Tests build-time weaving (**100** patches applied / **2** skipped), safe re-runs, metadata cleanup, rollback on failure, runtime toggles, `[HarmonyBefore]`/`[HarmonyAfter]` ordering, and catching disallowed APIs / invalid roles. | See CI |
| **Runtime Smoke** (`Tests/HarmonyAot.Runtime.Smoke`) | Runs the full lifecycle with real `0Harmony.dll 2.3.6.0`: install, execute, clean up, and reinstall. | See CI |
| **Behavioral Parity** (`Tests/HarmonyAot.Compatibility/Compare.ps1`) | Runs the exact same patch suite on real `0Harmony.dll` vs. HarmonyAot static weaving and compares every result — **91 / 91** cases identical (**0** diffs). | See CI |

> [!NOTE]
> **Coverage summary:** All everyday patch roles, `MethodType` targets (`Normal`, `Setter`, `StaticConstructor`, `Enumerator`, `Async`), `[HarmonyDelegate]`, `ArgumentType[]` (`Ref`/`Out`), parameter injections (including `__originalMethod`), `[HarmonyDebug]`, transpilers, reverse patches, and `AccessTools` / `Traverse` / `FastAccess` / `MethodInvoker` helpers are 1:1 parity-tested against real `0Harmony.dll` (**91/91** identical). Lifecycle hooks (`Prepare`/`Cleanup`), `[HarmonyBefore]`/`[HarmonyAfter]`, categories, runtime toggles, open generics, and HarmonyAot extensions are verified end-to-end in `CodeGen.Smoke`.

> These are managed fixture results, not blanket API parity. Unity Editor, UnityLinker, IL2CPP and Android/iOS device behavior have not been verified by this run; metadata stripping in the fixture is not UnityLinker.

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
> **A:** Scanned calls that cannot be safely rewritten fail at build time with a diagnostic; a runtime exception means execution reached an unreplaced facade stub. Use one of the supported literal forms described in the [user guide](docs/en/user-guide.md#build-time-rewritten-fieldref-accessors); inherited fields are supported subject to the same identity, accessibility and writability constraints.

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

HarmonyAot is licensed under the [**MIT + NO CLAUDE License (MITNC-1.0)**](https://github.com/zhicheng233/HarmonyAot/blob/main/LICENSE) (`LicenseRef-MITNC-1.0`, from [the-shop/mitnc](https://github.com/the-shop/mitnc)).

You have standard **MIT permissions** to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of this software (including for commercial use) — **except** that Anthropic, PBC, its affiliates, and its models/products/crawlers (including Claude, Claude Code, and ClaudeBot) are explicitly excluded from all rights under this license.

*HarmonyAot implements a build-time AOT compatibility layer targeting the [Harmony 2.x](https://github.com/pardeike/Harmony) API (Harmony itself is licensed under the MIT License by Andreas Pardeike).*
