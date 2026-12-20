using HarmonyAot;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;

[assembly: HarmonyAotPatchAssembly("fixture")]

namespace HarmonyAot.Fixture.Patches
{
	public sealed class CrossAssemblyFieldDerived : HarmonyAot.Fixture.CrossAssemblyFieldBase { }

	public static class FieldConsumers
	{
		public static string CheckCrossAssembly()
		{
			var counter = new HarmonyAot.Fixture.Counter(5);
			AccessTools.FieldRefAccess<HarmonyAot.Fixture.Counter, int>(counter, "_offset") = 33;
			var target = new CrossAssemblyFieldDerived();
			AccessTools.FieldRefAccess<CrossAssemblyFieldDerived, int>("Value")(target) = 34;
			int first = target.Read();
			AccessTools.FieldRefAccess<CrossAssemblyFieldDerived, int>(target, "Value") = 35;
			return counter.ReadOffset() + ":" + first + ":" + target.Read();
		}

		public static string CheckInheritedReceivers()
		{
			var derived = new CrossAssemblyFieldDerived();
			var parent = new CrossAssemblyFieldBase();
			AccessTools.FieldRefAccess<CrossAssemblyFieldDerived, int>(derived, "Value") = 36;
			int direct = derived.Read();
			AccessTools.FieldRefAccess<CrossAssemblyFieldDerived, int>("Value")(derived) = 37;
			int typed = derived.Read();
			var first = AccessTools.FieldRefAccess<int>(typeof(CrossAssemblyFieldDerived), "Value");
			var second = AccessTools.FieldRefAccess<int>(typeof(CrossAssemblyFieldDerived), "Value");
			var named = AccessTools.FieldRefAccess<int>("HarmonyAot.Fixture.Patches.CrossAssemblyFieldDerived:Value");
			first(derived) = 38;
			int firstValue = derived.Read();
			second(derived) = 39;
			int secondValue = derived.Read();
			named(derived) = 40;
			int namedValue = derived.Read();
			AccessTools.FieldRefAccess<int>(typeof(CrossAssemblyFieldBase), "Value")(parent) = 41;
			int parentValue = parent.Read();
			string typeFailure = WriteWrongReceiver(first, parent);
			string nameFailure = WriteWrongReceiver(named, parent);
			return $"{direct}:{typed}:{firstValue}:{secondValue}:{namedValue}:{parentValue}:{typeFailure}:{nameFailure}:{parent.Read()}";
		}

		private static string WriteWrongReceiver(AccessTools.FieldRef<object, int> field, CrossAssemblyFieldBase parent)
		{
			try { field(parent) = 99; }
			catch (InvalidCastException error) { return error.GetType().Name; }
			return "none";
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "Add")]
	internal static class AddPatch
	{
		[HarmonyPrefix]
		[HarmonyAotTargetParameterTypes("System.Int32")]
		private static void Prefix(ref int value, ref int ____offset)
		{
			value += 1;
			____offset += 2;
		}

		[HarmonyPostfix]
		private static void Postfix(ref int __result, object __instance)
		{
			if (__instance != null)
			{
				__result *= 2;
			}
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "Skip")]
	internal static class SkipPatch
	{
		[HarmonyPrefix]
		[HarmonyAotTargetParameterTypes("System.Int32")]
		private static bool Prefix(int value, ref int __result)
		{
			__result = value * 10;
			return false;
		}

		[HarmonyPostfix]
		private static int Postfix(int __result)
		{
			return __result + 5;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "DummyTouchPanel", MethodType.Getter)]
	internal static class DummyTouchPanelPatch
	{
		[HarmonyPrefix]
		private static bool Prefix(ref bool __result)
		{
			__result = true;
			return false;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "SumArgs")]
	internal static class ArgsPatch
	{
		[HarmonyPrefix]
		[HarmonyAotTargetParameterTypes("System.Int32", "System.Int32")]
		private static void Prefix(object[] __args)
		{
			__args[0] = (int)__args[0] + 3;
			__args[1] = (int)__args[1] + 4;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", MethodType.Constructor)]
	internal static class ConstructorPatch
	{
		[HarmonyPostfix]
		[HarmonyAotTargetParameterTypes("System.Int32")]
		private static void Postfix(ref int ____offset)
		{
			____offset += 1;
		}
	}

	internal static class CecilExtensions
	{
		[HarmonyAotReplaceCall("HarmonyAot.Fixture.Target", "HarmonyAot.Fixture.Counter", "OriginalCall", "System.Int32")]
		private static int ReplaceOriginalCall(int value)
		{
			return value + 100;
		}

		[HarmonyAotReplaceFieldStore("HarmonyAot.Fixture.Target", "HarmonyAot.Fixture.Counter", "StoredValue")]
		private static void ReplaceStoredValue(int value)
		{
			HarmonyAot.Fixture.Counter.StoredValue = value + 7;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "Throwing")]
	internal static class ExceptionPatch
	{
		[HarmonyPostfix]
		private static void Postfix()
		{
			HarmonyAot.Fixture.Counter.PostfixCount++;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "Ordered")]
	internal static class OrderingPatch
	{
		[HarmonyPostfix]
		[HarmonyPriority(Priority.Low)]
		[HarmonyAotTargetParameterTypes("System.Int32")]
		private static int Low(int __result)
		{
			return __result * 2;
		}

		[HarmonyPostfix]
		[HarmonyPriority(Priority.High)]
		private static int High(int __result)
		{
			return __result + 10;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "Transpiled")]
	internal static class TranspilerPatch
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			foreach (CodeInstruction instruction in instructions)
			{
				if (instruction.opcode == OpCodes.Ldc_I4_1)
				{
					yield return new CodeInstruction(OpCodes.Ldc_I4, 10);
				}
				else
				{
					yield return instruction;
				}
			}
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "MatcherTarget")]
	internal static class CodeMatcherTranspilerPatch
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			CodeMatcher matcher = new CodeMatcher(instructions);
			matcher.MatchStartForward(new CodeMatch(OpCodes.Ldc_I4_1))
				.Set(OpCodes.Ldc_I4, 7);
			return matcher.Instructions();
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "StateValue")]
	internal static class StatePatch
	{
		[HarmonyPrefix]
		private static void Prefix(out int __state)
		{
			__state = 4;
		}

		[HarmonyPostfix]
		private static void Postfix(int __state, ref int __result)
		{
			__result += __state;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ThrowForFinalizer")]
	internal static class FinalizerPatch
	{
		[HarmonyFinalizer]
		private static Exception Finalizer(Exception __exception)
		{
			return null;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ReverseSource")]
	internal static class ReversePatch
	{
		[HarmonyReversePatch]
		public static int Call(int value)
		{
			return 0;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ReverseSource")]
	internal static class ReverseSourcePostfix
	{
		[HarmonyPostfix]
		private static int Postfix(int __result)
		{
			return __result + 10;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ReverseSource")]
	internal static class SnapshotReversePatch
	{
		[HarmonyReversePatch(HarmonyReversePatchType.Snapshot)]
		public static int Call(int value)
		{
			return 0;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "Add")]
	internal static class PrepareSkipPatch
	{
		private static bool Prepare()
		{
			return false;
		}

		private static void Prefix(ref int value)
		{
			value = 999;
		}
	}

	[HarmonyPatchAll(typeof(HarmonyAot.Fixture.AllTarget))]
	internal static class PatchAllPatch
	{
		[HarmonyPostfix]
		private static void Postfix(HarmonyAot.Fixture.AllTarget __instance)
		{
			__instance.Hits++;
		}
	}

	[HarmonyPatch(typeof(HarmonyAot.Fixture.Counter))]
	internal static class DynamicTargetPatch
	{
		private static System.Reflection.MethodBase TargetMethod()
		{
			return typeof(HarmonyAot.Fixture.Counter).GetMethod("DynamicTarget");
		}

		[HarmonyPostfix]
		private static int Postfix(int __result)
		{
			return __result + 6;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "Conditional")]
	internal static class BranchTranspilerPatch
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			return instructions;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ArgsAndRef")]
	internal static class ArgsAndRefPatch
	{
		[HarmonyPrefix]
		private static void Prefix(ref int value)
		{
			value += 3;
		}

		[HarmonyPrefix]
		private static void PrefixArgs(object[] __args)
		{
			__args[0] = (int)__args[0] + 4;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ObjectResult")]
	internal static class ObjectResultPatch
	{
		[HarmonyPostfix]
		private static void Postfix(object __result)
		{
			if (!(__result is int value) || value != 7)
			{
				throw new InvalidOperationException("value result was not boxed");
			}
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ReferenceResult")]
	internal static class ReferenceResultPatch
	{
		[HarmonyPostfix]
		private static void Postfix(object __result)
		{
			if (!Equals(__result, "value"))
			{
				throw new InvalidOperationException("reference result was not passed");
			}
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ThrowWithRefFinalizer")]
	internal static class RefFinalizerPatch
	{
		[HarmonyFinalizer]
		private static void Finalizer(ref Exception __exception)
		{
			__exception = null;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "AliasArgs")]
	[HarmonyArgument("first", "renamedFirst")]
	internal static class AliasArgumentPatch
	{
		[HarmonyPrefix]
		private static void Prefix(int renamedFirst, [HarmonyArgument("second")] ref int secondAlias)
		{
			if (renamedFirst != 2)
			{
				throw new InvalidOperationException("class-level HarmonyArgument did not bind first");
			}
			secondAlias += 5;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "NamedArgs")]
	[HarmonyArgument(0, "renamedFirst")]
	internal static class IndexedArgumentPatch
	{
		[HarmonyPrefix]
		private static void Prefix(int renamedFirst, [HarmonyArgument(1)] ref int second)
		{
			if (renamedFirst != 2)
			{
				throw new InvalidOperationException("indexed HarmonyArgument did not bind first");
			}
			second += 1;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "GeneratedLabelTarget")]
	internal static class GeneratedLabelTranspilerPatch
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(ILGenerator generator)
		{
			Label label = generator.DefineLabel();
			yield return new CodeInstruction(OpCodes.Br_S, label);
			CodeInstruction target = new CodeInstruction(OpCodes.Ldc_I4, 42);
			target.labels.Add(label);
			yield return target;
			yield return new CodeInstruction(OpCodes.Ret);
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ExceptionBlockTarget")]
	internal static class ExceptionBlockTranspilerPatch
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			return instructions;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "NestedExceptionTarget")]
	internal static class NestedExceptionTranspilerPatch
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			return instructions;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.ValueCounter", "Get")]
	internal static class ValueInstancePatch
	{
		[HarmonyPostfix]
		private static void Postfix(object __instance, ref int __result)
		{
			if (!(__instance is HarmonyAot.Fixture.ValueCounter counter) || counter.Value != 9)
			{
				throw new InvalidOperationException("struct __instance was not boxed correctly");
			}
			__result++;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "InvokePrivateReverseSource")]
	internal static class PrivateReversePatch
	{
		[HarmonyReversePatch]
		public static int Call(int value)
		{
			return 0;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.ConstructorTarget", MethodType.Constructor)]
	internal static class ConstructorPrefixPatch
	{
		[HarmonyPrefix]
		private static void Prefix()
		{
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.MissingType", "MissingMethod")]
	[HarmonyAotOptional]
	internal static class OptionalMissingPatch
	{
		[HarmonyPrefix]
		private static void Prefix()
		{
		}
	}

	internal static class OverloadPatches
	{
		[HarmonyPatch("HarmonyAot.Fixture.Counter", "Overloaded")]
		[HarmonyPostfix]
		[HarmonyAotTargetParameterTypes("System.Int32")]
		private static int Int32Postfix(int __result)
		{
			return __result + 1;
		}

		[HarmonyPatch("HarmonyAot.Fixture.Counter", "Overloaded")]
		[HarmonyPostfix]
		[HarmonyAotTargetParameterTypes("System.String")]
		private static int StringPostfix(int __result)
		{
			return __result + 2;
		}
	}

	[HarmonyPatch("HarmonyAot.Fixture.Counter", "BeforeAfterOrdered")]
	internal static class BeforeAfterOrderingPatch
	{
		[HarmonyPostfix]
		[HarmonyPriority(Priority.High)]
		[HarmonyAfter("fixture:HarmonyAot.Fixture.Patches.BeforeAfterOrderingPatch.Middle")]
		private static int ForcedLast(int __result)
		{
			return __result * 3;
		}

		[HarmonyPostfix]
		[HarmonyPriority(Priority.Normal)]
		private static int Middle(int __result)
		{
			return __result + 10;
		}

		[HarmonyPostfix]
		[HarmonyPriority(Priority.Low)]
		[HarmonyBefore("fixture:HarmonyAot.Fixture.Patches.BeforeAfterOrderingPatch.Middle")]
		private static int ForcedFirst(int __result)
		{
			return __result * 2;
		}
	}
}
