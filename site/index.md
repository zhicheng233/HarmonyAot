---
layout: home

hero:
  name: HarmonyAot
  text: Harmony 2.x for Unity IL2CPP & Mono
  tagline: Write familiar Harmony 2.x patches once — run live in Unity Editor & Desktop, and weave statically for IL2CPP at build time with zero runtime JIT or Reflection.Emit.
  actions:
    - theme: brand
      text: Get Started
      link: /en/getting-started
    - theme: alt
      text: Compatibility Matrix
      link: /en/compatibility
    - theme: alt
      text: GitHub
      link: https://github.com/zhicheng233/HarmonyAot

features:
  - icon: 🧩
    title: Familiar Harmony 2.x Syntax on IL2CPP
    details: Keep using [HarmonyPatch], Prefix, Postfix, Transpiler, Finalizer, and ReversePatch. HarmonyAot weaves static IL at build time with Mono.Cecil — zero runtime JIT or Reflection.Emit.
  - icon: 🔄
    title: One Codebase for Editor, Desktop & Mobile
    details: Iterate live in Unity Editor and Desktop builds via bundled 0Harmony.dll, while Android and iOS IL2CPP builds automatically weave the exact same patch source into static IL.
  - icon: 🛡️
    title: Fail-Fast Safety & JSON Diagnostics
    details: Missing targets, ambiguous overloads, and signature mismatches stop the build early with structured reports in Library/HarmonyAot/*.json. Mark version-dependent hooks with [HarmonyAotOptional].
  - icon: ⚡
    title: AOT Extensions & Lock-Free Toggles
    details: Module-wide call-site replacement ([HarmonyAotReplaceCall]), field-store replacement ([HarmonyAotReplaceFieldStore]), compile-time FieldRefAccess rewrites, and lock-free runtime toggles.
  - icon: 🔧
    title: Standalone .NET 8 CLI Worker
    details: Patch already-compiled Unity games outside the Unity Editor by running Tools/HarmonyAot.Worker directly against a copy of Managed/ and your external patch DLLs.
  - icon: ✅
    title: 91 / 91 Behavioral Parity with 0Harmony
    details: Continuously tested against real 0Harmony.dll 2.3.6.0 across 91 managed parity fixtures (0 diffs), plus 100-patch CodeGen smoke and runtime lifecycle suites.
---

<div class="parity-banner">
  <div>
    <strong>91 / 91 Behavioral Parity Against Real 0Harmony.dll 2.3.6.0</strong>
    <p>Prefix, Postfix, Finalizer, Transpiler, ReversePatch, MethodTypes (Normal, Setter, .cctor, Enumerator, Async), [HarmonyDelegate], parameter injections, and helper APIs verified with 0 diffs in CI.</p>
  </div>
  <div class="parity-badges">
    <a href="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml"><img src="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
    <img src="https://img.shields.io/badge/Harmony-2.3.6.0-blue" alt="Harmony 2.3.6.0" />
    <img src="https://img.shields.io/badge/Unity-IL2CPP%20%26%20Mono-black?logo=unity" alt="Unity IL2CPP & Mono" />
    <img src="https://img.shields.io/badge/.NET-8.0%20Worker-512BD4?logo=dotnet" alt=".NET 8 Worker" />
  </div>
</div>

## Why HarmonyAot?

HarmonyAot started as a personal tool I built while doing **Unity game porting and platform adaptation**.

When adapting an exported Unity game for another platform, modifying the original game source code directly comes with a painful tax: **every time the original game ships an update, you have to re-diff and manually re-apply every single edit** — tedious, slow, and easy to get wrong.

- **On Desktop / Editor (Mono)**, [Harmony 2.x](https://github.com/pardeike/Harmony) solves this cleanly: keep all your adaptation logic in decoupled patch classes without touching the original source tree. When the game updates, your patches keep working with little to no changes.
- **On Mobile / IL2CPP (AOT)**, runtime JIT and `Reflection.Emit` aren't available, so `0Harmony.dll` simply can't run — forcing you back into hacking the original source tree by hand or maintaining two separate codebases.

**HarmonyAot bridges that exact gap**: write your decoupled Harmony 2.x patches once. Editor and Desktop run them live via `0Harmony.dll`, while IL2CPP builds statically weave the exact same patches at build time using `Mono.Cecil` — giving you fast, repeatable game-version updates without ever hand-patching the original source code again.

## Quick Start Preview

Mark your patch assembly with `[assembly: HarmonyAotPatchAssembly("...")]` and write standard Harmony annotations — works live in Unity Editor / Desktop and weaves statically on IL2CPP:

```csharp
using HarmonyAot;
using HarmonyLib;

// 1. Register this assembly with a unique ID so both backends discover it
[assembly: HarmonyAotPatchAssembly("com.example.my-mod")]

namespace Example.Mod
{
    // 2. Target by full type name (no hard reference to Assembly-CSharp needed)
    [HarmonyPatch("Game.Namespace.TargetType", "Calculate")]
    internal static class CalculatePatch
    {
        // 3. Disambiguate overloads explicitly with full parameter type names
        [HarmonyPrefix]
        [HarmonyAotTargetParameterTypes("System.Int32")]
        private static bool Prefix(ref int value, ref int __result)
        {
            if (value >= 0)
                return true; // Continue to the original method

            __result = 0;    // Override the return value
            return false;    // Skip the original method
        }

        // 4. Postfix runs after the original (or skipped Prefix)
        [HarmonyPostfix]
        private static void Postfix(ref int __result)
        {
            __result += 1;
        }
    }
}
```

## Dual-Backend Pipeline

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

Ready to integrate? Jump to [Getting Started](/en/getting-started), explore the [Patch & API Guide](/en/user-guide), or inspect the [Compatibility Matrix & CI Results](/en/compatibility).
