using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using Mono.Cecil;

namespace HarmonyAot.CodeGen.Smoke
{
	internal static class Program
	{
		private static readonly string[] SwitchablePatches =
		{
			"fixture:HarmonyAot.Fixture.Patches.OrderingPatch.High",
			"fixture:HarmonyAot.Fixture.Patches.TranspilerPatch.Transpiler"
		};
		private static readonly string[] ReverseSnapshots =
		{
			"fixture:Compatibility.BoundarySnapshot.Call",
			"fixture:Compatibility.RefBoundarySnapshot.Call"
		};

		private static int Main()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.CodeGen.Smoke", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			try
			{
				CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
				CopyFixture(directory, "HarmonyAot.Fixture.Patches.dll");

				HarmonyAotWeaveResult result = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false,
					ReverseSnapshots = ReverseSnapshots,
					SwitchablePatches = SwitchablePatches
				});
				if (!result.Success)
				{
					throw new InvalidOperationException("Weave failed:\n" + string.Join("\n", result.Errors));
				}

				AssertPatchOrdering();
				AssertReflectionMethodMapping();
				ReverseReferenceChecks.Run();
				FieldReferenceChecks.Run();
				AssertRuntimeRegistrationIsRejected();
				AssertInvalidBindingIsRejected();
				AssertCategoriesAndLifecycle();
				AssertInvalidFinalizerIsRejected();
				AssertForbiddenBuildTimeCodeIsRejected();
				AssertMetadataStrippingIsSafe();
				AssertCommitRollsBack();
				AssertEqual(100, result.Entries.Count(entry => entry.Status == "applied"), "applied patch entries");
				foreach (string patch in new[] { "RefOriginal.Call", "TextOriginal.Call", "RefBoundaryEarly.Transpiler", "RefBoundaryOriginal.Call", "RefBoundarySnapshot.Call", "RefBoundaryLate.Transpiler" })
					AssertEqual(1, result.Entries.Count(entry => entry.Status == "applied" && entry.PatchId == "fixture:Compatibility." + patch), patch + " applied entries");
				AssertEqual(2, result.Entries.Count(entry => entry.Status == "skipped"), "skipped entries");
				AssertEqual(1, result.Entries.Single(entry => entry.Kind == "ReplaceCall").MatchCount, "ReplaceCall match count");
				AssertEqual(1, result.Entries.Single(entry => entry.Kind == "ReplaceFieldStore").MatchCount, "ReplaceFieldStore match count");
				var firstBytes = SnapshotAssemblies(directory);
				HarmonyAotWeaveResult secondPass = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false,
					ReverseSnapshots = ReverseSnapshots,
					SwitchablePatches = SwitchablePatches
				});
				if (!secondPass.Success || secondPass.Entries.Any(entry => entry.Status == "applied"))
				{
					throw new InvalidOperationException("Second weave pass was not idempotent:\n" + string.Join("\n", secondPass.Errors));
				}
				AssertAssembliesUnchanged(firstBytes);
				HarmonyAotWeaveResult changedConfig = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false,
					ReverseSnapshots = ReverseSnapshots,
					SwitchablePatches = Array.Empty<string>()
				});
				AssertTrue(!changedConfig.Success, "changed switch configuration requires clean input");
				AssertFieldBridges(directory);


				using (FixtureLoadContext context = new FixtureLoadContext(directory))
				{
					Assembly targetAssembly = context.LoadFromAssemblyPath(Path.Combine(directory, "HarmonyAot.Fixture.Target.dll"));
					Type counterType = targetAssembly.GetType("HarmonyAot.Fixture.Counter", true);
					Type allTargetType = targetAssembly.GetType("HarmonyAot.Fixture.AllTarget", true);
					Type constructorTargetType = targetAssembly.GetType("HarmonyAot.Fixture.ConstructorTarget", true);
					Type valueCounterType = targetAssembly.GetType("HarmonyAot.Fixture.ValueCounter", true);
					object counter = Activator.CreateInstance(counterType, new object[] { 2 });
					AssertEqual(2, GetProperty(counterType, counter, "ConstructedValue"), "constructor original body");
					AssertTrue(GetBooleanProperty(counterType, counter, "DummyTouchPanel"), "getter Prefix skip and result");
					AssertEqual(20, Invoke(counterType, counter, "Add", 4), "Prefix argument/field and Postfix result");
					AssertEqual(35, Invoke(counterType, counter, "Skip", 3), "bool Prefix skip and pass-through Postfix");
					AssertEqual(10, Invoke(counterType, counter, "SumArgs", 1, 2), "__args write-back");
					AssertEqual(6, Invoke(counterType, null, "NamedArgs", 2, 3), "indexed HarmonyArgument alias");
					AssertEqual(105, Invoke(counterType, null, "InvokeOriginalCall", 5), "ReplaceCall");
					counterType.GetMethod("StoreValue", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { 5 });
					AssertEqual(12, (int)counterType.GetField("StoredValue").GetValue(null), "ReplaceFieldStore");
					try
					{
						counterType.GetMethod("Throwing", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
						throw new InvalidOperationException("Throwing fixture did not throw.");
					}
					catch (TargetInvocationException exception) when (exception.InnerException is InvalidOperationException)
					{
					}
					AssertEqual(0, (int)counterType.GetField("PostfixCount").GetValue(null), "Postfix after original exception");
					AssertEqual(22, Invoke(counterType, null, "Ordered", 1), "Postfix priority order");
					AssertEqual(36, Invoke(counterType, null, "BeforeAfterOrdered", 1), "Postfix HarmonyBefore/HarmonyAfter order");
					AssertEqual(15, Invoke(counterType, null, "Transpiled", 5), "Transpiler rewrite");
					AssertEqual(7, Invoke(counterType, null, "MatcherTarget"), "CodeMatcher transpiler rewrite");
					AssertEqual(9, Invoke(counterType, null, "StateValue", 5), "__state Prefix/Postfix");
					AssertEqual(0, Invoke(counterType, null, "ThrowForFinalizer"), "Finalizer exception suppression");
					object allTarget = Activator.CreateInstance(allTargetType);
					AssertEqual(1, (int)allTargetType.GetField("Hits").GetValue(allTarget), "HarmonyPatchAll constructor");
					AssertEqual(1, (int)allTargetType.GetMethod("Value").Invoke(allTarget, null), "HarmonyPatchAll method result");
					AssertEqual(2, (int)allTargetType.GetField("Hits").GetValue(allTarget), "HarmonyPatchAll method");
					AssertEqual(11, Invoke(counterType, null, "DynamicTarget", 5), "TargetMethod discovery");
					AssertEqual(6, Invoke(counterType, null, "Conditional", 5), "Transpiler branch preservation positive");
					AssertEqual(-2, Invoke(counterType, null, "Conditional", -1), "Transpiler branch preservation negative");
					AssertEqual(9, Invoke(counterType, null, "ArgsAndRef", 5), "__args and ref parameter ordering");
					AssertEqual(7, Invoke(counterType, null, "ObjectResult"), "boxed value __result");
					AssertEqual("value", InvokeObject(counterType, null, "ReferenceResult"), "reference __result");
					AssertEqual(0, Invoke(counterType, null, "ThrowWithRefFinalizer"), "ref finalizer exception suppression");
					AssertEqual(10, Invoke(counterType, null, "AliasArgs", 2, 3), "HarmonyArgument aliases");
					AssertEqual(42, Invoke(counterType, null, "GeneratedLabelTarget"), "Transpiler generated Label");
					AssertEqual(2, Invoke(counterType, null, "ExceptionBlockTarget", 1), "Transpiler exception block positive");
					AssertEqual(99, Invoke(counterType, null, "ExceptionBlockTarget", -1), "Transpiler exception block catch");
					AssertEqual(11, Invoke(counterType, null, "NestedExceptionTarget", -1), "Transpiler nested first catch");
					AssertEqual(22, Invoke(counterType, null, "NestedExceptionTarget", -2), "Transpiler nested second catch");
					AssertEqual(3, Invoke(counterType, null, "NestedExceptionTarget", 3), "Transpiler nested normal path");
					AssertEqual(3, (int)counterType.GetField("FinallyCount").GetValue(null), "Transpiler nested finally");
					object valueCounter = Activator.CreateInstance(valueCounterType);
					valueCounterType.GetField("Value").SetValue(valueCounter, 9);
					AssertEqual(10, (int)valueCounterType.GetMethod("Get").Invoke(valueCounter, null), "value-type __instance");
					object constructorTarget = Activator.CreateInstance(constructorTargetType);
					AssertEqual(21, GetProperty(constructorTargetType, constructorTarget, "Value"), "constructor field initialization before Prefix");
					Assembly patchAssembly = context.LoadFromAssemblyPath(Path.Combine(directory, "HarmonyAot.Fixture.Patches.dll"));
					patchAssembly.GetType("Compatibility.Cases", true).GetMethod("Run").Invoke(null, null);
					Type casesType = patchAssembly.GetType("Compatibility.Cases", true);
					AssertFieldConsumers(patchAssembly);
					AssertRefConsumers(casesType);
					AssertEqual(18, Invoke(casesType, null, "Source", 5), "reverse source normal postfix");
					AssertEqual(13, Invoke(casesType, null, "SnapshotSource"), "normal call includes late transpiler and postfix");
					AssertEqual(1, Invoke(patchAssembly.GetType("Compatibility.BoundaryOriginal", true), null, "Call"), "original excludes transpilers");
					AssertEqual(2, Invoke(patchAssembly.GetType("Compatibility.BoundarySnapshot", true), null, "Call"), "snapshot excludes later transpiler and postfix");
					AssertEqual(9, Invoke(patchAssembly.GetType("Compatibility.ReverseLocal", true), null, "Call", 5), "reverse local transpiler");
					AssertEqual(91, Invoke(patchAssembly.GetType("Compatibility.ManyArgumentsReverse", true), null, "Call", 1, 2, 3, 4, 5, 6), "reverse arguments beyond fourth slot");
					Type reverseValueType = patchAssembly.GetType("Compatibility.ReverseValueTarget", true);
					object reverseValue = Activator.CreateInstance(reverseValueType);
					reverseValueType.GetField("Value").SetValue(reverseValue, 3);
					object[] reverseArguments = { reverseValue, 4 };
					MethodInfo reverseValueCall = patchAssembly.GetType("Compatibility.ReverseValuePatch", true).GetMethod("Call");
					AssertEqual(7, (int)reverseValueCall.Invoke(null, reverseArguments), "reverse struct return");
					AssertEqual(7, (int)reverseValueType.GetField("Value").GetValue(reverseArguments[0]), "reverse struct instance writeback");
					Type reverseType = patchAssembly.GetType("HarmonyAot.Fixture.Patches.ReversePatch", true);
					AssertEqual(8, (int)reverseType.GetMethod("Call", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { 5 }), "ReversePatch body copy");
					Type snapshotReverseType = patchAssembly.GetType("HarmonyAot.Fixture.Patches.SnapshotReversePatch", true);
					AssertEqual(8, (int)snapshotReverseType.GetMethod("Call", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { 5 }), "ReversePatch frozen snapshot");
					Type privateReverseType = patchAssembly.GetType("HarmonyAot.Fixture.Patches.PrivateReversePatch", true);
					AssertEqual(55, (int)privateReverseType.GetMethod("Call", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { 3 }), "ReversePatch private target members");
					AssertEqual(4, InvokeOverload(counterType, typeof(int), 3), "int overload patch");
					AssertRegistrySwitches(targetAssembly, patchAssembly);
					AssertEqual(5, InvokeOverload(counterType, typeof(string), "abc"), "string overload patch");
				}

				Console.WriteLine("HarmonyAot.CodeGen smoke passed: Prefix/Postfix, constructor, __args, ReplaceCall and ReplaceFieldStore");
				return 0;
			}
			catch (Exception exception)
			{
				Console.Error.WriteLine(exception);
				return 1;
			}
			finally
			{
				try
				{
					Directory.Delete(directory, true);
				}
				catch
				{
				}
			}
		}

		private static void AssertPatchOrdering()
		{
			HarmonyAotDirectoryWeaver.PatchMethod first = CreateOrderedPatch("z-first", 400, 0);
			HarmonyAotDirectoryWeaver.PatchMethod second = CreateOrderedPatch("a-second", 400, 1);
			HarmonyAotWeaveResult stableResult = new HarmonyAotWeaveResult();
			var stable = HarmonyAotDirectoryWeaver.OrderPatches(new[] { second, first }, stableResult);
			AssertTrue(stable.SequenceEqual(new[] { first, second }) && stableResult.Success && stableResult.Warnings.Count == 0, "equal-priority registration order");

			HarmonyAotDirectoryWeaver.PatchMethod high = CreateOrderedPatch("high", 800, 0);
			HarmonyAotDirectoryWeaver.PatchMethod low = CreateOrderedPatch("low", 100, 1);
			low.Before.Add(high.OwnerId);
			HarmonyAotWeaveResult dependencyResult = new HarmonyAotWeaveResult();
			var dependent = HarmonyAotDirectoryWeaver.OrderPatches(new[] { high, low }, dependencyResult);
			AssertTrue(dependent.SequenceEqual(new[] { low, high }) && dependencyResult.Success && dependencyResult.Warnings.Count == 0, "dependency overrides priority");

			HarmonyAotDirectoryWeaver.PatchMethod cycleFirst = CreateOrderedPatch("cycle-first", 400, 0);
			HarmonyAotDirectoryWeaver.PatchMethod cycleSecond = CreateOrderedPatch("cycle-second", 400, 1);
			cycleFirst.Before.Add(cycleSecond.OwnerId);
			cycleSecond.Before.Add(cycleFirst.OwnerId);
			HarmonyAotWeaveResult cycleResult = new HarmonyAotWeaveResult();
			var cycle = HarmonyAotDirectoryWeaver.OrderPatches(new[] { cycleFirst, cycleSecond }, cycleResult);
			AssertTrue(cycle.Count == 2 && cycle.Contains(cycleFirst) && cycle.Contains(cycleSecond) && cycleResult.Success && cycleResult.Warnings.Count > 0, "ordering cycle resolves with warning");
		}

		private static HarmonyAotDirectoryWeaver.PatchMethod CreateOrderedPatch(string id, int priority, int registrationIndex)
		{
			return new HarmonyAotDirectoryWeaver.PatchMethod
			{
				OwnerId = id,
				PatchId = id,
				Priority = priority,
				RegistrationIndex = registrationIndex,
				Before = new HashSet<string>(StringComparer.Ordinal),
				After = new HashSet<string>(StringComparer.Ordinal)
			};
		}

		private static void AssertReflectionMethodMapping()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.CodeGen.Mapping", Guid.NewGuid().ToString("N"));
			string realDirectory = Path.Combine(directory, "real");
			Directory.CreateDirectory(realDirectory);
			try
			{
				using (AssemblyDefinition duplicate = AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition("MappingDuplicate", new Version(1, 0)), "MappingDuplicate", ModuleKind.Dll))
				{
					ModuleDefinition module = duplicate.MainModule;
					TypeDefinition type = new TypeDefinition(typeof(MappingTarget).Namespace, nameof(MappingTarget), Mono.Cecil.TypeAttributes.Public | Mono.Cecil.TypeAttributes.Class, module.TypeSystem.Object);
					module.Types.Add(type);
					MethodDefinition method = new MethodDefinition(nameof(MappingTarget.Resolve), Mono.Cecil.MethodAttributes.Public | Mono.Cecil.MethodAttributes.Static, module.TypeSystem.Void);
					method.Parameters.Add(new ParameterDefinition(module.ImportReference(typeof(int[,]).MakeByRefType())));
					method.Body.Instructions.Add(Mono.Cecil.Cil.Instruction.Create(Mono.Cecil.Cil.OpCodes.Ret));
					type.Methods.Add(method);
					duplicate.Write(Path.Combine(directory, "MappingDuplicate.dll"));
				}
				string realPath = Path.Combine(realDirectory, Path.GetFileName(typeof(MappingTarget).Assembly.Location));
				File.Copy(typeof(MappingTarget).Assembly.Location, realPath);
				HarmonyAotWeaveResult result = new HarmonyAotWeaveResult();
				using (var catalog = new HarmonyAotDirectoryWeaver.AssemblyCatalog(directory, Array.Empty<string>(), new[] { realPath }, result))
				{
					MethodInfo reflectionMethod = typeof(MappingTarget).GetMethod(nameof(MappingTarget.Resolve), new[] { typeof(int[,]).MakeByRefType() });
					MethodDefinition mapped = HarmonyAotDirectoryWeaver.MapReflectionMethod(catalog, reflectionMethod);
					AssertTrue(mapped != null && mapped.Module.Assembly.Name.Name == typeof(MappingTarget).Assembly.GetName().Name && mapped.MetadataToken.ToInt32() == reflectionMethod.MetadataToken, "reflection method assembly and multidimensional ref signature");
					using (AssemblyDefinition independentlyLoaded = AssemblyDefinition.ReadAssembly(Path.Combine(directory, "MappingDuplicate.dll")))
					using (AssemblyDefinition independentlyLoadedPatch = AssemblyDefinition.ReadAssembly(realPath))
					{
						TypeDefinition physical = independentlyLoaded.MainModule.GetType(typeof(MappingTarget).FullName);
						TypeDefinition patchType = independentlyLoadedPatch.MainModule.GetType(typeof(MappingTarget).FullName);
						TypeDefinition writable = catalog.MapWritableType(physical, out var owner);
						AssertTrue(owner != null && !owner.PatchOnly && !ReferenceEquals(physical, writable), "independently loaded type maps to writable input");
						AssertTrue(HarmonyAotDirectoryWeaver.StrictSameType(physical, writable), "physical definition identity");
						AssertTrue(!HarmonyAotDirectoryWeaver.StrictSameType(physical, patchType), "same name in different assemblies differs");
						bool rejected = false;
						try { catalog.MapWritableType(patchType, out _); }
						catch (InvalidOperationException error) { rejected = error.Message.Contains("PatchOnly"); }
						AssertTrue(rejected, "patch-only type is not writable");
						TypeReference integer = writable.Module.TypeSystem.Int32;
						AssertTrue(HarmonyAotDirectoryWeaver.StrictSameType(new ByReferenceType(new ArrayType(integer, 2)), new ByReferenceType(new ArrayType(integer, 2))), "compound equal identity");
						AssertTrue(!HarmonyAotDirectoryWeaver.StrictSameType(new ArrayType(integer, 2), new ArrayType(integer, 3)), "array ranks differ");
						AssertTrue(!HarmonyAotDirectoryWeaver.StrictSameType(new RequiredModifierType(writable, integer), new OptionalModifierType(writable, integer)), "modifier kinds differ");
						AssertTrue(HarmonyAotDirectoryWeaver.StrictSameType(new RequiredModifierType(physical, integer), new RequiredModifierType(writable, integer)), "modifier type identity");
						var fresh = new TypeDefinition("Test", "Fresh", Mono.Cecil.TypeAttributes.Public);
						var otherFresh = new TypeDefinition("Test", "Fresh", Mono.Cecil.TypeAttributes.Public);
						AssertTrue(HarmonyAotDirectoryWeaver.StrictSameType(fresh, fresh) && !HarmonyAotDirectoryWeaver.StrictSameType(fresh, otherFresh), "unassigned definition identity");
					}
					AssertTrue(result.Success, "reflection mapping catalog");
				}
			}
			finally
			{
				Directory.Delete(directory, true);
			}
		}

		private static void AssertCommitRollsBack()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.CodeGen.Commit", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			try
			{
				const string first = "HarmonyAot.Fixture.Patches.dll";
				const string second = "HarmonyAot.Fixture.Target.dll";
				CopyFixture(directory, first);
				CopyFixture(directory, second);
				string firstPath = Path.Combine(directory, first);
				byte[] original = File.ReadAllBytes(firstPath);
				var result = new HarmonyAotWeaveResult();
				using var catalog = new HarmonyAotDirectoryWeaver.AssemblyCatalog(directory, Array.Empty<string>(), null, result);
				foreach (var unit in catalog.Units)
				{
					unit.Assembly.MainModule.Resources.Add(new EmbeddedResource("rollback-test", Mono.Cecil.ManifestResourceAttributes.Private, new byte[] { 1 }));
					unit.Changed = true;
				}
				File.Delete(Path.Combine(directory, second));
				catalog.Commit(result);
				AssertTrue(!result.Success, "missing destination fails commit");
				AssertTrue(File.ReadAllBytes(firstPath).SequenceEqual(original), "failed commit restores the first assembly byte for byte");
				AssertTrue(!Directory.EnumerateFiles(directory, "*.harmonyaot.*").Any(), "rollback removes temporary files");
			}
			finally { Directory.Delete(directory, true); }
		}

		private static void CopyFixture(string directory, string name)
		{
			string source = Path.Combine(AppContext.BaseDirectory, name);
			if (!File.Exists(source))
			{
				throw new FileNotFoundException("Fixture assembly was not copied to the smoke output.", source);
			}
			File.Copy(source, Path.Combine(directory, name), true);
		}

		private static void AssertRuntimeRegistrationIsRejected()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.CodeGen.RuntimeRegistration", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			try
			{
				CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
				CopyFixture(directory, "HarmonyAot.Fixture.RuntimeRegistration.dll");
				HarmonyAotWeaveResult result = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false
				});
				if (result.Success || !result.Errors.Any(error => error.Contains("Harmony.Patch.")) || !result.Errors.Any(error => error.Contains("Harmony.ReversePatch.")) || result.Errors.Any(error => error.Contains("CreateAndPatchAll") || error.Contains("PatchAllUncategorized") || error.Contains("calls Harmony.PatchAll.")))
				{
					throw new InvalidOperationException("Arbitrary runtime Harmony registration was not rejected correctly: " + string.Join(" | ", result.Errors));
				}
			}
			finally
			{
				try
				{
					Directory.Delete(directory, true);
				}
				catch
				{
				}
			}
		}

		private static void AssertMetadataStrippingIsSafe()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.CodeGen.Metadata", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			try
			{
				CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
				CopyFixture(directory, "HarmonyAot.Fixture.Patches.dll");
				HarmonyAotWeaveResult result = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = true,
					ReverseSnapshots = ReverseSnapshots,
					SwitchablePatches = SwitchablePatches
				});
				if (!result.Success)
				{
					throw new InvalidOperationException("Metadata stripping weave failed: " + string.Join("\n", result.Errors));
				}
				var firstBytes = SnapshotAssemblies(directory);
				HarmonyAotWeaveResult secondPass = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = true,
					ReverseSnapshots = ReverseSnapshots,
					SwitchablePatches = SwitchablePatches
				});
				AssertTrue(secondPass.Success && !secondPass.Entries.Any(entry => entry.Status == "applied"), "stripped second pass is idempotent: " + string.Join(" | ", secondPass.Errors));
				AssertAssembliesUnchanged(firstBytes);
				AssertFieldBridges(directory);
				using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(Path.Combine(directory, "HarmonyAot.Fixture.Patches.dll")))
				{
					foreach (TypeDefinition type in HarmonyAotDirectoryWeaver.EnumerateTypes(assembly.MainModule))
					{
						if (type.CustomAttributes.Any(IsHarmonyMetadata) || type.Methods.Any(method => method.CustomAttributes.Any(IsHarmonyMetadata) || method.Parameters.Any(parameter => parameter.CustomAttributes.Any(IsHarmonyMetadata))))
						{
							throw new InvalidOperationException("Harmony metadata remained after StripPatchMetadata.");
						}
					}
				}
				using (FixtureLoadContext context = new FixtureLoadContext(directory))
				{
					Assembly target = context.LoadFromAssemblyPath(Path.Combine(directory, "HarmonyAot.Fixture.Target.dll"));
					AssertEqual(15, Invoke(target.GetType("HarmonyAot.Fixture.Counter", true), null, "Transpiled", 5), "metadata-stripped assembly load");
					Assembly patch = context.LoadFromAssemblyPath(Path.Combine(directory, "HarmonyAot.Fixture.Patches.dll"));
					AssertFieldConsumers(patch);
					AssertRefConsumers(patch.GetType("Compatibility.Cases", true));
					AssertRegistrySwitches(target, patch);
				}
			}
			finally
			{
				try
				{
					Directory.Delete(directory, true);
				}
				catch
				{
				}
			}
		}

		private static Dictionary<string, byte[]> SnapshotAssemblies(string directory) =>
			Directory.EnumerateFiles(directory, "*.dll").ToDictionary(path => path, File.ReadAllBytes);

		private static void AssertAssembliesUnchanged(Dictionary<string, byte[]> before)
		{
			foreach (var entry in before)
				AssertTrue(File.ReadAllBytes(entry.Key).SequenceEqual(entry.Value), "second weave changed " + Path.GetFileName(entry.Key));
		}

		private static void AssertFieldConsumers(Assembly patch)
		{
			Type access = patch.GetType("HarmonyLib.AccessTools", true);
			var typeByName = access.GetMethod("TypeByName", new[] { typeof(string) });
			AssertTrue(typeByName.Invoke(null, new object[] { string.Empty }) == null, "empty type name returns null");
			Type advanced = patch.GetType("Compatibility.AdvancedCases", true);
			AssertEqual("21:22:1", InvokeObject(advanced, null, "CheckFieldDirect"), "direct field references");
			AssertEqual("23:24:25:26:27", InvokeObject(advanced, null, "CheckFieldFixed"), "fixed field references");
			AssertEqual("28:29:0:30", InvokeObject(advanced, null, "CheckFieldBase"), "inherited field references");
			AssertEqual("ArgumentNullException:instance:NullReferenceException:InvalidCastException", InvokeObject(advanced, null, "CheckFieldReceivers"), "field reference receivers");
			Type consumers = patch.GetType("HarmonyAot.Fixture.Patches.FieldConsumers", true);
			AssertEqual("33:34:35", InvokeObject(consumers, null, "CheckCrossAssembly"), "cross-assembly field references");
			AssertEqual("36:37:38:39:40:41:InvalidCastException:InvalidCastException:41", InvokeObject(consumers, null, "CheckInheritedReceivers"), "inherited field receiver and write-through");
		}

		private static void AssertFieldBridges(string directory)
		{
			using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(Path.Combine(directory, "HarmonyAot.Fixture.Target.dll")))
			{
				foreach (string name in new[] { "HarmonyAot.Fixture.Counter", "HarmonyAot.Fixture.CrossAssemblyFieldBase" })
				{
					TypeDefinition type = assembly.MainModule.GetType(name);
					string fieldName = name.EndsWith("Counter", StringComparison.Ordinal) ? "_offset" : "Value";
					var bridges = type.Methods.Where(method => method.Name.StartsWith("<HarmonyAotFieldRef>", StringComparison.Ordinal) && method.HasBody && method.Body.Instructions.Any(instruction => instruction.OpCode == Mono.Cecil.Cil.OpCodes.Ldflda && instruction.Operand is FieldReference field && field.Name == fieldName)).ToArray();
					AssertEqual(1, bridges.Length, name + " field bridge count");
					MethodDefinition bridge = bridges[0];
					AssertTrue(bridge.IsStatic && bridge.ReturnType is ByReferenceType && bridge.Parameters.Count == 1 && bridge.Parameters[0].ParameterType.FullName == name, name + " field bridge signature");
					var body = bridge.Body.Instructions;
					AssertTrue(body.Count == 3 && body[0].OpCode == Mono.Cecil.Cil.OpCodes.Ldarg_0 &&
						body[1].Operand is FieldReference addressed && addressed.DeclaringType.FullName == name &&
						body[2].OpCode == Mono.Cecil.Cil.OpCodes.Ret, name + " field bridge uses its own declaration only");
					if (fieldName == "Value") AssertInheritedFieldAdapters(directory, bridge);
				}
			}
		}

		private static void AssertInheritedFieldAdapters(string directory, MethodDefinition bridge)
		{
			using var patch = AssemblyDefinition.ReadAssembly(Path.Combine(directory, "HarmonyAot.Fixture.Patches.dll"));
			var helper = patch.MainModule.GetType("HarmonyAot.Generated.FieldRefAdapters");
			var adapters = helper.Methods.Where(m => m.HasBody && m.Body.Instructions.Any(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Call &&
				i.Operand is MethodReference call && call.Name == bridge.Name && call.DeclaringType.FullName == bridge.DeclaringType.FullName &&
				call.DeclaringType.Scope is AssemblyNameReference scope && scope.FullName == bridge.Module.Assembly.Name.FullName)).ToArray();
			AssertEqual(4, adapters.Length, "inherited field adapters across assemblies");
			const string derived = "HarmonyAot.Fixture.Patches.CrossAssemblyFieldDerived";
			string parent = bridge.DeclaringType.FullName;
			MethodDefinition FindAdapter(string prefix, string receiver, string cast)
			{
				return adapters.Single(m => m.Name.StartsWith(prefix, StringComparison.Ordinal) &&
					m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == receiver &&
					m.Body.Instructions.Where(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Castclass).Select(i => ((TypeReference)i.Operand).FullName)
						.SequenceEqual(cast == null ? Array.Empty<string>() : new[] { cast }));
			}
			var direct = FindAdapter("<direct>", derived, null);
			var typed = FindAdapter("<delegate>", derived, null);
			var derivedObject = FindAdapter("<delegate>", "System.Object", derived);
			var baseObject = FindAdapter("<delegate>", "System.Object", parent);
			var calls = patch.MainModule.GetType("HarmonyAot.Fixture.Patches.FieldConsumers").Methods
				.Where(m => m.Name == "CheckCrossAssembly" || m.Name == "CheckInheritedReceivers")
				.SelectMany(m => m.Body.Instructions).Where(i => i.OpCode == Mono.Cecil.Cil.OpCodes.Call || i.OpCode == Mono.Cecil.Cil.OpCodes.Ldftn)
				.Select(i => i.Operand).OfType<MethodReference>().ToArray();
			foreach (var (method, count) in new[] { (direct, 2), (typed, 2), (derivedObject, 3), (baseObject, 1) })
				AssertEqual(count, calls.Count(call => call.FullName == method.FullName), method.Name + " reused by field consumers");
		}

		private static void AssertRefConsumers(Type casesType)
		{
			AssertEqual("31:32:seed:reverse:patched", InvokeObject(casesType, null, "CheckRefOriginal"), "reverse reference original write-through");
			AssertEqual("41:42:43", InvokeObject(casesType, null, "CheckRefSnapshot"), "reverse reference snapshot write-through");
		}

		private static void AssertCategoriesAndLifecycle()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.CodeGen.Lifecycle", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			string log = Path.Combine(directory, "lifecycle.log");
			string previousLog = Environment.GetEnvironmentVariable("HARMONYAOT_LIFECYCLE_LOG");
			try
			{
				Environment.SetEnvironmentVariable("HARMONYAOT_LIFECYCLE_LOG", log);
				CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
				CopyFixture(directory, "HarmonyAot.Fixture.InvalidBinding.dll");
				HarmonyAotWeaveResult lifecycle = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false,
					PatchCategory = "lifecycle"
				});
				AssertTrue(lifecycle.Success, "lifecycle category weave: " + string.Join(" | ", lifecycle.Errors));
				AssertEqual("prepare:class\nprepare:LifecycleFirst\ncleanup:LifecycleFirst:ok\nprepare:LifecycleSecond\ncleanup:LifecycleSecond:ok\ncleanup:class:ok\n", File.ReadAllText(log).Replace("\r\n", "\n"), "class and per-target lifecycle sequence");
				using (FixtureLoadContext context = new FixtureLoadContext(directory))
				{
					Type counter = context.LoadFromAssemblyPath(Path.Combine(directory, "HarmonyAot.Fixture.Target.dll")).GetType("HarmonyAot.Fixture.Counter", true);
					AssertEqual(11, Invoke(counter, null, "LifecycleFirst"), "prepared target patched");
					AssertEqual(2, Invoke(counter, null, "LifecycleSecond"), "prepare false skips target");
					AssertEqual(3, Invoke(counter, null, "CategoryTarget"), "excluded category does not patch");
				}
				CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
				CopyFixture(directory, "HarmonyAot.Fixture.InvalidBinding.dll");
				HarmonyAotWeaveResult selected = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false,
					PatchCategory = "selected"
				});
				AssertTrue(selected.Success, "selected category excludes invalid categories: " + string.Join(" | ", selected.Errors));
				using (FixtureLoadContext context = new FixtureLoadContext(directory))
				{
					Type counter = context.LoadFromAssemblyPath(Path.Combine(directory, "HarmonyAot.Fixture.Target.dll")).GetType("HarmonyAot.Fixture.Counter", true);
					AssertEqual(23, Invoke(counter, null, "CategoryTarget"), "selected category patch");
				}
				CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
				CopyFixture(directory, "HarmonyAot.Fixture.InvalidBinding.dll");
				HarmonyAotWeaveResult classSkip = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false,
					PatchCategory = "class-skip"
				});
				AssertTrue(classSkip.Success, "class prepare false: " + string.Join(" | ", classSkip.Errors));
				using (FixtureLoadContext context = new FixtureLoadContext(directory))
				{
					Type counter = context.LoadFromAssemblyPath(Path.Combine(directory, "HarmonyAot.Fixture.Target.dll")).GetType("HarmonyAot.Fixture.Counter", true);
					AssertEqual(3, Invoke(counter, null, "CategoryTarget"), "class prepare false skips all targets");
				}
				foreach (string category in new[] { "conflict", "invalid-bulk", "invalid-role" })
				{
					CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
					CopyFixture(directory, "HarmonyAot.Fixture.InvalidBinding.dll");
					HarmonyAotWeaveResult invalid = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
					{
						ManagedDirectory = directory,
						AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
						StripPatchMetadata = false,
						PatchCategory = category
					});
					AssertTrue(!invalid.Success, category + " must be rejected");
				}
			}
			finally
			{
				Environment.SetEnvironmentVariable("HARMONYAOT_LIFECYCLE_LOG", previousLog);
				Directory.Delete(directory, true);
			}
		}

		private static void AssertInvalidBindingIsRejected()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.CodeGen.InvalidBinding", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			try
			{
				CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
				CopyFixture(directory, "HarmonyAot.Fixture.InvalidBinding.dll");
				HarmonyAotWeaveResult result = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false,
					PatchCategory = ""
				});
				if (result.Success || !result.Errors.Any(error => error.Contains("__result type does not match")))
				{
					throw new InvalidOperationException("Invalid ref long __result binding was not rejected: " + string.Join(" | ", result.Errors));
				}
			}
			finally
			{
				try
				{
					Directory.Delete(directory, true);
				}
				catch
				{
				}
			}
		}

		private static void AssertInvalidFinalizerIsRejected()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.CodeGen.InvalidFinalizer", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			try
			{
				CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
				CopyFixture(directory, "HarmonyAot.Fixture.InvalidFinalizer.dll");
				HarmonyAotWeaveResult result = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false
				});
				if (result.Success || !result.Errors.Any(error => error.Contains("Finalizer must return void or System.Exception")))
				{
					throw new InvalidOperationException("Invalid object Finalizer return was not rejected: " + string.Join(" | ", result.Errors));
				}
			}
			finally
			{
				try
				{
					Directory.Delete(directory, true);
				}
				catch
				{
				}
			}
		}

		private static void AssertForbiddenBuildTimeCodeIsRejected()
		{
			string directory = Path.Combine(Path.GetTempPath(), "HarmonyAot.CodeGen.ForbiddenBuildTime", Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(directory);
			try
			{
				CopyFixture(directory, "HarmonyAot.Fixture.Target.dll");
				CopyFixture(directory, "HarmonyAot.Fixture.ForbiddenBuildTime.dll");
				HarmonyAotWeaveResult result = HarmonyAotDirectoryWeaver.Weave(new HarmonyAotWeaveOptions
				{
					ManagedDirectory = directory,
					AdditionalSearchDirectories = new[] { AppContext.BaseDirectory },
					StripPatchMetadata = false
				});
				if (result.Success || !result.Errors.Any(error => error.Contains("P/Invoke")))
				{
					throw new InvalidOperationException("Forbidden build-time P/Invoke was not rejected.");
				}
			}
			finally
			{
				try
				{
					Directory.Delete(directory, true);
				}
				catch
				{
				}
			}
		}

		private static void AssertRegistrySwitches(Assembly targetAssembly, Assembly patchAssembly)
		{
			Type harmonyType = patchAssembly.GetType("HarmonyLib.Harmony", true);
			Type counter = targetAssembly.GetType("HarmonyAot.Fixture.Counter", true);
			MethodInfo ordered = counter.GetMethod("Ordered");
			MethodInfo transpiled = counter.GetMethod("Transpiled");
			MethodInfo high = patchAssembly.GetType("HarmonyAot.Fixture.Patches.OrderingPatch", true).GetMethod("High", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
			MethodInfo low = patchAssembly.GetType("HarmonyAot.Fixture.Patches.OrderingPatch", true).GetMethod("Low", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
			MethodInfo transpiler = patchAssembly.GetType("HarmonyAot.Fixture.Patches.TranspilerPatch", true).GetMethod("Transpiler", BindingFlags.NonPublic | BindingFlags.Static);
			MethodInfo info = harmonyType.GetMethod("GetPatchInfo");
			MethodInfo unpatch = harmonyType.GetMethod("Unpatch", new[] { typeof(MethodBase), typeof(MethodInfo) });
			object harmony = Activator.CreateInstance(harmonyType, "fixture");
			AssertTrue(info.Invoke(null, new object[] { ordered }) != null && info.Invoke(null, new object[] { transpiled }) != null, "registry reports enabled patches");
			AssertEqual(2, PatchCount(info, ordered, "Postfixes"), "enabled postfix query count");
			AssertEqual(1, PatchCount(info, transpiled, "Transpilers"), "enabled transpiler query count");
			unpatch.Invoke(harmony, new object[] { ordered, high });
			AssertTrue(info.Invoke(null, new object[] { ordered }) != null, "fixed postfix remains queryable");
			AssertEqual(1, PatchCount(info, ordered, "Postfixes"), "disabled postfix query count");
			AssertEqual(2, Invoke(counter, null, "Ordered", 1), "disabled postfix leaves fixed postfix active");
			unpatch.Invoke(harmony, new object[] { transpiled, transpiler });
			AssertEqual(6, Invoke(counter, null, "Transpiled", 5), "disabled transpiler variant");
			AssertTrue(info.Invoke(null, new object[] { transpiled }) == null, "disabled transpiler omitted from query");
			AssertEqual(2, Invoke(patchAssembly.GetType("Compatibility.BoundarySnapshot", true), null, "Call"), "frozen reverse snapshot while disabled");
			try
			{
				unpatch.Invoke(harmony, new object[] { ordered, low });
				throw new InvalidOperationException("Fixed patch was disabled.");
			}
			catch (TargetInvocationException exception) when (exception.InnerException is NotSupportedException) { }
			harmonyType.GetMethod("PatchAll", new[] { typeof(Assembly) }).Invoke(harmony, new object[] { patchAssembly });
			AssertEqual(22, Invoke(counter, null, "Ordered", 1), "re-enabled postfix");
			AssertEqual(15, Invoke(counter, null, "Transpiled", 5), "re-enabled transpiler variant");
			AssertTrue(info.Invoke(null, new object[] { transpiled }) != null, "re-enabled transpiler query");
			AssertEqual(2, PatchCount(info, ordered, "Postfixes"), "re-enabled postfix query count");
			AssertEqual(1, PatchCount(info, transpiled, "Transpilers"), "re-enabled transpiler query count");
			AssertEqual(2, Invoke(patchAssembly.GetType("Compatibility.BoundarySnapshot", true), null, "Call"), "frozen reverse snapshot after re-enable");
		}

		private static int PatchCount(MethodInfo info, MethodBase target, string field)
		{
			object patches = info.Invoke(null, new object[] { target });
			return patches == null ? 0 : ((System.Collections.ICollection)patches.GetType().GetField(field).GetValue(patches)).Count;
		}

		private static bool IsHarmonyMetadata(Mono.Cecil.CustomAttribute attribute)
		{
			string name = attribute.AttributeType.FullName;
			return name.StartsWith("HarmonyLib.Harmony", StringComparison.Ordinal) || name.StartsWith("HarmonyAot.HarmonyAot", StringComparison.Ordinal);
		}

		private static int Invoke(Type type, object instance, string name, params object[] arguments)
		{
			return (int)type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static).Invoke(instance, arguments);
		}

		private static object InvokeObject(Type type, object instance, string name, params object[] arguments)
		{
			return type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static).Invoke(instance, arguments);
		}

		private static int GetProperty(Type type, object instance, string name)
		{
			return (int)type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance).GetValue(instance);
		}

		private static bool GetBooleanProperty(Type type, object instance, string name)
		{
			return (bool)type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance).GetValue(instance);
		}

		private static int InvokeOverload(Type type, Type parameterType, object argument)
		{
			return (int)type.GetMethod("Overloaded", BindingFlags.Public | BindingFlags.Static, null, new[] { parameterType }, null).Invoke(null, new[] { argument });
		}

		private static void AssertEqual(int expected, int actual, string description)
		{
			if (expected != actual)
			{
				throw new InvalidOperationException(description + ": expected " + expected + ", got " + actual);
			}
		}

		private static void AssertEqual(string expected, object actual, string description)
		{
			if (!string.Equals(expected, actual as string, StringComparison.Ordinal))
			{
				throw new InvalidOperationException(description + ": expected " + expected + ", got " + actual);
			}
		}

		private static void AssertTrue(bool value, string description)
		{
			if (!value)
			{
				throw new InvalidOperationException(description + ": expected true.");
			}
		}

		private sealed class FixtureLoadContext : AssemblyLoadContext, IDisposable
		{
			private readonly string _directory;

			public FixtureLoadContext(string directory)
				: base("HarmonyAotFixture-" + Guid.NewGuid().ToString("N"), true)
			{
				_directory = directory;
			}

			public new Assembly LoadFromAssemblyPath(string path)
			{
				using var stream = File.OpenRead(path);
				return LoadFromStream(stream);
			}

			protected override Assembly Load(AssemblyName assemblyName)
			{
				string path = Path.Combine(_directory, assemblyName.Name + ".dll");
				return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
			}

			public void Dispose()
			{
				Unload();
			}
		}
	}

	internal static class MappingTarget
	{
		public static void Resolve(ref int[,] value) { }
		public static void Resolve(ref int[] value) { }
	}
}
