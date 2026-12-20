using System;
using System.IO;
using System.Linq;
using TypeAttributes = Mono.Cecil.TypeAttributes;
using MethodAttributes = Mono.Cecil.MethodAttributes;
using FieldAttributes = Mono.Cecil.FieldAttributes;
using System.Runtime.Loader;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HarmonyAot.CodeGen.Smoke
{
	internal static class FieldReferenceChecks
	{
		private const string Target = "HarmonyAot.Fixture.Target.dll";
		private const string Patches = "HarmonyAot.Fixture.Patches.dll";
		private const string Prefix = "HarmonyAot accessor in System.Void Compatibility.FieldBoundary::Probe()";

		internal static void Run()
		{
			CheckShortBranchMappings();
			WithFixture(CheckCrossCoreFields);
			foreach (var signature in new[] {
				("FieldRefAccess", 2, 1), ("FieldRefAccess", 2, 2),
				("StructFieldRefAccess", 2, 1), ("StructFieldRefAccess", 2, 2),
				("StaticFieldRefAccess", 2, 1), ("StaticFieldRefAccess", 1, 1) })
			{
				var item = signature;
				Reject("FieldInfo " + item, "Unsupported accessor overload", (module, method) => {
					var access = Accessor(module, item.Item1, item.Item2, item.Item3, "System.Reflection.FieldInfo");
					EmitCall(method, access, null);
				});
			}
			Reject("dynamic name", "Field name must be an immediately preceding string literal", (m, p) => EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String"), null));
			Reject("dynamic Type", "Type argument must be a literal typeof expression", (m, p) => EmitCall(p, Accessor(m, "FieldRefAccess", 1, 2, "System.String"), "Value"));
			foreach (string literal in new[] { "Value", ":Value", "Compatibility.AdvancedFieldTarget:", "A:B:C" })
				Reject("invalid literal " + literal, "Expected an exact Type:field literal", (m, p) => EmitCall(p, Accessor(m, "FieldRefAccess", 1, 1, "System.String"), literal));
			Reject("missing owner", "Type:field owner must uniquely match", (m, p) => EmitCall(p, Accessor(m, "FieldRefAccess", 1, 1, "System.String"), "Missing.Type:Value"));
			Reject("missing field", "Field 'Compatibility.AdvancedFieldTarget.Absent' not found", (m, p) => EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String"), "Absent"));
			Reject("wrong type", "Field type must exactly match", (m, p) => EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String", value: m.TypeSystem.Int64), "Value"));
			Reject("wrong staticness", "Field staticness or class/struct owner", (m, p) => EmitCall(p, Accessor(m, "StaticFieldRefAccess", 2, 1, "System.String"), "Value"));
			Reject("class as struct", "Field staticness or class/struct owner", (m, p) => EmitCall(p, Accessor(m, "StructFieldRefAccess", 2, 1, "System.String"), "Value"));
			Reject("struct as class", "Field staticness or class/struct owner", (m, p) => EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String", owner: m.GetType("Compatibility.AdvancedFieldStruct")), "Value"));
			Reject("readonly", "Readonly or literal field", (m, p) => { m.GetType("Compatibility.AdvancedFieldTarget").Fields.Single(f => f.Name == "Value").IsInitOnly = true; EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String"), "Value"); });
			Reject("constant", "Readonly or literal field", (m, p) => { var f = m.GetType("Compatibility.AdvancedFieldTarget").Fields.Single(x => x.Name == "StaticValue"); f.IsLiteral = true; f.HasConstant = true; f.Constant = 1; EmitCall(p, Accessor(m, "StaticFieldRefAccess", 2, 1, "System.String"), "StaticValue"); });
			Reject("hidden field wrong type", "Field type must exactly match", (m, p) => { var t = m.GetType("Compatibility.AdvancedFieldHidden"); t.Fields.Single(f => f.Name == "Value").FieldType = m.TypeSystem.Int64; EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String", owner: t), "Value"); });
			Reject("generic owner", "Generic field owner or declaring chain", (m, p) =>
			{
				var owner = new TypeDefinition("Compatibility", "GenericFieldOwner`1", TypeAttributes.Public | TypeAttributes.Class, m.TypeSystem.Object);
				owner.GenericParameters.Add(new GenericParameter("T", owner));
				owner.Fields.Add(new FieldDefinition("Value", FieldAttributes.Public, m.TypeSystem.Int32));
				m.Types.Add(owner);
				EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String", owner: owner), "Value");
			});
			Reject("nonpublic enclosing type", "Field declaring type and enclosing types must be public", (m, p) => { var outer = new TypeDefinition("Compatibility", "HiddenOuter", TypeAttributes.NotPublic | TypeAttributes.Class, m.TypeSystem.Object); var inner = new TypeDefinition("", "Inner", TypeAttributes.NestedPublic | TypeAttributes.Class, m.TypeSystem.Object); inner.Fields.Add(new FieldDefinition("Value", FieldAttributes.Public, m.TypeSystem.Int32)); outer.NestedTypes.Add(inner); m.Types.Add(outer); EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String", owner: inner), "Value"); });
			Reject("branch into arguments", "Branch enters the accessor argument sequence", (m, p) => { var il = p.Body.GetILProcessor(); var call = EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String"), "Value"); il.InsertBefore(call.Previous, il.Create(OpCodes.Br, call)); });
			Reject("exception boundary", "Exception boundary enters the accessor argument sequence", (m, p) => { var il = p.Body.GetILProcessor(); var call = EmitCall(p, Accessor(m, "FieldRefAccess", 2, 1, "System.String"), "Value"); var end = il.Create(OpCodes.Ret); il.Append(end); p.Body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Finally) { TryStart = call.Previous, TryEnd = call, HandlerStart = call, HandlerEnd = end }); });
			RejectExternalType(false, false);
			RejectExternalType(true, false);
			RejectExternalType(false, true);
			AmbiguousOwner(false);
			AmbiguousOwner(true);
			ShortBranch();
		}

		private static void CheckShortBranchMappings()
		{
			var target = Instruction.Create(OpCodes.Nop);
			var shortBranches = typeof(OpCodes).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
				.Where(field => field.FieldType == typeof(OpCode)).Select(field => (OpCode)field.GetValue(null))
				.Where(op => op.OperandType == OperandType.ShortInlineBrTarget).ToArray();
			if (shortBranches.Length != 14) throw new InvalidOperationException("Unexpected Cecil short branch set: " + shortBranches.Length);
			foreach (var op in shortBranches)
			{
				var instruction = Instruction.Create(op, target);
				TranspilerWeaver.ExpandShortBranch(instruction);
				var expanded = instruction.OpCode;
				if (expanded.OperandType != OperandType.InlineBrTarget || expanded.Name != op.Name.Substring(0, op.Name.Length - 2) ||
					!ReferenceEquals(instruction.Operand, target)) throw new InvalidOperationException("Incorrect expansion for " + op.Name);
				TranspilerWeaver.ExpandShortBranch(instruction);
				if (instruction.OpCode != expanded || !ReferenceEquals(instruction.Operand, target))
					throw new InvalidOperationException("Branch expansion was not idempotent for " + op.Name);
			}
			var branch = Instruction.Create(OpCodes.Br, target);
			TranspilerWeaver.ExpandShortBranch(branch);
			TranspilerWeaver.ExpandShortBranch(target);
			if (branch.OpCode != OpCodes.Br || !ReferenceEquals(branch.Operand, target) || target.OpCode != OpCodes.Nop || target.Operand != null)
				throw new InvalidOperationException("Branch expansion altered an instruction that was not a short branch.");
		}

		private static void CheckCrossCoreFields(string directory)
		{
			using var facade = AssemblyDefinition.ReadAssembly(Path.Combine(directory, Patches), new ReaderParameters { InMemory = true });
			var accessor = Accessor(facade.MainModule, "FieldRefAccess", 2, 1, "System.String").ElementMethod;
			var frameworkVersion = new Version(4, 0, 0, 0);
			using var target = ReverseReferenceChecks.CreateCoreAssembly("CoreFieldTarget", "mscorlib", frameworkVersion);
			var targetModule = target.MainModule;
			var owner = new TypeDefinition("CoreFields", "Owner", TypeAttributes.Public | TypeAttributes.Class, targetModule.TypeSystem.Object);
			targetModule.Types.Add(owner);
			var fields = new[] { ("Value", MetadataType.Int32), ("Text", MetadataType.String) };
			foreach (var (name, metadata) in fields)
				owner.Fields.Add(new FieldDefinition(name, FieldAttributes.Private, metadata == MetadataType.Int32 ? targetModule.TypeSystem.Int32 : targetModule.TypeSystem.String));
			target.Write(Path.Combine(directory, "CoreFieldTarget.dll"));
			foreach (int minor in new[] { 0, 1 })
			{
				string assemblyName = "CoreFieldCaller" + minor;
				using var caller = ReverseReferenceChecks.CreateCoreAssembly(assemblyName, "netstandard", new Version(2, minor, 0, 0));
				var module = caller.MainModule;
				var consumer = new TypeDefinition("CoreFields", "Consumer", TypeAttributes.Public | TypeAttributes.Class, module.TypeSystem.Object);
				module.Types.Add(consumer);
				foreach (var (name, metadata) in fields)
				{
					var call = new GenericInstanceMethod(module.ImportReference(accessor));
					call.GenericArguments.Add(module.ImportReference(owner));
					call.GenericArguments.Add(metadata == MetadataType.Int32 ? module.TypeSystem.Int32 : module.TypeSystem.String);
					var method = new MethodDefinition(name, MethodAttributes.Public | MethodAttributes.Static, module.TypeSystem.Void);
					consumer.Methods.Add(method);
					var il = method.Body.GetILProcessor();
					il.Emit(OpCodes.Ldstr, name);
					il.Emit(OpCodes.Call, call);
					il.Emit(OpCodes.Pop);
					il.Emit(OpCodes.Ret);
				}
				caller.Write(Path.Combine(directory, assemblyName + ".dll"));
			}

			var result = new HarmonyAotWeaveResult();
			using var catalog = new HarmonyAotDirectoryWeaver.AssemblyCatalog(directory, new[] { AppContext.BaseDirectory }, null, result);
			owner = catalog.FindUnit("CoreFieldTarget").Assembly.MainModule.GetType("CoreFields.Owner");
			foreach (var (name, metadata) in fields)
				ReverseReferenceChecks.AssertCorePrimitive(owner.Fields.Single(f => f.Name == name).FieldType, metadata, "mscorlib", frameworkVersion);
			var callers = new[] { "CoreFieldCaller0", "CoreFieldCaller1" }.Select(name => catalog.FindUnit(name).Assembly.MainModule.GetType("CoreFields.Consumer")).ToArray();
			for (int minor = 0; minor < callers.Length; minor++)
				foreach (var (name, metadata) in fields)
				{
					var call = (GenericInstanceMethod)callers[minor].Methods.Single(m => m.Name == name).Body.Instructions[1].Operand;
					ReverseReferenceChecks.AssertCorePrimitive(call.GenericArguments[1], metadata, "netstandard", new Version(2, minor, 0, 0));
				}
			AccessorGenerator.Apply(catalog, result);
			if (!result.Success) throw new InvalidOperationException("Cross-core field rewrite failed: " + string.Join(" | ", result.Errors));
			foreach (var (name, metadata) in fields)
			{
				var field = owner.Fields.Single(f => f.Name == name);
				var bridge = owner.Methods.Single(m => m.Body.Instructions.Any(i => i.OpCode == OpCodes.Ldflda && ReferenceEquals(i.Operand, field)));
				if (!(bridge.ReturnType is ByReferenceType byRef) || byRef.ElementType.MetadataType != metadata)
					throw new InvalidOperationException("Unexpected cross-core field bridge signature: " + bridge.FullName);
				foreach (var consumer in callers)
				{
					var address = consumer.Methods.Single(m => m.Name == name).Body.Instructions.Single(i => i.OpCode == OpCodes.Ldftn);
					if (!(address.Operand is MethodReference method) || method.FullName != bridge.FullName || address.Next.OpCode != OpCodes.Newobj)
						throw new InvalidOperationException("Expected the cross-core field delegate to reference " + bridge.FullName);
				}
			}
		}

		private static GenericInstanceMethod Accessor(ModuleDefinition module, string name, int arity, int count, string lastParameter, TypeReference owner = null, TypeReference value = null)
		{
			var type = module.GetType("HarmonyLib.AccessTools");
			var definition = type.Methods.Single(x => x.Name == name && x.GenericParameters.Count == arity && x.Parameters.Count == count && x.Parameters[count - 1].ParameterType.FullName == lastParameter);
			var call = new GenericInstanceMethod(definition);
			if (arity == 2) call.GenericArguments.Add(owner ?? module.GetType("Compatibility.AdvancedFieldTarget"));
			call.GenericArguments.Add(value ?? module.TypeSystem.Int32);
			return call;
		}

		private static Instruction EmitCall(MethodDefinition method, MethodReference accessor, string literal)
		{
			var il = method.Body.GetILProcessor();
			if (literal != null) il.Append(il.Create(OpCodes.Ldstr, literal));
			var call = il.Create(OpCodes.Call, accessor); il.Append(call); il.Append(il.Create(OpCodes.Ret));
			return call;
		}

		private static void Reject(string name, string reason, Action<ModuleDefinition, MethodDefinition> mutation)
		{
			WithFixture(directory => RejectInDirectory(directory, name, reason, mutation));
		}

		private static void RejectInDirectory(string directory, string name, string reason, Action<ModuleDefinition, MethodDefinition> mutation,
			string externalDirectory = null, string patchOnly = null)
		{
			string path = Path.Combine(directory, Patches);
			using (var assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true }))
			{
				var module = assembly.MainModule;
				var type = new TypeDefinition("Compatibility", "FieldBoundary", TypeAttributes.Public | TypeAttributes.Class, module.TypeSystem.Object);
				module.Types.Add(type);
				var method = new MethodDefinition("Probe", MethodAttributes.Public | MethodAttributes.Static, module.TypeSystem.Void);
				type.Methods.Add(method);
				mutation(module, method);
				assembly.Write(path);
			}
			var before = Directory.GetFiles(directory, "*.dll", SearchOption.AllDirectories).ToDictionary(x => x, File.ReadAllBytes);
			var result = Weave(directory, externalDirectory, patchOnly);
			if (result.Success || !result.Errors.Any(e => e.Contains(Prefix) && e.Contains(reason)))
				throw new InvalidOperationException(name + " was not rejected for the expected reason: " + string.Join(" | ", result.Errors));
			foreach (var item in before)
				if (!item.Value.SequenceEqual(File.ReadAllBytes(item.Key))) throw new InvalidOperationException(name + " modified " + item.Key);
		}

		private static HarmonyAotWeaveResult Weave(string directory, string externalDirectory = null, string patchOnly = null) => HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions {
			ManagedDirectory = directory, AdditionalSearchDirectories = externalDirectory == null ? new[] { AppContext.BaseDirectory } : new[] { externalDirectory, AppContext.BaseDirectory },
			PatchAssemblies = patchOnly == null ? null : new[] { patchOnly }, StripPatchMetadata = false,
			ReverseSnapshots = new[] { "fixture:Compatibility.BoundarySnapshot.Call", "fixture:Compatibility.RefBoundarySnapshot.Call" },
			SwitchablePatches = new[] { "fixture:HarmonyAot.Fixture.Patches.OrderingPatch.High", "fixture:HarmonyAot.Fixture.Patches.TranspilerPatch.Transpiler" }
		});

		private static void WithFixture(Action<string> action)
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.FieldChecks", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			try { foreach (string file in new[] { Target, Patches }) File.Copy(Path.Combine(AppContext.BaseDirectory, file), Path.Combine(directory, file)); action(directory); }
			finally { Directory.Delete(directory, true); }
		}
		private static void RejectExternalType(bool patchOnly, bool differentFieldType)
		{
			WithFixture(directory =>
			{
				string external = Path.Combine(directory, "external");
				Directory.CreateDirectory(external);
				string path = Path.Combine(external, "FieldBoundaryExternal.dll");
				using var assembly = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("FieldBoundaryExternal", new Version(1, 0)), "FieldBoundaryExternal", ModuleKind.Dll);
				var module = assembly.MainModule;
				var type = new TypeDefinition("Compatibility", "FieldIdentity", TypeAttributes.Public | TypeAttributes.Class, module.TypeSystem.Object);
				module.Types.Add(type);
				type.Fields.Add(new FieldDefinition("Value", FieldAttributes.Public, module.TypeSystem.Int32));
				assembly.Write(path);
				string reason = differentFieldType ? "Field type must exactly match" : patchOnly ? "input assembly is PatchOnly" : "expected one input module, found 0";
				RejectInDirectory(directory, "external field type: " + reason, reason, (m, probe) =>
				{
					TypeReference imported = m.ImportReference(type);
					if (differentFieldType)
					{
						var duplicate = new TypeDefinition(type.Namespace, type.Name, TypeAttributes.Public | TypeAttributes.Class, m.TypeSystem.Object);
						m.Types.Add(duplicate);
						m.GetType("Compatibility.AdvancedFieldTarget").Fields.Add(new FieldDefinition("Identity", FieldAttributes.Public, duplicate));
						EmitCall(probe, Accessor(m, "FieldRefAccess", 2, 1, "System.String", value: imported), "Identity");
					}
					else EmitCall(probe, Accessor(m, "FieldRefAccess", 2, 1, "System.String", owner: imported), "Value");
				}, external, patchOnly ? path : null);
			});
		}

		private static void AmbiguousOwner(bool typed)
		{
			WithFixture(directory => {
				string path = Path.Combine(directory, Target);
				using (var assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true })) {
					var duplicate = new TypeDefinition("Compatibility", "AdvancedFieldTarget", TypeAttributes.Public | TypeAttributes.Class, assembly.MainModule.TypeSystem.Object);
					duplicate.Fields.Add(new FieldDefinition("Value", FieldAttributes.Public, assembly.MainModule.TypeSystem.Int32)); assembly.MainModule.Types.Add(duplicate); assembly.Write(path);
				}
				// Convert the name-only calls to typeof forms so the same consumer can prove write-through.
				if (typed) using (var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(directory, Patches), new ReaderParameters { InMemory = true }))
				{
					var m = assembly.MainModule;
					var method = m.GetType("Compatibility.AdvancedCases").Methods.Single(x => x.Name == "CheckFieldFixed");
					var il = method.Body.GetILProcessor();
					var getType = (MethodReference)method.Body.Instructions.First(i => i.Operand is MethodReference r && r.Name == "GetTypeFromHandle").Operand;
					foreach (var literal in method.Body.Instructions.Where(i => i.OpCode == OpCodes.Ldstr && i.Operand is string s && s.StartsWith("Compatibility.AdvancedFieldTarget:", StringComparison.Ordinal)).ToArray())
					{
						var call = literal.Next;
						il.InsertBefore(literal, il.Create(OpCodes.Ldtoken, m.GetType("Compatibility.AdvancedFieldTarget")));
						il.InsertBefore(literal, il.Create(OpCodes.Call, getType));
						literal.Operand = ((string)literal.Operand).Split(':')[1];
						call.Operand = Accessor(m, ((MethodReference)call.Operand).Name, 1, 2, "System.String");
					}
					assembly.Write(Path.Combine(directory, Patches));
				}
				var before = Directory.GetFiles(directory, "*.dll").ToDictionary(x => x, File.ReadAllBytes);
				var result = Weave(directory);
				if (!typed) {
					if (result.Success || !result.Errors.Any(e => e.Contains("CheckFieldFixed") && e.Contains("Type:field owner must uniquely match"))) throw new InvalidOperationException("Ambiguous name accepted: " + string.Join(" | ", result.Errors));
					foreach (var item in before) if (!item.Value.SequenceEqual(File.ReadAllBytes(item.Key))) throw new InvalidOperationException("Ambiguous lookup changed inputs");
				}
				else
				{
					if (!result.Success) throw new InvalidOperationException("Typed lookup rejected duplicate name: " + string.Join(" | ", result.Errors));
					InvokeWoven(directory, "Compatibility.AdvancedCases", "CheckFieldFixed", method =>
					{
						if (!Equals(method.Invoke(null, null), "23:24:25:26:27")) throw new InvalidOperationException("Typed lookup did not write to the specified assembly's fields");
					});
				}
			});
		}
		private static void ShortBranch()
		{
			WithFixture(directory => {
				string path = Path.Combine(directory, Patches);
				using (var assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { InMemory = true })) {
					var m = assembly.MainModule; var owner = m.GetType("Compatibility.AdvancedFieldTarget");
					var type = new TypeDefinition("Compatibility", "FieldBranch", TypeAttributes.Public | TypeAttributes.Class, m.TypeSystem.Object); m.Types.Add(type);
					var method = new MethodDefinition("Probe", MethodAttributes.Public | MethodAttributes.Static, m.TypeSystem.Int32); method.Parameters.Add(new ParameterDefinition(m.TypeSystem.Boolean)); type.Methods.Add(method);
					method.Body.InitLocals = true; var local = new VariableDefinition(owner); method.Body.Variables.Add(local);
					var il = method.Body.GetILProcessor(); var load = il.Create(OpCodes.Ldloc, local);
					il.Append(il.Create(OpCodes.Newobj, owner.Methods.Single(x => x.IsConstructor && !x.IsStatic))); il.Append(il.Create(OpCodes.Stloc, local)); il.Append(il.Create(OpCodes.Ldarg_0)); il.Append(il.Create(OpCodes.Brfalse_S, load));
					for (int i = 0; i < 105; i++) il.Append(il.Create(OpCodes.Nop));
					il.Append(il.Create(OpCodes.Ldstr, "Value")); il.Append(il.Create(OpCodes.Call, Accessor(m, "FieldRefAccess", 2, 1, "System.String"))); il.Append(il.Create(OpCodes.Ldloc, local));
					var delegateType = ((GenericInstanceMethod)Accessor(m, "FieldRefAccess", 2, 1, "System.String")).Resolve().ReturnType as GenericInstanceType;
					var closed = new GenericInstanceType(delegateType.ElementType); closed.GenericArguments.Add(owner); closed.GenericArguments.Add(m.TypeSystem.Int32);
					var definition = delegateType.ElementType.Resolve().Methods.Single(x => x.Name == "Invoke");
					var invoke = new MethodReference("Invoke", definition.ReturnType, closed) { HasThis = true }; invoke.Parameters.Add(new ParameterDefinition(definition.Parameters[0].ParameterType));
					il.Append(il.Create(OpCodes.Callvirt, invoke)); il.Append(il.Create(OpCodes.Ldc_I4_S, (sbyte)37)); il.Append(il.Create(OpCodes.Stind_I4)); il.Append(load); il.Append(il.Create(OpCodes.Callvirt, owner.Methods.Single(x => x.Name == "Read"))); il.Append(il.Create(OpCodes.Ret)); assembly.Write(path);
				}
				var result = Weave(directory); if (!result.Success) throw new InvalidOperationException("Short branch weave failed: " + string.Join(" | ", result.Errors));
				InvokeWoven(directory, "Compatibility.FieldBranch", "Probe", method =>
				{
					if ((int)method.Invoke(null, new object[] { false }) != 0 || (int)method.Invoke(null, new object[] { true }) != 37)
						throw new InvalidOperationException("Short branch execution returned wrong field values");
				});
			});
		}

		private static void InvokeWoven(string directory, string type, string name, Action<System.Reflection.MethodInfo> invoke)
		{
			var context = new AssemblyLoadContext("field-check-" + Guid.NewGuid().ToString("N"), true);
			try
			{
				context.Resolving += (c, n) =>
				{
					string path = Path.Combine(directory, n.Name + ".dll");
					if (!File.Exists(path)) return null;
					using var stream = File.OpenRead(path);
					return c.LoadFromStream(stream);
				};
				using var input = File.OpenRead(Path.Combine(directory, Patches));
				var assembly = context.LoadFromStream(input);
				invoke(assembly.GetType(type, true).GetMethod(name));
			}
			finally { context.Unload(); }
		}
	}
}
