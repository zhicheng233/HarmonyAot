#if HARMONYAOT_WORKER
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using AssemblyCatalog = HarmonyAot.CodeGen.HarmonyAotDirectoryWeaver.AssemblyCatalog;
using AssemblyUnit = HarmonyAot.CodeGen.HarmonyAotDirectoryWeaver.AssemblyUnit;
using PatchMethod = HarmonyAot.CodeGen.HarmonyAotDirectoryWeaver.PatchMethod;

namespace HarmonyAot.CodeGen
{
	internal sealed class PatchRegistryGenerator
	{
		private const string ProviderName = "<HarmonyAotPatchManifest>";
		private readonly AssemblyCatalog catalog;
		private readonly HarmonyAotWeaveResult result;
		private readonly Dictionary<AssemblyUnit, List<Record>> records = new Dictionary<AssemblyUnit, List<Record>>();

		private sealed class Record
		{
			public MethodDefinition Target;
			public PatchMethod Patch;
			public MethodDefinition Replacement;
		}

		internal PatchRegistryGenerator(AssemblyCatalog catalog, HarmonyAotWeaveResult result)
		{
			this.catalog = catalog;
			this.result = result;
		}

		internal void Add(MethodDefinition target, PatchMethod patch, MethodDefinition replacement)
		{
			var unit = catalog.FindUnit(target.Module.Assembly);
			if (unit.PatchOnly || patch.Assembly.PatchOnly || (replacement != null && catalog.FindUnit(replacement.Module.Assembly).PatchOnly))
			{
				result.Errors.Add("Player patch registration requires target, patch and replacement assemblies in the writable Player input: " + patch.Method.FullName);
				return;
			}
			if (!records.TryGetValue(unit, out var list)) records.Add(unit, list = new List<Record>());
			if (!list.Any(item => item.Target == target && item.Patch == patch && item.Replacement == replacement))
				list.Add(new Record { Target = target, Patch = patch, Replacement = replacement });
		}

		internal void Emit()
		{
			if (records.Count == 0) return;
			var registry = catalog.FindTypes("HarmonyAot.PlayerPatchRegistry").FirstOrDefault();
			var manifest = catalog.FindTypes("HarmonyAot.PlayerPatchManifestAttribute").FirstOrDefault();
			if (registry == null || manifest == null)
			{
				result.Warnings.Add("Player patch registry facade is absent; no runtime patch manifests were generated (expected for synthetic inputs without the Player facade).");
				return;
			}
			var register = registry.Methods.Single(method => method.Name == "Register" && method.IsStatic && method.Parameters.Count == 12);
			var manifestConstructor = manifest.Methods.Single(method => method.IsConstructor && !method.IsStatic && method.Parameters.Count == 1);
			var preserve = manifest.Module.GetType("HarmonyAot.PreserveAttribute") ??
				throw new InvalidOperationException("Player patch registry facade has no linker preservation attribute. Rebuild the facade with the current worker.");
			var preserveConstructor = preserve.Methods.Single(method => method.IsConstructor && !method.IsStatic && !method.HasParameters);

			foreach (var group in records)
			{
				var unit = group.Key;
				var module = unit.Assembly.MainModule;
				// A prior weave owns its provider and attribute. Never duplicate either on reweave.
				var old = module.Types.FirstOrDefault(type => type.Namespace == "HarmonyAot.Generated" && type.Name == ProviderName);
				if (old != null)
				{
					foreach (var attribute in unit.Assembly.CustomAttributes.Where(attribute => attribute.AttributeType.FullName == manifest.FullName && attribute.ConstructorArguments.Count == 1 && attribute.ConstructorArguments[0].Value is TypeReference type && type.FullName == old.FullName).ToArray())
						unit.Assembly.CustomAttributes.Remove(attribute);
					module.Types.Remove(old);
				}
				var provider = new TypeDefinition("HarmonyAot.Generated", ProviderName, Mono.Cecil.TypeAttributes.NotPublic | Mono.Cecil.TypeAttributes.Abstract | Mono.Cecil.TypeAttributes.Sealed | Mono.Cecil.TypeAttributes.BeforeFieldInit, module.TypeSystem.Object);
				module.Types.Add(provider);
				var method = new MethodDefinition("Register", Mono.Cecil.MethodAttributes.Public | Mono.Cecil.MethodAttributes.Static | Mono.Cecil.MethodAttributes.HideBySig, module.TypeSystem.Void);
				provider.Methods.Add(method);
				provider.CustomAttributes.Add(new CustomAttribute(module.ImportReference(preserveConstructor)));
				method.CustomAttributes.Add(new CustomAttribute(module.ImportReference(preserveConstructor)));
				var attributeValue = new CustomAttribute(module.ImportReference(manifestConstructor));
				attributeValue.ConstructorArguments.Add(new CustomAttributeArgument(module.ImportReference(manifestConstructor.Parameters[0].ParameterType), provider));
				unit.Assembly.CustomAttributes.Add(attributeValue);
				var il = method.Body.GetILProcessor();
				foreach (var record in group.Value)
				{
					EmitMethod(il, module, record.Target, false);
					EmitMethod(il, module, record.Patch.Method, true);
					EmitMethod(il, module, record.Replacement, false);
					EmitString(il, record.Patch.PatchId);
					EmitString(il, record.Patch.OwnerId);
					EmitString(il, record.Patch.Category);
					il.Append(il.Create(OpCodes.Ldc_I4, (int)record.Patch.Kind));
					il.Append(il.Create(OpCodes.Ldc_I4, record.Patch.Priority));
					il.Append(il.Create(OpCodes.Ldc_I4, record.Patch.RegistrationIndex));
					EmitStrings(il, module, record.Patch.Before);
					EmitStrings(il, module, record.Patch.After);
					il.Append(il.Create(OpCodes.Ldc_I4, record.Patch.SwitchIndex));
					il.Append(il.Create(OpCodes.Call, module.ImportReference(register)));
				}
				il.Append(il.Create(OpCodes.Ret));
				unit.Changed = true;
			}
		}

		private static void EmitMethod(ILProcessor il, ModuleDefinition module, MethodDefinition method, bool methodInfo)
		{
			if (method == null) { il.Append(il.Create(OpCodes.Ldnull)); return; }
			il.Append(il.Create(OpCodes.Ldtoken, module.ImportReference(method)));
			il.Append(il.Create(OpCodes.Ldtoken, module.ImportReference(method.DeclaringType)));
			il.Append(il.Create(OpCodes.Call, MethodWeaver.PlayerGetMethodFromHandle(module, true)));
			if (methodInfo) il.Append(il.Create(OpCodes.Castclass, MethodWeaver.PlayerCoreType(module, "System.Reflection", "MethodInfo")));
		}

		private static void EmitString(ILProcessor il, string value)
		{
			il.Append(value == null ? il.Create(OpCodes.Ldnull) : il.Create(OpCodes.Ldstr, value));
		}

		private static void EmitStrings(ILProcessor il, ModuleDefinition module, HashSet<string> values)
		{
			var sorted = values == null ? Array.Empty<string>() : values.OrderBy(value => value, StringComparer.Ordinal).ToArray();
			il.Append(il.Create(OpCodes.Ldc_I4, sorted.Length));
			il.Append(il.Create(OpCodes.Newarr, module.TypeSystem.String));
			for (int index = 0; index < sorted.Length; index++)
			{
				il.Append(il.Create(OpCodes.Dup));
				il.Append(il.Create(OpCodes.Ldc_I4, index));
				il.Append(il.Create(OpCodes.Ldstr, sorted[index]));
				il.Append(il.Create(OpCodes.Stelem_Ref));
			}
		}
	}
}
#endif
