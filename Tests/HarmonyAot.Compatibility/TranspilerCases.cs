using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

namespace Compatibility
{
	internal static class TranspilerCases
	{
		private static string trace;

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static void Increment(ref int value) { value++; }

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Locals(int input)
		{
			int existing = input * 2;
			Increment(ref existing);
			return existing;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Branch(int input) { return input == 0 ? 10 : 20; }

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Generic(int input) { return input + 1; }

		public static T Identity<T>(T value) { return (T)(object)((int)(object)value + 100); }

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Nested(int input)
		{
			int result = 0;
			try
			{
				try
				{
					trace += "T";
					if (input == 1) throw new ArgumentException();
					if (input == 2) throw new InvalidOperationException();
					result = 10;
				}
				catch (ArgumentException) { trace += "C"; result = 20; }
				finally { trace += "F"; }
			}
			catch (InvalidOperationException) { trace += "O"; result = 30; }
			finally { trace += "E"; }
			return result;
		}

		public static void Run()
		{
			Console.WriteLine("PARITY Transpiler Locals=" + Locals(4));
			Console.WriteLine("PARITY Transpiler Branch=" + Branch(0) + ":" + Branch(1));
			Console.WriteLine("PARITY Transpiler Generic=" + Generic(4));
			for (int i = 0; i < 3; i++)
			{
				trace = "";
				int result = Nested(i);
				Console.WriteLine("PARITY Transpiler Nested(" + i + ")=" + result + ":" + trace);
			}
		}

		internal static IEnumerable<CodeInstruction> AddLocal(IEnumerable<CodeInstruction> instructions, ILGenerator generator, int value)
		{
			LocalBuilder local = generator.DeclareLocal(typeof(int));
			var codes = instructions.ToList();
			codes.InsertRange(0, new[] { new CodeInstruction(OpCodes.Ldc_I4, value), new CodeInstruction(OpCodes.Stloc, local) });
			for (int i = 0; i < codes.Count; i++)
			{
				if (codes[i].opcode != OpCodes.Ret) continue;
				var load = new CodeInstruction(OpCodes.Ldloc, local);
				load.labels.AddRange(codes[i].labels);
				codes[i].labels.Clear();
				codes.InsertRange(i, new[] { load, new CodeInstruction(OpCodes.Add) });
				i += 2;
			}
			return codes;
		}
	}

	[HarmonyPatch(typeof(TranspilerCases), "Locals")]
	internal static class LocalTranspilers
	{
		[HarmonyTranspiler, HarmonyPriority(Priority.High)]
		private static IEnumerable<CodeInstruction> First(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
		{
			return TranspilerCases.AddLocal(instructions, generator, 3);
		}

		[HarmonyTranspiler, HarmonyPriority(Priority.Low)]
		private static IEnumerable<CodeInstruction> Second(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
		{
			return TranspilerCases.AddLocal(instructions, generator, 7);
		}
	}

	[HarmonyPatch(typeof(TranspilerCases), "Branch")]
	internal static class LongBranchTranspiler
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var codes = instructions.ToList();
			int branch = codes.FindIndex(code => code.opcode.FlowControl == FlowControl.Cond_Branch && code.operand is Label);
			if (branch < 0) throw new InvalidOperationException("Expected a conditional branch");
			codes.InsertRange(branch + 1, Enumerable.Range(0, 200).Select(_ => new CodeInstruction(OpCodes.Nop)));
			return codes;
		}
	}

	[HarmonyPatch(typeof(TranspilerCases), "Generic")]
	internal static class GenericCallTranspiler
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			MethodInfo method = typeof(TranspilerCases).GetMethod("Identity").MakeGenericMethod(typeof(int));
			foreach (var instruction in instructions)
			{
				if (instruction.opcode == OpCodes.Ret)
				{
					var call = new CodeInstruction(OpCodes.Call, method);
					call.labels.AddRange(instruction.labels);
					instruction.labels.Clear();
					yield return call;
				}
				yield return instruction;
			}
		}
	}

	[HarmonyPatch(typeof(TranspilerCases), "Nested")]
	internal static class NestedTranspiler
	{
		[HarmonyTranspiler]
		private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			return instructions;
		}
	}
}
