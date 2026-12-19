using HarmonyLib;
using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace Compatibility
{
	internal static class AdvancedCases
	{
		internal static int First;
		internal static int Second;
		internal static string Text;

		private delegate int IntOperation(int value);

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static int Double(int value) { return value * 2; }
		[MethodImpl(MethodImplOptions.NoInlining)]
		public static ref int ResultValue() { return ref First; }

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static ref string TextResult() { return ref Text; }

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static ref int ResultReference() { return ref First; }

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Closure(int value) { return value * 2; }

#if HARMONYAOT_STANDALONE_FACADE
		[MethodImpl(MethodImplOptions.NoInlining)]
		public static T GenericMethod<T>(T value) where T : struct, IComparable<T> { return value; }
#endif

		internal static ref int SecondReference() { return ref Second; }

		public static void Run()
		{
			First = 4;
			Second = 20;
			ref int value = ref ResultValue();
			value += 3;
			Console.WriteLine("PARITY Advanced result-value=" + value + ":" + First + ":" + Second);

			First = 4;
			Second = 20;
			ref int reference = ref ResultReference();
			reference += 3;
			IntOperation operation = AccessTools.MethodDelegate<IntOperation>(typeof(AdvancedCases).GetMethod("Double", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static));
			Console.WriteLine("PARITY Advanced static-delegate=" + operation(7));
			Console.WriteLine("PARITY Advanced result-reference=" + reference + ":" + First + ":" + Second);

			Text = "original";
			ref string text = ref TextResult();
			string patched = text;
			text = "caller";
			Console.WriteLine("PARITY Advanced result-reference-type=" + patched + ":" + text + ":" + Text);
			Console.WriteLine("PARITY Advanced closure=" + Closure(3));
			var instance = new AdvancedFieldTarget();
			AccessTools.FieldRef<AdvancedFieldTarget, int> field = AccessTools.FieldRefAccess<AdvancedFieldTarget, int>("Value");
			field(instance) = 12;
			var structure = new AdvancedFieldStruct();
			AccessTools.StructFieldRef<AdvancedFieldStruct, int> structField = AccessTools.StructFieldRefAccess<AdvancedFieldStruct, int>("Value");
			structField(ref structure) = 13;
			ref int staticField = ref AccessTools.StaticFieldRefAccess<AdvancedFieldTarget, int>("StaticValue");
			staticField = 14;
			Console.WriteLine("PARITY Advanced field-refs=" + instance.Read() + ":" + structure.Value + ":" + AdvancedFieldTarget.StaticValue);
#if HARMONYAOT_STANDALONE_FACADE
			GenericObservations.Calls = 0;
			if (GenericMethod<int>(7) != 7 || GenericMethod<long>(9L) != 9L || GenericObservations.Calls != 2)
				throw new InvalidOperationException("Generic method definition did not preserve type-specific behavior.");
			GenericObservations.Calls = 0;
			if (GenericTarget<int>.Echo(3) != 3 || GenericTarget<long>.Echo(5L) != 5L || GenericObservations.Calls != 2)
				throw new InvalidOperationException("Generic declaring type did not preserve type-specific behavior.");
#endif
		}
	}

	public sealed class AdvancedFieldTarget
	{
		private int Value;
		public static int StaticValue;
		public int Read() { return Value; }
	}

	public struct AdvancedFieldStruct
	{
		public int Value;
	}

	[HarmonyPatch(typeof(AdvancedCases), "ResultValue")]
	internal static class AdvancedResultValuePatch
	{
		[HarmonyPostfix]
		private static void Postfix(ref int __result) { __result += 10; }
	}

	[HarmonyPatch(typeof(AdvancedCases), "ResultReference")]
	internal static class AdvancedResultReferencePatch
	{
		[HarmonyPostfix]
		private static void Postfix(ref RefResult<int> __resultRef) { __resultRef = AdvancedCases.SecondReference; }
	}

	[HarmonyPatch(typeof(AdvancedCases), "TextResult")]
	internal static class AdvancedTextResultPatch
	{
		[HarmonyPostfix]
		private static void Postfix(ref string __result) { __result = "patched"; }
	}

	[HarmonyPatch(typeof(AdvancedCases), "Closure")]
	internal static class AdvancedClosurePatch
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			foreach (CodeInstruction instruction in instructions)
			{
				if (instruction.opcode == OpCodes.Ret)
					yield return CodeInstruction.CallClosure<Func<int, int>>(value => value + 7);
				yield return instruction;
			}
		}
	}

#if HARMONYAOT_STANDALONE_FACADE
	internal static class GenericTarget<T> where T : struct, IComparable<T>
	{
		[MethodImpl(MethodImplOptions.NoInlining)]
		public static T Echo(T value) { return value; }
	}

	[HarmonyPatch(typeof(AdvancedCases), "GenericMethod")]
	internal static class GenericMethodPatch
	{
		[HarmonyPostfix]
		private static void Postfix() { GenericObservations.Calls++; }
	}

	[HarmonyPatch(typeof(GenericTarget<>), "Echo")]
	internal static class GenericTypePatch
	{
		[HarmonyPostfix]
		private static void Postfix() { GenericObservations.Calls++; }
	}

	internal static class GenericObservations
	{
		internal static int Calls;
	}
#endif
}
