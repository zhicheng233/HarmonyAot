using HarmonyAot;
using HarmonyLib;

[assembly: HarmonyAotPatchAssembly("runtime-registration")]

namespace HarmonyAot.Fixture.RuntimeRegistration
{
	public static class RuntimeRegistration
	{
		public static void Install()
		{
			new Harmony("runtime-registration").PatchAll();
		}

		public static void InstallViaFactory()
		{
			Harmony.CreateAndPatchAll(typeof(RuntimeRegistration).Assembly, "runtime-registration");
		}

		public static void InstallCategory()
		{
			new Harmony("runtime-registration").PatchAllUncategorized();
		}

		public static void InstallArbitrary()
		{
			new Harmony("runtime-registration").Patch(null);
		}

		public static void InstallReverse()
		{
			Harmony.ReversePatch(null, null);
		}
	}
}
