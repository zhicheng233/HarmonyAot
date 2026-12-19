#if HARMONYAOT_WORKER
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Mono.Cecil;

namespace HarmonyAot.CodeGen
{
	internal sealed class BuildTimeLoadContext : AssemblyLoadContext, IDisposable
	{
		private static readonly string[] ForbiddenReferences =
		{
			"Assembly-CSharp",
			"MelonLoader"
		};

		private readonly Dictionary<string, string> _assemblies;

		internal BuildTimeLoadContext(IEnumerable<string> directories)
			: base("HarmonyAot.BuildTime." + Guid.NewGuid().ToString("N"), isCollectible: true)
		{
			_assemblies = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			foreach (string directory in directories.Where(Directory.Exists))
			{
				foreach (string path in Directory.EnumerateFiles(directory, "*.dll", SearchOption.TopDirectoryOnly))
				{
					string name = Path.GetFileNameWithoutExtension(path);
					if (!_assemblies.ContainsKey(name))
					{
						_assemblies.Add(name, path);
					}
				}
			}
		}

		internal Assembly LoadPureManaged(string path, AssemblyDefinition definition, string purpose)
		{
			ValidatePureManaged(definition, purpose);
			return LoadAssemblyFromStream(path);
		}

		internal Assembly LoadManaged(string path)
		{
			return LoadAssemblyFromStream(path);
		}

		protected override Assembly Load(AssemblyName assemblyName)
		{
			if (assemblyName?.Name != null && _assemblies.TryGetValue(assemblyName.Name, out string path))
			{
				return LoadAssemblyFromStream(path);
			}
			return null;
		}

		private Assembly LoadAssemblyFromStream(string path)
		{
			using FileStream assemblyStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			string symbolPath = Path.ChangeExtension(path, ".pdb");
			if (File.Exists(symbolPath))
			{
				using FileStream symbolStream = new FileStream(symbolPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
				return LoadFromStream(assemblyStream, symbolStream);
			}
			return LoadFromStream(assemblyStream);
		}

		public void Dispose()
		{
			Unload();
		}

		internal static void ValidatePureManaged(AssemblyDefinition assembly, string purpose)
		{
			foreach (AssemblyNameReference reference in assembly.MainModule.AssemblyReferences)
			{
				string name = reference.Name ?? string.Empty;
				if (ForbiddenReferences.Any(forbidden => string.Equals(forbidden, name, StringComparison.OrdinalIgnoreCase)) ||
					name.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase) ||
					name.StartsWith("UnityEditor", StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidOperationException(purpose + " must use pure managed dependencies. Forbidden reference: " + name + ".");
				}
			}

		}

		internal static void ValidateExecutionMethod(AssemblyDefinition assembly, MethodDefinition method, string purpose)
		{
			ValidatePureManaged(assembly, purpose);
			if (method == null)
			{
				throw new InvalidOperationException(purpose + " method could not be resolved.");
			}
			if (method.IsPInvokeImpl)
			{
				throw new InvalidOperationException(purpose + " cannot be a P/Invoke method: " + method.FullName + ".");
			}
			ValidateExecutionMethod(assembly, method, purpose, new HashSet<MethodDefinition>());
		}

		private static void ValidateExecutionMethod(AssemblyDefinition assembly, MethodDefinition method, string purpose, HashSet<MethodDefinition> visited)
		{
			if (method == null || !visited.Add(method) || !method.HasBody)
			{
				return;
			}
			foreach (Mono.Cecil.Cil.Instruction instruction in method.Body.Instructions)
			{
				if ((instruction.OpCode != Mono.Cecil.Cil.OpCodes.Call && instruction.OpCode != Mono.Cecil.Cil.OpCodes.Callvirt) || !(instruction.Operand is MethodReference called))
				{
					continue;
				}
				MethodDefinition resolved = called.Resolve();
				if (resolved != null && resolved.IsPInvokeImpl)
				{
					throw new InvalidOperationException(purpose + " cannot call P/Invoke method " + resolved.FullName + ".");
				}
				if (resolved != null && resolved.Module.Assembly.Name.Name == assembly.Name.Name)
				{
					ValidateExecutionMethod(assembly, resolved, purpose, visited);
				}
			}
		}
	}
}
#endif
