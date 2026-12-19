using HarmonyAot;
using HarmonyLib;

[assembly: HarmonyAotPatchAssembly("invalid-finalizer")]

namespace HarmonyAot.Fixture.InvalidFinalizer
{
	[HarmonyPatch("HarmonyAot.Fixture.Counter", "ThrowForFinalizer")]
	internal static class InvalidFinalizerPatch
	{
		[HarmonyFinalizer]
		private static object Finalizer()
		{
			return null;
		}
	}
}
