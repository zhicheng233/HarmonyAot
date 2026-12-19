using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyAot;
using HarmonyLib;

[assembly: HarmonyAotPatchAssembly("forbidden-buildtime")]

namespace HarmonyAot.Fixture.ForbiddenBuildTime
{
	[HarmonyPatch(typeof(HarmonyAot.Fixture.Counter))]
	internal static class ForbiddenBuildTimePatch
	{
		[DllImport("kernel32")]
		private static extern uint GetCurrentThreadId();

		[HarmonyTargetMethod]
		private static MethodBase TargetMethod()
		{
			NativeWrapper();
			return typeof(HarmonyAot.Fixture.Counter).GetMethod("DynamicTarget");
		}

		[HarmonyPostfix]
		private static void Postfix()
		{
		}

		private static uint NativeWrapper()
		{
			return GetCurrentThreadId();
		}
	}
}

