#if HARMONYAOT_WORKER
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace HarmonyAot.CodeGen
{
	public sealed class HarmonyAotWeaveOptions
	{
		public string ManagedDirectory;
		public IEnumerable<string> AdditionalSearchDirectories;
		public IEnumerable<string> PatchAssemblies;
		public bool StripPatchMetadata = true;
		public string PatchCategory;
		public IEnumerable<string> ReverseSnapshots;
		public IEnumerable<string> SwitchablePatches;
	}

	public static class HarmonyAotDirectoryWeaver
	{
		private const string WeaveStamp = "HarmonyAot.Build.Configuration.v1";
		private const string PatchAssemblyAttribute = "HarmonyAot.HarmonyAotPatchAssemblyAttribute";
		private const string OptionalAttribute = "HarmonyAot.HarmonyAotOptionalAttribute";
		private const string TargetParameterTypesAttribute = "HarmonyAot.HarmonyAotTargetParameterTypesAttribute";
		private const string ReplaceCallAttribute = "HarmonyAot.HarmonyAotReplaceCallAttribute";
		private const string ReplaceFieldStoreAttribute = "HarmonyAot.HarmonyAotReplaceFieldStoreAttribute";
		private const string HarmonyPatchAttribute = "HarmonyLib.HarmonyPatch";
		private const string HarmonyPrefixAttribute = "HarmonyLib.HarmonyPrefix";
		private const string HarmonyPostfixAttribute = "HarmonyLib.HarmonyPostfix";
		private const string HarmonyTranspilerAttribute = "HarmonyLib.HarmonyTranspiler";
		private const string HarmonyFinalizerAttribute = "HarmonyLib.HarmonyFinalizer";
		private const string HarmonyReversePatchAttribute = "HarmonyLib.HarmonyReversePatch";
		private const string HarmonyPrepareAttribute = "HarmonyLib.HarmonyPrepare";
		private const string HarmonyCleanupAttribute = "HarmonyLib.HarmonyCleanup";
		private const string HarmonyTargetMethodAttribute = "HarmonyLib.HarmonyTargetMethod";
		private const string HarmonyTargetMethodsAttribute = "HarmonyLib.HarmonyTargetMethods";
		private const string HarmonyPriorityAttribute = "HarmonyLib.HarmonyPriority";
		private const string HarmonyBeforeAttribute = "HarmonyLib.HarmonyBefore";
		private const string HarmonyAfterAttribute = "HarmonyLib.HarmonyAfter";

		private static readonly string[] UnsupportedAttributes = Array.Empty<string>();

		public static HarmonyAotWeaveResult Weave(HarmonyAotWeaveOptions options)
		{
			HarmonyAotWeaveResult result = new HarmonyAotWeaveResult();
			if (options == null || string.IsNullOrEmpty(options.ManagedDirectory) || !Directory.Exists(options.ManagedDirectory))
			{
				result.Errors.Add("HarmonyAot managed directory does not exist: " + (options?.ManagedDirectory ?? "<null>"));
				return result;
			}

			using (AssemblyCatalog catalog = new AssemblyCatalog(options.ManagedDirectory, options.AdditionalSearchDirectories, options.PatchAssemblies, result))
			{
				string configuration = BuildConfigurationStamp(options);
				var woven = catalog.Units.Where(unit => unit.Assembly.MainModule.Resources.Any(resource => resource.Name == WeaveStamp)).ToArray();
				if (woven.Length != 0)
				{
					var expected = System.Text.Encoding.UTF8.GetBytes(configuration + "\n" + WeaveInventory(woven));
					if (woven.Any(unit => !unit.Assembly.MainModule.Resources.OfType<EmbeddedResource>().Single(resource => resource.Name == WeaveStamp).GetResourceData().SequenceEqual(expected)) ||
						catalog.Units.Except(woven).Any(unit => FindAttribute(unit.Assembly.CustomAttributes, PatchAssemblyAttribute) != null))
						result.Errors.Add("HarmonyAot configuration or patch inputs changed; rebuild from clean managed assemblies.");
					return result;
				}
				List<PatchMethod> patches = ScanPatchAssemblies(catalog, result, options.PatchCategory);
				using var lifecycle = new PatchLifecycle(catalog.LoadDirectories);
				var registry = new PatchRegistryGenerator(catalog, result);
				try
				{
					if (result.Success) RejectRuntimeHarmonyCalls(catalog, result);
					if (result.Success)
					{
						PlanLifecycle(catalog, lifecycle, patches, result);
						ConfigureSwitches(catalog, patches, options.SwitchablePatches, result);
						ApplyReversePatches(catalog, patches, result, options.ReverseSnapshots);
						ApplyMethodPatches(catalog, lifecycle, registry, patches, result);
						ApplyCallReplacements(catalog, patches, result);
						ApplyFieldStoreReplacements(catalog, patches, result);
						foreach (var group in patches.GroupBy(p => p.Method.DeclaringType))
						{
							var patch = group.First();
							var failure = Cleanup(catalog, lifecycle, patch, null, group.Select(p => p.ClassFailure).FirstOrDefault(e => e != null));
							if (failure != null) result.Errors.Add(patch.PatchId + " Cleanup failed: " + failure);
						}
					}
					if (result.Success) registry.Emit();
				}
				catch (Exception exception)
				{
					result.Errors.Add("HarmonyAot unexpected weave failure: " + exception);
				}
				if (result.Success) AccessorGenerator.Apply(catalog, result);
				if (result.Success && options.StripPatchMetadata)
				{
					StripPatchMetadata(catalog, result);
				}
				if (result.Success)
				{
					var participants = catalog.Units.Where(unit => !unit.PatchOnly && (unit.Changed ||
						FindAttribute(unit.Assembly.CustomAttributes, PatchAssemblyAttribute) != null)).ToArray();
					var bytes = System.Text.Encoding.UTF8.GetBytes(configuration + "\n" + WeaveInventory(participants));
					foreach (var unit in participants)
					{
						unit.Assembly.MainModule.Resources.Add(new EmbeddedResource(WeaveStamp, ManifestResourceAttributes.Private, bytes));
						unit.Changed = true;
						result.ChangedAssemblies.Add(unit.Assembly.Name.Name);
					}
					catalog.Commit(result);
				}
			}
			return result;
		}

		private static string WeaveInventory(IEnumerable<AssemblyUnit> units) => string.Join("\n", units.Select(unit => unit.Assembly.Name.FullName).OrderBy(name => name, StringComparer.Ordinal));

		private static string BuildConfigurationStamp(HarmonyAotWeaveOptions options)
		{
			static string Encode(string value) => value == null ? "-" : Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(value));
			static string EncodeList(IEnumerable<string> values) => string.Join(",", (values ?? Enumerable.Empty<string>()).Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).Select(Encode));
			return Encode(options.PatchCategory) + "|" + EncodeList(options.SwitchablePatches) + "|" + EncodeList(options.ReverseSnapshots) + "|" + options.StripPatchMetadata;
		}

		private static List<PatchMethod> ScanPatchAssemblies(AssemblyCatalog catalog, HarmonyAotWeaveResult result, string requestedCategory)
		{
			List<PatchMethod> patches = new List<PatchMethod>();
			foreach (AssemblyUnit unit in catalog.Units)
			{
				CustomAttribute marker = FindAttribute(unit.Assembly.CustomAttributes, PatchAssemblyAttribute);
				if (marker == null)
				{
					continue;
				}
				string ownerId = ReadString(marker, 0) ?? unit.Assembly.Name.Name;
				if (string.IsNullOrWhiteSpace(ownerId))
				{
					result.Errors.Add("HarmonyAot patch assembly marker has an empty ID: " + unit.Path);
					continue;
				}

				foreach (TypeDefinition type in EnumerateTypes(unit.Assembly.MainModule))
				{
					string category = ReadCategory(type);
					bool patchClass = HasAttribute(type.CustomAttributes, HarmonyPatchAttribute) || HasAttribute(type.CustomAttributes, "HarmonyLib.HarmonyPatchAll");
					TargetSpec classTarget = null;
					bool classTargetParsed = false;
					bool classOptional = HasAttribute(type.CustomAttributes, OptionalAttribute);
					foreach (MethodDefinition method in type.Methods)
					{
						string methodCategory = ReadCategory(method);
						string effectiveCategory = methodCategory ?? category;
						if (requestedCategory != null && (requestedCategory.Length == 0 ? !string.IsNullOrEmpty(effectiveCategory) : !string.Equals(requestedCategory, effectiveCategory, StringComparison.Ordinal)))
							continue;
						bool explicitTarget = HasAttribute(method.CustomAttributes, HarmonyPatchAttribute) || HasAttribute(method.CustomAttributes, "HarmonyLib.HarmonyPatchAll");
						bool extension = HasAttribute(method.CustomAttributes, ReplaceCallAttribute) || HasAttribute(method.CustomAttributes, ReplaceFieldStoreAttribute);
						if (!patchClass && !explicitTarget && !extension)
							continue;
						ValidateUnsupported(method, result);
						PatchKind kind = GetPatchKind(method, result);
						if (IsAuxiliaryMethod(method))
						{
							continue;
						}
						List<CustomAttribute> replaceCalls = FindAttributes(method.CustomAttributes, ReplaceCallAttribute);
						List<CustomAttribute> replaceStores = FindAttributes(method.CustomAttributes, ReplaceFieldStoreAttribute);
						if (kind == PatchKind.None && replaceCalls.Count == 0 && replaceStores.Count == 0)
						{
							continue;
						}

						if (!classTargetParsed)
						{
							classTarget = ParseTarget(type.CustomAttributes, null, result, type.FullName);
							classTargetParsed = true;
						}
						TargetSpec target = ParseTarget(method.CustomAttributes, classTarget, result, method.FullName);
						if ((classTarget?.AllMethods == true && explicitTarget) || (target?.AllMethods == true && (!string.IsNullOrEmpty(target.MethodName) || target.HasMethodType || target.ParameterTypeNames != null)))
						{
							result.Errors.Add(method.FullName + " combines HarmonyPatchAll with an individual target.");
							continue;
						}
						CustomAttribute targetParameters = FindAttribute(method.CustomAttributes, TargetParameterTypesAttribute);
						if (targetParameters != null)
						{
							if (target == null) target = new TargetSpec();
							if (target.AllMethods)
							{
								result.Errors.Add(method.FullName + " combines HarmonyPatchAll with individual target parameters.");
								continue;
							}
							target.ParameterTypeNames = ReadStringArray(targetParameters, 0);
						}
						PatchMethod patch = new PatchMethod
						{
							RegistrationIndex = patches.Count,
							OwnerId = ownerId,
							PatchId = ownerId + ":" + NormalizeTypeName(type.FullName) + "." + method.Name,
							Assembly = unit,
							Method = method,
							Kind = kind,
							Target = target,
							Optional = classOptional || HasAttribute(method.CustomAttributes, OptionalAttribute),
							Priority = ReadPriority(method, type),
							Before = ReadOrdering(method, type, HarmonyBeforeAttribute),
							After = ReadOrdering(method, type, HarmonyAfterAttribute),
							ReplaceCalls = replaceCalls,
							ReplaceFieldStores = replaceStores,
							TargetMethodProvider = FindAuxiliaryProvider(type, HarmonyTargetMethodAttribute, "TargetMethod"),
							TargetMethodsProvider = FindAuxiliaryProvider(type, HarmonyTargetMethodsAttribute, "TargetMethods"),
							PrepareProvider = FindAuxiliaryProvider(type, HarmonyPrepareAttribute, "Prepare"),
							CleanupProvider = FindAuxiliaryProvider(type, HarmonyCleanupAttribute, "Cleanup"),
							Category = effectiveCategory,
							ReversePatchSnapshot = false
						};
						if ((patch.TargetMethodProvider != null || patch.TargetMethodsProvider != null) &&
							(target?.AllMethods == true || target?.MethodName != null || target?.ParameterTypeNames != null || (target?.MethodType ?? 0) != 0))
						{
							result.Errors.Add(method.FullName + " combines a target provider with an individual target or HarmonyPatchAll.");
							continue;
						}
						patches.Add(patch);
					}
				}
			}
			return patches;
		}


		private static void ApplyReversePatches(AssemblyCatalog catalog, List<PatchMethod> patches, HarmonyAotWeaveResult result, IEnumerable<string> reverseSnapshots)
		{
			HashSet<string> snapshots = new HashSet<string>(reverseSnapshots ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
			foreach (PatchMethod patch in patches.Where(item => item.Kind == PatchKind.ReversePatch))
			{
				patch.ReversePatchSnapshot = snapshots.Contains(patch.PatchId);
				MethodDefinition target = ResolveTarget(catalog, patch, result);
				if (target == null)
				{
					continue;
				}
				try
				{
					AssemblyUnit targetAssembly = catalog.FindUnit(target.Module.Assembly);
					int classStart = patches.Where(item => item.Method.DeclaringType == patch.Method.DeclaringType).Min(item => item.RegistrationIndex);
					List<PatchMethod> prior = new List<PatchMethod>();
					if (patch.ReversePatchSnapshot)
					{
						foreach (PatchMethod candidate in patches.Where(item => item.Kind == PatchKind.Transpiler && item.RegistrationIndex < classStart))
							if (ResolveTargets(catalog, candidate, result).Contains(target)) prior.Add(candidate);
					}
					List<PatchMethod> orderedPrior = OrderPatches(prior, result);
					MethodDefinition local = patch.Method.DeclaringType.Methods.FirstOrDefault(method => method.Name.StartsWith("<" + patch.Method.Name + ">", StringComparison.Ordinal) && method.ReturnType.FullName == "System.Collections.Generic.IEnumerable`1<HarmonyLib.CodeInstruction>");
					string bridgePrefix = "__HarmonyAotReverseBridge_";
					bool hasFrozenBridge = target.DeclaringType.Methods.Any(method => method.Name.StartsWith(bridgePrefix, StringComparison.Ordinal) && patch.Method.HasBody && patch.Method.Body.Instructions.Any(instruction => instruction.Operand is MethodReference called && called.Name == method.Name && SameType(called.DeclaringType, target.DeclaringType)));
					if (!hasFrozenBridge && patches.Where(item => item.Kind == PatchKind.Transpiler).Any(item => target.DeclaringType.Methods.Any(method => method.Name == TranspilerWeaver.BuildMarkerName(target, item))))
						throw new InvalidOperationException("ReversePatch requires clean original IL for " + target.FullName + ".");
					bool changed = ReversePatchWeaver.Apply(target, patch.Method, patch.PatchId, patch.ReversePatchSnapshot, string.Join("|", orderedPrior.Select(item => item.PatchId)), frozen =>
					{
						using var pipeline = new TranspilerWeaver.Pipeline(frozen, targetAssembly.Path, catalog.LoadDirectories, result, target);
						foreach (PatchMethod transpiler in orderedPrior) pipeline.Apply(transpiler, false);
						if (local != null)
						{
							PatchMethod localPatch = new PatchMethod { Assembly = patch.Assembly, Method = local, PatchId = patch.PatchId + ":" + local.Name };
							pipeline.Apply(localPatch, false);
						}
						pipeline.Finish();
					}, targetAssembly);
					patch.Assembly.Changed |= changed;
					targetAssembly.Changed |= changed;
					if (changed)
					{
						result.ChangedAssemblies.Add(patch.Assembly.Assembly.Name.Name);
						result.ChangedAssemblies.Add(targetAssembly.Assembly.Name.Name);
					}
					AddEntry(result, patch, "ReversePatch", target.FullName, changed ? "applied" : "already-applied", changed ? 1 : 0, null);
				}
				catch (Exception exception)
				{
					result.Errors.Add("HarmonyAot failed to reverse-patch " + patch.Method.FullName + " from " + target.FullName + ": " + exception.GetBaseException().Message);
				}
			}
		}

		private static void ValidateUnsupported(MethodDefinition method, HarmonyAotWeaveResult result)
		{
			foreach (string attributeName in UnsupportedAttributes)
			{
				if (HasAttribute(method.CustomAttributes, attributeName))
				{
					result.Errors.Add(method.FullName + " uses [" + ShortName(attributeName) + "], which cannot be converted to deterministic AOT IL. Use Prefix/Postfix or a HarmonyAot call/field replacement extension.");
				}
			}
			// TargetMethod/TargetMethods are resolved by the build-time auxiliary pass.
		}

		private static void RejectRuntimeHarmonyCalls(AssemblyCatalog catalog, HarmonyAotWeaveResult result)
		{
			foreach (AssemblyUnit unit in catalog.Units.Where(item => FindAttribute(item.Assembly.CustomAttributes, PatchAssemblyAttribute) != null))
			{
				foreach (TypeDefinition type in EnumerateTypes(unit.Assembly.MainModule))
				{
					// Smoke fixtures may link the source-compatible facade into the
					// marked assembly. Its own throwing methods are not mod code and
					// must not be reported as runtime registration calls.
					if (type.Namespace == "HarmonyLib" || type.FullName.StartsWith("HarmonyLib.", StringComparison.Ordinal))
					{
						continue;
					}
					foreach (MethodDefinition method in type.Methods.Where(item => item.HasBody))
					{
						foreach (Instruction instruction in method.Body.Instructions)
						{
							if ((instruction.OpCode != OpCodes.Call && instruction.OpCode != OpCodes.Callvirt) || !(instruction.Operand is MethodReference called) || NormalizeTypeName(called.DeclaringType.FullName) != "HarmonyLib.Harmony")
							{
								continue;
							}
							if (called.Name == "Patch" || called.Name == "CreateReversePatcher" || called.Name == "ReversePatch")
							{
								string message = "HarmonyAot runtime registration is not supported: " + method.FullName + " calls Harmony." + called.Name + ". Use annotations on the patch methods instead.";
								result.Errors.Add(message);
								result.Entries.Add(new HarmonyAotWeaveEntry
								{
									PatchId = unit.Assembly.Name.Name + ":runtime-registration",
									Kind = "RuntimeRegistration",
									Source = method.FullName,
									Target = "HarmonyLib.Harmony." + called.Name,
									Status = "error",
									MatchCount = 1,
									Message = message
								});
							}
						}
					}
				}
			}
		}

		private static void ApplyMethodPatches(AssemblyCatalog catalog, PatchLifecycle lifecycle, PatchRegistryGenerator registry, List<PatchMethod> patches, HarmonyAotWeaveResult result)
		{
			Dictionary<MethodDefinition, List<PatchMethod>> groups = new Dictionary<MethodDefinition, List<PatchMethod>>();
			foreach (PatchMethod patch in patches.Where(item => IsOrdinaryPatch(item.Kind)))
			{
				foreach (MethodDefinition target in ResolveTargets(catalog, patch, result))
				{
					if (!groups.TryGetValue(target, out List<PatchMethod> targetPatches))
					{
						targetPatches = new List<PatchMethod>();
						groups.Add(target, targetPatches);
					}
					targetPatches.Add(patch);
				}
			}

			foreach (KeyValuePair<MethodDefinition, List<PatchMethod>> group in groups)
			{
				MethodDefinition target = group.Key;
				AssemblyUnit targetAssembly = catalog.FindUnit(target.Module.Assembly);
				var accepted = new List<PatchMethod>();
				foreach (var job in group.Value.GroupBy(p => p.Method.DeclaringType))
				{
					var patch = job.First();
					try
					{
						if (!(lifecycle.Invoke(patch, patch.PrepareProvider, target, targetAssembly.Path, null, LifecycleRole.Prepare) is false))
						{
							accepted.AddRange(job);
							continue;
						}
						foreach (var skipped in job) AddEntry(result, skipped, "Prepare", target.FullName, "skipped", 0, "Target Prepare returned false.");
						patch.ClassFailure ??= Cleanup(catalog, lifecycle, patch, target, null);
					}
					catch (Exception exception) { patch.ClassFailure ??= Cleanup(catalog, lifecycle, patch, target, exception); }
				}
				if (accepted.Count == 0 || !result.Success) continue;
				var prefixes = OrderPatches(accepted.Where(p => p.Kind == PatchKind.Prefix), result);
				var postfixes = OrderPatches(accepted.Where(p => p.Kind == PatchKind.Postfix), result);
				var finalizers = OrderPatches(accepted.Where(p => p.Kind == PatchKind.Finalizer), result);
				var originalBody = target.Body;
				var originalMethods = new HashSet<MethodDefinition>(target.DeclaringType.Methods);
				bool transactional = accepted.Any(p => p.CleanupProvider != null);
				var applied = new HashSet<PatchMethod>();
				Exception failure = null;
				try
				{
					if (transactional && target.HasBody) MethodWeaver.CloneBody(target, target, new Mono.Cecil.Cil.MethodBody(target));
					var transpilers = OrderPatches(accepted.Where(p => p.Kind == PatchKind.Transpiler), result);
					if (transpilers.Count != 0)
					{
						if (transpilers.Any(p => p.SwitchIndex >= 0))
						{
							if (accepted.Any(p => p.Kind != PatchKind.Transpiler && p.SwitchIndex >= 0))
								throw new NotSupportedException("A toggleable Transpiler cannot share a target with switchable wrapper patches: " + target.FullName);
							if (TranspilerVariantWeaver.Apply(target, transpilers, targetAssembly.Path, catalog.LoadDirectories, result)) applied.UnionWith(transpilers);
						}
						else
						{
							using var pipeline = new TranspilerWeaver.Pipeline(target, targetAssembly.Path, catalog.LoadDirectories, result);
							foreach (var patch in transpilers) if (pipeline.Apply(patch)) applied.Add(patch);
							pipeline.Finish();
						}
					}
					var wrapper = prefixes.Concat(postfixes).Concat(finalizers).ToArray();
					if (wrapper.Length != 0)
					{
						PreparePatchVisibility(wrapper, result);
						bool changed = target.IsConstructor && !target.IsStatic
							? MethodWeaver.WeaveConstructor(target, prefixes, postfixes, finalizers)
							: MethodWeaver.WeaveMethod(target, prefixes, postfixes, finalizers);
						if (changed) applied.UnionWith(wrapper);
					}
				}
				catch (Exception exception) { failure = exception; }
				bool applyFailed = failure != null;
				foreach (var job in accepted.GroupBy(p => p.Method.DeclaringType))
				{
					var patch = job.First();
					failure = Cleanup(catalog, lifecycle, patch, target, failure);
					if (failure != null) patch.ClassFailure ??= failure;
				}
				if (applyFailed || failure != null)
				{
					if (transactional)
					{
						target.Body = originalBody;
						foreach (var helper in target.DeclaringType.Methods.Where(m => !originalMethods.Contains(m)).ToArray())
							target.DeclaringType.Methods.Remove(helper);
					}
					else result.Errors.Add("HarmonyAot failed to weave " + target.FullName + ": " + failure);
					if (failure == null) foreach (var patch in accepted)
						AddEntry(result, patch, patch.Kind.ToString(), target.FullName, "skipped", 0, "Cleanup suppressed the error; original IL retained.");
					continue;
				}
				var replacement = target.Body.Instructions.Select(i => i.Operand).OfType<MethodDefinition>()
					.FirstOrDefault(m => m.Name.StartsWith("__HarmonyAotOriginal_", StringComparison.Ordinal));
				foreach (var patch in accepted)
				{
					bool didApply = applied.Contains(patch);
					registry.Add(target, patch, replacement);
					if (didApply)
					{
						targetAssembly.Changed = true;
						result.ChangedAssemblies.Add(targetAssembly.Assembly.Name.Name);
						if (patch.Kind != PatchKind.Transpiler)
						{
							patch.Assembly.Changed = true;
							result.ChangedAssemblies.Add(patch.Assembly.Assembly.Name.Name);
						}
					}
					if (didApply || patch.Kind != PatchKind.Transpiler)
						AddEntry(result, patch, patch.Kind.ToString(), target.FullName, didApply ? "applied" : "already-applied", didApply ? 1 : 0, null);
				}
			}
		}

		private static List<MethodDefinition> ResolveTargets(AssemblyCatalog catalog, PatchMethod patch, HarmonyAotWeaveResult result)
		{
			if (patch.ResolvedTargets != null) return patch.ResolvedTargets;
			if (!string.IsNullOrEmpty(patch.TargetMethodProvider) || !string.IsNullOrEmpty(patch.TargetMethodsProvider))
			{
				return ResolveDynamicTargets(catalog, patch, result);
			}
			TargetSpec target = patch.Target;
			if (target == null || string.IsNullOrEmpty(target.TypeName))
			{
				ReportMissing(patch, "does not declare a target type", result);
				return new List<MethodDefinition>();
			}
			List<TypeDefinition> types = catalog.FindTypes(target.TypeName).ToList();
			if (types.Count != 1)
			{
				ReportMissing(patch, types.Count == 0 ? "target type was not found: " + target.TypeName : "target type is present in multiple assemblies: " + target.TypeName, result);
				return new List<MethodDefinition>();
			}
			TypeDefinition type = types[0];
			if (target.AllMethods)
			{
				List<MethodDefinition> allMethods = type.Methods.Where(method => method.HasBody && !method.IsAbstract && !method.IsPInvokeImpl && !method.Name.StartsWith("__HarmonyAot", StringComparison.Ordinal)).ToList();
				if (allMethods.Count == 0)
				{
					ReportMissing(patch, "HarmonyPatchAll target type has no managed methods: " + target.TypeName, result);
				}
				return allMethods;
			}
			string methodName = target.MethodName;
			switch (target.MethodType)
			{
				case 1:
					methodName = methodName != null && methodName.StartsWith("get_", StringComparison.Ordinal) ? methodName : "get_" + methodName;
					break;
				case 2:
					methodName = methodName != null && methodName.StartsWith("set_", StringComparison.Ordinal) ? methodName : "set_" + methodName;
					break;
				case 3:
					methodName = ".ctor";
					break;
				case 4:
					methodName = ".cctor";
					break;
			case 5:
			case 6:
				return ResolveStateMachineTarget(type, target, patch, result);
			}
			if (string.IsNullOrEmpty(methodName))
			{
				ReportMissing(patch, "does not declare a target method", result);
				return new List<MethodDefinition>();
			}
			List<MethodDefinition> methods = type.Methods.Where(method => method.Name == methodName).ToList();
			if (target.ParameterTypeNames != null)
			{
				methods = methods.Where(method => ParameterTypesMatch(method, target.ParameterTypeNames)).ToList();
			}
			if (methods.Count != 1)
			{
				string signature = target.ParameterTypeNames == null ? "" : "(" + string.Join(", ", target.ParameterTypeNames) + ")";
				ReportMissing(patch, methods.Count == 0 ? "target method was not found: " + target.TypeName + "." + methodName + signature : "target overload is ambiguous: " + target.TypeName + "." + methodName + "; specify argument types", result);
				return new List<MethodDefinition>();
			}
			MethodDefinition resolved = methods[0];
			if (!resolved.HasBody || resolved.IsAbstract || resolved.IsPInvokeImpl)
			{
				ReportMissing(patch, "target has no managed IL body: " + resolved.FullName, result);
				return new List<MethodDefinition>();
			}
			return new List<MethodDefinition> { resolved };
		}

		private static List<MethodDefinition> ResolveStateMachineTarget(TypeDefinition type, TargetSpec target, PatchMethod patch, HarmonyAotWeaveResult result)
		{
			if (string.IsNullOrEmpty(target.MethodName))
			{
				ReportMissing(patch, "Enumerator/Async target does not declare the source method name", result);
				return new List<MethodDefinition>();
			}
			List<MethodDefinition> sourceMethods = type.Methods.Where(method => method.Name == target.MethodName).ToList();
			if (target.ParameterTypeNames != null)
			{
				sourceMethods = sourceMethods.Where(method => ParameterTypesMatch(method, target.ParameterTypeNames)).ToList();
			}
			if (sourceMethods.Count != 1)
			{
				ReportMissing(patch, sourceMethods.Count == 0 ? "state-machine source method was not found: " + target.TypeName + "." + target.MethodName : "state-machine source overload is ambiguous: " + target.TypeName + "." + target.MethodName, result);
				return new List<MethodDefinition>();
			}
			MethodDefinition source = sourceMethods[0];
			string attributeName = target.MethodType == 5 ? "System.Runtime.CompilerServices.IteratorStateMachineAttribute" : "System.Runtime.CompilerServices.AsyncStateMachineAttribute";
			CustomAttribute stateMachineAttribute = FindAttribute(source.CustomAttributes, attributeName);
			TypeDefinition stateMachine = null;
			if (stateMachineAttribute != null && stateMachineAttribute.ConstructorArguments.Count > 0 && stateMachineAttribute.ConstructorArguments[0].Value is TypeReference stateType)
			{
				stateMachine = stateType.Resolve();
			}
			if (stateMachine == null)
			{
				stateMachine = type.NestedTypes.FirstOrDefault(nested => nested.Name.StartsWith("<" + target.MethodName + ">", StringComparison.Ordinal));
			}
			MethodDefinition moveNext = stateMachine?.Methods.FirstOrDefault(method => method.Name == "MoveNext" && method.HasBody);
			if (moveNext == null)
			{
				ReportMissing(patch, "generated state-machine MoveNext method was not found for " + source.FullName, result);
				return new List<MethodDefinition>();
			}
			return new List<MethodDefinition> { moveNext };
		}

		private static MethodDefinition ResolveTarget(AssemblyCatalog catalog, PatchMethod patch, HarmonyAotWeaveResult result)
		{
			return ResolveTargets(catalog, patch, result).FirstOrDefault();
		}

		private static List<MethodDefinition> ResolveDynamicTargets(AssemblyCatalog catalog, PatchMethod patch, HarmonyAotWeaveResult result)
		{
			try
			{
				BuildTimeLoadContext.ValidateExecutionMethod(patch.Assembly.Assembly, FindDeclaredMethod(patch.Method.DeclaringType, patch.TargetMethodsProvider ?? patch.TargetMethodProvider), "TargetMethod provider " + patch.PatchId);
				using BuildTimeLoadContext context = new BuildTimeLoadContext(catalog.LoadDirectories);
				System.Reflection.Assembly assembly = context.LoadPureManaged(patch.Assembly.Path, patch.Assembly.Assembly, "TargetMethod provider " + patch.PatchId);
				System.Type patchType = assembly.GetType(patch.Method.DeclaringType.FullName.Replace('/', '+'), true);
				string providerName = patch.TargetMethodsProvider ?? patch.TargetMethodProvider;
				System.Reflection.MethodInfo provider = patchType.GetMethod(providerName, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
				if (provider == null || provider.GetParameters().Length != 0)
				{
					throw new InvalidOperationException("Target provider must be a parameterless static method: " + patch.Method.FullName);
				}
				object value = provider.Invoke(null, null);
				List<System.Reflection.MethodBase> reflected = new List<System.Reflection.MethodBase>();
				if (!string.IsNullOrEmpty(patch.TargetMethodsProvider))
				{
					if (!(value is IEnumerable enumerable))
					{
						throw new InvalidOperationException("TargetMethods must return IEnumerable<MethodBase>: " + provider);
					}
					foreach (object item in enumerable)
					{
						if (!(item is System.Reflection.MethodBase method))
						{
							throw new InvalidOperationException("TargetMethods returned a non-MethodBase value: " + provider);
						}
						reflected.Add(method);
					}
				}
				else if (value is System.Reflection.MethodBase method)
				{
					reflected.Add(method);
				}
				else
				{
					throw new InvalidOperationException("TargetMethod must return MethodBase: " + provider);
				}
				List<MethodDefinition> resolved = new List<MethodDefinition>();
				foreach (System.Reflection.MethodBase method in reflected)
				{
					if (method.DeclaringType?.IsConstructedGenericType == true || method is System.Reflection.MethodInfo info && info.IsGenericMethod && !info.IsGenericMethodDefinition)
						throw new NotSupportedException("HarmonyAot cannot isolate a closed generic patch target from other shared instances: " + method);
					MethodDefinition definition = MapReflectionMethod(catalog, method);
					if (definition == null)
					{
						throw new InvalidOperationException("Could not map build-time target method: " + method);
					}
					resolved.Add(definition);
				}
				return resolved;
			}
			catch (Exception exception)
			{
				string message = "build-time target discovery failed: " + exception.GetBaseException().Message;
				AddEntry(result, patch, patch.Kind.ToString(), patch.Target?.ToString(), patch.Optional ? "skipped" : "error", 0, message);
				if (patch.Optional)
				{
					result.Warnings.Add(patch.PatchId + ": " + message);
				}
				else
				{
					result.Errors.Add(patch.PatchId + ": " + message);
				}
				return new List<MethodDefinition>();
			}
		}

		internal static MethodDefinition MapReflectionMethod(AssemblyCatalog catalog, System.Reflection.MethodBase method)
		{
			var module = method.Module;
			var match = catalog.Units.Where(unit => unit.Assembly.Name.FullName == module.Assembly.FullName)
				.SelectMany(unit => unit.Assembly.Modules).SingleOrDefault(candidate => candidate.Mvid == module.ModuleVersionId);
			if (match == null || method.DeclaringType == null) return null;
			// A MethodDef token in the same physical module identifies the complete signature,
			// including array bounds, custom modifiers, overloads and nested generic types.
			var target = match.LookupToken(method.MetadataToken) as MethodDefinition;
			Type declaring = method.DeclaringType;
			if (declaring.IsConstructedGenericType) declaring = declaring.GetGenericTypeDefinition();
			return target != null && target.Name == method.Name && target.IsStatic == method.IsStatic &&
				NormalizeTypeName(target.DeclaringType.FullName) == NormalizeTypeName(declaring.FullName) ? target : null;
		}

		private static bool IsOrdinaryPatch(PatchKind kind) => kind == PatchKind.Prefix || kind == PatchKind.Postfix ||
			kind == PatchKind.Finalizer || kind == PatchKind.Transpiler;

		private static void ConfigureSwitches(AssemblyCatalog catalog, List<PatchMethod> patches, IEnumerable<string> patchIds, HarmonyAotWeaveResult result)
		{
			if (patches.Count == 0) return;
			var ids = (patchIds ?? Enumerable.Empty<string>()).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();
			for (int index = 0; index < ids.Length; index++)
			{
				string id = ids[index];
				var matches = patches.Where(p => p.PatchId == id && IsOrdinaryPatch(p.Kind)).ToArray();
				if (matches.Length != 1)
				{
					result.Errors.Add("Switchable patch must name exactly one discovered ordinary patch: " + id);
					continue;
				}
				var patch = matches[0];
				var capture = catalog.FindTypes("HarmonyAot.PlayerPatchRegistry").FirstOrDefault(type => type.Module == patch.Method.Module)
					?? catalog.FindTypes("HarmonyAot.PlayerPatchRegistry").SingleOrDefault();
				patch.RegistryCapture = capture?.Methods.SingleOrDefault(m => m.Name == "Capture" && m.IsStatic && !m.HasParameters);
				if (patch.RegistryCapture == null) result.Errors.Add("Player registry facade missing for " + id);
				patch.SwitchIndex = index;
			}
		}

		private static void PlanLifecycle(AssemblyCatalog catalog, PatchLifecycle lifecycle, List<PatchMethod> patches, HarmonyAotWeaveResult result)
		{
			foreach (var group in patches.GroupBy(p => p.Method.DeclaringType).ToArray())
			{
				var patch = group.First();
				int errors = result.Errors.Count;
				Exception failure = null;
				try
				{
					if (lifecycle.Invoke(patch, patch.PrepareProvider, null, null, null, LifecycleRole.Prepare) is false)
					{
						foreach (var skipped in group) AddEntry(result, skipped, "Prepare", skipped.Target?.ToString(), "skipped", 0, "Class Prepare returned false.");
					}
					else
					{
						foreach (var item in group.Where(p => p.Kind != PatchKind.None)) item.ResolvedTargets = ResolveTargets(catalog, item, result);
						if (errors == result.Errors.Count) continue;
						failure = new InvalidOperationException(string.Join("; ", result.Errors.Skip(errors)));
						result.Errors.RemoveRange(errors, result.Errors.Count - errors);
					}
				}
				catch (Exception exception) { failure = exception; }
				foreach (var skipped in group) patches.Remove(skipped);
				failure = Cleanup(catalog, lifecycle, patch, null, failure);
				if (failure != null)
				{
					if (patch.Optional) result.Warnings.Add(patch.PatchId + ": " + failure.Message);
					else result.Errors.Add(patch.PatchId + ": " + failure.Message);
				}
			}
		}

		private static Exception Cleanup(AssemblyCatalog catalog, PatchLifecycle lifecycle, PatchMethod patch, MethodDefinition target, Exception failure)
		{
			if (patch.CleanupProvider == null) return failure;
			try
			{
				object value = lifecycle.Invoke(patch, patch.CleanupProvider, target,
					target == null ? null : catalog.FindUnit(target.Module.Assembly).Path, failure, LifecycleRole.Cleanup);
				return FindDeclaredMethod(patch.Method.DeclaringType, patch.CleanupProvider).ReturnType.FullName == "System.Void" ? failure : (Exception)value;
			}
			catch (Exception exception) { return exception; }
		}

		internal static List<PatchMethod> OrderPatches(IEnumerable<PatchMethod> source, HarmonyAotWeaveResult result)
		{
			var remaining = source.OrderByDescending(item => item.Priority).ThenBy(item => item.RegistrationIndex).ToList();
			if (remaining.Count < 2) return remaining;
			var dependencies = remaining.ToDictionary(item => item,
				item => remaining.Where(other => other != item && MustRunBefore(other, item)).ToList());
			var ordered = new List<PatchMethod>(remaining.Count);
			while (remaining.Count != 0)
			{
				var next = remaining.FirstOrDefault(candidate => dependencies[candidate].Count == 0);
				if (next == null)
				{
					var last = remaining[remaining.Count - 1];
					result.Warnings.Add("HarmonyAot ordering cycle: dropping dependency of " + last.PatchId + " on " + dependencies[last][0].PatchId);
					dependencies[last].RemoveAt(0);
					continue;
				}
				ordered.Add(next);
				remaining.Remove(next);
				foreach (var patch in remaining) dependencies[patch].Remove(next);
			}
			return ordered;
		}

		private static bool MustRunBefore(PatchMethod first, PatchMethod second)
		{
			return first.Before.Contains(second.OwnerId) || first.Before.Contains(second.PatchId) || second.After.Contains(first.OwnerId) || second.After.Contains(first.PatchId);
		}

		private static void PreparePatchVisibility(IEnumerable<PatchMethod> patches, HarmonyAotWeaveResult result)
		{
			foreach (PatchMethod patch in patches)
			{
				MethodDefinition method = patch.Method;
				if (!method.IsStatic)
				{
					throw new InvalidOperationException(patch.PatchId + " must be static for AOT direct calls.");
				}
				method.Attributes = (method.Attributes & ~MethodAttributes.MemberAccessMask) | MethodAttributes.Public;
				MakeTypePublic(method.DeclaringType);
				patch.Assembly.Changed = true;
				result.ChangedAssemblies.Add(patch.Assembly.Assembly.Name.Name);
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

		private static TargetSpec ParseTarget(IEnumerable<CustomAttribute> attributes, TargetSpec inherited, HarmonyAotWeaveResult result, string source)
		{
			TargetSpec target = inherited?.Clone();
			CustomAttribute patchAll = FindAttribute(attributes, "HarmonyLib.HarmonyPatchAll");
			if (patchAll != null)
			{
				target ??= new TargetSpec();
				target.AllMethods = true;
				if (patchAll.ConstructorArguments.Count > 0)
				{
					CustomAttributeArgument argument = patchAll.ConstructorArguments[0];
					if (argument.Type.FullName == "System.Type")
					{
						target.TypeName = NormalizeTypeName(((TypeReference)argument.Value).FullName);
					}
					else if (argument.Type.FullName == "System.String")
					{
						target.TypeName = NormalizeTypeName(argument.Value as string);
					}
				}
			}
			foreach (CustomAttribute attribute in attributes.Where(item => item.AttributeType.FullName == HarmonyPatchAttribute))
			{
				TargetSpec parsed = ParsePatchAttribute(attribute, target);
				if (target == null)
				{
					target = new TargetSpec();
				}
				if (!string.IsNullOrEmpty(parsed.TypeName))
				{
					target.TypeName = parsed.TypeName;
				}
				if (!string.IsNullOrEmpty(parsed.MethodName))
				{
					target.MethodName = parsed.MethodName;
				}
				if (parsed.HasMethodType)
				{
					target.MethodType = parsed.MethodType;
					target.HasMethodType = true;
				}
				if (parsed.ParameterTypeNames != null)
				{
					target.ParameterTypeNames = parsed.ParameterTypeNames;
				}
				if (parsed.ArgumentVariations != null)
				{
					target.ArgumentVariations = parsed.ArgumentVariations;
				}
				ApplyArgumentVariations(target);
			}
			return target;
		}

		private static TargetSpec ParsePatchAttribute(CustomAttribute attribute, TargetSpec inherited)
		{
			TargetSpec parsed = new TargetSpec();
			IList<ParameterDefinition> parameters = attribute.Constructor.Parameters;
			bool hasMultipleStrings = parameters.Count >= 2 && parameters[0].ParameterType.FullName == "System.String" && parameters[1].ParameterType.FullName == "System.String";
			for (int i = 0; i < attribute.ConstructorArguments.Count; i++)
			{
				CustomAttributeArgument argument = attribute.ConstructorArguments[i];
				string parameterType = parameters.Count > i ? parameters[i].ParameterType.FullName : argument.Type.FullName;
				if (parameterType == "System.Type")
				{
					parsed.TypeName = NormalizeTypeName(((TypeReference)argument.Value).FullName);
				}
				else if (parameterType == "System.Type[]")
				{
					parsed.ParameterTypeNames = ReadTypeArray(argument);
				}
				else if (parameterType == "HarmonyLib.ArgumentType[]")
				{
					parsed.ArgumentVariations = ReadEnumArray(argument);
				}
				else if (parameterType == "HarmonyLib.MethodType")
				{
					parsed.MethodType = Convert.ToInt32(argument.Value);
					parsed.HasMethodType = true;
					if (i == 1 && inherited != null && !string.IsNullOrEmpty(inherited.TypeName) && parsed.TypeName == null && parsed.MethodName == null)
					{
						// HarmonyPatch("Method", MethodType.Getter) is a method-level form.
						parsed.MethodName = ReadString(attribute, 0);
					}
				}
				else if (parameterType == "System.String")
				{
					string value = argument.Value as string;
					if (hasMultipleStrings && i == 0)
					{
						parsed.TypeName = NormalizeTypeName(value);
					}
					else if (hasMultipleStrings && i == 1)
					{
						parsed.MethodName = value;
					}
					else if (i == 0 && inherited == null && parameters.Count >= 2 && parameters[1].ParameterType.FullName == "HarmonyLib.MethodType")
					{
						parsed.TypeName = NormalizeTypeName(value);
					}
					else
					{
						parsed.MethodName = value;
					}
				}
			}
			return parsed;
		}

		private static void ApplyArgumentVariations(TargetSpec target)
		{
			if (target.ParameterTypeNames == null || target.ArgumentVariations == null)
			{
				return;
			}
			int count = Math.Min(target.ParameterTypeNames.Length, target.ArgumentVariations.Length);
			for (int i = 0; i < count; i++)
			{
				if (target.ArgumentVariations[i] == 1 || target.ArgumentVariations[i] == 2)
				{
					if (!target.ParameterTypeNames[i].EndsWith("&", StringComparison.Ordinal))
					{
						target.ParameterTypeNames[i] += "&";
					}
				}
				else if (target.ArgumentVariations[i] == 3 && !target.ParameterTypeNames[i].EndsWith("*", StringComparison.Ordinal))
				{
					target.ParameterTypeNames[i] += "*";
				}
			}
		}

		private static PatchKind GetPatchKind(MethodDefinition method, HarmonyAotWeaveResult result)
		{
			bool prefix = HasAttribute(method.CustomAttributes, HarmonyPrefixAttribute);
			bool postfix = HasAttribute(method.CustomAttributes, HarmonyPostfixAttribute);
			bool transpiler = HasAttribute(method.CustomAttributes, HarmonyTranspilerAttribute);
			bool finalizer = HasAttribute(method.CustomAttributes, HarmonyFinalizerAttribute);
			bool reversePatch = HasAttribute(method.CustomAttributes, HarmonyReversePatchAttribute);
			if (!prefix && !postfix && !transpiler && !finalizer && !reversePatch)
			{
				prefix = string.Equals(method.Name, "Prefix", StringComparison.Ordinal);
				postfix = string.Equals(method.Name, "Postfix", StringComparison.Ordinal);
				transpiler = string.Equals(method.Name, "Transpiler", StringComparison.Ordinal);
				finalizer = string.Equals(method.Name, "Finalizer", StringComparison.Ordinal);
			}
			if ((prefix ? 1 : 0) + (postfix ? 1 : 0) + (transpiler ? 1 : 0) + (finalizer ? 1 : 0) + (reversePatch ? 1 : 0) > 1)
			{
				result.Errors.Add(method.FullName + " cannot declare multiple Harmony patch roles.");
				return PatchKind.None;
			}
			return prefix ? PatchKind.Prefix : postfix ? PatchKind.Postfix : transpiler ? PatchKind.Transpiler : finalizer ? PatchKind.Finalizer : reversePatch ? PatchKind.ReversePatch : PatchKind.None;
		}


		private static bool IsAuxiliaryMethod(MethodDefinition method)
		{
			return HasAttribute(method.CustomAttributes, HarmonyPrepareAttribute) ||
				HasAttribute(method.CustomAttributes, HarmonyCleanupAttribute) ||
				HasAttribute(method.CustomAttributes, HarmonyTargetMethodAttribute) ||
				HasAttribute(method.CustomAttributes, HarmonyTargetMethodsAttribute) ||
				string.Equals(method.Name, "Prepare", StringComparison.Ordinal) ||
				string.Equals(method.Name, "Cleanup", StringComparison.Ordinal) ||
				string.Equals(method.Name, "TargetMethod", StringComparison.Ordinal) ||
				string.Equals(method.Name, "TargetMethods", StringComparison.Ordinal);
		}

		private static string FindAuxiliaryProvider(TypeDefinition type, string attributeName, string conventionalName)
		{
			MethodDefinition method = type.Methods.FirstOrDefault(item => HasAttribute(item.CustomAttributes, attributeName));
			if (method == null)
			{
				method = type.Methods.FirstOrDefault(item => string.Equals(item.Name, conventionalName, StringComparison.Ordinal));
			}
			return method?.Name;
		}

		private static MethodDefinition FindDeclaredMethod(TypeDefinition type, string name)
		{
			return string.IsNullOrEmpty(name) ? null : type.Methods.FirstOrDefault(method => method.Name == name);
		}

		private static string ReadCategory(TypeDefinition type)
		{
			return ReadCategory(type.CustomAttributes);
		}

		private static string ReadCategory(MethodDefinition method)
		{
			return ReadCategory(method.CustomAttributes);
		}

		private static string ReadCategory(IEnumerable<CustomAttribute> attributes)
		{
			CustomAttribute attribute = FindAttribute(attributes, "HarmonyLib.HarmonyPatchCategory");
			return attribute != null && attribute.ConstructorArguments.Count > 0 ? attribute.ConstructorArguments[0].Value as string : null;
		}

		private static int ReadPriority(MethodDefinition method, TypeDefinition type)
		{
			CustomAttribute attribute = FindAttribute(method.CustomAttributes, HarmonyPriorityAttribute) ?? FindAttribute(type.CustomAttributes, HarmonyPriorityAttribute);
			return attribute == null ? 400 : Convert.ToInt32(attribute.ConstructorArguments[0].Value);
		}

		private static HashSet<string> ReadOrdering(MethodDefinition method, TypeDefinition type, string attributeName)
		{
			HashSet<string> values = new HashSet<string>(StringComparer.Ordinal);
			foreach (CustomAttribute attribute in type.CustomAttributes.Concat(method.CustomAttributes).Where(item => item.AttributeType.FullName == attributeName))
			{
				foreach (string value in ReadStringArray(attribute, 0) ?? Array.Empty<string>())
				{
					values.Add(value);
				}
			}
			return values;
		}

		private static bool ParameterTypesMatch(MethodDefinition method, string[] parameterTypes)
		{
			return method.Parameters.Count == parameterTypes.Length && method.Parameters.Select(parameter => NormalizeTypeName(parameter.ParameterType.FullName)).SequenceEqual(parameterTypes.Select(NormalizeTypeName), StringComparer.Ordinal);
		}

		private static void ReportMissing(PatchMethod patch, string message, HarmonyAotWeaveResult result)
		{
			AddEntry(result, patch, patch.Kind.ToString(), patch.Target?.ToString(), patch.Optional ? "skipped" : "error", 0, message);
			if (patch.Optional)
			{
				result.Warnings.Add(patch.PatchId + ": " + message);
			}
			else
			{
				result.Errors.Add(patch.PatchId + ": " + message);
			}
		}

		private static void AddEntry(HarmonyAotWeaveResult result, PatchMethod patch, string kind, string target, string status, int matches, string message)
		{
			result.Entries.Add(new HarmonyAotWeaveEntry
			{
				PatchId = patch.PatchId,
				Kind = kind,
				Source = patch.Method.FullName,
				Configuration = status == "applied" || status == "already-applied" ? patch.SwitchIndex >= 0 ? "pre-registered" : "build-time-fixed" : null,
				Enabled = status == "applied" || status == "already-applied" ? true : (bool?)null,
				Target = target,
				Status = status,
				MatchCount = matches,
				Message = message
			});
		}

		internal static void AddDiagnosticEntry(HarmonyAotWeaveResult result, PatchMethod patch, string kind, string target, string status, int matches, string message)
		{
			AddEntry(result, patch, kind, target, status, matches, message);
		}

		private static void ApplyCallReplacements(AssemblyCatalog catalog, List<PatchMethod> patches, HarmonyAotWeaveResult result)
		{
			foreach (PatchMethod patch in patches.Where(item => item.ReplaceCalls.Count != 0))
			{
				foreach (CustomAttribute attribute in patch.ReplaceCalls)
				{
					string scope = ReadString(attribute, 0);
					string declaringType = NormalizeTypeName(ReadString(attribute, 1));
					string methodName = ReadString(attribute, 2);
					string[] parameterTypes = ReadStringArray(attribute, 3) ?? Array.Empty<string>();
					AssemblyUnit unit = catalog.FindUnit(scope);
					if (unit == null)
					{
						ReportExtensionMissing(patch, "ReplaceCall", scope, result);
						continue;
					}
					PreparePatchVisibility(new[] { patch }, result);
					int count = ReplaceCalls(unit.Assembly.MainModule, declaringType, methodName, parameterTypes, patch.Method);
					if (count == 0)
					{
						int existing = CountReplacementCalls(unit.Assembly.MainModule, patch.Method);
						if (existing != 0)
						{
							AddEntry(result, patch, "ReplaceCall", unit.Assembly.Name.Name + ":" + declaringType + "." + methodName, "already-applied", existing, "Call sites already reference the replacement method.");
							continue;
						}
						ReportExtensionMissing(patch, "ReplaceCall", declaringType + "." + methodName, result);
						continue;
					}
					unit.Changed = true;
					result.ChangedAssemblies.Add(unit.Assembly.Name.Name);
					AddEntry(result, patch, "ReplaceCall", unit.Assembly.Name.Name + ":" + declaringType + "." + methodName, "applied", count, null);
				}
			}
		}

		private static int ReplaceCalls(ModuleDefinition module, string declaringType, string methodName, string[] parameterTypes, MethodDefinition replacement)
		{
			int count = 0;
			foreach (TypeDefinition type in EnumerateTypes(module))
			{
				foreach (MethodDefinition method in type.Methods.Where(item => item.HasBody && !item.Name.StartsWith("__HarmonyAotReverseFrozen_", StringComparison.Ordinal)))
				{
					foreach (Instruction instruction in method.Body.Instructions)
					{
						if ((instruction.OpCode != OpCodes.Call && instruction.OpCode != OpCodes.Callvirt) || !(instruction.Operand is MethodReference original))
						{
							continue;
						}
						if (NormalizeTypeName(original.DeclaringType.FullName) != declaringType || original.Name != methodName || !ReferenceParametersMatch(original, parameterTypes))
						{
							continue;
						}
						ValidateCallReplacement(original, replacement);
						instruction.OpCode = OpCodes.Call;
						instruction.Operand = module.ImportReference(replacement);
						count++;
					}
				}
			}
			return count;
		}

		private static int CountReplacementCalls(ModuleDefinition module, MethodDefinition replacement)
		{
			return EnumerateTypes(module)
				.SelectMany(type => type.Methods)
				.Where(method => method.HasBody && !method.Name.StartsWith("__HarmonyAotReverseFrozen_", StringComparison.Ordinal))
				.SelectMany(method => method.Body.Instructions)
				.Count(instruction =>
					(instruction.OpCode == OpCodes.Call || instruction.OpCode == OpCodes.Callvirt) &&
					instruction.Operand is MethodReference called &&
					called.Name == replacement.Name &&
					NormalizeTypeName(called.DeclaringType.FullName) == NormalizeTypeName(replacement.DeclaringType.FullName));
		}

		private static void ValidateCallReplacement(MethodReference original, MethodDefinition replacement)
		{
			if (!replacement.IsStatic)
			{
				throw new InvalidOperationException("ReplaceCall method must be static: " + replacement.FullName);
			}
			List<string> expected = new List<string>();
			if (original.HasThis)
			{
				expected.Add(NormalizeTypeName(original.DeclaringType.FullName));
			}
			expected.AddRange(original.Parameters.Select(parameter => NormalizeTypeName(parameter.ParameterType.FullName)));
			List<string> actual = replacement.Parameters.Select(parameter => NormalizeTypeName(parameter.ParameterType.FullName)).ToList();
			if (!expected.SequenceEqual(actual, StringComparer.Ordinal) || !SameType(original.ReturnType, replacement.ReturnType))
			{
				throw new InvalidOperationException("ReplaceCall stack signature mismatch. Expected static (" + string.Join(", ", expected) + ") -> " + original.ReturnType.FullName + ", got " + replacement.FullName);
			}
		}

		private static void ApplyFieldStoreReplacements(AssemblyCatalog catalog, List<PatchMethod> patches, HarmonyAotWeaveResult result)
		{
			foreach (PatchMethod patch in patches.Where(item => item.ReplaceFieldStores.Count != 0))
			{
				foreach (CustomAttribute attribute in patch.ReplaceFieldStores)
				{
					string scope = ReadString(attribute, 0);
					string declaringType = NormalizeTypeName(ReadString(attribute, 1));
					string fieldName = ReadString(attribute, 2);
					AssemblyUnit unit = catalog.FindUnit(scope);
					if (unit == null)
					{
						ReportExtensionMissing(patch, "ReplaceFieldStore", scope, result);
						continue;
					}
					PreparePatchVisibility(new[] { patch }, result);
					int count = ReplaceFieldStores(unit.Assembly.MainModule, declaringType, fieldName, patch.Method);
					if (count == 0)
					{
						int existing = CountReplacementCalls(unit.Assembly.MainModule, patch.Method);
						if (existing != 0)
						{
							AddEntry(result, patch, "ReplaceFieldStore", unit.Assembly.Name.Name + ":" + declaringType + "." + fieldName, "already-applied", existing, "Field stores already call the replacement method.");
							continue;
						}
						ReportExtensionMissing(patch, "ReplaceFieldStore", declaringType + "." + fieldName, result);
						continue;
					}
					unit.Changed = true;
					result.ChangedAssemblies.Add(unit.Assembly.Name.Name);
					AddEntry(result, patch, "ReplaceFieldStore", unit.Assembly.Name.Name + ":" + declaringType + "." + fieldName, "applied", count, null);
				}
			}
		}

		private static int ReplaceFieldStores(ModuleDefinition module, string declaringType, string fieldName, MethodDefinition replacement)
		{
			int count = 0;
			foreach (TypeDefinition type in EnumerateTypes(module))
			{
				foreach (MethodDefinition method in type.Methods.Where(item => item.HasBody && !item.Name.StartsWith("__HarmonyAotReverseFrozen_", StringComparison.Ordinal)))
				{
					foreach (Instruction instruction in method.Body.Instructions)
					{
						if ((instruction.OpCode != OpCodes.Stsfld && instruction.OpCode != OpCodes.Stfld) || !(instruction.Operand is FieldReference field) || NormalizeTypeName(field.DeclaringType.FullName) != declaringType || field.Name != fieldName)
						{
							continue;
						}
						ValidateFieldStoreReplacement(field, instruction.OpCode == OpCodes.Stsfld, replacement);
						instruction.OpCode = OpCodes.Call;
						instruction.Operand = module.ImportReference(replacement);
						count++;
					}
				}
			}
			return count;
		}

		private static void ValidateFieldStoreReplacement(FieldReference field, bool isStatic, MethodDefinition replacement)
		{
			List<string> expected = new List<string>();
			if (!isStatic)
			{
				expected.Add(NormalizeTypeName(field.DeclaringType.FullName));
			}
			expected.Add(NormalizeTypeName(field.FieldType.FullName));
			if (!replacement.IsStatic || replacement.ReturnType.FullName != "System.Void" || !expected.SequenceEqual(replacement.Parameters.Select(parameter => NormalizeTypeName(parameter.ParameterType.FullName)), StringComparer.Ordinal))
			{
				throw new InvalidOperationException("ReplaceFieldStore stack signature mismatch for " + field.FullName + ". Replacement must be static void (" + string.Join(", ", expected) + ").");
			}
		}

		private static void ReportExtensionMissing(PatchMethod patch, string kind, string target, HarmonyAotWeaveResult result)
		{
			string message = kind + " target was not found: " + target;
			AddEntry(result, patch, kind, target, patch.Optional ? "skipped" : "error", 0, message);
			if (patch.Optional)
			{
				result.Warnings.Add(patch.PatchId + ": " + message);
			}
			else
			{
				result.Errors.Add(patch.PatchId + ": " + message);
			}
		}

		private static bool ReferenceParametersMatch(MethodReference method, string[] parameterTypes)
		{
			return method.Parameters.Count == parameterTypes.Length && method.Parameters.Select(parameter => NormalizeTypeName(parameter.ParameterType.FullName)).SequenceEqual(parameterTypes.Select(NormalizeTypeName), StringComparer.Ordinal);
		}

		private static void StripPatchMetadata(AssemblyCatalog catalog, HarmonyAotWeaveResult result)
		{
			foreach (AssemblyUnit unit in catalog.Units.Where(item => !item.PatchOnly && FindAttribute(item.Assembly.CustomAttributes, PatchAssemblyAttribute) != null))
			{
				RemoveAttributes(unit.Assembly.CustomAttributes, name => name == PatchAssemblyAttribute);
				foreach (TypeDefinition type in EnumerateTypes(unit.Assembly.MainModule))
				{
					RemoveAttributes(type.CustomAttributes, IsPatchMetadata);
					foreach (GenericParameter parameter in type.GenericParameters)
					{
						RemoveAttributes(parameter.CustomAttributes, IsPatchMetadata);
					}
					foreach (PropertyDefinition property in type.Properties)
					{
						RemoveAttributes(property.CustomAttributes, IsPatchMetadata);
						foreach (ParameterDefinition parameter in property.Parameters)
						{
							RemoveAttributes(parameter.CustomAttributes, IsPatchMetadata);
						}
					}
					foreach (EventDefinition @event in type.Events)
					{
						RemoveAttributes(@event.CustomAttributes, IsPatchMetadata);
					}
					foreach (MethodDefinition method in type.Methods)
					{
						RemoveAttributes(method.CustomAttributes, IsPatchMetadata);
						foreach (GenericParameter parameter in method.GenericParameters)
						{
							RemoveAttributes(parameter.CustomAttributes, IsPatchMetadata);
						}
						foreach (ParameterDefinition parameter in method.Parameters)
						{
							RemoveAttributes(parameter.CustomAttributes, IsPatchMetadata);
						}
					}
				}
				RemoveUnusedAnnotationReference(unit.Assembly.MainModule, result, unit);
				unit.Changed = true;
				result.ChangedAssemblies.Add(unit.Assembly.Name.Name);
			}
		}

		private static bool IsPatchMetadata(string name)
		{
			return name.StartsWith("HarmonyLib.Harmony", StringComparison.Ordinal) || name.StartsWith("HarmonyAot.HarmonyAot", StringComparison.Ordinal);
		}

		private static void RemoveAttributes(Mono.Collections.Generic.Collection<CustomAttribute> attributes, Func<string, bool> predicate)
		{
			for (int i = attributes.Count - 1; i >= 0; i--)
			{
				if (predicate(attributes[i].AttributeType.FullName))
				{
					attributes.RemoveAt(i);
				}
			}
		}

		private static void RemoveUnusedAnnotationReference(ModuleDefinition module, HarmonyAotWeaveResult result, AssemblyUnit unit)
		{
			if (UsesAnnotationAssembly(module))
			{
				result.Warnings.Add("HarmonyAot kept HarmonyAot.Annotations reference in " + unit.Assembly.Name.Name + " because a remaining signature, field, or IL operand still uses it.");
				return;
			}
			for (int i = module.AssemblyReferences.Count - 1; i >= 0; i--)
			{
				if (module.AssemblyReferences[i].Name == "HarmonyAot.Annotations")
				{
					module.AssemblyReferences.RemoveAt(i);
				}
			}
		}

		private static bool UsesAnnotationAssembly(ModuleDefinition module)
		{
			foreach (TypeDefinition type in EnumerateTypes(module))
			{
				if (type.GenericParameters.Any(parameter => ReferencesAnnotationAssembly(parameter) || parameter.Constraints.Any(constraint => ReferencesAnnotationAssembly(constraint.ConstraintType))) ||
					ReferencesAnnotationAssembly(type.BaseType) || type.Interfaces.Any(item => ReferencesAnnotationAssembly(item.InterfaceType)) || type.Fields.Any(field => ReferencesAnnotationAssembly(field.FieldType)) || type.Properties.Any(property => ReferencesAnnotationAssembly(property.PropertyType)) || type.Events.Any(@event => ReferencesAnnotationAssembly(@event.EventType)))
				{
					return true;
				}
				foreach (MethodDefinition method in type.Methods)
				{
					if (method.GenericParameters.Any(parameter => ReferencesAnnotationAssembly(parameter) || parameter.Constraints.Any(constraint => ReferencesAnnotationAssembly(constraint.ConstraintType))) ||
						ReferencesAnnotationAssembly(method.ReturnType) || method.Parameters.Any(parameter => ReferencesAnnotationAssembly(parameter.ParameterType)))
					{
						return true;
					}
					if (method.HasBody && (method.Body.Variables.Any(variable => ReferencesAnnotationAssembly(variable.VariableType)) ||
						method.Body.ExceptionHandlers.Any(handler => ReferencesAnnotationAssembly(handler.CatchType) || ReferencesAnnotationAssembly(handler.FilterStart?.Operand as TypeReference)) ||
						method.Body.Instructions.Any(instruction => ReferencesAnnotationOperand(instruction.Operand))))
					{
						return true;
					}
				}
			}
			return false;
		}

		private static bool ReferencesAnnotationOperand(object operand)
		{
			if (operand is TypeReference type)
			{
				return ReferencesAnnotationAssembly(type);
			}
			if (operand is MethodReference method)
			{
				return ReferencesAnnotationAssembly(method.DeclaringType) || ReferencesAnnotationAssembly(method.ReturnType) || method.Parameters.Any(parameter => ReferencesAnnotationAssembly(parameter.ParameterType)) || method.GenericParameters.Any(ReferencesAnnotationAssembly) || method is GenericInstanceMethod genericMethod && genericMethod.GenericArguments.Any(ReferencesAnnotationAssembly);
			}
			if (operand is FieldReference field)
			{
				return ReferencesAnnotationAssembly(field.DeclaringType) || ReferencesAnnotationAssembly(field.FieldType);
			}
			if (operand is CallSite callSite)
			{
				return ReferencesAnnotationAssembly(callSite.ReturnType) || callSite.Parameters.Any(parameter => ReferencesAnnotationAssembly(parameter.ParameterType));
			}
			return false;
		}

		private static bool ReferencesAnnotationAssembly(TypeReference type)
		{
			if (type == null)
			{
				return false;
			}
			if (type.Scope is AssemblyNameReference reference && reference.Name == "HarmonyAot.Annotations")
			{
				return true;
			}
			if (type is GenericInstanceType genericInstance && genericInstance.GenericArguments.Any(ReferencesAnnotationAssembly))
			{
				return true;
			}
			if (type is TypeSpecification specification && ReferencesAnnotationAssembly(specification.ElementType))
			{
				return true;
			}
			return false;
		}

		internal static IEnumerable<TypeDefinition> EnumerateTypes(ModuleDefinition module)
		{
			foreach (TypeDefinition type in module.Types)
			{
				foreach (TypeDefinition item in EnumerateType(type))
				{
					yield return item;
				}
			}
		}

		private static IEnumerable<TypeDefinition> EnumerateType(TypeDefinition type)
		{
			yield return type;
			foreach (TypeDefinition nested in type.NestedTypes)
			{
				foreach (TypeDefinition item in EnumerateType(nested))
				{
					yield return item;
				}
			}
		}

		internal static string NormalizeTypeName(string value)
		{
			return (value ?? string.Empty).Replace('+', '/').Trim();
		}

		internal static bool SameType(TypeReference first, TypeReference second)
		{
			return NormalizeTypeName(first.FullName) == NormalizeTypeName(second.FullName);
		}

		internal static bool StrictSameType(TypeReference first, TypeReference second)
		{
			if (first == null || second == null) return false;
			if (first is ByReferenceType || second is ByReferenceType)
			{
				return first is ByReferenceType a && second is ByReferenceType b && StrictSameType(a.ElementType, b.ElementType);
			}
			if (first is PointerType || second is PointerType)
			{
				return first is PointerType a && second is PointerType b && StrictSameType(a.ElementType, b.ElementType);
			}
			if (first is ArrayType || second is ArrayType)
			{
				if (!(first is ArrayType a) || !(second is ArrayType b) || a.IsVector != b.IsVector || a.Rank != b.Rank || !StrictSameType(a.ElementType, b.ElementType)) return false;
				for (int i = 0; i < a.Dimensions.Count; i++)
					if (a.Dimensions[i].LowerBound != b.Dimensions[i].LowerBound || a.Dimensions[i].UpperBound != b.Dimensions[i].UpperBound) return false;
				return true;
			}
			if (first is GenericInstanceType || second is GenericInstanceType)
			{
				if (!(first is GenericInstanceType a) || !(second is GenericInstanceType b) || a.GenericArguments.Count != b.GenericArguments.Count || !StrictSameType(a.ElementType, b.ElementType)) return false;
				for (int i = 0; i < a.GenericArguments.Count; i++)
					if (!StrictSameType(a.GenericArguments[i], b.GenericArguments[i])) return false;
				return true;
			}
			if (first is RequiredModifierType || second is RequiredModifierType)
			{
				return first is RequiredModifierType a && second is RequiredModifierType b && StrictSameType(a.ModifierType, b.ModifierType) && StrictSameType(a.ElementType, b.ElementType);
			}
			if (first is OptionalModifierType || second is OptionalModifierType)
			{
				return first is OptionalModifierType a && second is OptionalModifierType b && StrictSameType(a.ModifierType, b.ModifierType) && StrictSameType(a.ElementType, b.ElementType);
			}
			if (first is TypeSpecification || second is TypeSpecification || first is GenericParameter || second is GenericParameter) return false;
			if (NormalizeTypeName(first.FullName) != NormalizeTypeName(second.FullName)) return false;
			if (ReferenceEquals(first, second) && first is TypeDefinition) return true;
			bool firstCore = IsCorePrimitive(first), secondCore = IsCorePrimitive(second);
			if (firstCore || secondCore)
				return firstCore && secondCore && first.MetadataType == second.MetadataType;
			try
			{
				TypeDefinition a = first.Resolve();
				TypeDefinition b = second.Resolve();
				if (a == null || b == null || a.Module?.Assembly == null || b.Module?.Assembly == null) return false;
				if (ReferenceEquals(a, b)) return true;
				return a.MetadataToken.TokenType == TokenType.TypeDef && b.MetadataToken.TokenType == TokenType.TypeDef && a.MetadataToken.RID != 0 && b.MetadataToken.RID != 0 &&
					a.Module.Mvid != Guid.Empty && a.Module.Mvid == b.Module.Mvid && a.MetadataToken == b.MetadataToken &&
					a.Module.Assembly.Name.FullName == b.Module.Assembly.Name.FullName && NormalizeTypeName(a.FullName) == NormalizeTypeName(b.FullName);
			}
			catch (Exception) { return false; }
		}

		private static bool IsCorePrimitive(TypeReference type)
		{
			switch (type.MetadataType)
			{
				case MetadataType.Void: case MetadataType.Boolean: case MetadataType.Char: case MetadataType.SByte: case MetadataType.Byte:
				case MetadataType.Int16: case MetadataType.UInt16: case MetadataType.Int32: case MetadataType.UInt32:
				case MetadataType.Int64: case MetadataType.UInt64: case MetadataType.Single: case MetadataType.Double:
				case MetadataType.IntPtr: case MetadataType.UIntPtr: case MetadataType.String: case MetadataType.Object:
					return CoreScope(type) != null && ScopeIdentity(type.Scope) == CoreScope(type);
				default: return false;
			}
		}

		private static string CoreScope(TypeReference type) => type.Module == null ? null : ScopeIdentity(type.Module.TypeSystem.CoreLibrary);

		private static string ScopeIdentity(IMetadataScope scope)
		{
			if (scope is AssemblyNameReference assembly) return assembly.FullName;
			if (scope is ModuleDefinition module) return module.Assembly?.Name.FullName;
			return null;
		}

		private static CustomAttribute FindAttribute(IEnumerable<CustomAttribute> attributes, string fullName)
		{
			return attributes.FirstOrDefault(attribute => attribute.AttributeType.FullName == fullName);
		}

		private static List<CustomAttribute> FindAttributes(IEnumerable<CustomAttribute> attributes, string fullName)
		{
			return attributes.Where(attribute => attribute.AttributeType.FullName == fullName).ToList();
		}

		private static bool HasAttribute(IEnumerable<CustomAttribute> attributes, string fullName)
		{
			return attributes.Any(attribute => attribute.AttributeType.FullName == fullName);
		}

		private static string ReadString(CustomAttribute attribute, int index)
		{
			return attribute != null && attribute.ConstructorArguments.Count > index ? attribute.ConstructorArguments[index].Value as string : null;
		}

		private static string[] ReadStringArray(CustomAttribute attribute, int index)
		{
			if (attribute == null || attribute.ConstructorArguments.Count <= index)
			{
				return null;
			}
			CustomAttributeArgument argument = attribute.ConstructorArguments[index];
			if (!(argument.Value is CustomAttributeArgument[] values))
			{
				return Array.Empty<string>();
			}
			return values.Select(value => value.Value as string).ToArray();
		}

		private static string[] ReadTypeArray(CustomAttributeArgument argument)
		{
			return argument.Value is CustomAttributeArgument[] values
				? values.Select(value => NormalizeTypeName(((TypeReference)value.Value).FullName)).ToArray()
				: Array.Empty<string>();
		}

		private static int[] ReadEnumArray(CustomAttributeArgument argument)
		{
			return argument.Value is CustomAttributeArgument[] values
				? values.Select(value => Convert.ToInt32(value.Value)).ToArray()
				: Array.Empty<int>();
		}

		private static string ShortName(string fullName)
		{
			int dot = fullName.LastIndexOf('.');
			return dot < 0 ? fullName : fullName.Substring(dot + 1);
		}

		internal enum PatchKind
		{
			None,
			Prefix,
			Postfix,
			Transpiler,
			Finalizer,
			ReversePatch
		}

		internal sealed class TargetSpec
		{
			public string TypeName;
			public string MethodName;
			public int MethodType;
			public bool HasMethodType;
			public bool AllMethods;
			public string[] ParameterTypeNames;
			public int[] ArgumentVariations;

			public TargetSpec Clone()
			{
				return new TargetSpec { TypeName = TypeName, MethodName = MethodName, MethodType = MethodType, HasMethodType = HasMethodType, AllMethods = AllMethods, ParameterTypeNames = ParameterTypeNames?.ToArray(), ArgumentVariations = ArgumentVariations?.ToArray() };
			}

			public override string ToString()
			{
				return TypeName + "." + MethodName;
			}
		}

		internal sealed class PatchMethod
		{
			public int RegistrationIndex;
			public int SwitchIndex = -1;
			public MethodReference RegistryCapture;
			public string OwnerId;
			public string PatchId;
			public AssemblyUnit Assembly;
			public MethodDefinition Method;
			public PatchKind Kind;
			public TargetSpec Target;
			public bool Optional;
			public int Priority;
			public HashSet<string> Before;
			public HashSet<string> After;
			public List<CustomAttribute> ReplaceCalls;
			public List<CustomAttribute> ReplaceFieldStores;
			public string TargetMethodProvider;
			public string TargetMethodsProvider;
			public string PrepareProvider;
			public string CleanupProvider;
			public string Category;
			public bool ReversePatchSnapshot;
			public List<MethodDefinition> ResolvedTargets;
			public Exception ClassFailure;
		}

		internal sealed class AssemblyUnit
		{
			public string Path;
			public AssemblyDefinition Assembly;
			public bool Changed;
			public bool PatchOnly;
		}

		internal sealed class AssemblyCatalog : IDisposable
		{
			private sealed class InMemoryAssemblyResolver : DefaultAssemblyResolver
			{
				public override AssemblyDefinition Resolve(AssemblyNameReference name)
				{
					return Resolve(name, new ReaderParameters { AssemblyResolver = this, InMemory = true, ReadSymbols = false });
				}

				public override AssemblyDefinition Resolve(AssemblyNameReference name, ReaderParameters parameters)
				{
					if (parameters == null)
					{
						parameters = new ReaderParameters { AssemblyResolver = this, InMemory = true, ReadSymbols = false };
					}
					else
					{
						parameters.InMemory = true;
						parameters.ReadSymbols = false;
						if (parameters.AssemblyResolver == null)
						{
							parameters.AssemblyResolver = this;
						}
					}
					return base.Resolve(name, parameters);
				}
			}

			private readonly DefaultAssemblyResolver _resolver;
			private readonly List<AssemblyUnit> _units = new List<AssemblyUnit>();
			private readonly List<string> _loadDirectories = new List<string>();

			public IEnumerable<AssemblyUnit> Units => _units;

			public IEnumerable<string> LoadDirectories => _loadDirectories;

			public AssemblyCatalog(string managedDirectory, IEnumerable<string> additionalSearchDirectories, IEnumerable<string> patchAssemblies, HarmonyAotWeaveResult result)
			{
				_resolver = new InMemoryAssemblyResolver();
				_resolver.AddSearchDirectory(managedDirectory);
				_loadDirectories.Add(managedDirectory);
				foreach (string directory in additionalSearchDirectories ?? Array.Empty<string>())
				{
					if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
					{
						_resolver.AddSearchDirectory(directory);
						if (!_loadDirectories.Contains(directory, StringComparer.OrdinalIgnoreCase))
						{
							_loadDirectories.Add(directory);
						}
					}
				}
				HashSet<string> loadedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				foreach (string path in Directory.EnumerateFiles(managedDirectory, "*.dll", SearchOption.TopDirectoryOnly).OrderBy(path => path, StringComparer.Ordinal))
				{
					loadedPaths.Add(Path.GetFullPath(path));
					ReadUnit(path, false, result);
				}
				foreach (string patchPath in patchAssemblies ?? Array.Empty<string>())
				{
					string path = Path.GetFullPath(patchPath);
					if (!File.Exists(path))
					{
						result.Errors.Add("HarmonyAot patch assembly does not exist: " + path);
						continue;
					}
					if (!loadedPaths.Add(path))
					{
						continue;
					}
					string directory = Path.GetDirectoryName(path);
					if (!string.IsNullOrEmpty(directory) && !_loadDirectories.Contains(directory, StringComparer.OrdinalIgnoreCase))
					{
						_resolver.AddSearchDirectory(directory);
						_loadDirectories.Add(directory);
					}
					ReadUnit(path, true, result);
				}
			}

			private void ReadUnit(string path, bool patchOnly, HarmonyAotWeaveResult result)
			{
				try
				{
					AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { AssemblyResolver = _resolver, InMemory = true, ReadSymbols = false });
					_units.Add(new AssemblyUnit { Path = path, Assembly = assembly, PatchOnly = patchOnly });
				}
				catch (BadImageFormatException)
				{
				}
				catch (Exception exception)
				{
					result.Warnings.Add("HarmonyAot skipped unreadable assembly " + path + ": " + exception.Message);
				}
			}

			internal TypeDefinition MapWritableType(TypeDefinition type, out AssemblyUnit unit)
			{
				unit = null;
				if (type?.Module?.Assembly == null || type.Module.Mvid == Guid.Empty || type.MetadataToken.TokenType != TokenType.TypeDef || type.MetadataToken.RID == 0)
					throw new InvalidOperationException("Cannot map writable type: missing assembly, module identity or assigned TypeDef token for " + (type?.FullName ?? "<null>"));
				var matches = _units.SelectMany(candidate => candidate.Assembly.Modules.Select(module => (Unit: candidate, Module: module)))
					.Where(candidate => candidate.Unit.Assembly.Name.FullName == type.Module.Assembly.Name.FullName && candidate.Module.Mvid == type.Module.Mvid).ToArray();
				if (matches.Length != 1) throw new InvalidOperationException("Cannot map writable type " + type.FullName + ": expected one input module, found " + matches.Length);
				if (matches[0].Unit.PatchOnly) throw new InvalidOperationException("Cannot map writable type " + type.FullName + ": input assembly is PatchOnly");
				TypeDefinition mapped = matches[0].Module.LookupToken(type.MetadataToken) as TypeDefinition;
				if (mapped == null || NormalizeTypeName(mapped.FullName) != NormalizeTypeName(type.FullName))
					throw new InvalidOperationException("Cannot map writable type " + type.FullName + ": TypeDef token or name does not match input module");
				unit = matches[0].Unit;
				return mapped;
			}

			public IEnumerable<TypeDefinition> FindTypes(string fullName)
			{
				string normalized = NormalizeTypeName(fullName);
				return _units.SelectMany(unit => EnumerateTypes(unit.Assembly.MainModule)).Where(type => NormalizeTypeName(type.FullName) == normalized);
			}

			public AssemblyUnit FindUnit(string assemblyName)
			{
				string name = assemblyName ?? string.Empty;
				if (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
				{
					name = Path.GetFileNameWithoutExtension(name);
				}
				return _units.FirstOrDefault(unit => string.Equals(unit.Assembly.Name.Name, name, StringComparison.OrdinalIgnoreCase));
			}

			public AssemblyUnit FindUnit(AssemblyDefinition assembly)
			{
				return _units.First(unit => ReferenceEquals(unit.Assembly, assembly));
			}

			public void Commit(HarmonyAotWeaveResult result)
			{
				var staged = new List<(string Temp, string Path, string Backup)>();
				int published = 0;
				try
				{
					foreach (AssemblyUnit unit in _units.Where(item => item.Changed && !item.PatchOnly))
					{
						string temp = unit.Path + ".harmonyaot." + Guid.NewGuid().ToString("N") + ".tmp";
						staged.Add((temp, unit.Path, temp + ".bak"));
						unit.Assembly.Write(temp, new WriterParameters { WriteSymbols = false });
					}
					foreach (var file in staged)
					{
						File.Replace(file.Temp, file.Path, file.Backup);
						published++;
					}
				}
				catch (Exception exception)
				{
					result.Errors.Add("HarmonyAot failed to commit rewritten assemblies: " + exception);
					result.ChangedAssemblies.Clear();
					foreach (var file in staged.AsEnumerable().Reverse())
					{
						if (!File.Exists(file.Backup)) continue;
						try
						{
							File.Move(file.Backup, file.Path, overwrite: true);
						}
						catch (Exception rollbackError)
						{
							result.Errors.Add("HarmonyAot could not restore " + file.Path + "; original backup: " + file.Backup + ": " + rollbackError.Message);
							result.ChangedAssemblies.Add(Path.GetFileNameWithoutExtension(file.Path));
						}
					}
				}
				foreach (var file in staged)
				{
					string leftover = published == staged.Count && result.Success ? file.Backup : file.Temp;
					try { File.Delete(leftover); }
					catch (IOException error) { result.Warnings.Add("HarmonyAot could not remove " + leftover + ": " + error.Message); }
					catch (UnauthorizedAccessException error) { result.Warnings.Add("HarmonyAot could not remove " + leftover + ": " + error.Message); }
				}
			}

			public void Dispose()
			{
				foreach (AssemblyUnit unit in _units)
				{
					unit.Assembly.Dispose();
				}
				_resolver.Dispose();
			}
		}
	}
}
#endif
