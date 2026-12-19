using System;
using HarmonyAot.Runtime;
using HarmonyAot.Runtime.Smoke.Fixture;

internal static class Program
{
	private static int Main()
	{
		try
		{
			if (Target.Add(2) != 3)
			{
				throw new InvalidOperationException("Fixture unexpectedly changed before runtime installation.");
			}
			if (!HarmonyAotRuntime.InstallMarkedAssembly(typeof(Target).Assembly))
			{
				throw new InvalidOperationException("Runtime marker assembly was not installed.");
			}
			if (Target.Add(2) != 8)
			{
				throw new InvalidOperationException("Runtime Prefix did not change the target result.");
			}
			Compatibility.Cases.Run();
			if (HarmonyAotRuntime.InstallMarkedAssembly(typeof(Target).Assembly))
			{
				throw new InvalidOperationException("Runtime marker assembly was installed twice.");
			}
			HarmonyAotRuntime.UninstallAllMarkedAssemblies();
			if (Target.Add(2) != 3)
			{
				throw new InvalidOperationException("Runtime Prefix was not removed by lifecycle cleanup.");
			}
			if (!HarmonyAotRuntime.InstallMarkedAssembly(typeof(Target).Assembly) || Target.Add(2) != 8)
			{
				throw new InvalidOperationException("Runtime Prefix could not be reinstalled after cleanup.");
			}
			Console.WriteLine("HarmonyAot.Runtime smoke passed: real 0Harmony install, cleanup, reinstall, and idempotence.");
			return 0;
		}
		catch (Exception exception)
		{
			Console.Error.WriteLine(exception);
			return 1;
		}
	}
}
