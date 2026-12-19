using HarmonyAot;
using HarmonyLib;

[assembly: HarmonyAotPatchAssembly("runtime-smoke")]

namespace HarmonyAot.Runtime.Smoke.Fixture
{
	public static class Target
	{
		public static int Add(int value)
		{
			return value + 1;
		}
	}

	[HarmonyPatch(typeof(Target), "Add")]
	internal static class TargetPatch
	{
		[HarmonyPrefix]
		private static void Prefix(ref int value)
		{
			value += 5;
		}
	}
}
