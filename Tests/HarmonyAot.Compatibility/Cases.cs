using HarmonyLib;
using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace Compatibility
{
	public static class Cases
	{
		public static string Trace;
		public static int Calls;
		[MethodImpl(MethodImplOptions.NoInlining)] public static int Ordered(int x) => x;
		[MethodImpl(MethodImplOptions.NoInlining)] public static int Skip(int x) { Calls++; return x; }
		[MethodImpl(MethodImplOptions.NoInlining)] public static int Multiply(int x) => x * 10;
		[MethodImpl(MethodImplOptions.NoInlining)] public static int Args(int value) => value;
		[MethodImpl(MethodImplOptions.NoInlining)] public static int State(ref int x, out int y) { y = ++x; return y; }
		[MethodImpl(MethodImplOptions.NoInlining)] public static int Fail() { throw new ArgumentException(); }
		[MethodImpl(MethodImplOptions.NoInlining)] public static int Source(int value) => value + 3;
		[MethodImpl(MethodImplOptions.NoInlining)] public static int ManyArguments(int a, int b, int c, int d, int e, int f) => a + 2 * b + 3 * c + 4 * d + 5 * e + 6 * f;
		[MethodImpl(MethodImplOptions.NoInlining)] public static int SnapshotSource() => 1;
		private static readonly int[] RefSlots = new int[4];
		[MethodImpl(MethodImplOptions.NoInlining)] public static ref int RefSnapshotSource() { return ref RefSlots[1]; }

		public static string CheckRefOriginal()
		{
			AdvancedCases.First = 4;
			AdvancedCases.Second = 20;
			RefOriginal.Call() = 31;
			AdvancedCases.ResultReference() = 32;
			AdvancedCases.Text = "seed";
			string original = TextOriginal.Call();
			TextOriginal.Call() = "reverse";
			string written = AdvancedCases.Text;
			string patched = AdvancedCases.TextResult();
			return AdvancedCases.First + ":" + AdvancedCases.Second + ":" + original + ":" + written + ":" + patched;
		}

		public static string CheckRefSnapshot()
		{
			Array.Clear(RefSlots, 0, RefSlots.Length);
			RefBoundaryOriginal.Call() = 41;
			RefBoundarySnapshot.Call() = 42;
			RefSnapshotSource() = 43;
			return RefSlots[1] + ":" + RefSlots[2] + ":" + RefSlots[3];
		}
		public enum Button { Normal, Override }
		[MethodImpl(MethodImplOptions.NoInlining)] public static bool Monitor(out int monitorId, Button button, int input) { monitorId = input; return input >= 0; }
		[MethodImpl(MethodImplOptions.NoInlining)] public static int Mixed() => 2;
		[MethodImpl(MethodImplOptions.NoInlining)] public static int BoxedResult() => 3;
		[MethodImpl(MethodImplOptions.NoInlining)] public static int StaticInstance() => 4;

		public static void Run()
		{
			Trace = "";
			Calls = 0;
			Console.WriteLine("PARITY Ordered(1)=" + Ordered(1) + ":" + Trace);
			Trace = "";
			Console.WriteLine("PARITY Skip(2)=" + Skip(2) + ":" + Calls + ":" + Trace);
			Console.WriteLine("PARITY Multiply(2)=" + Multiply(2));
			Console.WriteLine("PARITY Args(5)=" + Args(5));
			int x = 4, y;
			Console.WriteLine("PARITY State(4)=" + State(ref x, out y) + ":" + x + ":" + y);
			Trace = "";
			try { Console.WriteLine("PARITY Fail()=" + Fail() + ":" + Trace); }
			catch (Exception e) { Console.WriteLine("PARITY Fail()=" + e.GetType().Name + ":" + Trace); }
			foreach (int input in new[] { -1, 0, 1 })
			{
				int monitorId;
				bool pressed = Monitor(out monitorId, Button.Normal, input);
				Console.WriteLine("PARITY Monitor(" + input + ")=" + pressed + ":" + monitorId);
			}
			int overridden;
			bool overridePressed = Monitor(out overridden, Button.Override, -1);
			Console.WriteLine("PARITY Monitor(override)=" + overridePressed + ":" + overridden);
			Trace = "";
			Console.WriteLine("PARITY Mixed()=" + Mixed() + ":" + Trace);
			Console.WriteLine("PARITY BoxedResult()=" + BoxedResult());
			Console.WriteLine("PARITY StaticInstance()=" + StaticInstance());
			Console.WriteLine("PARITY NumericField()=" + new FieldTarget().NumericField());
			Console.WriteLine("PARITY Source(5)=" + Source(5));
			PrepareExplicitSnapshot();
			Console.WriteLine("PARITY SnapshotBoundary=" + SnapshotSource() + ":" + BoundaryOriginal.Call() + ":" + BoundarySnapshot.Call());
			Console.WriteLine("PARITY Reverse ref-original=" + CheckRefOriginal());
			Console.WriteLine("PARITY Reverse ref-snapshot=" + CheckRefSnapshot());
			Console.WriteLine("PARITY Original(5)=" + Original.Call(5));
			Console.WriteLine("PARITY Snapshot(5)=" + Snapshot.Call(5));
			Console.WriteLine("PARITY ReverseLocal(5)=" + ReverseLocal.Call(5));
			Console.WriteLine("PARITY ManyArguments=" + ManyArgumentsReverse.Call(1, 2, 3, 4, 5, 6));
			var valueTarget = new ReverseValueTarget { Value = 3 };
			Console.WriteLine("PARITY ReverseValue=" + ReverseValuePatch.Call(ref valueTarget, 4) + ":" + valueTarget.Value);
			InstructionCases.Run();
			TranspilerCases.Run();
			AdvancedCases.Run();
			ExtendedCases.Run();
			ApiSurface.Run();
		}
		private static void PrepareExplicitSnapshot()
		{
#if NETFRAMEWORK
			var harmony = new Harmony("compatibility.snapshot.boundary");
			harmony.CreateReversePatcher(typeof(Cases).GetMethod(nameof(SnapshotSource)), new HarmonyMethod(typeof(BoundarySnapshot).GetMethod("Call"))).Patch(HarmonyReversePatchType.Snapshot);
			harmony.CreateReversePatcher(typeof(Cases).GetMethod(nameof(RefSnapshotSource)), new HarmonyMethod(typeof(RefBoundarySnapshot).GetMethod("Call"))).Patch(HarmonyReversePatchType.Snapshot);
			harmony.Patch(typeof(Cases).GetMethod(nameof(RefSnapshotSource)), transpiler: new HarmonyMethod(typeof(RefBoundaryLate).GetMethod("Transpiler")));
			harmony.Patch(typeof(Cases).GetMethod(nameof(SnapshotSource)), transpiler: new HarmonyMethod(typeof(BoundaryLate).GetMethod("Transpiler")));
#endif
		}
	}
	internal static class InstructionCases
	{
		private static void First() { }
		private static void Second() { }

		private static void Case(string name, Action action)
		{
			try { action(); }
			catch (Exception e) { Console.WriteLine("PARITY IL " + name + " exception=" + e.GetType().Name); }
		}

		private static void State(string name, CodeMatcher matcher)
		{
			var codes = matcher.Instructions();
			string stream = string.Join(",", codes.Select(c => c.opcode.Name + (c.operand is Label ? "->" + codes.FindIndex(t => t.labels.Contains((Label)c.operand)) : c.operand is MethodBase ? "->" + ((MethodBase)c.operand).Name : c.operand == null ? "" : "=" + c.operand) + "[" + c.labels.Count + "/" + string.Join("+", c.blocks.Select(b => b.blockType.ToString()).ToArray()) + "]").ToArray());
			Console.WriteLine("PARITY IL " + name + "=" + matcher.Pos + ":" + matcher.IsValid + ":" + matcher.Remaining + ":" + stream);
		}

		public static void Run()
		{
			Case("edits", () =>
			{
				var generator = new DynamicMethod("labels", typeof(void), Type.EmptyTypes).GetILGenerator();
				Label target = generator.DefineLabel();
				var destination = new CodeInstruction(OpCodes.Ret);
				destination.labels.Add(target);
				destination.blocks.Add(new ExceptionBlock(ExceptionBlockType.EndExceptionBlock));
				var copy = new CodeInstruction(destination);
				var clone = destination.Clone();
				Console.WriteLine("PARITY IL instruction-copies=" + copy.labels.Count + ":" + copy.blocks.Count + ":" + clone.labels.Count + ":" + clone.blocks.Count);
				var matcher = new CodeMatcher(new[] { new CodeInstruction(OpCodes.Br, target), new CodeInstruction(OpCodes.Nop), destination }, generator);
				State("initial", matcher);
				matcher.Start().Insert(new CodeInstruction(OpCodes.Ldc_I4_1));
				State("insert-before", matcher);
				matcher.InsertAfterAndAdvance(new CodeInstruction(OpCodes.Pop));
				State("insert-after", matcher);
				matcher.Advance(1).RemoveInstruction();
				State("remove", matcher);
				matcher.End();
				State("end", matcher);
				matcher.Advance(-1);
				Console.WriteLine("PARITY IL offsets=" + matcher.InstructionAt(1).opcode.Name + ":" + string.Join(",", matcher.InstructionsWithOffsets(-1, 1).Select(c => c.opcode.Name).ToArray()));
				matcher.Start().Advance(-3);
				State("before-start", matcher);
			});
			Case("ranges", () =>
			{
				var matcher = new CodeMatcher(new[] { new CodeInstruction(OpCodes.Ldc_I4_0), new CodeInstruction(OpCodes.Ldc_I4_1), new CodeInstruction(OpCodes.Ldc_I4_2), new CodeInstruction(OpCodes.Ldc_I4_3), new CodeInstruction(OpCodes.Ret) });
				matcher.Start().Advance(2);
				Console.WriteLine("PARITY IL inclusive-range=" + string.Join(",", matcher.InstructionsInRange(3, 1).Select(c => c.opcode.Name).ToArray()));
				matcher.RemoveInstructionsWithOffsets(-1, 1);
				State("remove-offset-range", matcher);
			});
			Case("matching", () =>
			{
				var generator = new DynamicMethod("jumps", typeof(void), Type.EmptyTypes).GetILGenerator();
				Label label = generator.DefineLabel();
				var destination = new CodeInstruction(OpCodes.Ret);
				destination.labels.Add(label);
				var matcher = new CodeMatcher(new[] { new CodeInstruction(OpCodes.Br, label), new CodeInstruction(OpCodes.Nop), destination }, generator);
				var jump = new CodeMatch(OpCodes.Br, null, "jump");
				jump.jumpsTo.Add(2);
				matcher.Start().MatchStartForward(jump);
				Console.WriteLine("PARITY IL jump-to=" + matcher.Pos + ":" + matcher.IsValid + ":" + matcher.NamedMatch("jump").opcode.Name);
				var target = new CodeMatch(OpCodes.Ret, null, "target");
				target.jumpsFrom.Add(0);
				matcher.Start().MatchStartForward(target);
				Console.WriteLine("PARITY IL jump-from=" + matcher.Pos + ":" + matcher.IsValid + ":" + matcher.NamedMatch("target").labels.Count);
				matcher.End().MatchEndBackwards(new CodeMatch(OpCodes.Br), new CodeMatch(OpCodes.Nop));
				State("backward-end", matcher);
				matcher.End().MatchStartBackwards(new CodeMatch(OpCodes.Br), new CodeMatch(OpCodes.Nop));
				State("backward-start", matcher);
				matcher.Start().MatchStartForward(new CodeMatch(OpCodes.Throw));
				State("not-found", matcher);
			});
			Case("repeat", () =>
			{
				var matcher = new CodeMatcher(new[] { new CodeInstruction(OpCodes.Ldc_I4_1), new CodeInstruction(OpCodes.Nop), new CodeInstruction(OpCodes.Ldc_I4_1), new CodeInstruction(OpCodes.Ret) });
				var positions = new List<int>();
				matcher.Start().MatchStartForward(new CodeMatch(OpCodes.Ldc_I4_1, null, "constant")).Repeat(m => { positions.Add(m.Pos); m.SetOpcodeAndAdvance(OpCodes.Ldc_I4_2); });
				Console.WriteLine("PARITY IL repeat-positions=" + string.Join(",", positions));
				State("repeat-result", matcher);
			});
			Case("replace", () =>
			{
				MethodInfo from = typeof(InstructionCases).GetMethod("First", BindingFlags.NonPublic | BindingFlags.Static);
				MethodInfo to = typeof(InstructionCases).GetMethod("Second", BindingFlags.NonPublic | BindingFlags.Static);
				var codes = new[] { new CodeInstruction(OpCodes.Call, from), new CodeInstruction(OpCodes.Ldtoken, from), new CodeInstruction(OpCodes.Callvirt, from), new CodeInstruction(OpCodes.Call, to) };
				State("replace-result", new CodeMatcher(Transpilers.MethodReplacer(codes, from, to)));
			});
		}
	}

	public sealed class FieldTarget
	{
		private int field = 5;
		[MethodImpl(MethodImplOptions.NoInlining)] public int NumericField() => field;
	}

	public struct ReverseValueTarget
	{
		public int Value;
		[MethodImpl(MethodImplOptions.NoInlining)] public int Add(int amount) { Value += amount; return Value; }
	}


	[HarmonyPatch(typeof(Cases), "Ordered")]
	internal static class Order
	{
		[HarmonyPostfix, HarmonyPriority(Priority.Low)] static int Low(int __result) { Cases.Trace += "L"; return __result * 2; }
		[HarmonyPostfix, HarmonyPriority(Priority.High)] static int High(int __result) { Cases.Trace += "H"; return __result + 10; }
	}
	[HarmonyPatch(typeof(Cases), "Skip")]
	internal static class Gate
	{
		[HarmonyPrefix, HarmonyPriority(Priority.First)] static bool Stop(ref int __result) { __result = 10; return false; }
		[HarmonyPrefix] static void Change(ref int __result) { __result += 5; }
		[HarmonyPrefix] static void Observe() { Cases.Trace += "O"; }
		[HarmonyPostfix] static void Postfix(bool __runOriginal) { Cases.Trace += __runOriginal ? "T" : "F"; }
	}
	[HarmonyPatch(typeof(Cases), "Multiply")]
	internal static class Pass
	{
		[HarmonyPostfix] static int Postfix(int x) => x + 1;
	}
	[HarmonyPatch(typeof(Cases), "Args")]
	internal static class Arguments
	{
		[HarmonyPrefix, HarmonyPriority(Priority.High)] static void Change(ref int value) { value += 3; }
		[HarmonyPrefix] static void Edit(object[] __args) { __args[0] = (int)__args[0] + 4; }
	}
	[HarmonyPatch(typeof(Cases), "State")]
	internal static class StatePatch
	{
		[HarmonyPrefix] static void Prefix(int x, out int __state) { __state = x; }
		[HarmonyPostfix] static void Postfix(int __state, ref int __result) { __result += __state; }
	}
	[HarmonyPatch(typeof(Cases), "Fail")]
	internal static class Suppress
	{
		[HarmonyFinalizer, HarmonyPriority(Priority.High)] static void ThrowAgain() { Cases.Trace += "A"; throw new InvalidOperationException(); }
		[HarmonyFinalizer, HarmonyPriority(Priority.Low)] static Exception Recover(Exception __exception) { Cases.Trace += __exception.GetType().Name; return null; }
	}
	[HarmonyPatch(typeof(Cases), "Monitor")]
	internal static class MonitorPatch
	{
		[HarmonyPostfix] static bool Postfix(bool __result, ref int __0, object __1)
		{
			if ((Cases.Button)__1 == Cases.Button.Override) { __0 = 1; return true; }
			return __result;
		}
	}
	[HarmonyPatch(typeof(Cases), "Mixed")]
	internal static class MixedPatch
	{
		[HarmonyPostfix, HarmonyPriority(Priority.Low)] static void Void(ref int __result) { Cases.Trace += "V"; __result += 3; }
		[HarmonyPostfix, HarmonyPriority(Priority.High)] static int Pass(int result) { Cases.Trace += "P"; return result * 2; }
	}
	[HarmonyPatch(typeof(Cases), "BoxedResult")]
	internal static class BoxedResultPatch
	{
		[HarmonyPostfix] static void Postfix(ref object __result) { __result = (int)__result + 4; }
	}
	[HarmonyPatch(typeof(Cases), "StaticInstance")]
	internal static class StaticInstancePatch
	{
		[HarmonyPostfix] static void Postfix(object __instance, ref int __result) { if (__instance == null) __result++; }
	}
	[HarmonyPatch(typeof(FieldTarget), "NumericField")]
	internal static class NumericFieldPatch
	{
		[HarmonyPrefix] static void Prefix(ref int ___0) { ___0 += 2; }
	}

	[HarmonyPatch(typeof(Cases), "Source")]
	internal static class Extra
	{
		[HarmonyPostfix] static int Postfix(int __result) => __result + 10;
	}
	[HarmonyPatch(typeof(Cases), "SnapshotSource")]
	internal static class BoundaryEarly
	{
		[HarmonyTranspiler] public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			foreach (var instruction in instructions)
			{
				if (instruction.opcode == OpCodes.Ldc_I4_1) instruction.opcode = OpCodes.Ldc_I4_2;
				yield return instruction;
			}
		}
		[HarmonyPostfix] static int Postfix(int __result) => __result + 10;
	}
	[HarmonyPatch(typeof(Cases), "SnapshotSource")]
	internal static class BoundaryOriginal
	{
		[HarmonyReversePatch, MethodImpl(MethodImplOptions.NoInlining)] public static int Call() { throw new NotImplementedException(); }
	}
	[HarmonyPatch(typeof(Cases), "SnapshotSource")]
	internal static class BoundarySnapshot
	{
		[HarmonyReversePatch(HarmonyReversePatchType.Snapshot), MethodImpl(MethodImplOptions.NoInlining)] public static int Call() { throw new NotImplementedException(); }
	}
#if !NETFRAMEWORK
	[HarmonyPatch(typeof(Cases), "SnapshotSource")]
#endif
	internal static class BoundaryLate
	{
#if !NETFRAMEWORK
		[HarmonyTranspiler]
#endif
		public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			foreach (var instruction in instructions)
			{
				if (instruction.opcode == OpCodes.Ldc_I4_2) instruction.opcode = OpCodes.Ldc_I4_3;
				yield return instruction;
			}
		}
	}
	[HarmonyPatch(typeof(AdvancedCases), "ResultReference")]
	internal static class RefOriginal
	{
		[HarmonyReversePatch, MethodImpl(MethodImplOptions.NoInlining)] public static ref int Call() { throw new NotImplementedException(); }
	}
	[HarmonyPatch(typeof(AdvancedCases), "TextResult")]
	internal static class TextOriginal
	{
		[HarmonyReversePatch, MethodImpl(MethodImplOptions.NoInlining)] public static ref string Call() { throw new NotImplementedException(); }
	}
	[HarmonyPatch(typeof(Cases), "RefSnapshotSource")]
	internal static class RefBoundaryEarly
	{
		[HarmonyTranspiler] public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) { return BoundaryEarly.Transpiler(instructions); }
	}
	[HarmonyPatch(typeof(Cases), "RefSnapshotSource")]
	internal static class RefBoundaryOriginal
	{
		[HarmonyReversePatch, MethodImpl(MethodImplOptions.NoInlining)] public static ref int Call() { throw new NotImplementedException(); }
	}
	[HarmonyPatch(typeof(Cases), "RefSnapshotSource")]
	internal static class RefBoundarySnapshot
	{
		[HarmonyReversePatch(HarmonyReversePatchType.Snapshot), MethodImpl(MethodImplOptions.NoInlining)] public static ref int Call() { throw new NotImplementedException(); }
	}
#if !NETFRAMEWORK
	[HarmonyPatch(typeof(Cases), "RefSnapshotSource")]
#endif
	internal static class RefBoundaryLate
	{
#if !NETFRAMEWORK
		[HarmonyTranspiler]
#endif
		public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) { return BoundaryLate.Transpiler(instructions); }
	}
	[HarmonyPatch(typeof(Cases), "Source")]
	internal static class Original
	{
		[HarmonyReversePatch, MethodImpl(MethodImplOptions.NoInlining)]
		public static int Call(int value) { throw new NotImplementedException(); }
	}
	[HarmonyPatch(typeof(Cases), "Source")]
	internal static class ReverseLocal
	{
		[HarmonyReversePatch, MethodImpl(MethodImplOptions.NoInlining)]
		public static int Call(int value)
		{
			IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
			{
				foreach (var instruction in instructions)
				{
					if (instruction.opcode == OpCodes.Ldc_I4_3)
						instruction.opcode = OpCodes.Ldc_I4_4;
					yield return instruction;
				}
			}
			throw new NotImplementedException();
		}
	}
	[HarmonyPatch(typeof(Cases), "ManyArguments")]
	internal static class ManyArgumentsReverse
	{
		[HarmonyReversePatch, MethodImpl(MethodImplOptions.NoInlining)]
		public static int Call(int a, int b, int c, int d, int e, int f) { throw new NotImplementedException(); }
	}
	[HarmonyPatch(typeof(ReverseValueTarget), "Add")]
	internal static class ReverseValuePatch
	{
		[HarmonyReversePatch, MethodImpl(MethodImplOptions.NoInlining)]
		public static int Call(ref ReverseValueTarget instance, int amount) { throw new NotImplementedException(); }
	}
	[HarmonyPatch(typeof(Cases), "Source")]
	internal static class Snapshot
	{
		[HarmonyReversePatch(HarmonyReversePatchType.Snapshot), MethodImpl(MethodImplOptions.NoInlining)]
		public static int Call(int value) { throw new NotImplementedException(); }
	}
}
