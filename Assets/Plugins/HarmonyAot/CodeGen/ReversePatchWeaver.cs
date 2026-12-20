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
			bool referenceReturn = ValidateTarget(target);
			if (!stub.IsStatic || stub.HasGenericParameters || (referenceReturn && HasGenericDeclaringType(stub.DeclaringType)))
			{
				throw new InvalidOperationException("ReversePatch stub must be a non-generic static method: " + stub.FullName);
			}
			if (referenceReturn || IsUnsupportedReturnShape(stub.ReturnType))
				ValidateReturnSignature(stub);
			if (!(referenceReturn ? HarmonyAotDirectoryWeaver.StrictSameType(stub.ReturnType, target.ReturnType) : SameType(stub.ReturnType, target.ReturnType)))
			{
				throw new InvalidOperationException("ReversePatch return type does not match target: " + stub.FullName);
			}

			int offset = target.IsStatic ? 0 : 1;
			if (stub.Parameters.Count != target.Parameters.Count + offset)
			{
				throw new InvalidOperationException("ReversePatch stub parameter count does not match target. Expected " + (target.Parameters.Count + offset) + ", got " + stub.Parameters.Count + ".");
			}
			if (!target.IsStatic && (!(referenceReturn ? HarmonyAotDirectoryWeaver.StrictSameType(stub.Parameters[0].ParameterType, target.DeclaringType.IsValueType ? (TypeReference)new ByReferenceType(target.DeclaringType) : target.DeclaringType) : SameType(stub.Parameters[0].ParameterType, target.DeclaringType.IsValueType ? (TypeReference)new ByReferenceType(target.DeclaringType) : target.DeclaringType)) || (referenceReturn && (stub.Parameters[0].IsIn || stub.Parameters[0].IsOut))))
			{
				throw new InvalidOperationException("ReversePatch instance stubs must receive the target instance as their first parameter.");
			}
			for (int i = 0; i < target.Parameters.Count; i++)
			{
				if (!(referenceReturn ? HarmonyAotDirectoryWeaver.StrictSameType(target.Parameters[i].ParameterType, stub.Parameters[i + offset].ParameterType) && SameParameterFlags(target.Parameters[i], stub.Parameters[i + offset]) : SameType(target.Parameters[i].ParameterType, stub.Parameters[i + offset].ParameterType)))
				{
					throw new InvalidOperationException("ReversePatch parameter " + i + " does not match target including ref/out variation.");
				}
			}

			string bridgePrefix = "__HarmonyAotReverseBridge_" + StableHash(target.FullName + "|" + patchId).ToString("x8");
			string bridgeName = bridgePrefix + (snapshot ? "_Snapshot_" + StableHash(snapshotIdentity).ToString("x8") : "_Original");
			if (target.DeclaringType.Methods.Any(method => method.Name.StartsWith(bridgePrefix, StringComparison.Ordinal) && method.Name != bridgeName))
				throw new InvalidOperationException("ReversePatch mode changed for " + patchId + "; weave from clean original assemblies.");
			MethodDefinition bridge = target.DeclaringType.Methods.FirstOrDefault(method => method.Name == bridgeName);
			if (bridge != null && referenceReturn && !BridgeMatches(bridge, target))
				throw new InvalidOperationException("ReversePatch existing bridge signature does not match target: " + bridge.FullName);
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
			if (IsBridgeCall(stub, bridge, referenceReturn))
			{
				return false;
			}
			BuildStubCall(stub, bridge);
			return true;
		}

		private static bool ValidateTarget(MethodDefinition target)
		{
			if (!target.HasBody || target.IsAbstract || target.IsPInvokeImpl)
				throw new InvalidOperationException("ReversePatch target does not contain managed IL: " + target.FullName);
			if (target.HasGenericParameters || HasGenericDeclaringType(target.DeclaringType))
				throw new InvalidOperationException("ReversePatch generic targets are not supported: " + target.FullName);
			return ValidateReturnSignature(target);
		}

		private static bool HasGenericDeclaringType(TypeDefinition type)
		{
			for (; type != null; type = type.DeclaringType)
				if (type.HasGenericParameters) return true;
			return false;
		}

		private static bool IsUnsupportedReturnShape(TypeReference type)
		{
			return type is ByReferenceType || type is PointerType || type is FunctionPointerType || type is RequiredModifierType || type is OptionalModifierType;
		}

		private static bool ValidateReturnSignature(MethodDefinition method)
		{
			TypeReference type = method.ReturnType;
			if (!(type is ByReferenceType reference))
			{
				if (IsUnsupportedReturnShape(type)) UnsupportedReturn(method, "modified or pointer return");
				return false;
			}
			if (HasReturnDirectionFlags(method) || method.MethodReturnType.CustomAttributes.Any(attribute =>
				attribute.AttributeType.FullName == "System.Runtime.CompilerServices.IsReadOnlyAttribute" || attribute.AttributeType.FullName == "System.Runtime.InteropServices.InAttribute"))
				UnsupportedReturn(method, "readonly or in/out return");
			TypeReference element = reference.ElementType;
			if (element is TypeSpecification || element is GenericParameter || element.MetadataType == MetadataType.Void || element.MetadataType == MetadataType.TypedByReference)
				UnsupportedReturn(method, "unsupported reference element " + element.FullName);
			switch (element.MetadataType)
			{
				case MetadataType.Boolean: case MetadataType.Char: case MetadataType.SByte: case MetadataType.Byte:
				case MetadataType.Int16: case MetadataType.UInt16: case MetadataType.Int32: case MetadataType.UInt32:
				case MetadataType.Int64: case MetadataType.UInt64: case MetadataType.Single: case MetadataType.Double:
				case MetadataType.IntPtr: case MetadataType.UIntPtr: case MetadataType.String: case MetadataType.Object:
					if (!HarmonyAotDirectoryWeaver.StrictSameType(element, element)) UnsupportedReturn(method, "invalid core type " + element.FullName);
					return true;
			}
			TypeDefinition definition;
			try { definition = element.Resolve(); }
			catch (Exception) { definition = null; }
			if (definition == null || HasGenericDeclaringType(definition)) UnsupportedReturn(method, "unresolved or generic reference element " + element.FullName);
			if (definition.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute"))
				UnsupportedReturn(method, "byref-like reference element " + element.FullName);
			return true;
		}

		private static void UnsupportedReturn(MethodDefinition method, string reason)
		{
			throw new InvalidOperationException("ReversePatch unsupported return signature: " + method.FullName + ": " + reason);
		}

		private static bool HasReturnDirectionFlags(MethodDefinition method) =>
			(method.MethodReturnType.Attributes & (ParameterAttributes.In | ParameterAttributes.Out)) != 0;

		private static bool SameParameterFlags(ParameterDefinition first, ParameterDefinition second)
		{
			return first.IsIn == second.IsIn && first.IsOut == second.IsOut;
		}

		private static bool BridgeMatches(MethodDefinition bridge, MethodDefinition target)
		{
			if (!bridge.IsStatic || bridge.HasGenericParameters || HasReturnDirectionFlags(bridge) ||
				!HarmonyAotDirectoryWeaver.StrictSameType(bridge.DeclaringType, target.DeclaringType) ||
				!HarmonyAotDirectoryWeaver.StrictSameType(bridge.ReturnType, target.ReturnType)) return false;
			int offset = target.IsStatic ? 0 : 1;
			if (bridge.Parameters.Count != target.Parameters.Count + offset) return false;
			if (offset != 0 && (bridge.Parameters[0].IsIn || bridge.Parameters[0].IsOut || !HarmonyAotDirectoryWeaver.StrictSameType(bridge.Parameters[0].ParameterType,
				target.DeclaringType.IsValueType ? (TypeReference)new ByReferenceType(target.DeclaringType) : target.DeclaringType))) return false;
			for (int i = 0; i < target.Parameters.Count; i++)
				if (!HarmonyAotDirectoryWeaver.StrictSameType(bridge.Parameters[i + offset].ParameterType, target.Parameters[i].ParameterType) ||
					!SameParameterFlags(bridge.Parameters[i + offset], target.Parameters[i])) return false;
			return true;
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

		private static bool IsBridgeCall(MethodDefinition stub, MethodDefinition bridge, bool strict)
		{
			return stub.Body.Instructions.Any(instruction =>
			{
				if (!(instruction.Operand is MethodReference method) || method.Name != bridge.Name) return false;
				if (!strict) return (instruction.OpCode == OpCodes.Call || instruction.OpCode == OpCodes.Callvirt) && SameType(method.DeclaringType, bridge.DeclaringType);
				if (instruction.OpCode != OpCodes.Call) return false;
				try
				{
					MethodDefinition resolved = method.Resolve();
					return resolved != null && resolved.MetadataToken == bridge.MetadataToken && resolved.Module.Mvid == bridge.Module.Mvid &&
						HarmonyAotDirectoryWeaver.StrictSameType(method.DeclaringType, bridge.DeclaringType) &&
						HarmonyAotDirectoryWeaver.StrictSameType(method.ReturnType, bridge.ReturnType) &&
						method.Parameters.Count == bridge.Parameters.Count &&
						method.Parameters.Select((parameter, index) => HarmonyAotDirectoryWeaver.StrictSameType(parameter.ParameterType, bridge.Parameters[index].ParameterType)).All(match => match);
				}
				catch (Exception) { return false; }
			});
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
