#if HARMONYAOT_WORKER
using System;
using System.Collections.Generic;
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
							if (instruction.OpCode != OpCodes.Call && instruction.OpCode != OpCodes.Ldftn && instruction.OpCode != OpCodes.Ldvirtftn) continue;
							try
							{
								var definition = called.Resolve();
								if (definition == null) throw new NotSupportedException("Cannot resolve accessor " + called.FullName);
								if (!definition.DeclaringType.Methods.Any(m => m.Name == "AccessorNotGenerated" && m.IsStatic && m.Parameters.Count == 0 && m.ReturnType.FullName == "System.NotSupportedException")) continue;
								if (instruction.OpCode != OpCodes.Call) throw new NotSupportedException("Accessor method-group address cannot be generated: " + called.FullName);
								Rewrite(catalog, unit, method, instruction, called, definition);
							}
							catch (Exception error) { result.Errors.Add("HarmonyAot accessor in " + method.FullName + ": " + called.FullName + ": " + error.Message); }
						}
					}
		}

		private static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> types)
		{
			foreach (var type in types) { yield return type; foreach (var child in Types(type.NestedTypes)) yield return child; }
		}

		private static bool Parameter(TypeReference type, int position, bool byRef = false)
		{
			if (byRef) { if (!(type is ByReferenceType reference)) return false; type = reference.ElementType; }
			return type is GenericParameter parameter && parameter.Type == GenericParameterType.Method && parameter.Position == position;
		}

		private static void Rewrite(HarmonyAotDirectoryWeaver.AssemblyCatalog catalog, HarmonyAotDirectoryWeaver.AssemblyUnit callerUnit, MethodDefinition caller, Instruction call, MethodReference called, MethodDefinition definition)
		{
			if (!(called is GenericInstanceMethod generic) || !definition.IsStatic || generic.GenericArguments.Count != definition.GenericParameters.Count)
				throw new NotSupportedException("Unsupported accessor signature.");
			int count = generic.GenericArguments.Count;
			bool two = count == 2, single = count == 1;
			bool structure = called.Name == "StructFieldRefAccess", statics = called.Name == "StaticFieldRefAccess";
			bool directInstance = two && !statics && definition.Parameters.Count == 2 && Parameter(definition.Parameters[0].ParameterType, 0, structure);
			bool typeForm = single && definition.Parameters.Count == 2 && definition.Parameters[0].ParameterType.FullName == "System.Type";
			bool simple = definition.Parameters.Count == 1;
			int valueIndex = two ? 1 : 0;
			bool direct = statics || directInstance;
			bool returnValid = direct ? Parameter(definition.ReturnType, valueIndex, true) :
				definition.ReturnType is GenericInstanceType delegateReturn && delegateReturn.ElementType.FullName == (structure ? "HarmonyLib.AccessTools/StructFieldRef`2" : "HarmonyLib.AccessTools/FieldRef`2") &&
				delegateReturn.GenericArguments.Count == 2 && Parameter(delegateReturn.GenericArguments[1], valueIndex) &&
				(two ? Parameter(delegateReturn.GenericArguments[0], 0) : delegateReturn.GenericArguments[0].MetadataType == MetadataType.Object);
			if ((!two && !single) || (single && structure) || !(simple || directInstance || typeForm) ||
				definition.Parameters[definition.Parameters.Count - 1].ParameterType.MetadataType != MetadataType.String || !returnValid)
				throw new NotSupportedException("Unsupported accessor overload (FieldInfo and dynamic signatures are not supported).");
			if (call.Previous == null || call.Previous.OpCode != OpCodes.Ldstr) throw new NotSupportedException("Field name must be an immediately preceding string literal.");
			var consumed = new List<Instruction> { call.Previous };
			string fieldName = (string)call.Previous.Operand;
			TypeReference owner;
			if (two) owner = generic.GenericArguments[0];
			else if (typeForm)
			{
				var getType = call.Previous.Previous;
				var token = getType?.Previous;
				if (token == null || token.OpCode != OpCodes.Ldtoken || !(token.Operand is TypeReference tokenType) || getType.OpCode != OpCodes.Call || !(getType.Operand is MethodReference get) ||
					get.Name != "GetTypeFromHandle" || get.DeclaringType.FullName != "System.Type" || get.HasThis || get.Parameters.Count != 1 || get.Parameters[0].ParameterType.FullName != "System.RuntimeTypeHandle" ||
					!HarmonyAotDirectoryWeaver.StrictSameType(get.DeclaringType, MethodWeaver.PlayerCoreType(caller.Module, "System", "Type")) ||
					!HarmonyAotDirectoryWeaver.StrictSameType(get.ReturnType, get.DeclaringType) ||
					!HarmonyAotDirectoryWeaver.StrictSameType(get.Parameters[0].ParameterType, MethodWeaver.PlayerCoreType(caller.Module, "System", "RuntimeTypeHandle", true)))
					throw new NotSupportedException("Type argument must be a literal typeof expression.");
				owner = tokenType; consumed.Insert(0, token); consumed.Insert(1, getType);
			}
			else
			{
				int colon = fieldName.IndexOf(':');
				if (colon <= 0 || colon != fieldName.LastIndexOf(':') || colon == fieldName.Length - 1) throw new NotSupportedException("Expected an exact Type:field literal.");
				string name = fieldName.Substring(0, colon); fieldName = fieldName.Substring(colon + 1);
				var matches = catalog.FindTypes(name).Where(t => t.FullName.Replace('/', '+') == name).ToArray();
				if (matches.Length != 1) throw new NotSupportedException("Type:field owner must uniquely match a full reflection type name: " + name);
				owner = matches[0];
			}
			ValidateSequence(caller, consumed, call);
			var fieldType = generic.GenericArguments[valueIndex];
			if (owner.ContainsGenericParameter || owner is TypeSpecification || fieldType.ContainsGenericParameter) throw new NotSupportedException("Generic or compound field owners and open field types are unsupported.");
			var ownerDefinition = owner.Resolve() ?? throw new NotSupportedException("Cannot resolve field owner " + owner.FullName);
			for (var t = ownerDefinition; t != null; t = t.DeclaringType)
				if (t.HasGenericParameters) throw new NotSupportedException("Generic field owner or declaring chain is unsupported.");
			FieldDefinition field = null;
			var declaring = ownerDefinition;
			HarmonyAotDirectoryWeaver.AssemblyUnit targetUnit = null;
			while (declaring != null)
			{
				if (declaring.Fields.Any(item => item.Name == fieldName))
				{
					declaring = catalog.MapWritableType(declaring, out targetUnit);
					field = declaring.Fields.FirstOrDefault(item => item.Name == fieldName);
					break;
				}
				declaring = declaring.BaseType?.Resolve();
			}
			if (field == null) throw new MissingFieldException(owner.FullName, fieldName);
			if (!HarmonyAotDirectoryWeaver.StrictSameType(field.FieldType, fieldType)) throw new NotSupportedException("Field type must exactly match the requested reference type.");
			if ((statics && !field.IsStatic) || (two && !statics && field.IsStatic) || (two && !statics && structure != ownerDefinition.IsValueType) || (single && !field.IsStatic && ownerDefinition.IsValueType))
				throw new NotSupportedException("Field staticness or class/struct owner does not match accessor.");
			if (structure && !HarmonyAotDirectoryWeaver.StrictSameType(ownerDefinition, declaring)) throw new NotSupportedException("Struct field must be declared on the owner itself.");
			if (field.IsInitOnly || field.IsLiteral) throw new NotSupportedException("Readonly or literal field cannot use an AOT field reference.");
			for (var visible = declaring; visible != null; visible = visible.DeclaringType)
			{
				if (visible.HasGenericParameters) throw new NotSupportedException("Generic declaring type is unsupported.");
				if (visible.DeclaringType == null ? !visible.IsPublic : !visible.IsNestedPublic) throw new NotSupportedException("Field declaring type and enclosing types must be public.");
			}
			var bridge = Bridge(field, targetUnit);
			MethodReference destination = caller.Module.ImportReference(bridge);
			if (directInstance && !structure) destination = Adapter(callerUnit, bridge, owner, true, null);
			else if (!direct && (single || (!structure && !HarmonyAotDirectoryWeaver.StrictSameType(owner, declaring))))
				destination = Adapter(callerUnit, bridge, single ? caller.Module.TypeSystem.Object : owner, false, single && !field.IsStatic ? owner : null);
			foreach (var instruction in consumed) { instruction.OpCode = OpCodes.Nop; instruction.Operand = null; }
			if (direct) { call.OpCode = OpCodes.Call; call.Operand = destination; }
			else
			{
				var returnType = (GenericInstanceType)definition.ReturnType;
				var delegateType = new GenericInstanceType(caller.Module.ImportReference(returnType.ElementType));
				delegateType.GenericArguments.Add(caller.Module.ImportReference(single ? caller.Module.TypeSystem.Object : owner));
				delegateType.GenericArguments.Add(caller.Module.ImportReference(fieldType));
				var constructor = new MethodReference(".ctor", caller.Module.TypeSystem.Void, delegateType) { HasThis = true };
				constructor.Parameters.Add(new ParameterDefinition(caller.Module.TypeSystem.Object)); constructor.Parameters.Add(new ParameterDefinition(caller.Module.TypeSystem.IntPtr));
				var il = caller.Body.GetILProcessor(); call.OpCode = OpCodes.Ldnull; call.Operand = null;
				var function = il.Create(OpCodes.Ldftn, destination); il.InsertAfter(call, function); il.InsertAfter(function, il.Create(OpCodes.Newobj, constructor));
				foreach (var instruction in caller.Body.Instructions) TranspilerWeaver.ExpandShortBranch(instruction);
			}
			callerUnit.Changed = true;
		}

		private static void ValidateSequence(MethodDefinition caller, List<Instruction> consumed, Instruction call)
		{
			var interior = new HashSet<Instruction>(consumed.Skip(1)) { call };
			foreach (var instruction in caller.Body.Instructions)
			{
				if (instruction.Operand is Instruction target && interior.Contains(target) || instruction.Operand is Instruction[] targets && targets.Any(interior.Contains))
					throw new NotSupportedException("Branch enters the accessor argument sequence.");
			}
			foreach (var handler in caller.Body.ExceptionHandlers)
				if (interior.Contains(handler.TryStart) || interior.Contains(handler.TryEnd) || interior.Contains(handler.HandlerStart) || interior.Contains(handler.HandlerEnd) || interior.Contains(handler.FilterStart))
					throw new NotSupportedException("Exception boundary enters the accessor argument sequence.");
			if (consumed[0].Previous != null && consumed[0].Previous.OpCode.OpCodeType == OpCodeType.Prefix || call.Previous.OpCode.OpCodeType == OpCodeType.Prefix)
				throw new NotSupportedException("Accessor argument sequence has an unsupported instruction prefix.");
		}

		private static MethodDefinition Bridge(FieldDefinition field, HarmonyAotDirectoryWeaver.AssemblyUnit unit)
		{
			var type = field.DeclaringType; string prefix = "<HarmonyAotFieldRef>";
			var existing = type.Methods.FirstOrDefault(m => m.Name.StartsWith(prefix, StringComparison.Ordinal) && m.HasBody && m.Body.Instructions.Any(i => (i.OpCode == OpCodes.Ldflda || i.OpCode == OpCodes.Ldsflda) && i.Operand is FieldReference f && f.Resolve() == field));
			if (existing != null) return existing;
			string name = prefix + type.Methods.Count; while (type.Methods.Any(m => m.Name == name)) name += "_";
			var bridge = new MethodDefinition(name, MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig, new ByReferenceType(type.Module.ImportReference(field.FieldType)));
			if (!field.IsStatic) bridge.Parameters.Add(new ParameterDefinition("instance", ParameterAttributes.None, type.IsValueType ? (TypeReference)new ByReferenceType(type) : type));
			type.Methods.Add(bridge); var il = bridge.Body.GetILProcessor(); if (!field.IsStatic) il.Append(il.Create(OpCodes.Ldarg_0));
			il.Append(il.Create(field.IsStatic ? OpCodes.Ldsflda : OpCodes.Ldflda, field)); il.Append(il.Create(OpCodes.Ret)); unit.Changed = true; return bridge;
		}

		private static MethodReference Adapter(HarmonyAotDirectoryWeaver.AssemblyUnit unit, MethodDefinition bridge, TypeReference receiver, bool nullCheck, TypeReference castType)
		{
			var module = unit.Assembly.MainModule;
			var helper = module.Types.FirstOrDefault(t => t.Namespace == "HarmonyAot.Generated" && t.Name == "FieldRefAdapters");
			if (helper == null) { helper = new TypeDefinition("HarmonyAot.Generated", "FieldRefAdapters", TypeAttributes.NotPublic | TypeAttributes.Abstract | TypeAttributes.Sealed, module.TypeSystem.Object); module.Types.Add(helper); }
			string prefix = nullCheck ? "<direct>" : "<delegate>";
			var existing = helper.Methods.FirstOrDefault(m => m.HasBody && m.Name.StartsWith(prefix, StringComparison.Ordinal) &&
				m.Parameters.Count == 1 && HarmonyAotDirectoryWeaver.StrictSameType(m.Parameters[0].ParameterType, receiver) &&
				MatchesAdapterBody(m, bridge, castType));
			if (existing != null) return existing;
			string name = prefix + helper.Methods.Count;
			while (helper.Methods.Any(m => m.Name == name)) name += "_";
			var method = new MethodDefinition(name, MethodAttributes.Assembly | MethodAttributes.Static | MethodAttributes.HideBySig, module.ImportReference(bridge.ReturnType));
			method.Parameters.Add(new ParameterDefinition("instance", ParameterAttributes.None, module.ImportReference(receiver))); helper.Methods.Add(method);
			var il = method.Body.GetILProcessor();
			if (nullCheck)
			{
				var valid = il.Create(OpCodes.Nop); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Brtrue, valid)); il.Append(il.Create(OpCodes.Ldstr, "instance"));
				var ctor = new MethodReference(".ctor", module.TypeSystem.Void, MethodWeaver.PlayerCoreType(module, "System", "ArgumentNullException")) { HasThis = true };
				ctor.Parameters.Add(new ParameterDefinition(module.TypeSystem.String)); il.Append(il.Create(OpCodes.Newobj, ctor)); il.Append(il.Create(OpCodes.Throw)); il.Append(valid);
			}
			if (bridge.Parameters.Count != 0)
			{
				il.Append(il.Create(OpCodes.Ldarg_0));
				if (castType != null) il.Append(il.Create(OpCodes.Castclass, module.ImportReference(castType)));
			}
			il.Append(il.Create(OpCodes.Call, module.ImportReference(bridge))); il.Append(il.Create(OpCodes.Ret)); unit.Changed = true; return method;
		}

		private static bool MatchesAdapterBody(MethodDefinition method, MethodDefinition bridge, TypeReference castType)
		{
			bool callsBridge = false, castsReceiver = false;
			foreach (var instruction in method.Body.Instructions)
			{
				if (instruction.OpCode == OpCodes.Call)
				{
					// The bridge may not exist in the resolver's on-disk assembly yet.
					if (callsBridge || !(instruction.Operand is MethodReference call) || call.Name != bridge.Name ||
						!HarmonyAotDirectoryWeaver.StrictSameType(call.DeclaringType, bridge.DeclaringType)) return false;
					callsBridge = true;
				}
				else if (instruction.OpCode == OpCodes.Castclass)
				{
					if (castsReceiver || castType == null || !(instruction.Operand is TypeReference cast) ||
						!HarmonyAotDirectoryWeaver.StrictSameType(cast, castType)) return false;
					castsReceiver = true;
				}
			}
			return callsBridge && castsReceiver == (castType != null);
		}
	}
}
#endif
