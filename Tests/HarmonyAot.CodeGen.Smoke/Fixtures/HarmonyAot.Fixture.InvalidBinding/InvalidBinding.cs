using HarmonyAot;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyAot.Fixture;

[assembly: HarmonyAotPatchAssembly("invalid-binding")]

namespace HarmonyAot.Fixture.InvalidBinding
{
	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ObjectResult")]
	internal static class InvalidBindingPatch
	{
		[HarmonyPostfix]
		private static void Postfix(ref long __result)
		{
		}
	}

	[HarmonyPatch(typeof(Counter)), HarmonyPatchCategory("lifecycle")]
	internal static class LifecyclePatch
	{
		private static void Record(string value) => File.AppendAllText(Environment.GetEnvironmentVariable("HARMONYAOT_LIFECYCLE_LOG"), value + "\n");

		[HarmonyPrepare]
		private static bool Prepare(MethodBase original)
		{
			Record("prepare:" + (original == null ? "class" : original.Name));
			return original == null || original.Name != nameof(Counter.LifecycleSecond);
		}

		[HarmonyTargetMethods]
		private static IEnumerable<MethodBase> Targets()
		{
			return new MethodBase[] { typeof(Counter).GetMethod(nameof(Counter.LifecycleFirst)), typeof(Counter).GetMethod(nameof(Counter.LifecycleSecond)) };
		}

		[HarmonyCleanup]
		private static void Cleanup(MethodBase original, Exception exception)
		{
			Record("cleanup:" + (original == null ? "class" : original.Name) + ":" + (exception == null ? "ok" : "error"));
		}

		[HarmonyPostfix]
		private static void Postfix(ref int __result) { __result += 10; }
	}

	[HarmonyPatch(typeof(Counter), nameof(Counter.CategoryTarget)), HarmonyPatchCategory("selected")]
	internal static class SelectedPatch
	{
		[HarmonyPostfix] private static void Postfix(ref int __result) { __result += 20; }
	}
	[HarmonyPatch(typeof(Counter), nameof(Counter.CategoryTarget)), HarmonyPatchCategory("class-skip")]
	internal static class ClassSkipPatch
	{
		[HarmonyPrepare] private static bool Prepare() => false;
		[HarmonyPostfix] private static void Postfix(ref int __result) { __result += 100; }
	}


	[HarmonyPatch(typeof(Counter)), HarmonyPatchCategory("conflict")]
	internal static class ConflictPatch
	{
		[HarmonyTargetMethod] private static MethodBase Target() => typeof(Counter).GetMethod(nameof(Counter.LifecycleFirst));
		[HarmonyPostfix, HarmonyPatch(nameof(Counter.LifecycleSecond))] private static void Postfix() { }
	}

	[HarmonyPatchAll(typeof(AllTarget)), HarmonyPatchCategory("invalid-bulk")]
	internal static class InvalidBulkPatch
	{
		[HarmonyPostfix] private static void Postfix(ref int __result) { __result++; }
	}

	[HarmonyPatch(typeof(Counter), nameof(Counter.CategoryTarget)), HarmonyPatchCategory("invalid-role")]
	internal static class InvalidRolePatch
	{
		[HarmonyPrefix, HarmonyPostfix] private static void Patch() { }
	}

}
