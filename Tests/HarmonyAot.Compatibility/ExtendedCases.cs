using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace Compatibility
{
	public sealed class SetterTarget
	{
		private int _value;

		public int Value
		{
			[MethodImpl(MethodImplOptions.NoInlining)]
			get => _value;
			[MethodImpl(MethodImplOptions.NoInlining)]
			set => _value = value;
		}
	}

	public static class StaticCtorTarget
	{
		public static int Initialized;

		static StaticCtorTarget()
		{
			Initialized = 10;
		}
	}

	public class DelegateBase
	{
		[MethodImpl(MethodImplOptions.NoInlining)]
		public virtual int Compute(int x) => x + 1;

		[MethodImpl(MethodImplOptions.NoInlining)]
		public int Entry(int x) => Compute(x);

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int StaticAdjust(ref int value)
		{
			value += 5;
			return value * 2;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int StaticEntry(int x) => x;
	}

	public sealed class DelegateDerived : DelegateBase
	{
		[MethodImpl(MethodImplOptions.NoInlining)]
		public override int Compute(int x) => x + 100;
	}

	[HarmonyDelegate(typeof(DelegateBase), nameof(DelegateBase.Compute))]
	internal delegate int VirtualComputeDelegate(int x);

	[HarmonyDelegate(typeof(DelegateBase), nameof(DelegateBase.Compute), MethodDispatchType.Call)]
	internal delegate int DirectComputeDelegate(int x);

	[HarmonyDelegate(typeof(DelegateBase), nameof(DelegateBase.StaticAdjust), new[] { typeof(int) }, new[] { ArgumentType.Ref })]
	internal delegate int StaticAdjustDelegate(ref int value);

	public sealed class FastAccessTarget
	{
		private int _field = 3;
		public int Prop { get; set; }

		public FastAccessTarget()
		{
			Prop = 7;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public int Multiply(int a, int b) => a * b + _field;
	}

	public static class ExtendedCases
	{
		public static string EnumeratorTrace;
		public static int AsyncMoveNextCount;
		public static string OriginalMethodTrace;

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static IEnumerable<int> YieldNumbers()
		{
			yield return 10;
			yield return 20;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static async Task<int> ComputeAsync(int input)
		{
			await Task.Yield();
			return input + 10;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Overload(int x) => x + 1;

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Overload(ref int x)
		{
			x += 10;
			return x;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int Overload(int x, out int y)
		{
			y = x * 2;
			return y;
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int OriginalMethodTarget(int x) => x * 3;

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static int DebugTarget(int x) => x + 2;

		public static void Run()
		{
			var setterTarget = new SetterTarget();
			setterTarget.Value = 5;
			Console.WriteLine("PARITY Extended setter=" + setterTarget.Value.ToString(CultureInfo.InvariantCulture));

#if HARMONYAOT_STANDALONE_FACADE
			if (StaticCtorTarget.Initialized != 15)
				throw new InvalidOperationException("Static constructor postfix did not run on first type initialization: " + StaticCtorTarget.Initialized);
#endif
			typeof(StaticCtorTarget).TypeInitializer.Invoke(null, null);
			Console.WriteLine("PARITY Extended static-ctor=" + StaticCtorTarget.Initialized.ToString(CultureInfo.InvariantCulture));

			EnumeratorTrace = "";
			var items = YieldNumbers().ToArray();
			Console.WriteLine("PARITY Extended enumerator=" + string.Join(",", items) + ":" + EnumeratorTrace);

			AsyncMoveNextCount = 0;
			int asyncResult = ComputeAsync(5).GetAwaiter().GetResult();
			Console.WriteLine("PARITY Extended async=" + asyncResult.ToString(CultureInfo.InvariantCulture) + ":" + AsyncMoveNextCount.ToString(CultureInfo.InvariantCulture));

			Console.WriteLine("PARITY Extended delegate-dispatch=" + new DelegateDerived().Entry(5).ToString(CultureInfo.InvariantCulture));
			Console.WriteLine("PARITY Extended delegate-ref=" + DelegateBase.StaticEntry(4).ToString(CultureInfo.InvariantCulture));

			int normalResult = Overload(3);
			int refArg = 3;
			int refResult = Overload(ref refArg);
			int outArg;
			int outResult = Overload(3, out outArg);
			Console.WriteLine("PARITY Extended argtype-overload=" + normalResult + ":" + refResult + ":" + refArg + ":" + outResult + ":" + outArg);

			OriginalMethodTrace = "";
			int originalMethodResult = OriginalMethodTarget(4);
			Console.WriteLine("PARITY Extended original-method=" + originalMethodResult + ":" + OriginalMethodTrace);

			Console.WriteLine("PARITY Extended debug-attr=" + DebugTarget(3).ToString(CultureInfo.InvariantCulture));

			RunFastAccessAndTraverse();
		}

		private static void RunFastAccessAndTraverse()
		{
#pragma warning disable CS0618
			FastAccessTarget target = new FastAccessTarget();
#if HARMONYAOT_STANDALONE_FACADE
			InstantiationHandler<FastAccessTarget> ctor = FastAccess.CreateInstantiationHandler<FastAccessTarget>();
			if (ctor().Prop != 7)
				throw new InvalidOperationException("FastAccess.CreateInstantiationHandler did not run constructor.");
#endif

			FieldInfo fieldInfo = AccessTools.Field(typeof(FastAccessTarget), "_field");
			GetterHandler<FastAccessTarget, int> fieldGetter = FastAccess.CreateGetterHandler<FastAccessTarget, int>(fieldInfo);
			SetterHandler<FastAccessTarget, int> fieldSetter = FastAccess.CreateSetterHandler<FastAccessTarget, int>(fieldInfo);
			GetterHandler<FastAccessTarget, int> fieldGetterByName = FastAccess.CreateFieldGetter<FastAccessTarget, int>("_field");
			int initialField = fieldGetter(target);
			fieldSetter(target, 11);
			int updatedField = fieldGetterByName(target);

			PropertyInfo propInfo = AccessTools.Property(typeof(FastAccessTarget), nameof(FastAccessTarget.Prop));
			GetterHandler<FastAccessTarget, int> propGetter = FastAccess.CreateGetterHandler<FastAccessTarget, int>(propInfo);
			SetterHandler<FastAccessTarget, int> propSetter = FastAccess.CreateSetterHandler<FastAccessTarget, int>(propInfo);
			int initialProp = propGetter(target);
			propSetter(target, 22);
			int updatedProp = propGetter(target);

			MethodInfo methodInfo = AccessTools.Method(typeof(FastAccessTarget), nameof(FastAccessTarget.Multiply), new[] { typeof(int), typeof(int) });
			FastInvokeHandler invoker = HarmonyLib.MethodInvoker.GetHandler(methodInfo);
			int invoked = (int)invoker(target, 3, 4);
#pragma warning restore CS0618

			Console.WriteLine("PARITY Extended fast-access=" + initialField + ":" + updatedField + ":" + initialProp + ":" + updatedProp + ":" + invoked);

			Traverse traverse = Traverse.Create(target);
			traverse.Field("_field").SetValue(42);
			int tField = traverse.Field<int>("_field").Value;
			traverse.Property(nameof(FastAccessTarget.Prop)).SetValue(99);
			int tProp = traverse.Property<int>(nameof(FastAccessTarget.Prop)).Value;
			int tMethod = traverse.Method(nameof(FastAccessTarget.Multiply), 2, 5).GetValue<int>();
			Console.WriteLine("PARITY Extended traverse=" + tField + ":" + tProp + ":" + tMethod);
		}
	}

	[HarmonyPatch(typeof(SetterTarget), nameof(SetterTarget.Value), MethodType.Setter)]
	internal static class SetterPatch
	{
		[HarmonyPrefix]
		private static void Prefix(ref int value)
		{
			value = value * 2 + 1;
		}
	}

	[HarmonyPatch(typeof(StaticCtorTarget), MethodType.StaticConstructor)]
	internal static class StaticCtorPatch
	{
		[HarmonyPostfix]
		private static void Postfix()
		{
			StaticCtorTarget.Initialized += 5;
		}
	}

	[HarmonyPatch(typeof(ExtendedCases), nameof(ExtendedCases.YieldNumbers), MethodType.Enumerator)]
	internal static class EnumeratorPatch
	{
		[HarmonyPostfix]
		private static void Postfix(bool __result)
		{
			ExtendedCases.EnumeratorTrace += __result ? "T" : "F";
		}
	}

	[HarmonyPatch(typeof(ExtendedCases), nameof(ExtendedCases.ComputeAsync), MethodType.Async)]
	internal static class AsyncPatch
	{
		[HarmonyPostfix]
		private static void Postfix()
		{
			ExtendedCases.AsyncMoveNextCount++;
		}
	}

	[HarmonyPatch(typeof(DelegateBase), nameof(DelegateBase.Entry))]
	internal static class DelegateDispatchPatch
	{
		[HarmonyPostfix]
		private static void Postfix(int x, VirtualComputeDelegate virtualCall, DirectComputeDelegate directCall, ref int __result)
		{
			__result = virtualCall(x) * 1000 + directCall(x);
		}
	}

	[HarmonyPatch(typeof(DelegateBase), nameof(DelegateBase.StaticEntry))]
	internal static class DelegateRefPatch
	{
		[HarmonyPostfix]
		private static void Postfix(int x, StaticAdjustDelegate adjust, ref int __result)
		{
			int local = x;
			int ret = adjust(ref local);
			__result = ret * 100 + local;
		}
	}

	[HarmonyPatch(typeof(ExtendedCases), nameof(ExtendedCases.Overload), new[] { typeof(int) }, new[] { ArgumentType.Ref })]
	internal static class RefOverloadPatch
	{
		[HarmonyPostfix]
		private static void Postfix(ref int __result)
		{
			__result += 100;
		}
	}

	[HarmonyPatch(typeof(ExtendedCases), nameof(ExtendedCases.Overload), new[] { typeof(int), typeof(int) }, new[] { ArgumentType.Normal, ArgumentType.Out })]
	internal static class OutOverloadPatch
	{
		[HarmonyPostfix]
		private static void Postfix(ref int __result)
		{
			__result += 200;
		}
	}

	[HarmonyPatch(typeof(ExtendedCases), nameof(ExtendedCases.OriginalMethodTarget))]
	internal static class OriginalMethodPatch
	{
		[HarmonyPostfix, HarmonyPriority(Priority.High)]
		private static void BaseInfo(MethodBase __originalMethod)
		{
			ExtendedCases.OriginalMethodTrace += "B:" + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name + ";";
		}

		[HarmonyPostfix, HarmonyPriority(Priority.Low)]
		private static void MethodInfoParam(MethodInfo __originalMethod)
		{
			ExtendedCases.OriginalMethodTrace += "M:" + __originalMethod.DeclaringType.Name + "." + __originalMethod.Name + ":" + __originalMethod.ReturnType.Name;
		}
	}

	[HarmonyPatch(typeof(ExtendedCases), nameof(ExtendedCases.DebugTarget))]
	[HarmonyDebug]
	internal static class DebugAttrPatch
	{
		[HarmonyPostfix]
		private static void Postfix(ref int __result)
		{
			__result += 7;
		}
	}
}
