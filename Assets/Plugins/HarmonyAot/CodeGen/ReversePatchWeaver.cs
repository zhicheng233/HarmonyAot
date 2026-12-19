#if HARMONYAOT_WORKER
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HarmonyAot.CodeGen
{
	internal static class ReversePatchWeaver
	{
		internal static bool Apply(MethodDefinition target, MethodDefinition stub, string patchId, bool snapshot, string snapshotIdentity, Action<MethodDefinition> transform, HarmonyAotDirectoryWeaver.AssemblyUnit targetAssembly)
		{
			ValidateTarget(target);
			if (!stub.IsStatic || stub.HasGenericParameters)
			{
				throw new InvalidOperationException("ReversePatch stub must be a non-generic static method: " + stub.FullName);
			}
			if (!SameType(stub.ReturnType, target.ReturnType))
			{
				throw new InvalidOperationException("ReversePatch return type does not match target: " + stub.FullName);
			}

			int offset = target.IsStatic ? 0 : 1;
			if (stub.Parameters.Count != target.Parameters.Count + offset)
			{
				throw new InvalidOperationException("ReversePatch stub parameter count does not match target. Expected " + (target.Parameters.Count + offset) + ", got " + stub.Parameters.Count + ".");
			}
			if (!target.IsStatic && !SameType(stub.Parameters[0].ParameterType, target.DeclaringType.IsValueType ? (TypeReference)new ByReferenceType(target.DeclaringType) : target.DeclaringType))
			{
				throw new InvalidOperationException("ReversePatch instance stubs must receive the target instance as their first parameter.");
			}
			for (int i = 0; i < target.Parameters.Count; i++)
			{
				if (!SameType(target.Parameters[i].ParameterType, stub.Parameters[i + offset].ParameterType))
				{
					throw new InvalidOperationException("ReversePatch parameter " + i + " does not match target including ref/out variation.");
				}
			}

			string bridgePrefix = "__HarmonyAotReverseBridge_" + StableHash(target.FullName + "|" + patchId).ToString("x8");
			string bridgeName = bridgePrefix + (snapshot ? "_Snapshot_" + StableHash(snapshotIdentity).ToString("x8") : "_Original");
			if (target.DeclaringType.Methods.Any(method => method.Name.StartsWith(bridgePrefix, StringComparison.Ordinal) && method.Name != bridgeName))
				throw new InvalidOperationException("ReversePatch mode changed for " + patchId + "; weave from clean original assemblies.");
			MethodDefinition bridge = target.DeclaringType.Methods.FirstOrDefault(method => method.Name == bridgeName);
			if (bridge == null)
			{
				if (target.DeclaringType.Methods.Any(method => method.Name.StartsWith("__HarmonyAotOriginal_" + Sanitize(target.Name) + "_", StringComparison.Ordinal)))
					throw new InvalidOperationException("ReversePatch requires clean original IL for " + target.FullName + ".");
				MakeTypePublic(target.DeclaringType);
				MethodDefinition frozen = CreateFrozenBody(target, bridgeName.Replace("ReverseBridge", "ReverseFrozen"));
				transform(frozen);
				bridge = CreateBridge(target, frozen, bridgeName);
				target.DeclaringType.Methods.Add(bridge);
				targetAssembly.Changed = true;
			}
			if (IsBridgeCall(stub, bridge))
			{
				return false;
			}
			BuildStubCall(stub, bridge);
			return true;
		}

		private static void ValidateTarget(MethodDefinition target)
		{
			if (!target.HasBody || target.IsAbstract || target.IsPInvokeImpl)
			{
				throw new InvalidOperationException("ReversePatch target does not contain managed IL: " + target.FullName);
			}
			if (target.HasGenericParameters || target.DeclaringType.HasGenericParameters)
			{
				throw new InvalidOperationException("ReversePatch generic targets are not supported: " + target.FullName);
			}
			if (target.ReturnType is ByReferenceType || target.ReturnType is PointerType)
			{
				throw new InvalidOperationException("ReversePatch by-ref and pointer returns are not supported: " + target.FullName);
			}
		}

		private static void MakeTypePublic(TypeDefinition type)
		{
			if (type.IsNested)
			{
				type.Attributes = (type.Attributes & ~TypeAttributes.VisibilityMask) | TypeAttributes.NestedPublic;
				MakeTypePublic(type.DeclaringType);
			}
			else
			{
				type.Attributes = (type.Attributes & ~TypeAttributes.VisibilityMask) | TypeAttributes.Public;
			}
		}

		private static MethodDefinition CreateFrozenBody(MethodDefinition target, string name)
		{
			MethodDefinition frozen = new MethodDefinition(name, MethodAttributes.Private | MethodAttributes.HideBySig | (target.IsStatic ? MethodAttributes.Static : 0), target.Module.ImportReference(target.ReturnType));
			frozen.ImplAttributes = target.ImplAttributes;
			foreach (ParameterDefinition parameter in target.Parameters)
				frozen.Parameters.Add(new ParameterDefinition(parameter.Name, parameter.Attributes, target.Module.ImportReference(parameter.ParameterType)));
			target.DeclaringType.Methods.Add(frozen);
			MethodWeaver.CloneBody(target, frozen);
			return frozen;
		}

		private static MethodDefinition CreateBridge(MethodDefinition target, MethodDefinition invocationTarget, string name)
		{
			ModuleDefinition module = target.Module;
			MethodDefinition bridge = new MethodDefinition(name, MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, module.ImportReference(target.ReturnType));
			if (!target.IsStatic)
			{
				TypeReference instance = target.DeclaringType.IsValueType ? (TypeReference)new ByReferenceType(target.DeclaringType) : target.DeclaringType;
				bridge.Parameters.Add(new ParameterDefinition("instance", ParameterAttributes.None, module.ImportReference(instance)));
			}
			foreach (ParameterDefinition parameter in target.Parameters)
			{
				bridge.Parameters.Add(new ParameterDefinition(parameter.Name, parameter.Attributes, module.ImportReference(parameter.ParameterType)));
			}
			ILProcessor il = bridge.Body.GetILProcessor();
			for (int i = 0; i < bridge.Parameters.Count; i++)
			{
				EmitLoadArgument(il, bridge.Parameters[i]);
			}
			il.Append(Instruction.Create(OpCodes.Call, module.ImportReference(invocationTarget)));
			il.Append(Instruction.Create(OpCodes.Ret));
			return bridge;
		}

		private static void BuildStubCall(MethodDefinition stub, MethodDefinition bridge)
		{
			stub.Body = new MethodBody(stub) { InitLocals = false };
			ILProcessor il = stub.Body.GetILProcessor();
			for (int i = 0; i < stub.Parameters.Count; i++)
			{
				EmitLoadArgument(il, stub.Parameters[i]);
			}
			il.Append(Instruction.Create(OpCodes.Call, stub.Module.ImportReference(bridge)));
			il.Append(Instruction.Create(OpCodes.Ret));
		}

		private static bool IsBridgeCall(MethodDefinition stub, MethodDefinition bridge)
		{
			return stub.Body.Instructions.Any(instruction =>
				(instruction.OpCode == OpCodes.Call || instruction.OpCode == OpCodes.Callvirt) &&
				instruction.Operand is MethodReference method && method.Name == bridge.Name && SameType(method.DeclaringType, bridge.DeclaringType));
		}

		private static void EmitLoadArgument(ILProcessor il, ParameterDefinition parameter)
		{
			switch (parameter.Index)
			{
				case 0: il.Append(Instruction.Create(OpCodes.Ldarg_0)); break;
				case 1: il.Append(Instruction.Create(OpCodes.Ldarg_1)); break;
				case 2: il.Append(Instruction.Create(OpCodes.Ldarg_2)); break;
				case 3: il.Append(Instruction.Create(OpCodes.Ldarg_3)); break;
				default: il.Append(Instruction.Create(OpCodes.Ldarg, parameter)); break;
			}
		}

		private static bool SameType(TypeReference first, TypeReference second)
		{
			return (first?.FullName ?? string.Empty).Replace('+', '/') == (second?.FullName ?? string.Empty).Replace('+', '/');
		}

		private static uint StableHash(string value)
		{
			uint hash = 2166136261;
			foreach (char character in value ?? string.Empty)
			{
				hash ^= character;
				hash *= 16777619;
			}
			return hash;
		}

		private static string Sanitize(string value)
		{
			return new string((value ?? string.Empty).Select(character => char.IsLetterOrDigit(character) ? character : '_').ToArray());
		}
	}
}
#endif
