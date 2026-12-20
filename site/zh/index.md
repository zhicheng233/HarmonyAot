---
layout: home

hero:
  name: HarmonyAot
  text: 面向 Unity IL2CPP 与 Mono 的 Harmony 2.x 方案
  tagline: 沿用熟悉的 Harmony 2.x 注解写法 —— Editor 与桌面端实时运行，IL2CPP 构建期自动静态织入，零运行时 JIT 与 Reflection.Emit。
  actions:
    - theme: brand
      text: 快速上手
      link: /zh/getting-started
    - theme: alt
      text: 语法支持度
      link: /zh/compatibility
    - theme: alt
      text: GitHub
      link: https://github.com/zhicheng233/HarmonyAot

features:
  - icon: 🧩
    title: 在 IL2CPP 上继续写 Harmony 2.x 注解
    details: 支持 [HarmonyPatch]、Prefix、Postfix、Transpiler、Finalizer 与 ReversePatch。构建期通过 Mono.Cecil 直接织入静态 IL，包体零运行时 JIT 或 Reflection.Emit。
  - icon: 🔄
    title: 一套代码覆盖 Editor、桌面端与移动端
    details: 在 Unity Editor 和桌面端通过内置 0Harmony.dll 实时调试，打包 Android / iOS IL2CPP 时自动走静态织入管线，无需维护两套补丁代码。
  - icon: 🛡️
    title: 默认严格校验与 JSON 诊断报告
    details: 目标缺失、重载歧义或签名不匹配都会在构建期直接报错，并输出结构化报告至 Library/HarmonyAot/*.json；多版本兼容补丁可用 [HarmonyAotOptional] 显式降级为警告。
  - icon: ⚡
    title: 确定性 AOT 扩展与无锁运行时开关
    details: 支持模块级调用点替换（[HarmonyAotReplaceCall]）、字段写入替换（[HarmonyAotReplaceFieldStore]）、编译期零反射 FieldRefAccess 重写，以及预注册补丁的无锁热开关。
  - icon: 🔧
    title: 独立 .NET 8 CLI 织入工具
    details: 无需 Unity 工程源码，直接运行 Tools/HarmonyAot.Worker 即可对已编译游戏的 Managed/ 副本与外部补丁 DLL 执行原子静态织入。
  - icon: ✅
    title: 91 / 91 行为一致性对比零差异
    details: 在 CI 中持续与真实 0Harmony.dll 2.3.6.0 执行 1:1 行为对比（91 / 91 零差异），并覆盖 100 补丁 CodeGen 冒烟测试与 Runtime 生命周期验证。
---

<div class="parity-banner">
  <div>
    <strong>与真实 0Harmony.dll 2.3.6.0 完成 91 / 91 行为一致性对比（0 差异）</strong>
    <p>涵盖 Prefix、Postfix、Finalizer、Transpiler、ReversePatch、各类 MethodType（Normal、Setter、.cctor、Enumerator、Async）、[HarmonyDelegate]、参数注入及辅助 API。</p>
  </div>
  <div class="parity-badges">
    <a href="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml"><img src="https://github.com/zhicheng233/HarmonyAot/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
    <img src="https://img.shields.io/badge/Harmony-2.3.6.0-blue" alt="Harmony 2.3.6.0" />
    <img src="https://img.shields.io/badge/Unity-IL2CPP%20%26%20Mono-black?logo=unity" alt="Unity IL2CPP & Mono" />
    <img src="https://img.shields.io/badge/.NET-8.0%20Worker-512BD4?logo=dotnet" alt=".NET 8 Worker" />
  </div>
</div>

## 为什么做这个项目？

这个项目最初源于我自己做 **Unity 游戏移植与平台适配** 时攒出来的自用工具。

做 Unity 移植时，一个非常现实的痛点是：**如果直接修改原游戏导出后的源码来做适配，每当原游戏发布新版本更新，你就得重新 diff、把所有改动再手工改一遍** —— 不仅枯燥耗时，还极容易漏改或改错。

- **在桌面端 / Editor（Mono）上**，[Harmony 2.x](https://github.com/pardeike/Harmony) 已经很优雅地解决了这个问题：把所有适配逻辑写进解耦的补丁类里，不动原游戏源码；原游戏更新后，大部分补丁几乎不用改就能继续跑。
- **但一到移动端 / IL2CPP（AOT）上**，运行时没有 JIT，也无法用 `Reflection.Emit` 动态打 Hook，`0Harmony.dll` 直接跑不起来 —— 大家往往只能回头继续硬改源码，或者维护两套完全不同的适配代码。

**HarmonyAot 就是为了填平这道鸿沟而生的**：只写一套解耦的 Harmony 2.x 补丁代码，Editor / 桌面端照常走 `0Harmony.dll` 实时调试，打 IL2CPP 包时在构建期通过 `Mono.Cecil` 自动静态织入进目标 DLL。原游戏更新时只需替换新版工程，无需再一遍遍手工魔改源码，就能快速完成新一轮移植适配。

## 快速预览

在程序集上标记 `[assembly: HarmonyAotPatchAssembly("...")]` 并使用标准 Harmony 注解 —— Editor / 桌面端实时生效，IL2CPP 构建期自动静态织入：

```csharp
using HarmonyAot;
using HarmonyLib;

// 1. 注册当前程序集与唯一补丁 ID，让桌面运行时和构建期织入器都能自动发现它
[assembly: HarmonyAotPatchAssembly("com.example.my-mod")]

namespace Example.Mod
{
    // 2. 使用字符串指定目标类型，避免对 Assembly-CSharp 产生硬编译引用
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

## 双后端工作原理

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

准备好接入了吗？立即查看 [上手与集成指南](/zh/getting-started)、[补丁与 API 指南](/zh/user-guide)，或查阅 [语法支持度与 CI 结果](/zh/compatibility)。
