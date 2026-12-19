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

## 🧩 Supported Features at a Glance

| Feature | Status | Notes |
| :--- | :--- | :--- |
| **Prefix / Postfix** (`[HarmonyPrefix]`, `[HarmonyPostfix]`) | Supported | Full parameter injection (`__instance`, `__result`, `__resultRef`, `__args`, `__state`, `__runOriginal`, `__originalMethod`, `___field`, `__0..N`, `[HarmonyArgument]`), `bool` skip, pass-through return replacement, and `ref` write-back. |
| **Finalizer** (`[HarmonyFinalizer]`) | Supported | Inspect, replace, or suppress `__exception`; supports `__state` shared from Prefix. |
| **Transpiler** (`[HarmonyTranspiler]`) | Supported | Runs at build time with `CodeInstruction`, `CodeMatcher`, `Code`, locals, labels, and exception blocks. |
| **ReversePatch** (`[HarmonyReversePatch]`) | Supported | `Original` (unmodified body) and explicit `Snapshot` (transpilers up to snapshot point) via `HARMONYAOT_REVERSE_SNAPSHOTS`. Non-generic, non-byref/pointer return targets. |
| **AOT Extensions** (`[HarmonyAotReplaceCall]`, `[HarmonyAotReplaceFieldStore]`) | Supported | Deterministic module-wide IL replacement of matching call sites or `stfld`/`stsfld` stores. |
| **Runtime Toggle** (`PlayerPatchRegistry`) | Pre-registered | Lock-free per-call toggle for patch IDs listed in `HARMONYAOT_SWITCHABLE_PATCHES` (or `--switchable-patch`). Fixed patches cannot be disabled at runtime. |
| **Compile-time Accessors** (`AccessTools.*FieldRefAccess`) | Rewritten | 2-generic-arg literal-name overloads are rewritten to static `ldflda`/`ldsflda` IL at build time (zero reflection). |
| **Lifecycle & Discovery** | Supported | `[HarmonyPrepare]`, `[HarmonyCleanup]`, `[HarmonyTargetMethod(s)]`, `[HarmonyPatchAll]`, `[HarmonyPriority]`, `[HarmonyBefore]`, `[HarmonyAfter]`, `[HarmonyPatchCategory]`. |

> [!TIP]
> Build-time behavior can be customized with three environment variables (or matching CLI flags on `HarmonyAot.Worker`): `HARMONYAOT_PATCH_CATEGORY` (`--category`), `HARMONYAOT_REVERSE_SNAPSHOTS` (`--reverse-snapshot`), and `HARMONYAOT_SWITCHABLE_PATCHES` (`--switchable-patch`). See the [User Guide](docs/en/user-guide.md) for details.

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
