using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HarmonyAot.CodeGen.Smoke
{
	internal static class ReverseReferenceChecks
	{
		internal static void Run()
		{
			CheckDistinctCoreLibraries();
			Check("value return", (target, stub, other) => stub.ReturnType = stub.Module.TypeSystem.Int32, "return type does not match");
			Check("different element", (target, stub, other) => stub.ReturnType = new ByReferenceType(stub.Module.TypeSystem.Int64), "return type does not match");
			Check("different assembly", (target, stub, other) =>
			{
				var first = NewType(target.Module, "Shared", "Element");
				var second = NewType(other.MainModule, "Shared", "Element");
				target.ReturnType = new ByReferenceType(first);
				stub.ReturnType = new ByReferenceType(second);
			}, "return type does not match");
			Check("outer modifier", (target, stub, other) => target.ReturnType = new RequiredModifierType(target.Module.TypeSystem.Object, target.ReturnType), "unsupported return signature");
			Check("inner modifier", (target, stub, other) => target.ReturnType = new ByReferenceType(new OptionalModifierType(target.Module.TypeSystem.Object, target.Module.TypeSystem.Int32)), "unsupported reference element");
			Check("readonly return", (target, stub, other) => target.MethodReturnType.Attributes |= ParameterAttributes.In, "readonly or in/out return");
			Check("pointer return", (target, stub, other) => target.ReturnType = new PointerType(target.Module.TypeSystem.Int32), "modified or pointer return");
			Check("readonly stub", (target, stub, other) => stub.MethodReturnType.Attributes |= ParameterAttributes.In, "readonly or in/out return");
			Check("reference to pointer", (target, stub, other) => target.ReturnType = new ByReferenceType(new PointerType(target.Module.TypeSystem.Int32)), "unsupported reference element");
			Check("generic stub", (target, stub, other) => stub.GenericParameters.Add(new GenericParameter("T", stub)), "stub must be a non-generic static method");
			Check("generic target", (target, stub, other) => target.GenericParameters.Add(new GenericParameter("T", target)), "generic targets are not supported");
			Check("generic declaring type", (target, stub, other) => target.DeclaringType.GenericParameters.Add(new GenericParameter("T", target.DeclaringType)), "generic targets are not supported");
			Check("missing body", (target, stub, other) => { target.Body = null; target.Attributes |= MethodAttributes.Abstract | MethodAttributes.Virtual; }, "does not contain managed IL");
			Check("instance receiver", (target, stub, other) =>
			{
				target.IsStatic = false;
				stub.Parameters.Add(new ParameterDefinition(stub.Module.TypeSystem.Object));
			}, "instance stubs must receive the target instance");
			Check("ref versus out", (target, stub, other) =>
			{
				target.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.None, new ByReferenceType(target.Module.TypeSystem.Int32)));
				stub.Parameters.Add(new ParameterDefinition("value", ParameterAttributes.Out, new ByReferenceType(stub.Module.TypeSystem.Int32)));
			}, "parameter 0 does not match target including ref/out variation");
			CheckFullWeave();
		}

		internal static AssemblyDefinition CreateCoreAssembly(string name, string coreName, Version version)
		{
			var assembly = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition(name, new Version(1, 0)), name, ModuleKind.Dll);
			var core = (AssemblyNameReference)assembly.MainModule.TypeSystem.CoreLibrary;
			core.Name = coreName;
			core.Version = version;
			core.PublicKeyToken = Convert.FromHexString(coreName == "mscorlib" ? "b77a5c561934e089" : "cc7b13ffcd2ddd51");
			return assembly;
		}

		internal static void AssertCorePrimitive(TypeReference type, MetadataType metadata, string coreName, Version version)
		{
			string token = coreName == "mscorlib" ? "b77a5c561934e089" : "cc7b13ffcd2ddd51";
			string identity = $"{coreName}, Version={version}, Culture=neutral, PublicKeyToken={token}";
			if (type.MetadataType != metadata || !(type.Scope is AssemblyNameReference scope) ||
				scope.FullName != identity || ((AssemblyNameReference)type.Module.TypeSystem.CoreLibrary).FullName != identity)
				throw new InvalidOperationException($"Expected {metadata} from {identity}; found {type.MetadataType} in {type.Scope} (core: {type.Module.TypeSystem.CoreLibrary}).");
		}

		private static void CheckDistinctCoreLibraries()
		{
			var frameworkVersion = new Version(4, 0, 0, 0);
			var standard20 = new Version(2, 0, 0, 0);
			var standard21 = new Version(2, 1, 0, 0);
			using var framework = CreateCoreAssembly("ReverseFramework", "mscorlib", frameworkVersion);
			using var standard = CreateCoreAssembly("ReverseStandard20", "netstandard", standard20);
			using var modern = CreateCoreAssembly("ReverseStandard21", "netstandard", standard21);
			var first = framework.MainModule.TypeSystem;
			var second = standard.MainModule.TypeSystem;
			var third = modern.MainModule.TypeSystem;
			AssertCorePrimitive(first.Int32, MetadataType.Int32, "mscorlib", frameworkVersion);
			AssertCorePrimitive(first.String, MetadataType.String, "mscorlib", frameworkVersion);
			AssertCorePrimitive(second.Int32, MetadataType.Int32, "netstandard", standard20);
			AssertCorePrimitive(second.String, MetadataType.String, "netstandard", standard20);
			AssertCorePrimitive(third.Int32, MetadataType.Int32, "netstandard", standard21);
			AssertCorePrimitive(third.String, MetadataType.String, "netstandard", standard21);
			foreach (var (a, b) in new[] { (first, second), (first, third), (second, third) })
			{
				if (ReferenceEquals(a.CoreLibrary, b.CoreLibrary)) throw new InvalidOperationException("Core test references must be independent.");
				foreach (var (left, right) in new[] { (a.Int32, b.Int32), (a.String, b.String) })
				{
					ExpectIdentity(left, right, true);
					ExpectIdentity(new ByReferenceType(left), new ByReferenceType(right), true);
				}
			}
			ExpectIdentity(first.Int32, second.Int64, false);
			ExpectIdentity(first.Int32, second.String, false);
			ExpectIdentity(new ByReferenceType(first.Int32), second.Int32, false);
			using var invalid = CreateCoreAssembly("ReverseInvalidCore", "mscorlib", frameworkVersion);
			var foreignInt = invalid.MainModule.TypeSystem.Int32;
			foreignInt.Scope = new AssemblyNameReference("Unrelated", new Version(1, 0));
			if (foreignInt.FullName != first.Int32.FullName || foreignInt.MetadataType != MetadataType.Int32 ||
				ReferenceEquals(foreignInt.Scope, invalid.MainModule.TypeSystem.CoreLibrary))
				throw new InvalidOperationException("Expected a primitive with an unrelated scope.");
			ExpectIdentity(first.Int32, foreignInt, false);

			foreach (var (original, stub) in new[] { (first.Int32, second.Int32), (first.String, second.String), (first.Int32, third.Int32), (first.String, third.String) })
				CheckCrossCoreReverse(original, stub);
		}

		private static void ExpectIdentity(TypeReference first, TypeReference second, bool expected)
		{
			if (HarmonyAotDirectoryWeaver.StrictSameType(first, second) != expected || HarmonyAotDirectoryWeaver.StrictSameType(second, first) != expected)
				throw new InvalidOperationException($"Expected identity {expected}: {first} in {first.Module.TypeSystem.CoreLibrary}, {second} in {second.Module.TypeSystem.CoreLibrary}.");
		}

		private static void CheckCrossCoreReverse(TypeReference originalElement, TypeReference stubElement)
		{
			var owner = NewType(originalElement.Module, "CrossCore", "Target" + stubElement.Module.Assembly.Name.Name + originalElement.Name);
			var caller = NewType(stubElement.Module, "CrossCore", "Caller" + stubElement.Name);
			owner.IsPublic = caller.IsPublic = true;
			var field = new FieldDefinition("Value", FieldAttributes.Private | FieldAttributes.Static, originalElement);
			owner.Fields.Add(field);
			var target = new MethodDefinition("Target", MethodAttributes.Public | MethodAttributes.Static, new ByReferenceType(originalElement));
			var stub = new MethodDefinition("Stub", MethodAttributes.Public | MethodAttributes.Static, new ByReferenceType(stubElement));
			owner.Methods.Add(target);
			caller.Methods.Add(stub);
			target.Body.Instructions.Add(Instruction.Create(OpCodes.Ldsflda, field));
			target.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
			stub.Body.Instructions.Add(Instruction.Create(OpCodes.Ldnull));
			stub.Body.Instructions.Add(Instruction.Create(OpCodes.Throw));
			var unit = new HarmonyAotDirectoryWeaver.AssemblyUnit { Assembly = target.Module.Assembly };
			if (!ReversePatchWeaver.Apply(target, stub, "cross-core", false, string.Empty, _ => { }, unit) || !unit.Changed)
				throw new InvalidOperationException("Cross-core reverse patch was not applied: " + stub.FullName);
			var bridge = owner.Methods.Single(m => m.Name.StartsWith("__HarmonyAotReverseBridge_", StringComparison.Ordinal));
			var instructions = stub.Body.Instructions;
			if (instructions.Count != 2 || instructions[0].OpCode != OpCodes.Call ||
				!(instructions[0].Operand is MethodReference call) || call.FullName != bridge.FullName || instructions[1].OpCode != OpCodes.Ret ||
				!HarmonyAotDirectoryWeaver.StrictSameType(bridge.ReturnType, stub.ReturnType))
				throw new InvalidOperationException("Cross-core reverse patch did not emit the expected reference bridge: " + stub.FullName);
		}

		private static TypeDefinition NewType(ModuleDefinition module, string ns, string name)
		{
			var type = new TypeDefinition(ns, name, TypeAttributes.NotPublic | TypeAttributes.Class, module.TypeSystem.Object);
			module.Types.Add(type);
			return type;
		}

		private static void Check(string label, Action<MethodDefinition, MethodDefinition, AssemblyDefinition> mutate, string expected)
		{
			using var assembly = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("ReverseNegative", new Version(1, 0)), "ReverseNegative", ModuleKind.Dll);
			using var other = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("ReverseOther", new Version(1, 0)), "ReverseOther", ModuleKind.Dll);
			var type = NewType(assembly.MainModule, "Negative", "Target");
			var target = new MethodDefinition("Target", MethodAttributes.Public | MethodAttributes.Static, new ByReferenceType(assembly.MainModule.TypeSystem.Int32));
			var stub = new MethodDefinition("Stub", MethodAttributes.Public | MethodAttributes.Static, new ByReferenceType(assembly.MainModule.TypeSystem.Int32));
			type.Methods.Add(target);
			type.Methods.Add(stub);
			target.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
			stub.Body.Instructions.Add(Instruction.Create(OpCodes.Ret));
			mutate(target, stub, other);
			var attributes = type.Attributes;
			int methodCount = type.Methods.Count;
			int stubInstructions = stub.Body.Instructions.Count;
			var unit = new HarmonyAotDirectoryWeaver.AssemblyUnit { Assembly = assembly };
			try
			{
				ReversePatchWeaver.Apply(target, stub, "negative", false, "", _ => throw new InvalidOperationException("unexpected transform"), unit);
				throw new InvalidOperationException("Reverse reference case unexpectedly succeeded: " + label);
			}
			catch (InvalidOperationException error)
			{
				if (!error.Message.Contains(expected))
					throw new InvalidOperationException("Reverse reference case " + label + " expected '" + expected + "', got: " + error.Message, error);
			}
			if (type.Attributes != attributes || type.Methods.Count != methodCount || stub.Body.Instructions.Count != stubInstructions || unit.Changed)
				throw new InvalidOperationException("Reverse reference case mutated input: " + label);
		}

		private static void CheckFullWeave()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.ReverseNegative", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			try
			{
				string[] names = { "HarmonyAot.Fixture.Target.dll", "HarmonyAot.Fixture.Patches.dll" };
				foreach (string name in names) File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(directory, name));
				string patchPath = Path.Combine(directory, names[1]);
				using (var assembly = AssemblyDefinition.ReadAssembly(patchPath, new ReaderParameters { InMemory = true }))
				{
					MethodDefinition stub = assembly.MainModule.GetType("Compatibility.RefOriginal").Methods.Single(method => method.Name == "Call");
					stub.ReturnType = new ByReferenceType(assembly.MainModule.TypeSystem.Int64);
					assembly.Write(patchPath);
				}
				byte[][] before = names.Select(name => File.ReadAllBytes(Path.Combine(directory, name))).ToArray();
				HarmonyAotWeaveResult result = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false,
					ReverseSnapshots = new[] { "fixture:Compatibility.BoundarySnapshot.Call", "fixture:Compatibility.RefBoundarySnapshot.Call" }
				});
				if (result.Success || !result.Errors.Any(error => error.Contains("Compatibility.RefOriginal::Call") && error.Contains("return type does not match target")))
					throw new InvalidOperationException("Full weave did not report the reverse return mismatch: " + string.Join("\n", result.Errors));
				for (int i = 0; i < names.Length; i++)
					if (!before[i].SequenceEqual(File.ReadAllBytes(Path.Combine(directory, names[i]))))
						throw new InvalidOperationException("Failed reverse weave changed " + names[i]);
			}
			finally { Directory.Delete(directory, true); }
		}
	}
}
