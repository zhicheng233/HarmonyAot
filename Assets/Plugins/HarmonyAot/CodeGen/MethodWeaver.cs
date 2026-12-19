#if HARMONYAOT_WORKER
using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using static HarmonyAot.CodeGen.HarmonyAotDirectoryWeaver;

namespace HarmonyAot.CodeGen
{
	internal static class MethodWeaver
	{
		private const string OriginalPrefix = "__HarmonyAotOriginal_";

		public static bool WeaveMethod(MethodDefinition target, IList<PatchMethod> prefixes, IList<PatchMethod> postfixes)
		{
			return WeaveMethod(target, prefixes, postfixes, new List<PatchMethod>());
		}

		public static bool WeaveMethod(MethodDefinition target, IList<PatchMethod> prefixes, IList<PatchMethod> postfixes, IList<PatchMethod> finalizers)
		{
			ValidateTarget(target);
			string helperName = BuildHelperName(target, prefixes.Concat(postfixes).Concat(finalizers));
			if (target.DeclaringType.Methods.Any(method => method.Name == helperName))
			{
				return false;
			}
			MethodReference stale = target.Body.Instructions
				.Where(instruction => instruction.OpCode == OpCodes.Call || instruction.OpCode == OpCodes.Callvirt)
				.Select(instruction => instruction.Operand as MethodReference)
				.FirstOrDefault(method => method != null &&
					NormalizeTypeName(method.DeclaringType.FullName) == NormalizeTypeName(target.DeclaringType.FullName) &&
					method.Name.StartsWith(OriginalPrefix + Sanitize(target.Name) + "_", StringComparison.Ordinal));
			if (stale != null)
			{
				throw new InvalidOperationException("A different HarmonyAot wrapper is already present (" + stale.Name + "). Rebuild from an unmodified managed assembly directory.");
			}

			ValidatePatches(target, prefixes, postfixes, finalizers, false);
			MethodDefinition original = MoveBodyToOriginal(target, helperName);
			BuildWrapper(target, original, prefixes, postfixes, finalizers);
			return true;
		}

		public static bool WeaveConstructor(MethodDefinition target, IList<PatchMethod> prefixes, IList<PatchMethod> postfixes)
		{
			return WeaveConstructor(target, prefixes, postfixes, new List<PatchMethod>());
		}

		public static bool WeaveConstructor(MethodDefinition target, IList<PatchMethod> prefixes, IList<PatchMethod> postfixes, IList<PatchMethod> finalizers)
		{
			ValidateTarget(target);
			string identity = BuildHelperName(target, Array.Empty<PatchMethod>()) + "_ctor_";
			string markerName = identity + BuildHelperName(target, prefixes.Concat(postfixes).Concat(finalizers));
			if (target.DeclaringType.Methods.Any(method => method.Name == markerName))
			{
				return false;
			}
			if (target.DeclaringType.Methods.Any(method => method.Name.StartsWith(identity, StringComparison.Ordinal)))
				throw new InvalidOperationException("Constructor already woven with different patches; rebuild clean input: " + target.FullName);
			ValidatePatches(target, prefixes, postfixes, finalizers, true);

			Instruction baseCall = FindConstructorInitializerCall(target);

			MethodDefinition marker = new MethodDefinition(markerName, MethodAttributes.Private | MethodAttributes.Static | MethodAttributes.HideBySig, target.Module.TypeSystem.Void);
			marker.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
			target.DeclaringType.Methods.Add(marker);

			BuildWrapper(target, null, prefixes, postfixes, finalizers, baseCall);
			return true;
		}

		private static void BuildWrapper(MethodDefinition target, MethodDefinition original, IList<PatchMethod> prefixes, IList<PatchMethod> postfixes, IList<PatchMethod> finalizers, Instruction initializer = null)
		{
			ModuleDefinition module = target.Module;
			Instruction[] tail = null;
			if (initializer == null)
				target.Body = new Mono.Cecil.Cil.MethodBody(target) { InitLocals = true };
			else
			{
				// Keep initialization and readonly field assignments inside the constructor.
				var body = target.Body;
				int start = body.Instructions.IndexOf(initializer) + 1;
				tail = body.Instructions.Skip(start).ToArray();
				var region = new HashSet<Instruction>(tail);
				if (body.ExceptionHandlers.Any(h => !region.Contains(h.TryStart) || !region.Contains(h.HandlerStart)) ||
					body.Instructions.Any(i => i.Operand is Instruction branch && region.Contains(branch) != region.Contains(i) ||
						i.Operand is Instruction[] targets && targets.Any(t => region.Contains(t) != region.Contains(i))))
					throw new InvalidOperationException("Control flow crosses constructor initialization: " + target.FullName);
				while (body.Instructions.Count > start) body.Instructions.RemoveAt(body.Instructions.Count - 1);
				body.InitLocals = true;
			}
			ILProcessor il = target.Body.GetILProcessor();
			Action<Instruction> emit = il.Append;
			VariableDefinition result = target.ReturnType.FullName == "System.Void" ? null : AddVariable(target, module.ImportReference(target.ReturnType));
			VariableDefinition args = prefixes.Concat(postfixes).Concat(finalizers).Any(PatchUsesArgs) ? AddVariable(target, new ArrayType(module.TypeSystem.Object)) : null;
			VariableDefinition runOriginal = prefixes.Any(patch => patch.Method.ReturnType.FullName == "System.Boolean") || prefixes.Concat(postfixes).Concat(finalizers).Any(PatchUsesRunOriginal) ? AddVariable(target, module.TypeSystem.Boolean) : null;
			VariableDefinition exception = finalizers.Count == 0 ? null : AddVariable(target, PlayerCoreType(module, "System", "Exception"));
			Dictionary<string, VariableDefinition> states = CreateStateVariables(target, prefixes.Concat(postfixes).Concat(finalizers));
			PatchMethod switchable = prefixes.Concat(postfixes).Concat(finalizers).FirstOrDefault(patch => patch.SwitchIndex >= 0);
			VariableDefinition snapshot = switchable == null ? null : AddVariable(target, new ArrayType(module.TypeSystem.Boolean));
			if (snapshot != null)
			{
				MethodReference capture = module.ImportReference(switchable.RegistryCapture);
				if (initializer == null)
				{
					Emit(emit, OpCodes.Call, capture);
					Emit(emit, OpCodes.Stloc, snapshot);
				}
				else
				{
					Instruction first = target.Body.Instructions[0];
					il.InsertBefore(first, Instruction.Create(OpCodes.Call, capture));
					il.InsertBefore(first, Instruction.Create(OpCodes.Stloc, snapshot));
				}
			}

			if (result != null && target.ReturnType is not ByReferenceType)
			{
				EmitDefaultValue(emit, target, result);
			}
			if (runOriginal != null)
			{
				Emit(emit, OpCodes.Ldc_I4_1);
				Emit(emit, OpCodes.Stloc, runOriginal);
			}
			foreach (VariableDefinition state in states.Values)
			{
				EmitDefaultValue(emit, target, state);
			}
			if (exception != null)
			{
				EmitDefaultValue(emit, target, exception);
			}

			Instruction tryStart = finalizers.Count == 0 ? null : Instruction.Create(OpCodes.Nop);
			Instruction postfixStart = Instruction.Create(OpCodes.Nop);
			if (args != null) EmitCreateArgs(emit, target, args);
			if (tryStart != null)
			{
				emit(tryStart);
			}
			EmitPrefixCalls(emit, target, prefixes, result, args, runOriginal, states, snapshot);
			if (runOriginal != null)
			{
				Emit(emit, OpCodes.Ldloc, runOriginal);
				Emit(emit, OpCodes.Brfalse, postfixStart);
			}
			if (tail != null)
			{
				foreach (Instruction instruction in tail)
				{
					if (instruction.OpCode == OpCodes.Ret)
					{
						instruction.OpCode = OpCodes.Br;
						instruction.Operand = postfixStart;
					}
					emit(instruction);
				}
				foreach (var handler in target.Body.ExceptionHandlers)
				{
					handler.TryEnd ??= postfixStart;
					handler.HandlerEnd ??= postfixStart;
				}
			}
			else
			{
				EmitLoadInstanceAndArguments(emit, target);
				MethodReference originalCall = original;
				if (target.DeclaringType.HasGenericParameters)
				{
					var declaring = new GenericInstanceType(target.DeclaringType);
					foreach (var parameter in target.DeclaringType.GenericParameters) declaring.GenericArguments.Add(parameter);
					originalCall = new MethodReference(original.Name, original.ReturnType, declaring)
						{ HasThis = original.HasThis, ExplicitThis = original.ExplicitThis, CallingConvention = original.CallingConvention };
					foreach (var parameter in original.GenericParameters) originalCall.GenericParameters.Add(new GenericParameter(parameter.Name, originalCall));
					foreach (var parameter in original.Parameters) originalCall.Parameters.Add(new ParameterDefinition(parameter.ParameterType));
				}
				if (original.HasGenericParameters)
				{
					var instance = new GenericInstanceMethod(originalCall);
					foreach (var parameter in target.GenericParameters) instance.GenericArguments.Add(parameter);
					originalCall = instance;
				}
				Emit(emit, OpCodes.Call, originalCall);
				if (result != null) Emit(emit, OpCodes.Stloc, result);
			}
			emit(postfixStart);
			EmitPostfixCalls(emit, target, postfixes, result, args, states, runOriginal, snapshot);
			if (exception != null)
			{
				void InvokeFinalizer(PatchMethod patch)
				{
					Instruction skip = EmitSwitchGuard(emit, patch, snapshot);
					EmitPatchCallWithArgs(emit, target, patch, result, args, states, exception, runOriginal);
					if (patch.Method.ReturnType.FullName != "System.Void") Emit(emit, OpCodes.Stloc, exception);
					if (skip != null) emit(skip);
				}
				void Catch(Instruction start, Instruction handler, Instruction end) => target.Body.ExceptionHandlers.Add(
					new ExceptionHandler(ExceptionHandlerType.Catch) { CatchType = exception.VariableType,
						TryStart = start, TryEnd = handler, HandlerStart = handler, HandlerEnd = end });
				var finish = Instruction.Create(OpCodes.Nop);
				var handlerStart = Instruction.Create(OpCodes.Stloc, exception);
				foreach (var patch in finalizers) InvokeFinalizer(patch);
				Emit(emit, OpCodes.Leave, finish);
				emit(handlerStart);
				var caught = AddVariable(target, exception.VariableType);
				Emit(emit, OpCodes.Ldloc, exception);
				Emit(emit, OpCodes.Stloc, caught);
				foreach (var patch in finalizers)
				{
					var start = Instruction.Create(OpCodes.Nop);
					var swallow = Instruction.Create(OpCodes.Pop);
					var end = Instruction.Create(OpCodes.Nop);
					emit(start);
					InvokeFinalizer(patch);
					Emit(emit, OpCodes.Leave, end);
					emit(swallow);
					Emit(emit, OpCodes.Leave, end);
					emit(end);
					Catch(start, swallow, end);
				}
				var changed = Instruction.Create(OpCodes.Leave, finish);
				Emit(emit, OpCodes.Ldloc, caught);
				Emit(emit, OpCodes.Ldloc, exception);
				Emit(emit, OpCodes.Bne_Un, changed);
				Emit(emit, OpCodes.Rethrow);
				emit(changed);
				emit(finish);
				Catch(tryStart, handlerStart, finish);
				var success = Instruction.Create(OpCodes.Nop);
				Emit(emit, OpCodes.Ldloc, exception);
				Emit(emit, OpCodes.Brfalse, success);
				Emit(emit, OpCodes.Ldloc, exception);
				Emit(emit, OpCodes.Throw);
				emit(success);
			}
			if (result != null)
			{
				if (target.ReturnType is ByReferenceType) EmitRequireReference(emit, target, result);
				Emit(emit, OpCodes.Ldloc, result);
			}
			Emit(emit, OpCodes.Ret);
		}

		private static void ValidateTarget(MethodDefinition target)
		{
			if (!target.HasBody || target.IsAbstract || target.IsPInvokeImpl)
			{
				throw new InvalidOperationException("Target does not contain managed IL: " + target.FullName);
			}
			if (target.ReturnType is PointerType)
			{
				throw new InvalidOperationException("Pointer returns are not supported: " + target.FullName);
			}
		}

		private static Instruction FindConstructorInitializerCall(MethodDefinition target)
		{
			TypeReference baseType = target.DeclaringType.BaseType;
			List<Instruction> candidates = target.Body.Instructions
				.Where(instruction => instruction.OpCode == OpCodes.Call && instruction.Operand is MethodReference method && method.Name == ".ctor")
				.Where(instruction =>
				{
					MethodReference method = (MethodReference)instruction.Operand;
					return HarmonyAotDirectoryWeaver.SameType(method.DeclaringType, target.DeclaringType) || (baseType != null && HarmonyAotDirectoryWeaver.SameType(method.DeclaringType, baseType));
				})
				.ToList();
			if (candidates.Count != 1)
			{
				throw new InvalidOperationException("Constructor must contain exactly one direct this/base initializer call: " + target.FullName);
			}
			return candidates[0];
		}

		private static void ValidatePatches(MethodDefinition target, IEnumerable<PatchMethod> prefixes, IEnumerable<PatchMethod> postfixes, IEnumerable<PatchMethod> finalizers, bool constructor)
		{
			foreach (PatchMethod patch in prefixes.Concat(postfixes).Concat(finalizers))
			{
				MethodDefinition method = patch.Method;
				if (!method.IsStatic || method.HasGenericParameters)
				{
					throw new InvalidOperationException(patch.PatchId + " must be a non-generic static method.");
				}
				if (patch.Kind == PatchKind.Prefix && method.ReturnType.FullName != "System.Void" && method.ReturnType.FullName != "System.Boolean")
				{
					throw new InvalidOperationException(patch.PatchId + " Prefix must return void or bool.");
				}
				if (patch.Kind == PatchKind.Postfix && method.ReturnType.FullName != "System.Void" && !HarmonyAotDirectoryWeaver.SameType(method.ReturnType, target.ReturnType))
				{
					throw new InvalidOperationException(patch.PatchId + " Postfix return type must be void or match " + target.ReturnType.FullName + ".");
				}
				if (patch.Kind == PatchKind.Finalizer && method.ReturnType.FullName != "System.Void" && !IsExceptionReturnType(method.ReturnType))
				{
					throw new InvalidOperationException(patch.PatchId + " Finalizer must return void or System.Exception.");
				}
				bool passThrough = patch.Kind == PatchKind.Postfix && method.ReturnType.FullName != "System.Void";
				if (passThrough && (method.Parameters.Count == 0 || !HarmonyAotDirectoryWeaver.SameType(method.Parameters[0].ParameterType, target.ReturnType)))
				{
					throw new InvalidOperationException(patch.PatchId + " pass-through Postfix must take the target return type as its first parameter.");
				}
				foreach (ParameterDefinition parameter in method.Parameters.Skip(passThrough ? 1 : 0))
				{
					ValidateBinding(target, patch, parameter, finalizers.Contains(patch));
				}
			}
			foreach (PatchMethod consumer in postfixes.Concat(finalizers))
			{
				if (BindingParameters(consumer).Any(parameter => GetBindingName(consumer, parameter) == "__state") &&
					!prefixes.Any(prefix => StateKey(prefix) == StateKey(consumer) && BindingParameters(prefix).Any(parameter => GetBindingName(prefix, parameter) == "__state")))
				{
					throw new InvalidOperationException(consumer.PatchId + " uses __state but its patch class has no Prefix that declares it.");
				}
			}
		}

		private static void ValidateBinding(MethodDefinition target, PatchMethod patch, ParameterDefinition parameter, bool finalizer)
		{
			string name = GetBindingName(patch, parameter);
			TypeReference patchType = EffectiveType(parameter.ParameterType);
			if (TryResolveDelegate(target, patch, parameter, out _, out _)) return;
			if (name == "__instance")
			{
				if (target.IsStatic)
				{
					if (patchType.FullName != "System.Object")
					{
						throw new InvalidOperationException(patch.PatchId + " static __instance must be object.");
					}
					return;
				}
				if ((parameter.ParameterType is ByReferenceType && !HarmonyAotDirectoryWeaver.SameType(target.DeclaringType, patchType) && patchType.FullName != "System.Object") || !CanReceive(target.DeclaringType, patchType))
				{
					throw new InvalidOperationException(patch.PatchId + " __instance type must be object or " + target.DeclaringType.FullName + ".");
				}
				return;
			}
			if (name == "__resultRef")
			{
				if (target.ReturnType is not ByReferenceType returned || parameter.ParameterType is not ByReferenceType ||
					patchType is not GenericInstanceType delegateType || delegateType.ElementType.FullName != "HarmonyLib.RefResult`1" ||
					delegateType.GenericArguments.Count != 1 || !HarmonyAotDirectoryWeaver.SameType(delegateType.GenericArguments[0], returned.ElementType))
					throw new InvalidOperationException(patch.PatchId + " __resultRef must be ref RefResult<T> matching the managed reference return.");
				return;
			}
			if (name == "__result")
			{
				TypeReference resultType = EffectiveType(target.ReturnType);
				if (target.ReturnType.FullName == "System.Void" || (parameter.ParameterType is ByReferenceType && !HarmonyAotDirectoryWeaver.SameType(patchType, resultType) && patchType.FullName != "System.Object") || (parameter.ParameterType is not ByReferenceType && !CanReceive(resultType, patchType)))
				{
					throw new InvalidOperationException(patch.PatchId + " __result type does not match " + target.ReturnType.FullName + ".");
				}
				return;
			}
			if (name == "__args")
			{
				if (parameter.ParameterType is ByReferenceType || patchType.FullName != "System.Object[]")
				{
					throw new InvalidOperationException(patch.PatchId + " __args must be object[].");
				}
				return;
			}
			if (name == "__state")
			{
				if (patch.Kind == PatchKind.Prefix && parameter.ParameterType is not ByReferenceType)
				{
					throw new InvalidOperationException(patch.PatchId + " Prefix __state must be declared as ref or out.");
				}
				return;
			}
			if (name == "__runOriginal")
			{
				if (parameter.ParameterType is ByReferenceType || patchType.FullName != "System.Boolean")
				{
					throw new InvalidOperationException(patch.PatchId + " __runOriginal must be a bool value parameter.");
				}
				return;
			}
			if (name == "__originalMethod")
			{
				if (parameter.ParameterType is ByReferenceType || !IsOriginalMethodType(patchType) || (target.IsConstructor && patchType.FullName == "System.Reflection.MethodInfo"))
				{
					throw new InvalidOperationException(patch.PatchId + " __originalMethod must be MethodBase, MethodInfo, or object.");
				}
				return;
			}
			if (name == "__exception")
			{
				if (!finalizer || (parameter.ParameterType is ByReferenceType && patchType.FullName != "System.Exception") || (parameter.ParameterType is not ByReferenceType && !IsExceptionType(patchType)))
				{
					throw new InvalidOperationException(patch.PatchId + " __exception is only valid on a Finalizer. By-ref use must be exactly ref System.Exception.");
				}
				return;
			}
			if (name.StartsWith("___", StringComparison.Ordinal))
			{
				FieldDefinition field = FindField(target.DeclaringType, name.Substring(3));
				if (field == null || (!field.IsStatic && target.IsStatic) || !HarmonyAotDirectoryWeaver.SameType(patchType, field.FieldType))
				{
					throw new InvalidOperationException(patch.PatchId + " field binding was not found or has the wrong type: " + name);
				}
				return;
			}

			ParameterDefinition targetParameter = FindTargetParameter(target, patch, parameter);
			if (targetParameter == null || (parameter.ParameterType is ByReferenceType && !HarmonyAotDirectoryWeaver.SameType(patchType, EffectiveType(targetParameter.ParameterType))) || (parameter.ParameterType is not ByReferenceType && !CanReceive(EffectiveType(targetParameter.ParameterType), patchType)))
			{
				throw new InvalidOperationException(patch.PatchId + " parameter binding was not found or has the wrong type: " + name);
			}
		}

		private static void EmitPrefixCalls(Action<Instruction> emit, MethodDefinition target, IList<PatchMethod> prefixes, VariableDefinition result, VariableDefinition args, VariableDefinition runOriginal, IDictionary<string, VariableDefinition> states, VariableDefinition snapshot)
		{
			foreach (PatchMethod prefix in prefixes)
			{
				Instruction switchSkip = EmitSwitchGuard(emit, prefix, snapshot);
				bool returnsBool = prefix.Method.ReturnType.FullName == "System.Boolean";
				bool guard = runOriginal != null && (returnsBool || prefix.Method.Parameters.Any(p =>
				{
					string name = GetBindingName(prefix, p);
					if (name == "__state" || name == "__instance" || name == "__originalMethod") return false;
					return p.IsOut || p.IsReturnValue || p.ParameterType.IsByReference || !p.ParameterType.IsValueType;
				}));
				Instruction skip = guard ? Instruction.Create(OpCodes.Nop) : null;
				if (guard)
				{
					Emit(emit, OpCodes.Ldloc, runOriginal);
					Emit(emit, OpCodes.Brfalse, skip);
				}
				EmitPatchCallWithArgs(emit, target, prefix, result, args, states, null, runOriginal);
				if (returnsBool) Emit(emit, OpCodes.Stloc, runOriginal);
				if (guard) emit(skip);
				if (switchSkip != null) emit(switchSkip);
			}
		}

		private static void EmitPostfixCalls(Action<Instruction> emit, MethodDefinition target, IList<PatchMethod> postfixes, VariableDefinition result, VariableDefinition args, IDictionary<string, VariableDefinition> states, VariableDefinition runOriginal, VariableDefinition snapshot)
		{
			foreach (PatchMethod postfix in postfixes.OrderBy(p => p.Method.ReturnType.FullName != "System.Void"))
			{
				Instruction skip = EmitSwitchGuard(emit, postfix, snapshot);
				EmitPatchCallWithArgs(emit, target, postfix, result, args, states, null, runOriginal);
				if (postfix.Method.ReturnType.FullName != "System.Void")
				{
					Emit(emit, OpCodes.Stloc, result);
				}
				if (skip != null) emit(skip);
			}
		}


		private static Instruction EmitSwitchGuard(Action<Instruction> emit, PatchMethod patch, VariableDefinition snapshot)
		{
			if (patch.SwitchIndex < 0) return null;
			Instruction enabled = Instruction.Create(OpCodes.Nop);
			Instruction skip = Instruction.Create(OpCodes.Nop);
			Emit(emit, OpCodes.Ldloc, snapshot);
			Emit(emit, OpCodes.Brfalse, enabled);
			Emit(emit, OpCodes.Ldloc, snapshot);
			Emit(emit, OpCodes.Ldlen);
			Emit(emit, OpCodes.Conv_I4);
			Emit(emit, OpCodes.Ldc_I4, patch.SwitchIndex);
			Emit(emit, OpCodes.Ble, enabled);
			Emit(emit, OpCodes.Ldloc, snapshot);
			Emit(emit, OpCodes.Ldc_I4, patch.SwitchIndex);
			Emit(emit, OpCodes.Ldelem_U1);
			Emit(emit, OpCodes.Brfalse, skip);
			emit(enabled);
			return skip;
		}

		private static void EmitPatchCallWithArgs(Action<Instruction> emit, MethodDefinition target, PatchMethod patch, VariableDefinition result, VariableDefinition args, IDictionary<string, VariableDefinition> states, VariableDefinition exception, VariableDefinition runOriginal)
		{
			bool usesArgs = PatchUsesArgs(patch);
			EmitPatchCall(emit, target, patch, result, args, states, exception, runOriginal);
			if (usesArgs)
			{
				EmitWriteBackArgs(emit, target, args);
			}
		}

		private static void EmitPatchCall(Action<Instruction> emit, MethodDefinition target, PatchMethod patch, VariableDefinition result, VariableDefinition args, IDictionary<string, VariableDefinition> states, VariableDefinition exception, VariableDefinition runOriginal)
		{
			VariableDefinition boxedResult = null;
			VariableDefinition boxedInstance = null;
			VariableDefinition resultRef = null;
			if (patch.Kind == PatchKind.Postfix && patch.Method.ReturnType.FullName != "System.Void")
			{
				Emit(emit, OpCodes.Ldloc, result);
			}
			foreach (ParameterDefinition parameter in BindingParameters(patch))
			{
				string name = GetBindingName(patch, parameter);
				if (name == "__resultRef")
				{
					resultRef = AddVariable(target, target.Module.ImportReference(EffectiveType(parameter.ParameterType)));
					Emit(emit, OpCodes.Ldloca, resultRef);
					continue;
				}
				if (parameter.ParameterType is ByReferenceType && EffectiveType(parameter.ParameterType).FullName == "System.Object" && name == "__result" && EffectiveType(target.ReturnType).FullName != "System.Object")
				{
					boxedResult = AddVariable(target, target.Module.TypeSystem.Object);
					if (target.ReturnType is ByReferenceType) EmitRequireReference(emit, target, result);
					Emit(emit, OpCodes.Ldloc, result);
					if (target.ReturnType is ByReferenceType) Emit(emit, OpCodes.Ldobj, target.Module.ImportReference(EffectiveType(target.ReturnType)));
					EmitConvert(emit, target.Module, EffectiveType(target.ReturnType), target.Module.TypeSystem.Object);
					Emit(emit, OpCodes.Stloc, boxedResult);
					Emit(emit, OpCodes.Ldloca, boxedResult);
				}
				else if (parameter.ParameterType is ByReferenceType && name == "__instance" && (target.IsStatic || (EffectiveType(parameter.ParameterType).FullName == "System.Object" && target.DeclaringType.FullName != "System.Object")))
				{
					boxedInstance = AddVariable(target, target.Module.TypeSystem.Object);
					if (target.IsStatic) Emit(emit, OpCodes.Ldnull);
					else
					{
						Emit(emit, OpCodes.Ldarg_0);
						if (target.DeclaringType.IsValueType) Emit(emit, OpCodes.Ldobj, target.Module.ImportReference(target.DeclaringType));
						EmitConvert(emit, target.Module, target.DeclaringType, target.Module.TypeSystem.Object);
					}
					Emit(emit, OpCodes.Stloc, boxedInstance);
					Emit(emit, OpCodes.Ldloca, boxedInstance);
				}
				else EmitBinding(emit, target, patch, parameter, result, args, states, exception, runOriginal);
			}
			Emit(emit, OpCodes.Call, target.Module.ImportReference(patch.Method));
			if (resultRef != null)
			{
				var skip = Instruction.Create(OpCodes.Nop);
				Emit(emit, OpCodes.Ldloc, resultRef);
				Emit(emit, OpCodes.Brfalse, skip);
				Emit(emit, OpCodes.Ldloc, resultRef);
				var delegateType = (GenericInstanceType)resultRef.VariableType;
				var invoke = new MethodReference("Invoke", new ByReferenceType(delegateType.ElementType.Resolve().GenericParameters[0]), delegateType) { HasThis = true };
				Emit(emit, OpCodes.Callvirt, invoke);
				Emit(emit, OpCodes.Stloc, result);
				emit(skip);
			}
			if (boxedResult != null)
			{
				if (target.ReturnType is ByReferenceType)
				{
					EmitRequireReference(emit, target, result);
					Emit(emit, OpCodes.Ldloc, result);
				}
				Emit(emit, OpCodes.Ldloc, boxedResult);
				EmitUnboxOrCast(emit, target.Module, EffectiveType(target.ReturnType));
				if (target.ReturnType is ByReferenceType) Emit(emit, OpCodes.Stobj, target.Module.ImportReference(EffectiveType(target.ReturnType)));
				else Emit(emit, OpCodes.Stloc, result);
			}
			if (boxedInstance != null && !target.IsStatic)
			{
				if (target.DeclaringType.IsValueType) Emit(emit, OpCodes.Ldarg_0);
				Emit(emit, OpCodes.Ldloc, boxedInstance);
				EmitUnboxOrCast(emit, target.Module, target.DeclaringType);
				if (target.DeclaringType.IsValueType) Emit(emit, OpCodes.Stobj, target.Module.ImportReference(target.DeclaringType));
				else Emit(emit, OpCodes.Starg, target.Body.ThisParameter);
			}
		}

		private static void EmitBinding(Action<Instruction> emit, MethodDefinition target, PatchMethod patch, ParameterDefinition parameter, VariableDefinition result, VariableDefinition args, IDictionary<string, VariableDefinition> states, VariableDefinition exception, VariableDefinition runOriginal)
		{
			string name = GetBindingName(patch, parameter);
			bool byReference = parameter.ParameterType is ByReferenceType;
			if (TryResolveDelegate(target, patch, parameter, out MethodDefinition delegateMethod, out bool direct))
			{
				TypeReference delegateType = target.Module.ImportReference(parameter.ParameterType);
				if (delegateMethod.IsStatic) Emit(emit, OpCodes.Ldnull);
				else Emit(emit, OpCodes.Ldarg_0);
				if (!delegateMethod.IsStatic && delegateMethod.IsVirtual && !direct)
				{
					Emit(emit, OpCodes.Dup);
					Emit(emit, OpCodes.Ldvirtftn, target.Module.ImportReference(delegateMethod));
				}
				else Emit(emit, OpCodes.Ldftn, target.Module.ImportReference(delegateMethod));
				var constructor = new MethodReference(".ctor", target.Module.TypeSystem.Void, delegateType) { HasThis = true };
				constructor.Parameters.Add(new ParameterDefinition(target.Module.TypeSystem.Object));
				constructor.Parameters.Add(new ParameterDefinition(target.Module.TypeSystem.IntPtr));
				Emit(emit, OpCodes.Newobj, constructor);
				return;
			}
			if (name == "__instance")
			{
				if (target.IsStatic)
				{
					Emit(emit, OpCodes.Ldnull);
					return;
				}
				if (byReference && !target.DeclaringType.IsValueType)
				{
					Emit(emit, OpCodes.Ldarga, target.Body.ThisParameter);
					return;
				}
				Emit(emit, OpCodes.Ldarg_0);
				if (byReference) return;
				if (target.DeclaringType.IsValueType)
				{
					Emit(emit, OpCodes.Ldobj, target.Module.ImportReference(target.DeclaringType));
				}
				EmitConvert(emit, target.Module, target.DeclaringType, EffectiveType(parameter.ParameterType));
				return;
			}
			if (name == "__result")
			{
				if (target.ReturnType is ByReferenceType)
				{
					EmitRequireReference(emit, target, result);
					Emit(emit, OpCodes.Ldloc, result);
					if (!byReference) Emit(emit, OpCodes.Ldobj, target.Module.ImportReference(EffectiveType(target.ReturnType)));
				}
				else Emit(emit, byReference ? OpCodes.Ldloca : OpCodes.Ldloc, result);
				if (!byReference)
				{
					EmitConvert(emit, target.Module, EffectiveType(target.ReturnType), EffectiveType(parameter.ParameterType));
				}
				return;
			}
			if (name == "__args")
			{
				Emit(emit, OpCodes.Ldloc, args);
				return;
			}
			if (name == "__state")
			{
				VariableDefinition state = states[StateKey(patch)];
				Emit(emit, byReference ? OpCodes.Ldloca : OpCodes.Ldloc, state);
				return;
			}
			if (name == "__runOriginal")
			{
				Emit(emit, OpCodes.Ldloc, runOriginal);
				return;
			}
			if (name == "__exception")
			{
				Emit(emit, byReference ? OpCodes.Ldloca : OpCodes.Ldloc, exception);
				if (!byReference)
				{
					EmitConvert(emit, target.Module, exception.VariableType, EffectiveType(parameter.ParameterType));
				}
				return;
			}
			if (name == "__originalMethod")
			{
				EmitOriginalMethod(emit, target, EffectiveType(parameter.ParameterType));
				return;
			}
			if (name.StartsWith("___", StringComparison.Ordinal))
			{
				FieldDefinition field = FindField(target.DeclaringType, name.Substring(3));
				if (field.IsStatic)
				{
					Emit(emit, byReference ? OpCodes.Ldsflda : OpCodes.Ldsfld, target.Module.ImportReference(field));
				}
				else
				{
					Emit(emit, OpCodes.Ldarg_0);
					Emit(emit, byReference ? OpCodes.Ldflda : OpCodes.Ldfld, target.Module.ImportReference(field));
				}
				if (!byReference) EmitConvert(emit, target.Module, field.FieldType, EffectiveType(parameter.ParameterType));
				return;
			}

			ParameterDefinition targetParameter = FindTargetParameter(target, patch, parameter);
			if (byReference)
			{
				EmitLoadArgument(emit, target, targetParameter, !(targetParameter.ParameterType is ByReferenceType));
			}
			else
			{
				EmitLoadArgument(emit, target, targetParameter, false);
				if (targetParameter.ParameterType is ByReferenceType)
				{
					Emit(emit, OpCodes.Ldobj, target.Module.ImportReference(EffectiveType(targetParameter.ParameterType)));
				}
				EmitConvert(emit, target.Module, EffectiveType(targetParameter.ParameterType), EffectiveType(parameter.ParameterType));
			}
		}

		private static void EmitCreateArgs(Action<Instruction> emit, MethodDefinition target, VariableDefinition args)
		{
			EmitLoadInt(emit, target.Parameters.Count);
			Emit(emit, OpCodes.Newarr, target.Module.TypeSystem.Object);
			Emit(emit, OpCodes.Stloc, args);
			for (int i = 0; i < target.Parameters.Count; i++)
			{
				ParameterDefinition parameter = target.Parameters[i];
				TypeReference type = EffectiveType(parameter.ParameterType);
				if ((parameter.IsOut || parameter.IsReturnValue) && parameter.ParameterType.IsByReference)
				{
					EmitLoadArgument(emit, target, parameter, false);
					Emit(emit, OpCodes.Initobj, target.Module.ImportReference(type));
				}
				Emit(emit, OpCodes.Ldloc, args);
				EmitLoadInt(emit, i);
				EmitLoadArgument(emit, target, parameter, false);
				if (parameter.ParameterType is ByReferenceType)
				{
					Emit(emit, OpCodes.Ldobj, target.Module.ImportReference(type));
				}
				if (type.IsValueType || type is GenericParameter)
				{
					Emit(emit, OpCodes.Box, target.Module.ImportReference(type));
				}
				Emit(emit, OpCodes.Stelem_Ref);
			}
		}


		private static void EmitWriteBackArgs(Action<Instruction> emit, MethodDefinition target, VariableDefinition args)
		{
			for (int i = 0; i < target.Parameters.Count; i++)
			{
				ParameterDefinition parameter = target.Parameters[i];
				TypeReference type = EffectiveType(parameter.ParameterType);
				if (parameter.ParameterType is ByReferenceType)
				{
					EmitLoadArgument(emit, target, parameter, false);
				}
				Emit(emit, OpCodes.Ldloc, args);
				EmitLoadInt(emit, i);
				Emit(emit, OpCodes.Ldelem_Ref);
				EmitUnboxOrCast(emit, target.Module, type);
				if (parameter.ParameterType is ByReferenceType)
				{
					Emit(emit, OpCodes.Stobj, target.Module.ImportReference(type));
				}
				else
				{
					Emit(emit, OpCodes.Starg, parameter);
				}
			}
		}


		private static void EmitUnboxOrCast(Action<Instruction> emit, ModuleDefinition module, TypeReference type)
		{
			Emit(emit, type.IsValueType || type is GenericParameter ? OpCodes.Unbox_Any : OpCodes.Castclass, module.ImportReference(type));
		}

		private static void EmitRequireReference(Action<Instruction> emit, MethodDefinition target, VariableDefinition result)
		{
			var valid = Instruction.Create(OpCodes.Nop);
			Emit(emit, OpCodes.Ldloc, result);
			Emit(emit, OpCodes.Brtrue, valid);
			Emit(emit, OpCodes.Newobj, new MethodReference(".ctor", target.Module.TypeSystem.Void,
				PlayerCoreType(target.Module, "System", "InvalidOperationException")) { HasThis = true });
			Emit(emit, OpCodes.Throw);
			emit(valid);
		}

		private static void EmitDefaultValue(Action<Instruction> emit, MethodDefinition target, VariableDefinition variable)
		{
			TypeReference type = variable.VariableType;
			if (type.IsValueType || type is GenericParameter)
			{
				Emit(emit, OpCodes.Ldloca, variable);
				Emit(emit, OpCodes.Initobj, target.Module.ImportReference(type));
			}
			else
			{
				Emit(emit, OpCodes.Ldnull);
				Emit(emit, OpCodes.Stloc, variable);
			}
		}

		private static void EmitLoadInstanceAndArguments(Action<Instruction> emit, MethodDefinition target)
		{
			if (!target.IsStatic)
			{
				Emit(emit, OpCodes.Ldarg_0);
			}
			foreach (ParameterDefinition parameter in target.Parameters)
			{
				EmitLoadArgument(emit, target, parameter, false);
			}
		}

		private static void EmitLoadArgument(Action<Instruction> emit, MethodDefinition target, ParameterDefinition parameter, bool address)
		{
			if (address)
			{
				Emit(emit, OpCodes.Ldarga, parameter);
				return;
			}
			int index = parameter.Index + (target.IsStatic ? 0 : 1);
			switch (index)
			{
				case 0: Emit(emit, OpCodes.Ldarg_0); break;
				case 1: Emit(emit, OpCodes.Ldarg_1); break;
				case 2: Emit(emit, OpCodes.Ldarg_2); break;
				case 3: Emit(emit, OpCodes.Ldarg_3); break;
				default: Emit(emit, OpCodes.Ldarg, parameter); break;
			}
		}

		private static void EmitLoadInt(Action<Instruction> emit, int value)
		{
			switch (value)
			{
				case -1: Emit(emit, OpCodes.Ldc_I4_M1); break;
				case 0: Emit(emit, OpCodes.Ldc_I4_0); break;
				case 1: Emit(emit, OpCodes.Ldc_I4_1); break;
				case 2: Emit(emit, OpCodes.Ldc_I4_2); break;
				case 3: Emit(emit, OpCodes.Ldc_I4_3); break;
				case 4: Emit(emit, OpCodes.Ldc_I4_4); break;
				case 5: Emit(emit, OpCodes.Ldc_I4_5); break;
				case 6: Emit(emit, OpCodes.Ldc_I4_6); break;
				case 7: Emit(emit, OpCodes.Ldc_I4_7); break;
				case 8: Emit(emit, OpCodes.Ldc_I4_8); break;
				default: Emit(emit, OpCodes.Ldc_I4, value); break;
			}
		}

		private static void Emit(Action<Instruction> emit, OpCode opcode)
		{
			emit(Instruction.Create(opcode));
		}

		private static void Emit(Action<Instruction> emit, OpCode opcode, VariableDefinition operand)
		{
			emit(Instruction.Create(opcode, operand));
		}

		private static void Emit(Action<Instruction> emit, OpCode opcode, ParameterDefinition operand)
		{
			emit(Instruction.Create(opcode, operand));
		}

		private static void Emit(Action<Instruction> emit, OpCode opcode, MethodReference operand)
		{
			emit(Instruction.Create(opcode, operand));
		}

		private static void Emit(Action<Instruction> emit, OpCode opcode, TypeReference operand)
		{
			emit(Instruction.Create(opcode, operand));
		}

		private static void Emit(Action<Instruction> emit, OpCode opcode, FieldReference operand)
		{
			emit(Instruction.Create(opcode, operand));
		}

		private static void Emit(Action<Instruction> emit, OpCode opcode, Instruction operand)
		{
			emit(Instruction.Create(opcode, operand));
		}

		private static void Emit(Action<Instruction> emit, OpCode opcode, int operand)
		{
			emit(Instruction.Create(opcode, operand));
		}

		private static VariableDefinition AddVariable(MethodDefinition method, TypeReference type)
		{
			VariableDefinition variable = new VariableDefinition(type);
			method.Body.Variables.Add(variable);
			return variable;
		}

		private static bool PatchUsesArgs(PatchMethod patch)
		{
			return BindingParameters(patch).Any(parameter => GetBindingName(patch, parameter) == "__args");
		}

		private static bool PatchUsesRunOriginal(PatchMethod patch)
		{
			return BindingParameters(patch).Any(parameter => GetBindingName(patch, parameter) == "__runOriginal");
		}

		private static IEnumerable<ParameterDefinition> BindingParameters(PatchMethod patch)
		{
			return patch.Method.Parameters.Skip(patch.Kind == PatchKind.Postfix && patch.Method.ReturnType.FullName != "System.Void" ? 1 : 0);
		}

		private static string StateKey(PatchMethod patch)
		{
			return patch.Method.Module.Assembly.Name.FullName + "|" + patch.Method.DeclaringType.FullName;
		}

		private static Dictionary<string, VariableDefinition> CreateStateVariables(MethodDefinition target, IEnumerable<PatchMethod> patches)
		{
			Dictionary<string, VariableDefinition> states = new Dictionary<string, VariableDefinition>(StringComparer.Ordinal);
			foreach (PatchMethod patch in patches)
			{
				foreach (ParameterDefinition parameter in BindingParameters(patch).Where(item => GetBindingName(patch, item) == "__state"))
				{
					TypeReference type = EffectiveType(parameter.ParameterType);
					string owner = StateKey(patch);
					if (states.TryGetValue(owner, out VariableDefinition existing))
					{
						if (!HarmonyAotDirectoryWeaver.SameType(existing.VariableType, type))
						{
							throw new InvalidOperationException(patch.PatchId + " uses a different __state type from another method in the same patch class.");
						}
					}
					else
					{
						states.Add(owner, AddVariable(target, target.Module.ImportReference(type)));
					}
				}
			}
			return states;
		}

		private static bool TryResolveDelegate(MethodDefinition target, PatchMethod patch, ParameterDefinition parameter, out MethodDefinition method, out bool direct)
		{
			method = null;
			direct = false;
			if (parameter.ParameterType is ByReferenceType || parameter.ParameterType is GenericParameter) return false;
			TypeDefinition delegateType;
			try { delegateType = parameter.ParameterType.Resolve(); }
			catch (AssemblyResolutionException) { return false; }
			if (delegateType == null) return false;
			var attributes = delegateType.CustomAttributes.Where(a => a.AttributeType.FullName == "HarmonyLib.HarmonyDelegate" || a.AttributeType.FullName == "HarmonyLib.HarmonyDelegateAttribute").ToArray();
			if (attributes.Length == 0) return false;
			TypeReference declaring = null;
			string name = null;
			TypeReference[] explicitTypes = null;
			int[] variations = null;
			foreach (var attribute in attributes)
			{
				for (int i = 0; i < attribute.ConstructorArguments.Count; i++)
				{
					var argument = attribute.ConstructorArguments[i];
					string kind = attribute.Constructor.Parameters[i].ParameterType.FullName;
					if (kind == "System.Type") declaring = (TypeReference)argument.Value;
					else if (kind == "System.String") name = (string)argument.Value;
					else if (kind == "HarmonyLib.MethodDispatchType") direct = Convert.ToInt32(argument.Value) == 1;
					else if (kind == "System.Type[]") explicitTypes = ((CustomAttributeArgument[])argument.Value).Select(a => (TypeReference)a.Value).ToArray();
					else if (kind == "HarmonyLib.ArgumentType[]") variations = ((CustomAttributeArgument[])argument.Value).Select(a => Convert.ToInt32(a.Value)).ToArray();
					else throw new InvalidOperationException(patch.PatchId + " has unsupported HarmonyDelegate metadata: " + kind);
				}
			}
			if (declaring == null || string.IsNullOrEmpty(name) || parameter.ParameterType is GenericInstanceType)
				throw new InvalidOperationException(patch.PatchId + " HarmonyDelegate requires a non-generic delegate, declaring type and method name.");
			if (variations != null)
			{
				if (explicitTypes == null || variations.Length != explicitTypes.Length) throw new InvalidOperationException(patch.PatchId + " has invalid HarmonyDelegate argument variations.");
				for (int i = 0; i < variations.Length; i++)
					if (variations[i] == 1 || variations[i] == 2) explicitTypes[i] = new ByReferenceType(explicitTypes[i]);
					else if (variations[i] == 3) explicitTypes[i] = new PointerType(explicitTypes[i]);
					else if (variations[i] != 0) throw new InvalidOperationException(patch.PatchId + " has invalid HarmonyDelegate argument variation.");
			}
			var invoke = delegateType.Methods.Single(m => m.Name == "Invoke");
			var signature = explicitTypes ?? invoke.Parameters.Select(p => p.ParameterType).ToArray();
			var candidates = new List<MethodDefinition>();
			for (var type = declaring.Resolve(); type != null; type = type.BaseType?.Resolve())
				candidates.AddRange(type.Methods.Where(m => m.Name == name && !m.HasGenericParameters && m.Parameters.Count == signature.Length &&
					m.Parameters.Select(p => p.ParameterType).Zip(signature, HarmonyAotDirectoryWeaver.SameType).All(equal => equal) &&
					HarmonyAotDirectoryWeaver.SameType(m.ReturnType, invoke.ReturnType) &&
					m.Parameters.Select(p => p.ParameterType).Zip(invoke.Parameters.Select(p => p.ParameterType), HarmonyAotDirectoryWeaver.SameType).All(equal => equal)));
			if (candidates.Count != 1) throw new InvalidOperationException(patch.PatchId + " HarmonyDelegate target is missing or ambiguous: " + declaring.FullName + "::" + name);
			method = candidates[0];
			if (method.DeclaringType.HasGenericParameters || (!method.IsStatic && (target.IsStatic || target.DeclaringType.IsValueType || !CanReceive(target.DeclaringType, method.DeclaringType))))
				throw new InvalidOperationException(patch.PatchId + " HarmonyDelegate receiver cannot be bound safely: " + method.FullName);
			if (!method.IsPublic && (method.IsPrivate ? method.DeclaringType != target.DeclaringType : method.Module.Assembly.Name.FullName != target.Module.Assembly.Name.FullName))
				throw new InvalidOperationException(patch.PatchId + " HarmonyDelegate target is not accessible from the target assembly: " + method.FullName);
			return true;
		}

		private static ParameterDefinition FindTargetParameter(MethodDefinition target, PatchMethod patch, ParameterDefinition patchParameter)
		{
			string bindingName = GetBindingName(patch, patchParameter);
			if (bindingName.StartsWith("__", StringComparison.Ordinal) && int.TryParse(bindingName.Substring(2), out int index))
			{
				return index >= 0 && index < target.Parameters.Count ? target.Parameters[index] : null;
			}
			return target.Parameters.FirstOrDefault(parameter => parameter.Name == bindingName);
		}

		private static FieldDefinition FindField(TypeDefinition type, string name)
		{
			if (int.TryParse(name, out int index))
			{
				return index >= 0 && index < type.Fields.Count ? type.Fields[index] : null;
			}
			for (TypeDefinition current = type; current != null; current = current.BaseType?.Resolve())
			{
				FieldDefinition field = current.Fields.FirstOrDefault(item => item.Name == name);
				if (field != null)
				{
					return field;
				}
			}
			return null;
		}

		private static TypeReference EffectiveType(TypeReference type)
		{
			return type is ByReferenceType byReference ? byReference.ElementType : type;
		}

		private static string GetBindingName(PatchMethod patch, ParameterDefinition parameter)
		{
			string name = parameter.Name ?? string.Empty;
			CustomAttribute attribute = parameter.CustomAttributes.FirstOrDefault(item => item.AttributeType.FullName == "HarmonyLib.HarmonyArgument");
			if (attribute != null)
			{
				return ReadParameterHarmonyArgument(attribute, name);
			}
			foreach (CustomAttribute candidate in patch.Method.CustomAttributes.Concat(patch.Method.DeclaringType.CustomAttributes).Where(item => item.AttributeType.FullName == "HarmonyLib.HarmonyArgument"))
			{
				if (TryReadScopedHarmonyArgument(candidate, name, out string binding))
				{
					return binding;
				}
			}
			return name;
		}

		private static string ReadParameterHarmonyArgument(CustomAttribute attribute, string fallback)
		{
			int? namedIndex = ReadNamedInt(attribute, "Index");
			if (namedIndex.HasValue && namedIndex.Value >= 0)
			{
				return "__" + namedIndex.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
			}
			string namedOriginal = ReadNamedString(attribute, "OriginalName", "Name");
			if (!string.IsNullOrEmpty(namedOriginal))
			{
				return namedOriginal;
			}
			if (attribute.ConstructorArguments.Count == 0)
			{
				return fallback;
			}
			CustomAttributeArgument argument = attribute.ConstructorArguments[0];
			if (argument.Type.FullName == "System.Int32")
			{
				return "__" + Convert.ToString(argument.Value, System.Globalization.CultureInfo.InvariantCulture);
			}
			return argument.Type.FullName == "System.String" && argument.Value is string text && !string.IsNullOrEmpty(text) ? text : fallback;
		}

		private static bool TryReadScopedHarmonyArgument(CustomAttribute attribute, string parameterName, out string binding)
		{
			binding = null;
			string namedNewName = ReadNamedString(attribute, "NewName", "Name");
			if (!string.IsNullOrEmpty(namedNewName) && string.Equals(namedNewName, parameterName, StringComparison.Ordinal))
			{
				int? namedIndex = ReadNamedInt(attribute, "Index");
				if (namedIndex.HasValue && namedIndex.Value >= 0)
				{
					binding = "__" + namedIndex.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
					return true;
				}
				string namedOriginal = ReadNamedString(attribute, "OriginalName");
				if (!string.IsNullOrEmpty(namedOriginal))
				{
					binding = namedOriginal;
					return true;
				}
			}
			if (attribute.ConstructorArguments.Count == 0)
			{
				return false;
			}
			CustomAttributeArgument first = attribute.ConstructorArguments[0];
			if (attribute.ConstructorArguments.Count < 2 || attribute.ConstructorArguments[1].Type.FullName != "System.String" || !(attribute.ConstructorArguments[1].Value is string alias) || !string.Equals(alias, parameterName, StringComparison.Ordinal))
			{
				return false;
			}
			if (first.Type.FullName == "System.Int32")
			{
				binding = "__" + Convert.ToString(first.Value, System.Globalization.CultureInfo.InvariantCulture);
				return true;
			}
			if (first.Type.FullName == "System.String" && first.Value is string original && !string.IsNullOrEmpty(original))
			{
				binding = original;
				return true;
			}
			return false;
		}

		private static string ReadNamedString(CustomAttribute attribute, params string[] names)
		{
			if (attribute == null || names == null)
			{
				return null;
			}
			foreach (CustomAttributeNamedArgument named in attribute.Properties.Concat(attribute.Fields))
			{
				if (names.Contains(named.Name, StringComparer.Ordinal) && named.Argument.Value is string value)
				{
					return value;
				}
			}
			return null;
		}

		private static int? ReadNamedInt(CustomAttribute attribute, string name)
		{
			if (attribute == null || string.IsNullOrEmpty(name))
			{
				return null;
			}
			foreach (CustomAttributeNamedArgument named in attribute.Properties.Concat(attribute.Fields))
			{
				if (string.Equals(named.Name, name, StringComparison.Ordinal) && named.Argument.Value != null)
				{
					try
					{
						return Convert.ToInt32(named.Argument.Value, System.Globalization.CultureInfo.InvariantCulture);
					}
					catch
					{
						return null;
					}
				}
			}
			return null;
		}

		private static bool CanReceive(TypeReference source, TypeReference destination)
		{
			if (HarmonyAotDirectoryWeaver.SameType(source, destination) || destination.FullName == "System.Object")
			{
				return true;
			}
			if (source.IsValueType || destination.IsValueType)
			{
				return false;
			}
			if (destination is TypeDefinition destinationDefinition)
			{
				return IsBaseOrInterface(source, destinationDefinition);
			}
			try
			{
				return IsBaseOrInterface(source.Resolve(), destination.Resolve());
			}
			catch
			{
				return false;
			}
		}

		private static bool IsBaseOrInterface(TypeReference source, TypeDefinition destination)
		{
			if (destination == null)
			{
				return false;
			}
			if (HarmonyAotDirectoryWeaver.SameType(source, destination))
			{
				return true;
			}
			TypeDefinition sourceDefinition = source as TypeDefinition ?? source.Resolve();
			if (sourceDefinition == null)
			{
				return false;
			}
			if (sourceDefinition.Interfaces.Any(item => HarmonyAotDirectoryWeaver.SameType(item.InterfaceType, destination) || IsBaseOrInterface(item.InterfaceType, destination)))
			{
				return true;
			}
			return sourceDefinition.BaseType != null && IsBaseOrInterface(sourceDefinition.BaseType, destination);
		}

		private static bool IsExceptionType(TypeReference type)
		{
			return type.FullName == "System.Exception" || type.FullName == "System.Object" ||
				(!type.IsValueType && IsBaseOrInterface(type, ResolveSystemException(type.Module)));
		}

		private static bool IsExceptionReturnType(TypeReference type)
		{
			// object is a valid value parameter for __exception, but a Finalizer
			// return value is stored directly into the Exception local.
			return type.FullName != "System.Object" && IsExceptionType(type);
		}

		private static TypeDefinition ResolveSystemException(ModuleDefinition module)
		{
			try
			{
				return PlayerCoreType(module, "System", "Exception").Resolve();
			}
			catch
			{
				return null;
			}
		}

		private static bool IsOriginalMethodType(TypeReference type)
		{
			return type.FullName == "System.Object" || type.FullName == "System.Reflection.MethodBase" || type.FullName == "System.Reflection.MethodInfo";
		}

		private static void EmitConvert(Action<Instruction> emit, ModuleDefinition module, TypeReference source, TypeReference destination)
		{
			if (HarmonyAotDirectoryWeaver.SameType(source, destination) || destination.FullName == "System.Object")
			{
				if ((source.IsValueType || source is GenericParameter) && destination.FullName == "System.Object")
				{
					Emit(emit, OpCodes.Box, module.ImportReference(source));
				}
				return;
			}
			if (source.IsValueType)
			{
				if (!destination.IsValueType)
				{
					Emit(emit, OpCodes.Box, module.ImportReference(source));
				}
				else
				{
					Emit(emit, OpCodes.Unbox_Any, module.ImportReference(destination));
				}
				return;
			}
			if (destination.IsValueType)
			{
				Emit(emit, OpCodes.Unbox_Any, module.ImportReference(destination));
				return;
			}
			Emit(emit, OpCodes.Castclass, module.ImportReference(destination));
		}

		private static void EmitOriginalMethod(Action<Instruction> emit, MethodDefinition target, TypeReference destination)
		{
			Emit(emit, OpCodes.Ldtoken, target);
			if (target.DeclaringType.HasGenericParameters)
			{
				var declaring = new GenericInstanceType(target.DeclaringType);
				foreach (var parameter in target.DeclaringType.GenericParameters) declaring.GenericArguments.Add(parameter);
				Emit(emit, OpCodes.Ldtoken, declaring);
			}
			MethodReference getMethod = PlayerGetMethodFromHandle(target.Module, target.DeclaringType.HasGenericParameters);
			Emit(emit, OpCodes.Call, getMethod);
			EmitConvert(emit, target.Module, getMethod.ReturnType, destination);
		}

		// These platform types must resolve in the Player profile, not the Worker's .NET runtime.
		internal static TypeReference PlayerCoreType(ModuleDefinition module, string ns, string name, bool valueType = false)
		{
			return new TypeReference(ns, name, module, module.TypeSystem.CoreLibrary, valueType);
		}

		internal static MethodReference PlayerGetMethodFromHandle(ModuleDefinition module, bool useDeclaringType)
		{
			TypeReference methodBase = PlayerCoreType(module, "System.Reflection", "MethodBase");
			var method = new MethodReference("GetMethodFromHandle", methodBase, methodBase);
			method.Parameters.Add(new ParameterDefinition(PlayerCoreType(module, "System", "RuntimeMethodHandle", true)));
			if (useDeclaringType)
				method.Parameters.Add(new ParameterDefinition(PlayerCoreType(module, "System", "RuntimeTypeHandle", true)));
			return method;
		}

		private static string BuildHelperName(MethodDefinition target, IEnumerable<PatchMethod> patches)
		{
			string identity = target.FullName + "|" + string.Join("|", patches.Select(patch => patch.PatchId + ":" + patch.Kind));
			uint hash = 2166136261;
			foreach (char character in identity)
			{
				hash ^= character;
				hash *= 16777619;
			}
			return OriginalPrefix + Sanitize(target.Name) + "_" + hash.ToString("x8");
		}

		private static string Sanitize(string value)
		{
			return new string(value.Select(character => char.IsLetterOrDigit(character) ? character : '_').ToArray());
		}

		private static MethodDefinition MoveBodyToOriginal(MethodDefinition source, string helperName)
		{
			ModuleDefinition module = source.Module;
			MethodDefinition target = new MethodDefinition(
				helperName,
				MethodAttributes.Private | MethodAttributes.HideBySig | (source.IsStatic ? MethodAttributes.Static : 0),
				module.TypeSystem.Void);
			source.DeclaringType.Methods.Add(target);
			target.ImplAttributes = source.ImplAttributes;
			foreach (var parameter in source.GenericParameters)
				target.GenericParameters.Add(new GenericParameter(parameter.Name, target) { Attributes = parameter.Attributes });
			foreach (var parameter in source.GenericParameters)
				foreach (var constraint in parameter.Constraints)
					target.GenericParameters[parameter.Position].Constraints.Add(new GenericParameterConstraint(RemapType(constraint.ConstraintType, source, target)));
			target.ReturnType = RemapType(source.ReturnType, source, target);
			foreach (ParameterDefinition parameter in source.Parameters)
			{
				target.Parameters.Add(new ParameterDefinition(parameter.Name, parameter.Attributes, RemapType(parameter.ParameterType, source, target)));
			}
			CloneBody(source, target);
			return target;
		}

		internal static void CloneBody(MethodDefinition source, MethodDefinition target, Mono.Cecil.Cil.MethodBody replacement = null)
		{
			var sourceBody = source.Body;
			if (replacement != null) target.Body = replacement;
			target.Body.InitLocals = sourceBody.InitLocals;
			Dictionary<ParameterDefinition, ParameterDefinition> parameters = new Dictionary<ParameterDefinition, ParameterDefinition>();
			if (source.HasThis) parameters[sourceBody.ThisParameter] = target.Body.ThisParameter;
			for (int i = 0; i < source.Parameters.Count; i++)
			{
				parameters[source.Parameters[i]] = target.Parameters[i];
			}
			Dictionary<VariableDefinition, VariableDefinition> variables = new Dictionary<VariableDefinition, VariableDefinition>();
			foreach (VariableDefinition variable in sourceBody.Variables)
			{
				VariableDefinition clone = new VariableDefinition(RemapType(variable.VariableType, source, target));
				target.Body.Variables.Add(clone);
				variables[variable] = clone;
			}
			Dictionary<Instruction, Instruction> instructions = new Dictionary<Instruction, Instruction>();
			foreach (Instruction instruction in sourceBody.Instructions)
			{
				Instruction clone = CloneInstruction(instruction, source, target, variables, parameters);
				target.Body.Instructions.Add(clone);
				instructions[instruction] = clone;
			}
			foreach (Instruction instruction in target.Body.Instructions)
			{
				if (instruction.Operand is Instruction branch)
				{
					instruction.Operand = instructions[branch];
				}
				else if (instruction.Operand is Instruction[] branches)
				{
					instruction.Operand = branches.Select(branch => instructions[branch]).ToArray();
				}
			}
			foreach (ExceptionHandler handler in sourceBody.ExceptionHandlers)
			{
				target.Body.ExceptionHandlers.Add(new ExceptionHandler(handler.HandlerType)
				{
					CatchType = handler.CatchType == null ? null : RemapType(handler.CatchType, source, target),
					TryStart = instructions[handler.TryStart],
					TryEnd = handler.TryEnd == null ? null : instructions[handler.TryEnd],
					HandlerStart = instructions[handler.HandlerStart],
					HandlerEnd = handler.HandlerEnd == null ? null : instructions[handler.HandlerEnd],
					FilterStart = handler.FilterStart == null ? null : instructions[handler.FilterStart]
				});
			}
		}

		private static TypeReference RemapType(TypeReference type, MethodDefinition source, MethodDefinition target)
		{
			if (type is GenericParameter parameter)
			{
				if (parameter.Type == GenericParameterType.Method && parameter.Owner == source && source != target)
					return target.GenericParameters[parameter.Position];
				return parameter;
			}
			if (type is ByReferenceType byref) return new ByReferenceType(RemapType(byref.ElementType, source, target));
			if (type is PointerType pointer) return new PointerType(RemapType(pointer.ElementType, source, target));
			if (type is ArrayType array)
			{
				var copy = array.IsVector ? new ArrayType(RemapType(array.ElementType, source, target)) : new ArrayType(RemapType(array.ElementType, source, target), array.Rank);
				for (int i = 0; i < array.Dimensions.Count; i++) copy.Dimensions[i] = array.Dimensions[i];
				return copy;
			}
			if (type is GenericInstanceType generic)
			{
				var copy = new GenericInstanceType(RemapType(generic.ElementType, source, target));
				foreach (var argument in generic.GenericArguments) copy.GenericArguments.Add(RemapType(argument, source, target));
				return copy;
			}
			if (type is RequiredModifierType required) return new RequiredModifierType(RemapType(required.ModifierType, source, target), RemapType(required.ElementType, source, target));
			if (type is OptionalModifierType optional) return new OptionalModifierType(RemapType(optional.ModifierType, source, target), RemapType(optional.ElementType, source, target));
			if (type is PinnedType pinned) return new PinnedType(RemapType(pinned.ElementType, source, target));
			if (type is SentinelType sentinel) return new SentinelType(RemapType(sentinel.ElementType, source, target));
			return target.Module.ImportReference(type);
		}

		private static MethodReference RemapMethod(MethodReference method, MethodDefinition source, MethodDefinition target)
		{
			if (method is GenericInstanceMethod instance)
			{
				var copy = new GenericInstanceMethod(RemapMethod(instance.ElementMethod, source, target));
				foreach (var argument in instance.GenericArguments) copy.GenericArguments.Add(RemapType(argument, source, target));
				return copy;
			}
			var result = new MethodReference(method.Name, target.Module.TypeSystem.Void, RemapType(method.DeclaringType, source, target))
				{ HasThis = method.HasThis, ExplicitThis = method.ExplicitThis, CallingConvention = method.CallingConvention };
			foreach (var parameter in method.GenericParameters) result.GenericParameters.Add(new GenericParameter(parameter.Name, result) { Attributes = parameter.Attributes });
			// Method-owned generic variables retain their positional signature; Cecil encodes them as !!n.
			result.ReturnType = RemapType(method.ReturnType, source, target);
			foreach (var parameter in method.Parameters) result.Parameters.Add(new ParameterDefinition(RemapType(parameter.ParameterType, source, target)));
			return result;
		}

		private static Instruction CloneInstruction(Instruction instruction, MethodDefinition source, MethodDefinition target, IDictionary<VariableDefinition, VariableDefinition> variables, IDictionary<ParameterDefinition, ParameterDefinition> parameters)
		{
			
			object operand = instruction.Operand;
			if (operand == null) return Instruction.Create(instruction.OpCode);
			if (operand is sbyte int8) return Instruction.Create(instruction.OpCode, int8);
			if (operand is byte uint8) return Instruction.Create(instruction.OpCode, uint8);
			if (operand is int int32) return Instruction.Create(instruction.OpCode, int32);
			if (operand is long int64) return Instruction.Create(instruction.OpCode, int64);
			if (operand is float single) return Instruction.Create(instruction.OpCode, single);
			if (operand is double number) return Instruction.Create(instruction.OpCode, number);
			if (operand is string text) return Instruction.Create(instruction.OpCode, text);
			if (operand is VariableDefinition variable) return Instruction.Create(instruction.OpCode, variables[variable]);
			if (operand is ParameterDefinition parameter) return Instruction.Create(instruction.OpCode, parameters.TryGetValue(parameter, out ParameterDefinition clone) ? clone : parameter);
			if (operand is MethodReference method) return Instruction.Create(instruction.OpCode, RemapMethod(method, source, target));
			if (operand is FieldReference field) return Instruction.Create(instruction.OpCode, new FieldReference(field.Name, RemapType(field.FieldType, source, target), RemapType(field.DeclaringType, source, target)));
			if (operand is TypeReference type) return Instruction.Create(instruction.OpCode, RemapType(type, source, target));
			if (operand is CallSite callSite)
			{
				var cloneSite = new CallSite(RemapType(callSite.ReturnType, source, target)) { CallingConvention = callSite.CallingConvention, HasThis = callSite.HasThis, ExplicitThis = callSite.ExplicitThis };
				foreach (var p in callSite.Parameters) cloneSite.Parameters.Add(new ParameterDefinition(RemapType(p.ParameterType, source, target)));
				return Instruction.Create(instruction.OpCode, cloneSite);
			}
			if (operand is Instruction branch) return Instruction.Create(instruction.OpCode, branch);
			if (operand is Instruction[] branches) return Instruction.Create(instruction.OpCode, branches);
			throw new NotSupportedException("Unsupported IL operand: " + operand.GetType().FullName);
		}
	}
}
#endif
