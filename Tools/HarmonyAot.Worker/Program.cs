using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using HarmonyAot.CodeGen;

namespace HarmonyAot.Worker
{
	internal static class Program
	{
		private static int Main(string[] args)
		{
			string managedDirectory = null;
			string reportPath = null;
			string patchCategory = null;
			List<string> searchDirectories = new List<string>();
			List<string> patchAssemblies = new List<string>();
			List<string> reverseSnapshots = new List<string>();
			List<string> switchablePatches = new List<string>();
			for (int i = 0; i < args.Length; i++)
			{
				if (i + 1 >= args.Length)
				{
					return Fail("Missing value for " + args[i]);
				}
				switch (args[i])
				{
					case "--managed": managedDirectory = args[++i]; break;
					case "--report": reportPath = args[++i]; break;
					case "--search": searchDirectories.Add(args[++i]); break;
					case "--patch": patchAssemblies.Add(args[++i]); break;
					case "--reverse-snapshot": reverseSnapshots.Add(args[++i]); break;
					case "--switchable-patch": switchablePatches.Add(args[++i]); break;
					case "--category": patchCategory = args[++i]; break;
					default: return Fail("Unknown option: " + args[i]);
				}
			}
			if (string.IsNullOrWhiteSpace(managedDirectory) || string.IsNullOrWhiteSpace(reportPath))
			{
				return Fail("Usage: --managed <directory> --report <json-path> [--patch <Patch.dll> ...] [--search <directory> ...] [--reverse-snapshot <PatchId> ...] [--switchable-patch <PatchId> ...] [--category <name-or-empty>]");
			}
			try
			{
				managedDirectory = Path.GetFullPath(managedDirectory);
				List<string> managedPatchAssemblies = new List<string>();
				foreach (string patchAssembly in patchAssemblies)
				{
					string source = Path.GetFullPath(patchAssembly);
					if (!File.Exists(source))
					{
						return Fail("Patch assembly was not found: " + source);
					}
					string destination = Path.Combine(managedDirectory, Path.GetFileName(source));
					if (!string.Equals(source, Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase))
					{
						Directory.CreateDirectory(managedDirectory);
						if (File.Exists(destination))
						{
							if (!FilesEqual(source, destination))
							{
								string sourceName = AssemblyName.GetAssemblyName(source).Name;
								string destinationName = AssemblyName.GetAssemblyName(destination).Name;
								if (!string.Equals(sourceName, destinationName, StringComparison.OrdinalIgnoreCase))
								{
									return Fail("Patch destination already contains a different assembly: " + destination);
								}
								File.Copy(source, destination, true);
								Console.WriteLine("[HarmonyAot] refreshed patch copy=" + destination);
							}
							else
							{
								Console.WriteLine("[HarmonyAot] patch already present=" + destination);
							}
							}
						else
						{
							File.Copy(source, destination);
							Console.WriteLine("[HarmonyAot] copied patch=" + source + " to=" + destination);
						}
					}
					managedPatchAssemblies.Add(destination);
				}
				HarmonyAotWeaveResult result = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = managedDirectory,
					AdditionalSearchDirectories = searchDirectories,
					PatchAssemblies = managedPatchAssemblies,
					ReverseSnapshots = reverseSnapshots,
					SwitchablePatches = switchablePatches,
					PatchCategory = patchCategory,
					StripPatchMetadata = true
				});
				result.WriteJson(Path.GetFullPath(reportPath));
				foreach (string warning in result.Warnings)
				{
					Console.Error.WriteLine("[HarmonyAot] warning: " + warning);
				}
				foreach (string error in result.Errors)
				{
					Console.Error.WriteLine("[HarmonyAot] error: " + error);
				}
				Console.WriteLine("[HarmonyAot] patches=" + result.Entries.Count + " changedAssemblies=" + string.Join(",", result.ChangedAssemblies) + " report=" + reportPath);
				return result.Success ? 0 : 1;
			}
			catch (Exception exception)
			{
				return Fail(exception.ToString());
			}
		}

		private static int Fail(string message)
		{
			Console.Error.WriteLine("[HarmonyAot] " + message);
			return 2;
		}

		private static bool FilesEqual(string left, string right)
		{
			if (new FileInfo(left).Length != new FileInfo(right).Length)
			{
				return false;
			}
			using SHA256 sha = SHA256.Create();
			using FileStream leftStream = File.OpenRead(left);
			using FileStream rightStream = File.OpenRead(right);
			byte[] leftHash = sha.ComputeHash(leftStream);
			sha.Initialize();
			byte[] rightHash = sha.ComputeHash(rightStream);
			return CryptographicOperations.FixedTimeEquals(leftHash, rightHash);
		}
	}
}
