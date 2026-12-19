#if HARMONYAOT_WORKER
using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HarmonyAot.CodeGen
{
	internal static class AccessorGenerator
	{
		internal static void Apply(HarmonyAotDirectoryWeaver.AssemblyCatalog catalog, HarmonyAotWeaveResult result)
		{
			foreach (var unit in catalog.Units.Where(item => !item.PatchOnly))
				foreach (var type in Types(unit.Assembly.MainModule.Types).ToArray())
					foreach (var method in type.Methods.ToArray())
					{
						if (!method.HasBody) continue;
						foreach (var instruction in method.Body.Instructions.ToArray())
						{
							if (!(instruction.Operand is MethodReference called) || called.DeclaringType.FullName != "HarmonyLib.AccessTools" ||
								(called.Name != "FieldRefAccess" && called.Name != "StructFieldRefAccess" && called.Name != "StaticFieldRefAccess")) continue;
							try { Rewrite(catalog, unit, method, instruction, called); }
							catch (Exception error) { result.Errors.Add("HarmonyAot accessor in " + method.FullName + ": " + error.Message); }
						}
					}
		}

		private static System.Collections.Generic.IEnumerable<TypeDefinition> Types(System.Collections.Generic.IEnumerable<TypeDefinition> types)
		{
			foreach (var type in types)
			{
				yield return type;
				foreach (var child in Types(type.NestedTypes)) yield return child;
			}
		}

		private static void Rewrite(HarmonyAotDirectoryWeaver.AssemblyCatalog catalog, HarmonyAotDirectoryWeaver.AssemblyUnit callerUnit, MethodDefinition caller, Instruction call, MethodReference called)
		{
			if (!(called is GenericInstanceMethod generic) || generic.GenericArguments.Count != 2 || called.Parameters.Count != 1 ||
				called.Parameters[0].ParameterType.FullName != "System.String" || call.Previous == null || call.Previous.OpCode != OpCodes.Ldstr)
				throw new NotSupportedException("Field access must use a two-type-parameter overload with an immediately preceding literal field name.");
			var owner = generic.GenericArguments[0];
			var fieldType = generic.GenericArguments[1];
			if (owner.ContainsGenericParameter || owner is GenericInstanceType || fieldType.ContainsGenericParameter)
				throw new NotSupportedException("Generic field owners and open field types cannot be isolated safely.");
			var ownerDefinition = owner.Resolve() ?? throw new NotSupportedException("Field owner cannot be resolved: " + owner.FullName);
			var declaring = ownerDefinition;
			FieldDefinition field = null;
			while (declaring != null)
			{
				field = declaring.Fields.FirstOrDefault(item => item.Name == (string)call.Previous.Operand);
				if (field != null) break;
				declaring = declaring.BaseType?.Resolve();
			}
			if (field == null) throw new MissingFieldException(owner.FullName, (string)call.Previous.Operand);
			if (field.FieldType.FullName != fieldType.FullName || field.FieldType.Scope.ToString() != fieldType.Scope.ToString())
				throw new NotSupportedException("Field type must exactly match the requested reference type.");
			if (!ReferenceEquals(field.DeclaringType, ownerDefinition))
				throw new NotSupportedException("Inherited field references require a bridge with a different declaring owner.");
			bool isStatic = called.Name == "StaticFieldRefAccess";
			bool isStruct = called.Name == "StructFieldRefAccess";
			if (field.IsStatic != isStatic || (!isStatic && ownerDefinition.IsValueType != isStruct))
				throw new NotSupportedException("Field staticness or owner value-type shape does not match the accessor.");
			if (field.IsInitOnly || field.IsLiteral || field.DeclaringType.HasGenericParameters)
				throw new NotSupportedException("Readonly, literal, or generic-declaring-type fields cannot use an AOT field reference.");
			for (var visible = field.DeclaringType; visible != null; visible = visible.DeclaringType)
				if (visible.DeclaringType == null ? !visible.IsPublic : !visible.IsNestedPublic)
					throw new NotSupportedException("Field declaring type must be publicly accessible to the generated bridge.");
			var targetUnit = catalog.Units.FirstOrDefault(item => ReferenceEquals(item.Assembly, field.Module.Assembly));
			if (targetUnit == null || targetUnit.PatchOnly) throw new NotSupportedException("Field declaring assembly is not writable Player input.");
			var targetModule = field.Module;
			string name = "<HarmonyAotFieldRef>" + field.DeclaringType.Methods.Count;
			while (field.DeclaringType.Methods.Any(item => item.Name == name)) name += "_";
			var bridge = new MethodDefinition(name, MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, new ByReferenceType(targetModule.ImportReference(fieldType)));
			if (!isStatic)
				bridge.Parameters.Add(new ParameterDefinition("instance", ParameterAttributes.None, isStruct ? (TypeReference)new ByReferenceType(targetModule.ImportReference(owner)) : targetModule.ImportReference(owner)));
			var il = bridge.Body.GetILProcessor();
			if (!isStatic) il.Append(il.Create(OpCodes.Ldarg_0));
			il.Append(il.Create(isStatic ? OpCodes.Ldsflda : OpCodes.Ldflda, field));
			il.Append(il.Create(OpCodes.Ret));
			field.DeclaringType.Methods.Add(bridge);
			targetUnit.Changed = true;
			call.Previous.OpCode = OpCodes.Nop;
			call.Previous.Operand = null;
			if (isStatic)
			{
				call.OpCode = OpCodes.Call;
				call.Operand = caller.Module.ImportReference(bridge);
			}
			else
			{
				var returnType = called.ReturnType as GenericInstanceType ?? throw new NotSupportedException("Unsupported field reference delegate signature.");
				var delegateType = new GenericInstanceType(caller.Module.ImportReference(returnType.ElementType));
				delegateType.GenericArguments.Add(caller.Module.ImportReference(owner));
				delegateType.GenericArguments.Add(caller.Module.ImportReference(fieldType));
				var constructor = new MethodReference(".ctor", caller.Module.TypeSystem.Void, delegateType) { HasThis = true };
				constructor.Parameters.Add(new ParameterDefinition(caller.Module.TypeSystem.Object));
				constructor.Parameters.Add(new ParameterDefinition(caller.Module.TypeSystem.IntPtr));
				var processor = caller.Body.GetILProcessor();
				call.OpCode = OpCodes.Ldnull;
				call.Operand = null;
				var function = processor.Create(OpCodes.Ldftn, caller.Module.ImportReference(bridge));
				processor.InsertAfter(call, function);
				processor.InsertAfter(function, processor.Create(OpCodes.Newobj, constructor));
			}
			callerUnit.Changed = true;
		}
	}
}
#endif
