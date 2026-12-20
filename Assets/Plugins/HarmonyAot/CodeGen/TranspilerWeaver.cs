#if HARMONYAOT_WORKER
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Mono.Cecil;
using Mono.Cecil.Cil;
using CecilOpCode = Mono.Cecil.Cil.OpCode;
using ReflectionOpCode = System.Reflection.Emit.OpCode;
using CecilOpCodes = Mono.Cecil.Cil.OpCodes;

namespace HarmonyAot.CodeGen
{
	internal static class TranspilerWeaver
	{
		private const string MarkerPrefix = "__HarmonyAotTranspiler_";
		private static readonly Dictionary<Mono.Cecil.Cil.Code, CecilOpCode> LongBranches = new Dictionary<Mono.Cecil.Cil.Code, CecilOpCode>
		{
			[Mono.Cecil.Cil.Code.Br_S] = CecilOpCodes.Br,
			[Mono.Cecil.Cil.Code.Brfalse_S] = CecilOpCodes.Brfalse,
			[Mono.Cecil.Cil.Code.Brtrue_S] = CecilOpCodes.Brtrue,
			[Mono.Cecil.Cil.Code.Beq_S] = CecilOpCodes.Beq,
			[Mono.Cecil.Cil.Code.Bge_S] = CecilOpCodes.Bge,
			[Mono.Cecil.Cil.Code.Bgt_S] = CecilOpCodes.Bgt,
			[Mono.Cecil.Cil.Code.Ble_S] = CecilOpCodes.Ble,
			[Mono.Cecil.Cil.Code.Blt_S] = CecilOpCodes.Blt,
			[Mono.Cecil.Cil.Code.Bne_Un_S] = CecilOpCodes.Bne_Un,
			[Mono.Cecil.Cil.Code.Bge_Un_S] = CecilOpCodes.Bge_Un,
			[Mono.Cecil.Cil.Code.Bgt_Un_S] = CecilOpCodes.Bgt_Un,
			[Mono.Cecil.Cil.Code.Ble_Un_S] = CecilOpCodes.Ble_Un,
			[Mono.Cecil.Cil.Code.Blt_Un_S] = CecilOpCodes.Blt_Un,
			[Mono.Cecil.Cil.Code.Leave_S] = CecilOpCodes.Leave
		};

		internal static void ExpandShortBranch(Instruction instruction)
		{
			if (instruction.OpCode.OperandType != Mono.Cecil.Cil.OperandType.ShortInlineBrTarget) return;
			if (!LongBranches.TryGetValue(instruction.OpCode.Code, out var opcode))
				throw new InvalidOperationException("Cannot expand short branch " + instruction.OpCode.Name);
			instruction.OpCode = opcode;
		}


		internal sealed class Pipeline : IDisposable
		{
			private readonly MethodDefinition _target;
			private readonly MethodDefinition _originalTarget;
			private readonly BuildTimeLoadContext _context;
			private readonly Assembly _targetAssembly;
			private readonly HarmonyAotWeaveResult _result;
			private ReflectionInstructionStream _stream;
			private Type _instructionType;
			private IList<object> _instructions;
			private readonly List<string> _markers = new List<string>();

			internal Pipeline(MethodDefinition target, string targetAssemblyPath, IEnumerable<string> loadDirectories, HarmonyAotWeaveResult result, MethodDefinition originalTarget = null)
			{
				_target = target;
				_originalTarget = originalTarget ?? target;
				_result = result;
				_context = new BuildTimeLoadContext(loadDirectories);
				try { _targetAssembly = _context.LoadManaged(targetAssemblyPath); }
				catch { _context.Dispose(); throw; }
			}

			internal bool Apply(HarmonyAotDirectoryWeaver.PatchMethod patch, bool addMarker = true)
			{
				string markerName = BuildMarkerName(_target, patch);
				if (addMarker && (_markers.Contains(markerName) || _target.DeclaringType.Methods.Any(method => method.Name == markerName)))
				{
					HarmonyAotDirectoryWeaver.AddDiagnosticEntry(_result, patch, "Transpiler", _target.FullName, "already-applied", 0, "Deterministic transpiler marker is already present.");
					return false;
				}
				BuildTimeLoadContext.ValidateExecutionMethod(patch.Assembly.Assembly, patch.Method, "Transpiler " + patch.PatchId);
				Assembly patchAssembly = _context.Assemblies.FirstOrDefault(assembly => string.Equals(assembly.GetName().Name, patch.Assembly.Assembly.Name.Name, StringComparison.OrdinalIgnoreCase))
					?? _context.LoadPureManaged(patch.Assembly.Path, patch.Assembly.Assembly, "Transpiler " + patch.PatchId);
				MethodInfo transpiler = ResolveMethod(patchAssembly, patch.Method) ?? throw new MissingMethodException("Could not load transpiler method " + patch.Method.FullName);
				Type instructionType = FindCodeInstructionType(transpiler) ?? throw new InvalidOperationException(patch.PatchId + " does not use HarmonyLib.CodeInstruction.");
				if (_stream == null)
				{
					_instructionType = instructionType;
					_stream = ReflectionInstructionStream.FromCecil(_target, _targetAssembly, instructionType, _context);
					_instructions = ((IEnumerable)_stream.CreateListObject()).Cast<object>().ToList();
				}
				else if (instructionType != _instructionType) throw new InvalidOperationException("Transpilers for " + _target.FullName + " use different CodeInstruction types.");
				IList input = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(_instructionType));
				foreach (object instruction in _instructions) input.Add(instruction);
				object[] arguments = BuildTranspilerArguments(transpiler, input, ResolveTargetMethod(_targetAssembly, _originalTarget), _stream.LabelGenerator);
				if (!(transpiler.Invoke(null, arguments) is IEnumerable output)) throw new InvalidOperationException(patch.PatchId + " returned null or a non-enumerable value from its Transpiler.");
				_instructions = output.Cast<object>().ToList();
				if (addMarker) _markers.Add(markerName);
				return true;
			}

			internal void Finish()
			{
				if (_stream == null) return;
				_stream.WriteToCecil(_target, _instructions);
				ValidateMethodBody(_target);
				foreach (string marker in _markers) AddMarker(_target, marker);
				_stream = null;
			}

			public void Dispose() => _context.Dispose();
		}

		private static object[] BuildTranspilerArguments(MethodInfo transpiler, object instructions, MethodBase original, ILGenerator labelGenerator)
		{
			ParameterInfo[] parameters = transpiler.GetParameters();
			object[] arguments = new object[parameters.Length];
			bool consumedInstructions = false;
			for (int i = 0; i < parameters.Length; i++)
			{
				Type parameterType = parameters[i].ParameterType;
				if (!consumedInstructions && IsInstructionSequence(parameterType))
				{
					arguments[i] = instructions;
					consumedInstructions = true;
				}
				else if (typeof(MethodBase).IsAssignableFrom(parameterType) || parameterType == typeof(object))
				{
					arguments[i] = original;
				}
				else if (parameterType == typeof(ILGenerator))
				{
					arguments[i] = labelGenerator;
				}
				else
				{
					throw new InvalidOperationException(transpiler + " has unsupported parameter " + parameters[i].Name + ".");
				}
			}
			if (!consumedInstructions && !IsInstructionSequence(transpiler.ReturnType))
			{
				throw new InvalidOperationException(transpiler + " has no IEnumerable<CodeInstruction> input parameter.");
			}
			return arguments;
		}

		private static bool IsInstructionSequence(Type type)
		{
			if (type.IsGenericType && type.GetGenericArguments().Length == 1)
			{
				string name = type.GetGenericTypeDefinition().FullName;
				return name == "System.Collections.Generic.IEnumerable`1" || name == "System.Collections.Generic.IList`1" || name == "System.Collections.Generic.IReadOnlyList`1" || name == "System.Collections.Generic.List`1";
			}
			return type.IsArray && type.GetElementType() != null;
		}

		private static Type FindCodeInstructionType(MethodInfo transpiler)
		{
			foreach (ParameterInfo parameter in transpiler.GetParameters())
			{
				Type type = parameter.ParameterType;
				if (type.IsGenericType)
				{
					Type argument = type.GetGenericArguments().FirstOrDefault();
					if (argument != null && argument.FullName == "HarmonyLib.CodeInstruction")
					{
						return argument;
					}
				}
				if (type.IsArray && type.GetElementType()?.FullName == "HarmonyLib.CodeInstruction")
				{
					return type.GetElementType();
				}
			}
			Type returnType = transpiler.ReturnType;
			if (returnType.IsGenericType)
			{
				Type argument = returnType.GetGenericArguments().FirstOrDefault();
				if (argument != null && argument.FullName == "HarmonyLib.CodeInstruction")
				{
					return argument;
				}
			}
			return null;
		}

		private static MethodInfo ResolveMethod(Assembly assembly, MethodDefinition definition)
		{
			Type type = assembly.GetType(definition.DeclaringType.FullName.Replace('/', '+'), true);
			return type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
				.FirstOrDefault(method => method.MetadataToken == definition.MetadataToken.ToInt32());
		}

		private static MethodBase ResolveTargetMethod(Assembly assembly, MethodDefinition definition)
		{
			return assembly.ManifestModule.ResolveMethod(definition.MetadataToken.ToInt32());
		}

		internal static string BuildMarkerName(MethodDefinition target, HarmonyAotDirectoryWeaver.PatchMethod patch)
		{
			string identity = target.FullName + "|" + patch.PatchId;
			uint hash = 2166136261;
			foreach (char character in identity)
			{
				hash ^= character;
				hash *= 16777619;
			}
			return MarkerPrefix + hash.ToString("x8");
		}

		private static void ValidateMethodBody(MethodDefinition method)
		{
			if (method.Body.Instructions.Count == 0)
			{
				throw new InvalidOperationException("Transpiler emitted an empty method body: " + method.FullName);
			}
			HashSet<Instruction> instructions = new HashSet<Instruction>(method.Body.Instructions);
			foreach (Instruction instruction in method.Body.Instructions)
			{
				if (instruction.OpCode.OperandType == Mono.Cecil.Cil.OperandType.InlineBrTarget || instruction.OpCode.OperandType == Mono.Cecil.Cil.OperandType.ShortInlineBrTarget)
				{
					if (!(instruction.Operand is Instruction target) || !instructions.Contains(target))
					{
						throw new InvalidOperationException("Transpiler emitted a branch with an invalid target in " + method.FullName + ".");
					}
				}
				else if (instruction.OpCode.OperandType == Mono.Cecil.Cil.OperandType.InlineSwitch)
				{
					if (!(instruction.Operand is Instruction[] targets) || targets.Any(target => !instructions.Contains(target)))
					{
						throw new InvalidOperationException("Transpiler emitted a switch with an invalid target in " + method.FullName + ".");
					}
				}
				else if (instruction.OpCode.Code == Code.Ret && method.ReturnType.FullName == "System.Void" && instruction.Operand != null)
				{
					throw new InvalidOperationException("Transpiler emitted an invalid void return operand in " + method.FullName + ".");
				}
			}
			Dictionary<Instruction, int> positions = method.Body.Instructions.Select((instruction, index) => new { instruction, index })
				.ToDictionary(item => item.instruction, item => item.index);
			foreach (ExceptionHandler handler in method.Body.ExceptionHandlers)
			{
				int handlerEnd = method.Body.Instructions.Count;
				if (handler.TryStart == null || handler.TryEnd == null || handler.HandlerStart == null ||
					!positions.TryGetValue(handler.TryStart, out int tryStart) || !positions.TryGetValue(handler.TryEnd, out int tryEnd) ||
					!positions.TryGetValue(handler.HandlerStart, out int handlerStart) || (handler.HandlerEnd != null && !positions.TryGetValue(handler.HandlerEnd, out handlerEnd)) ||
					tryStart >= tryEnd || tryEnd > handlerStart || handlerStart >= handlerEnd)
				{
					throw new InvalidOperationException("Transpiler emitted an invalid exception handler range in " + method.FullName + ".");
				}
				if (handler.HandlerType == ExceptionHandlerType.Catch && handler.CatchType == null)
				{
					throw new InvalidOperationException("Transpiler emitted a catch handler without an exception type in " + method.FullName + ".");
				}
				if (handler.HandlerType == ExceptionHandlerType.Filter && (handler.FilterStart == null || !positions.TryGetValue(handler.FilterStart, out int filterStart) || filterStart < tryEnd || filterStart >= handlerStart))
				{
					throw new InvalidOperationException("Transpiler emitted an invalid exception filter range in " + method.FullName + ".");
				}
			}
		}

		private static void AddMarker(MethodDefinition target, string name)
		{
			MethodDefinition marker = new MethodDefinition(name, Mono.Cecil.MethodAttributes.Private | Mono.Cecil.MethodAttributes.Static | Mono.Cecil.MethodAttributes.HideBySig, target.Module.TypeSystem.Void);
			marker.Body.Instructions.Add(Instruction.Create(Mono.Cecil.Cil.OpCodes.Ret));
			target.DeclaringType.Methods.Add(marker);
		}

		private sealed class ReflectionInstructionStream
		{
			private readonly Type _codeInstructionType;
			private readonly ConstructorInfo _constructor;
			private readonly FieldInfo _opcodeField;
			private readonly FieldInfo _operandField;
			private readonly FieldInfo _labelsField;
			private readonly FieldInfo _blocksField;
			private readonly ConstructorInfo _exceptionBlockConstructor;
			private readonly PropertyInfo _exceptionBlockTypeProperty;
			private readonly PropertyInfo _exceptionCatchTypeProperty;
			private readonly Dictionary<Instruction, Label> _instructionLabels = new Dictionary<Instruction, Label>();
			private readonly Dictionary<Instruction, int> _sourceIndices = new Dictionary<Instruction, int>();
			private readonly Dictionary<string, TypeReference> _sourceCatchTypes = new Dictionary<string, TypeReference>(StringComparer.Ordinal);
			private readonly List<object> _inputInstructions = new List<object>();
			private readonly Assembly _targetAssembly;
			private readonly BuildTimeLoadContext _loadContext;
			private readonly ILGenerator _labelGenerator;
			private MethodDefinition _target;
			private readonly Dictionary<int, VariableDefinition> _locals = new Dictionary<int, VariableDefinition>();
			private readonly Dictionary<VariableDefinition, LocalBuilder> _localBuilders = new Dictionary<VariableDefinition, LocalBuilder>();

			internal ILGenerator LabelGenerator => _labelGenerator;

			private ReflectionInstructionStream(Type codeInstructionType, Assembly targetAssembly, BuildTimeLoadContext loadContext)
			{
				_codeInstructionType = codeInstructionType;
				_targetAssembly = targetAssembly;
				_loadContext = loadContext;
				_labelGenerator = new DynamicMethod("HarmonyAotTranspilerLabels", typeof(void), Type.EmptyTypes, restrictedSkipVisibility: true).GetILGenerator();
				_constructor = codeInstructionType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
					.FirstOrDefault(item => item.GetParameters().Length == 2 && item.GetParameters()[0].ParameterType == typeof(ReflectionOpCode));
				_opcodeField = FindField(codeInstructionType, "opcode");
				_operandField = FindField(codeInstructionType, "operand");
				_labelsField = FindField(codeInstructionType, "labels");
				_blocksField = FindField(codeInstructionType, "blocks");
				Type blockType = _blocksField?.FieldType.GetGenericArguments().FirstOrDefault();
				_exceptionBlockConstructor = blockType?.GetConstructor(new[] { blockType.GetProperty("blockType")?.PropertyType, typeof(Type) });
				_exceptionBlockTypeProperty = blockType?.GetProperty("blockType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				_exceptionCatchTypeProperty = blockType?.GetProperty("catchType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				if (_constructor == null || _opcodeField == null || _operandField == null || _labelsField == null || _blocksField == null || _exceptionBlockConstructor == null || _exceptionBlockTypeProperty == null || _exceptionCatchTypeProperty == null)
				{
					throw new InvalidOperationException("HarmonyLib.CodeInstruction does not expose the expected opcode/operand/labels members.");
				}
			}

			internal static ReflectionInstructionStream FromCecil(MethodDefinition target, Assembly targetAssembly, Type codeInstructionType, BuildTimeLoadContext loadContext)
			{
				ReflectionInstructionStream stream = new ReflectionInstructionStream(codeInstructionType, targetAssembly, loadContext);
				stream._target = target;
				foreach (VariableDefinition variable in target.Body.Variables)
				{
					TypeReference variableType = variable.VariableType;
					bool pinned = variableType is PinnedType;
					if (pinned) variableType = ((PinnedType)variableType).ElementType;
					LocalBuilder local = stream._labelGenerator.DeclareLocal(stream.ResolveReflectionType(target.Module, variableType), pinned);
					stream._locals.Add(local.LocalIndex, variable);
					stream._localBuilders.Add(variable, local);
				}
				foreach (Instruction instruction in target.Body.Instructions)
				{
					if (instruction.Operand is Instruction branch)
					{
						stream.GetOrCreateLabel(branch);
					}
					else if (instruction.Operand is Instruction[] branches)
					{
						foreach (Instruction branchTarget in branches)
						{
							stream.GetOrCreateLabel(branchTarget);
						}
					}
				}
				for (int index = 0; index < target.Body.Instructions.Count; index++)
				{
					Instruction instruction = target.Body.Instructions[index];
					stream._sourceIndices.Add(instruction, index);
					stream._inputInstructions.Add(stream.CreateCodeInstruction(instruction));
				}
				stream.AttachSourceExceptionBlocks(target);
				return stream;
			}

			internal object CreateListObject()
			{
				IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(_codeInstructionType));
				foreach (object instruction in _inputInstructions)
				{
					list.Add(instruction);
				}
				return list;
			}

			internal void WriteToCecil(MethodDefinition target, IList<object> output)
			{
				List<Instruction> instructions = new List<Instruction>();
				List<object> operands = new List<object>();
				Dictionary<int, Instruction> outputLabels = new Dictionary<int, Instruction>();
				for (int i = 0; i < output.Count; i++)
				{
					object value = output[i];
					CecilOpCode opcode = ReadOpcode(value);
					object operand = ReadField(_operandField, value);
					Instruction instruction = Instruction.Create(Mono.Cecil.Cil.OpCodes.Nop);
					instruction.OpCode = opcode;
					instructions.Add(instruction);
					operands.Add(operand);
					foreach (Label label in ReadLabels(value))
					{
						if (outputLabels.ContainsKey(ReadLabelId(label))) throw new InvalidOperationException("Transpiler emitted a duplicate label in " + target.FullName + ".");
						outputLabels.Add(ReadLabelId(label), instruction);
					}
				}
				foreach (LocalBuilder local in operands.OfType<LocalBuilder>().OrderBy(item => item.LocalIndex))
				{
					if (_locals.ContainsKey(local.LocalIndex)) continue;
					if (local.LocalIndex != target.Body.Variables.Count)
						throw new InvalidOperationException("Transpiler declared an unused local before an emitted local; its type cannot be recovered.");
					TypeReference type = target.Module.ImportReference(local.LocalType);
					VariableDefinition variable = new VariableDefinition(local.IsPinned ? new PinnedType(type) : type);
					target.Body.Variables.Add(variable);
					_locals.Add(local.LocalIndex, variable);
				}
				for (int i = 0; i < instructions.Count; i++)
				{
					object operand = operands[i];
					instructions[i].Operand = ConvertOperand(target.Module, instructions[i].OpCode, operand, outputLabels);
					ExpandShortBranch(instructions[i]);
				}
				ILProcessor il = target.Body.GetILProcessor();
				for (int i = target.Body.Instructions.Count - 1; i >= 0; i--)
				{
					il.Remove(target.Body.Instructions[i]);
				}
				foreach (Instruction instruction in instructions)
				{
					Append(il, instruction);
				}
				RebuildExceptionHandlers(target, instructions, output);
			}

			private void AttachSourceExceptionBlocks(MethodDefinition target)
			{
				if (target.Body.ExceptionHandlers.Any(handler => handler.HandlerEnd == null))
				{
					Instruction end = Instruction.Create(Mono.Cecil.Cil.OpCodes.Nop);
					target.Body.Instructions.Add(end);
					_sourceIndices.Add(end, _inputInstructions.Count);
					_inputInstructions.Add(CreateCodeInstruction(end));
					foreach (ExceptionHandler handler in target.Body.ExceptionHandlers.Where(item => item.HandlerEnd == null)) handler.HandlerEnd = end;
				}
				var groups = target.Body.ExceptionHandlers
					.GroupBy(handler => new { handler.TryStart, handler.TryEnd })
					.OrderBy(group => FindInstructionIndex(group.Key.TryStart))
					.ThenByDescending(group => group.Max(handler => FindInstructionIndex(handler.HandlerEnd)))
					.ToList();
				foreach (var group in groups)
				{
					AddBlock(group.Key.TryStart, "BeginExceptionBlock", null);
					int expected = FindInstructionIndex(group.Key.TryEnd);
					foreach (ExceptionHandler handler in group.OrderBy(item => FindInstructionIndex(item.FilterStart ?? item.HandlerStart)))
					{
						if (FindInstructionIndex(handler.FilterStart ?? handler.HandlerStart) != expected)
							throw new InvalidOperationException("Exception clauses with gaps cannot be represented as Harmony exception blocks in " + target.FullName + ".");
						expected = FindInstructionIndex(handler.HandlerEnd);
					}
					foreach (ExceptionHandler handler in group.OrderBy(item => FindInstructionIndex(item.FilterStart ?? item.HandlerStart)))
					{
						if (handler.FilterStart != null)
						{
							AddBlock(handler.FilterStart, "BeginExceptFilterBlock", null);
							AddBlock(handler.HandlerStart, "BeginCatchBlock", null);
						}
						else if (handler.HandlerType == ExceptionHandlerType.Catch)
						{
							Type catchType = ResolveReflectionType(target.Module, handler.CatchType);
							_sourceCatchTypes[catchType.FullName] = handler.CatchType;
							AddBlock(handler.HandlerStart, "BeginCatchBlock", catchType);
						}
						else if (handler.HandlerType == ExceptionHandlerType.Finally)
						{
							AddBlock(handler.HandlerStart, "BeginFinallyBlock", null);
						}
						else if (handler.HandlerType == ExceptionHandlerType.Fault)
						{
							AddBlock(handler.HandlerStart, "BeginFaultBlock", null);
						}
						else
						{
							throw new InvalidOperationException("Unsupported source exception handler: " + handler.HandlerType);
						}
					}
					Instruction end = group.OrderByDescending(item => FindInstructionIndex(item.HandlerEnd)).First().HandlerEnd;
					int endIndex = FindInstructionIndex(end);
					if (endIndex <= 0) throw new InvalidOperationException("Invalid exception handler end in " + target.FullName + ".");
					AddBlock(target.Body.Instructions[endIndex - 1], "EndExceptionBlock", null, insertFirst: true);
				}
			}

			private void AddBlock(Instruction instruction, string kind, Type catchType, bool insertFirst = false)
			{
				if (instruction == null)
				{
					return;
				}
				int index = FindInstructionIndex(instruction);
				if (index < 0 || index >= _inputInstructions.Count)
				{
					throw new InvalidOperationException("Exception block boundary could not be mapped to a CodeInstruction.");
				}
				object codeInstruction = _inputInstructions[index];
				object blocks = ReadField(_blocksField, codeInstruction);
				IList list = blocks as IList ?? throw new InvalidOperationException("Harmony CodeInstruction.blocks must be a list.");
				Type enumType = _exceptionBlockTypeProperty.PropertyType;
				object enumValue = Enum.Parse(enumType, kind);
				object block = _exceptionBlockConstructor.Invoke(new[] { enumValue, catchType });
				if (insertFirst)
				{
					int endCount = 0;
					while (endCount < list.Count && Convert.ToString(_exceptionBlockTypeProperty.GetValue(list[endCount], null)) == "EndExceptionBlock") endCount++;
					list.Insert(endCount, block);
				}
				else
				{
					list.Add(block);
				}
			}

			private int FindInstructionIndex(Instruction instruction)
			{
				return instruction != null && _sourceIndices.TryGetValue(instruction, out int index) ? index : -1;
			}

			private Type ResolveReflectionType(ModuleDefinition module, TypeReference type)
			{
				if (type == null)
				{
					return null;
				}
				if (type is ByReferenceType byReference) return ResolveReflectionType(module, byReference.ElementType).MakeByRefType();
				if (type is PointerType pointer) return ResolveReflectionType(module, pointer.ElementType).MakePointerType();
				if (type is ArrayType array) return array.IsVector ? ResolveReflectionType(module, array.ElementType).MakeArrayType() : ResolveReflectionType(module, array.ElementType).MakeArrayType(array.Rank);
				if (type is GenericInstanceType generic) return ResolveReflectionType(module, generic.ElementType).MakeGenericType(generic.GenericArguments.Select(argument => ResolveReflectionType(module, argument)).ToArray());
				if (type is GenericParameter) throw new InvalidOperationException("Cannot represent open generic type in Transpiler: " + type.FullName);
				if (type.FullName == "System.Exception")
				{
					return typeof(Exception);
				}
				string fullName = type.FullName.Replace('/', '+');
				TypeDefinition definition = type.Resolve();
				Assembly owner = definition == null ? null : ResolveAssembly(definition.Module);
				return owner?.GetType(fullName, false) ?? _targetAssembly.GetType(fullName, false) ??
					AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(fullName, false)).FirstOrDefault(value => value != null) ??
					throw new InvalidOperationException("Could not load type for Transpiler: " + type.FullName);
			}

			private TypeReference ImportReflectionType(ModuleDefinition module, Type type)
			{
				if (_sourceCatchTypes.TryGetValue(type.FullName.Replace('+', '/'), out TypeReference original))
				{
					return module.ImportReference(original);
				}
				TypeReference existing = module.GetType(type.FullName);
				if (existing != null)
				{
					return existing;
				}
				string assemblyName = type.Assembly.GetName().Name;
				IMetadataScope scope = module.AssemblyReferences.FirstOrDefault(reference => reference.Name == assemblyName);
				if (scope == null)
				{
					AssemblyName name = type.Assembly.GetName();
					AssemblyNameReference reference = new AssemblyNameReference(name.Name, name.Version ?? new Version(0, 0, 0, 0));
					module.AssemblyReferences.Add(reference);
					scope = reference;
				}
				return new TypeReference(type.Namespace ?? string.Empty, type.Name, module, scope, type.IsValueType);
			}

			private void RebuildExceptionHandlers(MethodDefinition target, IList<Instruction> instructions, IList<object> output)
			{
				target.Body.ExceptionHandlers.Clear();
				Stack<ExceptionContext> contexts = new Stack<ExceptionContext>();
				for (int i = 0; i < output.Count; i++)
				{
					foreach (object block in ReadBlocks(output[i]).OrderBy(item => Convert.ToString(_exceptionBlockTypeProperty.GetValue(item, null)) == "EndExceptionBlock" ? 1 : 0))
					{
						string kind = Convert.ToString(_exceptionBlockTypeProperty.GetValue(block, null));
						switch (kind)
						{
							case "BeginExceptionBlock":
								contexts.Push(new ExceptionContext { TryStart = instructions[i] });
								break;
							case "BeginExceptFilterBlock":
								ExceptionContext filterContext = RequireContext(contexts, i);
								FinishHandler(filterContext, instructions[i]);
								filterContext.FilterStart = instructions[i];
								filterContext.TryEnd ??= instructions[i];
								break;
							case "BeginCatchBlock":
							case "BeginFinallyBlock":
							case "BeginFaultBlock":
								ExceptionContext context = RequireContext(contexts, i);
								FinishHandler(context, instructions[i]);
								context.TryEnd ??= instructions[i];
								context.Current = new HandlerBoundary
								{
									Start = instructions[i],
									Type = context.FilterStart != null ? ExceptionHandlerType.Filter : kind == "BeginCatchBlock" ? ExceptionHandlerType.Catch : kind == "BeginFinallyBlock" ? ExceptionHandlerType.Finally : ExceptionHandlerType.Fault,
									CatchType = kind == "BeginCatchBlock" && context.FilterStart == null ? _exceptionCatchTypeProperty.GetValue(block, null) as Type : null,
									FilterStart = context.FilterStart
								};
								context.FilterStart = null;
								break;
							case "EndExceptionBlock":
								ExceptionContext completed = RequireContext(contexts, i);
								FinishHandler(completed, i + 1 < instructions.Count ? instructions[i + 1] : null);
								if (completed.Handlers.Count == 0 || completed.TryEnd == null || completed.FilterStart != null)
								{
									throw new InvalidOperationException("Transpiler emitted an incomplete exception block.");
								}
								foreach (HandlerBoundary handler in completed.Handlers)
								{
									target.Body.ExceptionHandlers.Add(new ExceptionHandler(handler.Type)
									{
										CatchType = handler.CatchType == null ? null : ImportReflectionType(target.Module, handler.CatchType),
										TryStart = completed.TryStart,
										TryEnd = completed.TryEnd,
										HandlerStart = handler.Start,
										HandlerEnd = handler.End,
										FilterStart = handler.FilterStart
									});
								}
								contexts.Pop();
								break;
							default:
								throw new InvalidOperationException("Unsupported Transpiler exception block marker: " + kind);
						}
					}
				}
				if (contexts.Count != 0)
				{
					throw new InvalidOperationException("Transpiler emitted an unclosed exception block.");
				}
			}

			private IEnumerable<object> ReadBlocks(object value)
			{
				object blocks = ReadField(_blocksField, value);
				return blocks is IEnumerable enumerable ? enumerable.Cast<object>() : Enumerable.Empty<object>();
			}

			private static ExceptionContext RequireContext(Stack<ExceptionContext> contexts, int index)
			{
				if (contexts.Count == 0)
				{
					throw new InvalidOperationException("Transpiler emitted an exception block boundary without a begin at instruction " + index + ".");
				}
				return contexts.Peek();
			}

			private static void FinishHandler(ExceptionContext context, Instruction end)
			{
				if (context.Current != null)
				{
					context.Current.End = end;
					context.Handlers.Add(context.Current);
					context.Current = null;
				}
			}

			private sealed class ExceptionContext
			{
				internal Instruction TryStart;
				internal Instruction TryEnd;
				internal Instruction FilterStart;
				internal HandlerBoundary Current;
				internal readonly List<HandlerBoundary> Handlers = new List<HandlerBoundary>();
			}

			private sealed class HandlerBoundary
			{
				internal Instruction Start;
				internal Instruction End;
				internal Instruction FilterStart;
				internal ExceptionHandlerType Type;
				internal Type CatchType;
			}


			private static void Append(ILProcessor il, Instruction instruction)
			{
				il.Append(instruction);
			}

			private object CreateCodeInstruction(Instruction instruction)
			{
				ReflectionOpCode opcode = ToReflectionOpcode(instruction.OpCode);
				object operand = ToReflectionOperand(instruction.Operand);
				object value = _constructor.Invoke(new[] { (object)opcode, operand });
				object labels = ReadField(_labelsField, value);
				if (labels is IList list && _instructionLabels.TryGetValue(instruction, out Label label))
				{
					list.Add(label);
				}
				return value;
			}

			private object ToReflectionOperand(object operand)
			{
				if (operand == null)
				{
					return null;
				}
				if (operand is Instruction instruction)
				{
					return GetOrCreateLabel(instruction);
				}
				if (operand is Instruction[] instructions)
				{
					return instructions.Select(GetOrCreateLabel).ToArray();
				}
				if (operand is VariableDefinition variable) return _localBuilders[variable];
				if (operand is ParameterDefinition parameter) return parameter.Index + (_target.HasThis ? 1 : 0);
				if (operand is MethodReference method)
				{
					MethodDefinition resolved = method.Resolve();
					Type declaring = ResolveReflectionType(_target.Module, method.DeclaringType);
					MethodBase value = declaring.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static).Cast<MethodBase>()
						.Concat(declaring.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
						.FirstOrDefault(item => item.MetadataToken == resolved.MetadataToken.ToInt32() && item.Module.ModuleVersionId == resolved.Module.Mvid);
					if (value is MethodInfo info && method is GenericInstanceMethod instance)
						value = info.MakeGenericMethod(instance.GenericArguments.Select(argument => ResolveReflectionType(_target.Module, argument)).ToArray());
					return value ?? throw new InvalidOperationException("Cannot resolve Transpiler method operand: " + method.FullName);
				}
				if (operand is FieldReference field)
				{
					FieldDefinition resolved = field.Resolve();
					Type declaring = ResolveReflectionType(_target.Module, field.DeclaringType);
					return declaring.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
						.FirstOrDefault(item => item.MetadataToken == resolved.MetadataToken.ToInt32() && item.Module.ModuleVersionId == resolved.Module.Mvid)
						?? throw new InvalidOperationException("Cannot resolve Transpiler field operand: " + field.FullName);
				}
				if (operand is TypeReference type) return ResolveReflectionType(_target.Module, type);
				if (operand is CallSite)
				{
					return new CecilOperandBox(operand);
				}
				return operand;
			}

			private CecilOpCode ReadOpcode(object value)
			{
				ReflectionOpCode reflectionOpcode = (ReflectionOpCode)ReadField(_opcodeField, value);
				string name = reflectionOpcode.Name.Replace('.', '_');
				FieldInfo field = typeof(Mono.Cecil.Cil.OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
					.FirstOrDefault(item => item.FieldType == typeof(CecilOpCode) && string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
				if (field == null)
				{
					throw new InvalidOperationException("Could not map reflection opcode " + reflectionOpcode.Name + " to Cecil.");
				}
				return (CecilOpCode)field.GetValue(null);
			}

			private static ReflectionOpCode ToReflectionOpcode(CecilOpCode opcode)
			{
				string name = opcode.Name.Replace('.', '_');
				FieldInfo field = typeof(System.Reflection.Emit.OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
					.FirstOrDefault(item => item.FieldType == typeof(ReflectionOpCode) && string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
				if (field == null)
				{
					throw new InvalidOperationException("Could not map Cecil opcode " + opcode.Name + " to System.Reflection.Emit.");
				}
				return (ReflectionOpCode)field.GetValue(null);
			}

			private IEnumerable<Label> ReadLabels(object value)
			{
				object labels = ReadField(_labelsField, value);
				if (!(labels is IEnumerable enumerable))
				{
					yield break;
				}
				foreach (object label in enumerable)
				{
					yield return (Label)label;
				}
			}

			private Label GetOrCreateLabel(Instruction instruction)
			{
				if (_instructionLabels.TryGetValue(instruction, out Label label))
				{
					return label;
				}
				label = _labelGenerator.DefineLabel();
				_instructionLabels.Add(instruction, label);
				return label;
			}

			private object ConvertOperand(ModuleDefinition module, CecilOpCode opcode, object operand, IDictionary<int, Instruction> labels)
			{
				if (operand is LocalBuilder local)
				{
					if (!_locals.TryGetValue(local.LocalIndex, out VariableDefinition variable))
					{
						TypeReference localType = module.ImportReference(local.LocalType);
						variable = new VariableDefinition(local.IsPinned ? new PinnedType(localType) : localType);
						_target.Body.Variables.Add(variable);
						_locals.Add(local.LocalIndex, variable);
					}
					return variable;
				}
				if ((operand is byte || operand is sbyte || operand is short || operand is ushort || operand is int) &&
					(opcode.OperandType == Mono.Cecil.Cil.OperandType.InlineVar || opcode.OperandType == Mono.Cecil.Cil.OperandType.ShortInlineVar))
				{
					int index = Convert.ToInt32(operand);
					bool argument = opcode.Code == Code.Ldarg || opcode.Code == Code.Ldarg_S || opcode.Code == Code.Ldarga || opcode.Code == Code.Ldarga_S || opcode.Code == Code.Starg || opcode.Code == Code.Starg_S;
					if (argument)
					{
						if (_target.HasThis && index == 0) return _target.Body.ThisParameter;
						return _target.Parameters[index - (_target.HasThis ? 1 : 0)];
					}
					return _target.Body.Variables[index];
				}
				if (operand is CecilOperandBox box)
				{
					return box.Value;
				}
				if (operand is Label label)
				{
					return labels.TryGetValue(ReadLabelId(label), out Instruction instruction) ? instruction : throw new InvalidOperationException("Transpiler returned an unknown branch label.");
				}
				if (operand is Label[] labelArray)
				{
					return labelArray.Select(label => labels.TryGetValue(ReadLabelId(label), out Instruction instruction) ? instruction : throw new InvalidOperationException("Transpiler returned an unknown switch label.")).ToArray();
				}
				if (operand is Delegate closure)
					return ResolveClosure(module, closure);
				if (operand is MethodBase method)
				{
					return module.ImportReference(method);
				}
				if (operand is FieldInfo field)
				{
					return module.ImportReference(field);
				}
				if (operand is Type type)
				{
					return module.ImportReference(type);
				}
				return operand;
			}

			private static MethodReference ResolveClosure(ModuleDefinition module, Delegate closure)
			{
				var method = closure.Method;
				Type type = method.DeclaringType;
				if (closure.Target == null || method.IsStatic || type == null || type.IsGenericType ||
					method.IsGenericMethod || module.Mvid != method.Module.ModuleVersionId ||
					!type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false) ||
					type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Length != 0 ||
					!(module.LookupToken(method.MetadataToken) is MethodDefinition implementation))
					throw new NotSupportedException("HarmonyAot cannot reconstruct CallClosure target: " + method);
				var declaringType = implementation.DeclaringType;
				var singletons = declaringType.Fields.Where(f => f.IsStatic && f.IsInitOnly && f.FieldType.FullName == declaringType.FullName).ToArray();
				if (singletons.Length != 1 || !declaringType.IsNested || declaringType.DeclaringType.HasGenericParameters)
					throw new NotSupportedException("HarmonyAot CallClosure requires a unique compiler singleton: " + method);
				var owner = declaringType.DeclaringType;
				var name = "__HarmonyAotClosure_" + method.MetadataToken.ToString("x8");
				var existing = owner.Methods.FirstOrDefault(m => m.Name == name);
				if (existing != null) return existing;
				var bridge = new MethodDefinition(name, Mono.Cecil.MethodAttributes.Assembly | Mono.Cecil.MethodAttributes.Static, implementation.ReturnType);
				foreach (var p in implementation.Parameters)
					bridge.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, p.ParameterType));
				owner.Methods.Add(bridge);
				var il = bridge.Body.GetILProcessor();
				il.Emit(Mono.Cecil.Cil.OpCodes.Ldsfld, singletons[0]);
				foreach (var p in bridge.Parameters) il.Emit(Mono.Cecil.Cil.OpCodes.Ldarg, p);
				il.Emit(Mono.Cecil.Cil.OpCodes.Call, implementation);
				il.Emit(Mono.Cecil.Cil.OpCodes.Ret);
				return bridge;
			}

			private Assembly ResolveAssembly(ModuleDefinition module)
			{
				if (string.Equals(module.Assembly.Name.Name, _targetAssembly.GetName().Name, StringComparison.OrdinalIgnoreCase))
				{
					return _targetAssembly;
				}
				Assembly loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(item => string.Equals(item.GetName().Name, module.Assembly.Name.Name, StringComparison.OrdinalIgnoreCase));
				if (loaded != null)
				{
					return loaded;
				}
				return !string.IsNullOrEmpty(module.FileName) && File.Exists(module.FileName) ? _loadContext.LoadManaged(module.FileName) : null;
			}

			private static FieldInfo FindField(Type type, string name)
			{
				return type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
			}

			private static object ReadField(FieldInfo field, object instance)
			{
				return field.GetValue(instance);
			}

			private static int ReadLabelId(Label label)
			{
				FieldInfo field = typeof(Label).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).FirstOrDefault(item => item.FieldType == typeof(int));
				return field == null ? throw new InvalidOperationException("Unable to inspect System.Reflection.Emit.Label on this build host.") : (int)field.GetValue(label);
			}

		}

		private sealed class CecilOperandBox
		{
			internal readonly object Value;

			internal CecilOperandBox(object value)
			{
				Value = value;
			}
		}

		private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
		{
			internal static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
			public new bool Equals(object first, object second) => ReferenceEquals(first, second);
			public int GetHashCode(object value) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
		}
	}
}
#endif
