using UnityEditor;

namespace HarmonyAot.Editor
{
	[InitializeOnLoad]
	internal static class HarmonyAotEditorLifecycle
	{
		static HarmonyAotEditorLifecycle()
		{
			AssemblyReloadEvents.beforeAssemblyReload += CleanupRuntimePatches;
			EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
			EditorApplication.quitting += CleanupRuntimePatches;
		}

		private static void OnPlayModeStateChanged(PlayModeStateChange state)
		{
			if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode)
			{
				CleanupRuntimePatches();
			}
		}

		private static void CleanupRuntimePatches()
		{
			HarmonyAot.Runtime.HarmonyAotRuntime.UninstallAllMarkedAssemblies();
		}
	}
}
