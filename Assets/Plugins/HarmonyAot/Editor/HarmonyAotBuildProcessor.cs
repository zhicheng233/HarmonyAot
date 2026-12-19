using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.UnityLinker;
using UnityEngine;

namespace HarmonyAot.Editor
{
	public sealed class HarmonyAotBuildProcessor : IPreprocessBuildWithReport, IPostBuildPlayerScriptDLLs, IUnityLinkerProcessor
	{
		private const int CallbackOrder = -975;

		public int callbackOrder
		{
			get { return CallbackOrder; }
		}

		public void OnPreprocessBuild(BuildReport report)
		{
			if (!IsIl2CppBuild(report))
			{
				return;
			}
			string reportDirectory = GetReportDirectory();
			Directory.CreateDirectory(reportDirectory);
			Debug.Log("[HarmonyAot] Build-time annotation weaving enabled for " + report.summary.platform + ". Reports: " + reportDirectory);
		}

		public void OnPostBuildPlayerScriptDLLs(BuildReport report)
		{
			if (!IsIl2CppBuild(report))
			{
				return;
			}
			string managedDirectory = Path.Combine(GetProjectRoot(), "Library", "Bee", "PlayerScriptAssemblies");
			WeaveOrFail(managedDirectory, "player-script", GetDefaultSearchDirectories(managedDirectory));
		}

		public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
		{
			if (!IsIl2CppBuild(report) || data == null)
			{
				return null;
			}
			string inputDirectory = data.inputDirectory;
			if (string.IsNullOrEmpty(inputDirectory) || !Directory.Exists(inputDirectory) || !Directory.EnumerateFiles(inputDirectory, "*.dll", SearchOption.TopDirectoryOnly).Any())
			{
				Debug.Log("[HarmonyAot] UnityLinker did not expose managed DLL inputs; PlayerScript assemblies were already woven.");
				return null;
			}
			WeaveOrFail(inputDirectory, "unity-linker", GetDefaultSearchDirectories(inputDirectory));
			return null;
		}

		private static void WeaveOrFail(string managedDirectory, string phase, IEnumerable<string> searchDirectories)
		{
			string reportPath = Path.Combine(GetReportDirectory(), phase + ".json");
			string workerProject = Path.Combine(GetProjectRoot(), "Tools", "HarmonyAot.Worker", "HarmonyAot.Worker.csproj");
			if (!File.Exists(workerProject))
			{
				throw new BuildFailedException("HarmonyAot worker project was not found: " + workerProject);
			}
			StringBuilder arguments = new StringBuilder("run --project ").Append(Quote(workerProject)).Append(" -- --managed ").Append(Quote(managedDirectory)).Append(" --report ").Append(Quote(reportPath));
			string category = Environment.GetEnvironmentVariable("HARMONYAOT_PATCH_CATEGORY");
			if (category != null)
				arguments.Append(" --category ").Append(Quote(category == "@uncategorized" ? string.Empty : category));
			string snapshots = Environment.GetEnvironmentVariable("HARMONYAOT_REVERSE_SNAPSHOTS");
			if (!string.IsNullOrWhiteSpace(snapshots))
				foreach (string patchId in snapshots.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
					arguments.Append(" --reverse-snapshot ").Append(Quote(patchId.Trim()));
			string switches = Environment.GetEnvironmentVariable("HARMONYAOT_SWITCHABLE_PATCHES");
			if (!string.IsNullOrWhiteSpace(switches))
				foreach (string patchId in switches.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
					arguments.Append(" --switchable-patch ").Append(Quote(patchId.Trim()));
			foreach (string searchDirectory in searchDirectories.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
			{
				arguments.Append(" --search ").Append(Quote(searchDirectory));
			}
			ProcessStartInfo startInfo = new ProcessStartInfo("dotnet", arguments.ToString())
			{
				WorkingDirectory = GetProjectRoot(),
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardOutput = true,
				RedirectStandardError = true
			};
			StringBuilder output = new StringBuilder();
			using (Process process = new Process { StartInfo = startInfo })
			{
				process.OutputDataReceived += (sender, eventArgs) => AppendLine(output, eventArgs.Data);
				process.ErrorDataReceived += (sender, eventArgs) => AppendLine(output, eventArgs.Data);
				try
				{
					process.Start();
					process.BeginOutputReadLine();
					process.BeginErrorReadLine();
					if (!process.WaitForExit(600000))
					{
						process.Kill();
						throw new BuildFailedException("HarmonyAot " + phase + " worker timed out after 10 minutes. " + reportPath);
					}
					process.WaitForExit();
					if (process.ExitCode != 0)
					{
						throw new BuildFailedException("HarmonyAot " + phase + " worker failed (exit " + process.ExitCode + "). " + output + " Report: " + reportPath);
					}
				}
				catch (System.ComponentModel.Win32Exception exception)
				{
					throw new BuildFailedException("HarmonyAot needs the .NET 8 SDK on the Unity build host to run the managed worker: " + exception.Message);
				}
			}
			Debug.Log("[HarmonyAot] " + phase + " " + output);
		}

		private static void AppendLine(StringBuilder output, string line)
		{
			if (line == null)
			{
				return;
			}
			lock (output)
			{
				output.AppendLine(line);
			}
		}

		private static string Quote(string argument)
		{
			string value = argument ?? string.Empty;
			return "\"" + value.Replace("\"", "\\\"") + new string('\\', value.Reverse().TakeWhile(character => character == '\\').Count()) + "\"";
		}

		private static bool IsIl2CppBuild(BuildReport report)
		{
			return report != null && PlayerSettings.GetScriptingBackend(
				NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(report.summary.platform))) == ScriptingImplementation.IL2CPP;
		}

		private static IEnumerable<string> GetDefaultSearchDirectories(string managedDirectory)
		{
			yield return managedDirectory;
			yield return Path.Combine(GetProjectRoot(), "Library", "ScriptAssemblies");
			yield return Path.Combine(GetProjectRoot(), "Library", "Bee", "PlayerScriptAssemblies");
			yield return Path.Combine(EditorApplication.applicationContentsPath, "Managed");
			yield return Path.Combine(EditorApplication.applicationContentsPath, "Managed", "UnityEngine");
			yield return Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "Variations", "il2cpp", "Managed");
		}

		private static string GetProjectRoot()
		{
			return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
		}

		private static string GetReportDirectory()
		{
			return Path.Combine(GetProjectRoot(), "Library", "HarmonyAot");
		}
	}
}
