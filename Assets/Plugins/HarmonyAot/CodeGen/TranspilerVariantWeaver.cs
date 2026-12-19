#if HARMONYAOT_WORKER
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using static HarmonyAot.CodeGen.HarmonyAotDirectoryWeaver;

namespace HarmonyAot.CodeGen
{
	internal static class TranspilerVariantWeaver
	{
		internal static bool Apply(MethodDefinition target, IList<PatchMethod> ordered, string targetPath, IEnumerable<string> loadDirectories, HarmonyAotWeaveResult result)
		{
			var switches = ordered.Where(patch => patch.SwitchIndex >= 0).ToArray();
			if (switches.Length != 1)
				throw new InvalidOperationException("Exactly one switchable transpiler is supported per target: " + target.FullName);
			PatchMethod selected = switches[0];
			if (selected.RegistryCapture == null)
				throw new InvalidOperationException("Switchable transpiler has no registry snapshot method: " + selected.PatchId);

			string prefix = "__HarmonyAotTranspilerVariant_" + Hash(target.FullName) + "_";
			string identity = string.Join("|", ordered.Select(patch => patch.PatchId + ":" + patch.SwitchIndex)) + "|" + selected.RegistryCapture.FullName;
			string name = prefix + Hash(identity);
			string disabledName = name + "_disabled";
			string enabledName = name + "_enabled";
			var existing = target.DeclaringType.Methods.Where(method => method.Name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
			if (existing.Length != 0)
			{
				if (existing.Length == 2 && existing.Any(method => method.Name == disabledName) && existing.Any(method => method.Name == enabledName)) return false;
				throw new InvalidOperationException("A different HarmonyAot transpiler variant is already present. Rebuild from an unmodified managed assembly directory: " + target.FullName);
			}
			if (!target.HasBody || target.IsConstructor || target.HasGenericParameters || HasGenericDeclaringType(target.DeclaringType))
				throw new NotSupportedException("Switchable transpilers require a non-constructor, non-generic method body: " + target.FullName);
			if (ordered.Any(patch => target.DeclaringType.Methods.Any(method => method.Name == TranspilerWeaver.BuildMarkerName(target, patch))))
				throw new InvalidOperationException("A transpiler was already woven without variants. Rebuild from an unmodified managed assembly directory: " + target.FullName);

			MethodDefinition disabled = null;
			MethodDefinition enabled = null;
			try
			{
				disabled = CreateHelper(target, disabledName);
				enabled = CreateHelper(target, enabledName);
				Transform(disabled, target, ordered.Where(patch => patch != selected), targetPath, loadDirectories, result);
				Transform(enabled, target, ordered, targetPath, loadDirectories, result);
				BuildDispatch(target, disabled, enabled, selected);
			}
			catch
			{
				if (disabled != null) target.DeclaringType.Methods.Remove(disabled);
				if (enabled != null) target.DeclaringType.Methods.Remove(enabled);
				throw;
			}
			return true;
		}

		private static bool HasGenericDeclaringType(TypeDefinition type)
		{
			for (; type != null; type = type.DeclaringType)
				if (type.HasGenericParameters) return true;
			return false;
		}

		private static MethodDefinition CreateHelper(MethodDefinition target, string name)
		{
			var attributes = MethodAttributes.Private | MethodAttributes.HideBySig | (target.IsStatic ? MethodAttributes.Static : 0);
			var helper = new MethodDefinition(name, attributes, target.ReturnType) { ImplAttributes = target.ImplAttributes };
			foreach (var parameter in target.Parameters)
				helper.Parameters.Add(new ParameterDefinition(parameter.Name, parameter.Attributes, parameter.ParameterType));
			target.DeclaringType.Methods.Add(helper);
			try { MethodWeaver.CloneBody(target, helper); }
			catch { target.DeclaringType.Methods.Remove(helper); throw; }
			return helper;
		}

		private static void Transform(MethodDefinition helper, MethodDefinition original, IEnumerable<PatchMethod> patches, string targetPath, IEnumerable<string> loadDirectories, HarmonyAotWeaveResult result)
		{
			using var pipeline = new TranspilerWeaver.Pipeline(helper, targetPath, loadDirectories, result, original);
			foreach (var patch in patches) pipeline.Apply(patch, false);
			pipeline.Finish();
		}

		private static void BuildDispatch(MethodDefinition target, MethodDefinition disabled, MethodDefinition enabled, PatchMethod selected)
		{
			var body = new Mono.Cecil.Cil.MethodBody(target);
			var il = body.GetILProcessor();
			var useDisabled = Instruction.Create(OpCodes.Nop);
			var useEnabled = Instruction.Create(OpCodes.Nop);
			var snapshot = new VariableDefinition(target.Module.ImportReference(selected.RegistryCapture.ReturnType));
			body.Variables.Add(snapshot);
			il.Emit(OpCodes.Call, target.Module.ImportReference(selected.RegistryCapture));
			il.Emit(OpCodes.Stloc, snapshot);
			il.Emit(OpCodes.Ldloc, snapshot);
			il.Emit(OpCodes.Brfalse, useEnabled);
			il.Emit(OpCodes.Ldloc, snapshot);
			il.Emit(OpCodes.Ldlen);
			il.Emit(OpCodes.Conv_I4);
			il.Emit(OpCodes.Ldc_I4, selected.SwitchIndex);
			il.Emit(OpCodes.Ble, useEnabled);
			il.Emit(OpCodes.Ldloc, snapshot);
			il.Emit(OpCodes.Ldc_I4, selected.SwitchIndex);
			il.Emit(OpCodes.Ldelem_U1);
			il.Emit(OpCodes.Brfalse, useDisabled);
			il.Append(useEnabled);
			EmitCall(il, target, enabled);
			il.Append(useDisabled);
			EmitCall(il, target, disabled);
			target.Body = body;
		}

		private static void EmitCall(ILProcessor il, MethodDefinition target, MethodDefinition helper)
		{
			if (target.HasThis) il.Append(Instruction.Create(OpCodes.Ldarg_0));
			foreach (var parameter in target.Parameters) il.Append(Instruction.Create(OpCodes.Ldarg, parameter));
			il.Append(Instruction.Create(OpCodes.Call, helper));
			il.Append(Instruction.Create(OpCodes.Ret));
		}

		private static string Hash(string value)
		{
			uint hash = 2166136261;
			foreach (char character in value) { hash ^= character; hash *= 16777619; }
			return hash.ToString("x8");
		}
	}
}
#endif
