using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HarmonyAot.Runtime
{
	public static class HarmonyAotRuntime
	{
		private static readonly object SyncRoot = new object();
		private static readonly Dictionary<string, string> InstalledAssemblies = new Dictionary<string, string>(StringComparer.Ordinal);
		private static bool _assemblyLoadSubscribed;
		private static bool _uninstalling;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
		private static void InstallMarkedPatchAssemblies()
		{
			InstallAllMarkedAssemblies();
			if (!_assemblyLoadSubscribed)
			{
				_assemblyLoadSubscribed = true;
				AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
			}
		}

		public static void InstallAllMarkedAssemblies()
		{
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				InstallMarkedAssembly(assembly);
			}
		}

		public static bool InstallMarkedAssembly(Assembly assembly)
		{
			if (assembly == null || assembly == typeof(HarmonyAotRuntime).Assembly)
			{
				return false;
			}
			HarmonyAot.HarmonyAotPatchAssemblyAttribute marker = assembly.GetCustomAttribute<HarmonyAot.HarmonyAotPatchAssemblyAttribute>();
			if (marker == null || string.IsNullOrEmpty(marker.Id))
			{
				return false;
			}

			string assemblyKey = assembly.FullName ?? assembly.GetName().Name;
			lock (SyncRoot)
			{
				if (_uninstalling || InstalledAssemblies.ContainsKey(assemblyKey))
				{
					return false;
				}
			}

			try
			{
				new Harmony(marker.Id).PatchAll(assembly);
				lock (SyncRoot)
				{
					if (!_uninstalling)
					{
						InstalledAssemblies[assemblyKey] = marker.Id;
					}
				}
				Debug.Log("[HarmonyAot] Runtime patches installed assembly=" + assembly.GetName().Name + " id=" + marker.Id);
				return true;
			}
			catch (Exception exception)
			{
				try
				{
					// Harmony can apply earlier patch classes before reporting a later failure.
					new Harmony(marker.Id).UnpatchAll(marker.Id);
				}
				catch (Exception cleanupException)
				{
					Debug.LogWarning("[HarmonyAot] Runtime patch rollback failed id=" + marker.Id + ": " + cleanupException);
				}
				Debug.LogError("[HarmonyAot] Runtime patch installation failed assembly=" + assembly.GetName().Name + ": " + exception);
				return false;
			}
		}

		public static void UninstallAllMarkedAssemblies()
		{
			KeyValuePair<string, string>[] installed;
			lock (SyncRoot)
			{
				if (_uninstalling || InstalledAssemblies.Count == 0)
				{
					return;
				}
				_uninstalling = true;
				installed = new List<KeyValuePair<string, string>>(InstalledAssemblies).ToArray();
			}

			try
			{
				for (int i = 0; i < installed.Length; i++)
				{
					try
					{
						new Harmony(installed[i].Value).UnpatchAll(installed[i].Value);
					}
					catch (Exception exception)
					{
						Debug.LogWarning("[HarmonyAot] Runtime patch cleanup failed id=" + installed[i].Value + ": " + exception);
					}
				}
			}
			finally
			{
				lock (SyncRoot)
				{
					InstalledAssemblies.Clear();
					_uninstalling = false;
				}
			}
		}

		private static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
		{
			InstallMarkedAssembly(args.LoadedAssembly);
		}
	}
}
