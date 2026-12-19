<p align="center">
  <a href="../../README.md">🏠 Home</a> ·
  <strong>🚀 Getting Started</strong> ·
  <a href="user-guide.md">📘 User Guide</a> ·
  <a href="developer-guide.md">🛠️ Developer Guide</a> ·
  <a href="../zh-CN/getting-started.md">简体中文</a>
</p>

# 🚀 Getting Started & Integration Guide

Welcome! This guide walks you through integrating **HarmonyAot** into your Unity project, writing your first dual-backend patch, running it in the Unity Editor, and shipping it to IL2CPP players (or weaving assemblies from the command line).

The core idea is simple: **write standard Harmony 2.x attribute-based patches once**. On Editor and Desktop Mono builds, HarmonyAot hands your patch assembly to the real `0Harmony.dll` at runtime. On IL2CPP builds, an external .NET 8 worker weaves those same patches directly into the managed DLLs at build time—zero runtime `Reflection.Emit` or JIT required.

---

## 📋 Prerequisites

Before you start, make sure your environment has:

| Requirement | Why it's needed |
| :--- | :--- |
| **Unity with IL2CPP support** | Required to build IL2CPP players where build-time weaving runs automatically. |
| **.NET 8 SDK** on the build host | `HarmonyAotBuildProcessor` invokes `dotnet run` against `Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj` during IL2CPP builds. |
| **`0Harmony.dll`** (Harmony 2.3.6.0) | Used by `HarmonyAot.Runtime` in the Unity Editor and Desktop builds. Excluded from Android/iOS IL2CPP players—the `HarmonyAot.Annotations` facade replaces it there. |

> [!NOTE]
> Target devices (such as Android/iOS phones) do **not** need the .NET SDK and do **not** ship `0Harmony.dll`—all IL rewriting happens on the build host, producing pure static IL.

---

## 📦 Installation

Follow these 5 steps to install **HarmonyAot** in your Unity project:

### 1. Copy the plugin into `Assets/Plugins/HarmonyAot/`

Copy the entire `HarmonyAot` folder into `Assets/Plugins/HarmonyAot/` in your Unity project.

> [!IMPORTANT]
> **Preserve all `.asmdef` and `.meta` files.** `HarmonyAot.Runtime.asmdef` references `HarmonyAot.Annotations` by GUID, and keeping the `.meta` files intact ensures platform filters and assembly references work out of the box.

### 2. Add `0Harmony.dll` (Harmony 2.3.6.0) and configure its platforms

1. Place **`0Harmony.dll` (Harmony 2.3.6.0)** inside `Assets/Plugins/` (for example, `Assets/Plugins/0Harmony.dll`).
2. Select `0Harmony.dll` in the Unity **Project** window and open its **Plugin Inspector**:
   - Uncheck **Any Platform**.
   - Enable **Editor and Desktop platforms only** (`Editor`, `Standalone`: Windows / macOS / Linux).
   - **Disable Android and iOS**, then click **Apply**.

> [!TIP]
> On Android and iOS, `HarmonyAot.Annotations` automatically provides the AOT `HarmonyLib` facade. Leaving `0Harmony.dll` enabled on mobile targets will cause duplicate `HarmonyLib` type collisions.

### 3. Install the .NET 8 SDK and set up `HarmonyAot.Worker`

1. Install the **.NET 8 SDK** on your build machine and verify `dotnet` is on your `PATH`:
   ```bash
   dotnet --version
   ```
2. Place the standalone worker project at the exact path invoked by `HarmonyAotBuildProcessor`:
   ```text
   <UnityProjectRoot>/Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj
   ```
3. Run a quick build from `<UnityProjectRoot>` to verify the worker compiles cleanly:
   ```bash
   dotnet build Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj
   ```

### 4. Wire up your patch `.asmdef`

In your patch assembly definition (for example, `MyGame.Patches.asmdef`), configure references as follows:
- **Every platform**: Reference **`HarmonyAot.Annotations`** so `[HarmonyPatch]`, `[HarmonyAotPatchAssembly]`, and other AOT attributes resolve across Editor, Desktop, and mobile targets.
- **Editor / Desktop**: Reference **`0Harmony.dll`** (or leave *Auto Referenced* enabled on `0Harmony.dll`) so your patches compile against the real `HarmonyLib` on Editor/Desktop and seamlessly fall back to the `HarmonyAot.Annotations` facade on Android/iOS.
- **Custom bootstrap code (optional)**: If you write Editor/Desktop bootstrap code that calls `HarmonyAotRuntime` directly (for example, `InstallAllMarkedAssemblies()`), add a reference to **`HarmonyAot.Runtime`** in that Editor/Desktop assembly as well.

### 5. Quick sanity check

Before writing your first patch, verify these three items:
- [ ] Unity refreshes and compiles cleanly with **no** missing-reference errors (including `HarmonyAot.Runtime` resolving `0Harmony.dll`).
- [ ] Switching build targets between **Editor / Desktop** and **Android / iOS** produces **no** duplicate `HarmonyLib` type/namespace errors.
- [ ] `dotnet --version` reports `8.x` (or newer) and `dotnet build Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj` succeeds.

---

## 🗂️ Assembly & Folder Layout

HarmonyAot is split into four assemblies so each platform compiles only what it needs:

```text
Assets/Plugins/HarmonyAot/
├── Annotations/    # HarmonyAot.Annotations.asmdef  (attributes + AOT HarmonyLib facade)
├── Runtime/        # HarmonyAot.Runtime.asmdef      (Editor/Desktop auto-bootstrap via 0Harmony.dll)
├── Editor/         # HarmonyAot.Editor.asmdef       (IL2CPP build processor & Editor lifecycle cleanup)
├── CodeGen/        # HarmonyAot.CodeGen.asmdef      (Mono.Cecil weaver, compiled by the .NET worker)
└── Templates/      # Starter patch template (HarmonyAotPatchTemplate.cs.txt)

Tools/
└── HarmonyAot.Worker/   # Standalone .NET 8 CLI that hosts HarmonyAot.CodeGen
```

### Assembly Definition (`.asmdef`) Matrix

| Assembly | Platforms | References | Notes |
| :--- | :--- | :--- | :--- |
| **`HarmonyAot.Annotations`** | Editor, Android, iOS, Windows, macOS, Linux | None (`noEngineReferences: true`) | Always provides `HarmonyAot.*` attributes. On `UNITY_ANDROID \|\| UNITY_IOS \|\| HARMONYAOT_STANDALONE_FACADE`, also compiles the `HarmonyLib` AOT facade and `PlayerPatchRegistry`. |
| **`HarmonyAot.Runtime`** | Editor, Windows, macOS, Linux *(excluded on Android/iOS)* | `HarmonyAot.Annotations`, precompiled `0Harmony.dll` (`overrideReferences: true`) | Auto-discovers and applies marked patch assemblies at runtime on Editor/Desktop. |
| **`HarmonyAot.Editor`** | Editor only | `HarmonyAot.Runtime` | Runs IL2CPP build hooks (`HarmonyAotBuildProcessor`) and cleans up patches on Play Mode / Domain Reload (`HarmonyAotEditorLifecycle`). |
| **`HarmonyAot.CodeGen`** | Editor only (`autoReferenced: false`) | Precompiled `Unity.Cecil.dll` (`noEngineReferences: true`) | All `.cs` files are guarded by `#if HARMONYAOT_WORKER`, so Unity compiles it empty; the external .NET 8 worker compiles it with `HARMONYAOT_WORKER` defined. |

---

## ⚡ Writing Your First Dual-Backend Patch

1. **Mark your patch assembly** with `[assembly: HarmonyAotPatchAssembly("com.example.mod")]`. Both the Editor runtime bootstrapper and the IL2CPP build worker use this attribute to discover your patch assembly.
2. **Add your patch class** using standard Harmony attributes. HarmonyAot ships a ready-to-copy starter template at `Assets/Plugins/HarmonyAot/Templates/HarmonyAotPatchTemplate.cs.txt`:

```csharp
using HarmonyAot;
using HarmonyLib;

// The Patch asmdef must reference HarmonyAot.Annotations on every target.
// For Editor/desktop it must also reference the real 0Harmony.dll.

[assembly: HarmonyAotPatchAssembly("com.example.mod")]

namespace Example.Mod
{
	// Target by full type name and method name (works even for non-public types)
	[HarmonyPatch("Game.Namespace.TargetType", "TargetMethod")]
	internal static class TargetMethodPatch
	{
		// Disambiguate overloads cleanly without needing compile-time Type references
		[HarmonyPrefix]
		[HarmonyAotTargetParameterTypes("System.Int32")]
		private static bool Prefix(object __instance, ref int value, ref int __result)
		{
			// Return true to run the original method, or false to skip it
			return true;
		}

		[HarmonyPostfix]
		private static void Postfix(ref int __result)
		{
			// Inspect or modify __result after the original method finishes
		}
	}
}
```

> [!WARNING]
> **Never call `Harmony.Patch()`, `Harmony.ReversePatch()`, or `Harmony.CreateReversePatcher()` inside a patch assembly.** Use declarative attributes so both the desktop Harmony runtime and the IL2CPP build-time weaver can process the exact same code. Direct dynamic patch calls fail the IL2CPP build by design.

That's it—drop this into your patch assembly, hit Play in the Editor, or run an IL2CPP build. Enjoy!

---

## 🖥️ Running in Unity Editor & Desktop

On Editor and Desktop (Mono) targets, `HarmonyAot.Runtime` handles patch installation automatically—you don't need to write any bootstrap code.

### Automatic Startup (`HarmonyAotRuntime`)

At startup (`[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`), `HarmonyAotRuntime` scans every loaded assembly for `[HarmonyAotPatchAssembly("id")]`, calls `new Harmony(id).PatchAll(assembly)`, and subscribes to `AppDomain.CurrentDomain.AssemblyLoad` so late-loaded patch assemblies are installed automatically too.

You can also control installation manually when needed:

| API (`HarmonyAot.Runtime.HarmonyAotRuntime`) | What it does |
| :--- | :--- |
| `InstallAllMarkedAssemblies()` | Scans all currently loaded assemblies in the `AppDomain` and installs any unmarked ones that carry `[HarmonyAotPatchAssembly]`. |
| `InstallMarkedAssembly(Assembly assembly)` | Installs a single marked assembly if not already installed. Returns `true` if newly installed, `false` if skipped or failed. |
| `UninstallAllMarkedAssemblies()` | Calls `UnpatchAll(id)` for every assembly installed by `HarmonyAotRuntime` and clears its tracking table. |

> [!WARNING]
> Give each patch assembly its own unique `[HarmonyAotPatchAssembly("...")]` ID. If installation fails midway through an assembly, `HarmonyAotRuntime` rolls back with `new Harmony(marker.Id).UnpatchAll(marker.Id)`—if two assemblies share the same ID, rolling back one will also unpatch the other.

### Automatic Editor Cleanup (`HarmonyAotEditorLifecycle`)

In the Unity Editor, `HarmonyAotEditorLifecycle` (`[InitializeOnLoad]`) automatically calls `HarmonyAotRuntime.UninstallAllMarkedAssemblies()` on:
- `AssemblyReloadEvents.beforeAssemblyReload` (before script recompilation / domain reload)
- `EditorApplication.playModeStateChanged` (`ExitingEditMode` and `ExitingPlayMode`)
- `EditorApplication.quitting`

This prevents duplicate patches or stale delegates from leaking across Play Mode sessions.

---

## 🏗️ Automatic IL2CPP Build Weaving

When you build a Unity player with the **IL2CPP** scripting backend, `HarmonyAotBuildProcessor` (`callbackOrder = -975`) hooks into the build pipeline automatically—no manual build scripts required.

### Build Pipeline Stages

1. **`OnPreprocessBuild`**: Creates `Library/HarmonyAot/` to store diagnostic JSON reports.
2. **`OnPostBuildPlayerScriptDLLs`**: Invokes `HarmonyAot.Worker` on `Library/Bee/PlayerScriptAssemblies` and writes `Library/HarmonyAot/player-script.json`.
3. **`GenerateAdditionalLinkXmlFile` (`IUnityLinkerProcessor`)**: If UnityLinker exposes managed DLL inputs in `data.inputDirectory`, weaves that directory as well and writes `Library/HarmonyAot/unity-linker.json`. (Weaving is idempotent—already-woven assemblies with a matching configuration stamp are cleanly skipped as a no-op.)

Each worker run has a **10-minute timeout**. If any non-optional patch fails to resolve or weave, the worker exits with a non-zero code and Unity aborts the build with a `BuildFailedException` pointing directly to the JSON report.

### Diagnostic Reports (`Library/HarmonyAot/*.json`)

After every IL2CPP build (successful or failed), inspect `Library/HarmonyAot/player-script.json` and `Library/HarmonyAot/unity-linker.json`. Each report lists:
- **`entries`**: Every discovered patch (`patchId`, `kind`, `source`, `target`, `status`, `matchCount`, `message`, `configuration` as `"pre-registered"` or `"build-time-fixed"`, and `enabled`)
- **`warnings`** and **`errors`**: Actionable build diagnostics
- **`changedAssemblies`**: Which DLLs were modified on disk

### Build-Time Environment Variables

You can customize how `HarmonyAotBuildProcessor` configures the worker using environment variables before starting the Unity build:

| Environment Variable | Format | What it controls |
| :--- | :--- | :--- |
| `HARMONYAOT_PATCH_CATEGORY` | Category name, or `@uncategorized` | Filters which `[HarmonyPatchCategory("...")]` patches are woven. Set to `@uncategorized` to weave only patches *without* a category (passes `--category ""`). Omit to weave all patches. |
| `HARMONYAOT_REVERSE_SNAPSHOTS` | Semicolon-separated patch IDs (`id1;id2`) | Marks `[HarmonyReversePatch]` methods with matching patch IDs to capture a **snapshot** (including prior transpilers) instead of clean original IL. |
| `HARMONYAOT_SWITCHABLE_PATCHES` | Semicolon-separated patch IDs (`id1;id2`) | Emits runtime enable/disable guards for those patch IDs so you can toggle them at runtime via `Harmony` / `PlayerPatchRegistry` on IL2CPP. Patches not listed here are woven as build-time-fixed with zero branch overhead. |

> [!NOTE]
> HarmonyAot embeds a configuration stamp (`HarmonyAot.Build.Configuration.v1`) into every woven assembly. If you change any of the environment variables above, perform a **clean rebuild**—re-weaving already-stamped DLLs with a different configuration fails fast instead of silently mixing old and new IL.

---

## 🔧 Standalone CLI (`HarmonyAot.Worker`)

You don't need the Unity Editor to weave assemblies—you can run `HarmonyAot.Worker` directly from CI, build scripts, or standalone test harnesses.

### Command-Line Options

| Option | Required | Repeatable | Description |
| :--- | :---: | :---: | :--- |
| `--managed <directory>` | Yes | No | Directory containing the target managed `*.dll` files to weave in place. |
| `--report <json-path>` | Yes | No | Output path for the JSON weave report. |
| `--patch <Patch.dll>` | No | Yes | Path to an external patch assembly. If it isn't already inside `--managed`, the worker copies (or refreshes) it into `--managed` before weaving. |
| `--search <directory>` | No | Yes | Additional directory for Cecil assembly resolution (e.g., Unity `Managed/` or `UnityEngine/` folders). |
| `--category <name-or-empty>` | No | No | Only weave patches matching this `[HarmonyPatchCategory]`. Pass `""` for uncategorized patches only. |
| `--reverse-snapshot <PatchId>` | No | Yes | Treat the specified reverse patch ID as a `Snapshot` reverse patch. |
| `--switchable-patch <PatchId>` | No | Yes | Emit a runtime toggle switch for the specified patch ID. |

### Exit Codes

| Exit Code | Meaning |
| :---: | :--- |
| `0` | Weaving succeeded (check `warnings` in the JSON report if any optional patches were skipped). |
| `1` | Weaving completed with one or more errors (details written to `stderr` and the JSON report). |
| `2` | Invalid CLI arguments, missing files, or an unhandled exception before weaving finished. |

### Examples

**Basic weave of a managed folder with an external patch DLL:**

```powershell
dotnet run --project Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj -- `
  --managed "Build/Managed" `
  --patch "Build/Patches/MyGame.Patches.dll" `
  --search "C:/Program Files/Unity/Hub/Editor/6000.5.3f1/Editor/Data/Managed" `
  --report "Build/harmony-report.json"
```

**Weave a specific category with runtime-toggleable patches:**

```powershell
dotnet run --project Tools/HarmonyAot.Worker/HarmonyAot.Worker.csproj -- `
  --managed "Build/Managed" `
  --category "Gameplay" `
  --switchable-patch "com.example.mod" `
  --switchable-patch "com.example.debug" `
  --report "Build/harmony-gameplay.json"
```

---

## 🌐 Cross-Platform & Desktop IL2CPP Notes

Out of the box, HarmonyAot is preconfigured for **Editor/Desktop (Mono + `0Harmony.dll`)** and **Android/iOS (IL2CPP + AOT facade)**. If you target **Desktop IL2CPP** (Windows, macOS, or Linux with the IL2CPP scripting backend), keep two things in mind:

1. **Enable the AOT facade and exclude `0Harmony.dll`:**
   - The `HarmonyLib` facade in `HarmonyAot.Annotations` is guarded by `#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE`.
   - For a Desktop IL2CPP build, add `HARMONYAOT_STANDALONE_FACADE` to **Player Settings → Scripting Define Symbols**, and exclude `0Harmony.dll` and `HarmonyAot.Runtime` from that target so they don't collide with the facade.
2. **Managed search directories during IL2CPP builds:**
   - `HarmonyAotBuildProcessor.GetDefaultSearchDirectories` automatically searches `Library/ScriptAssemblies`, `Library/Bee/PlayerScriptAssemblies`, `Editor/Data/Managed`, `Editor/Data/Managed/UnityEngine`, and `PlaybackEngines/AndroidPlayer/Variations/il2cpp/Managed`.
   - If an iOS or Desktop IL2CPP build needs extra platform-specific `Managed` assemblies resolved by Cecil, either pass them via `--search` when invoking `HarmonyAot.Worker` directly or add the corresponding `PlaybackEngines/<Platform>/Variations/il2cpp/Managed` path in `HarmonyAotBuildProcessor`.

---

## ➡️ Next Steps

- Ready to write real patches? Head to the **[User Guide](user-guide.md)** for all 5 patch types, parameter injections, runtime toggling, AOT extensions, and troubleshooting.
- Want to understand how the Cecil weaver works or extend HarmonyAot itself? Check out the **[Developer Guide](developer-guide.md)**.
