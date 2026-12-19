#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;

namespace HarmonyLib
{
	public enum MethodDispatchType { VirtualCall, Call }

	[AttributeUsage(AttributeTargets.Delegate, AllowMultiple = true)]
	public class HarmonyDelegate : HarmonyPatch
	{
		public HarmonyDelegate(Type declaringType) : base(declaringType) { }
		public HarmonyDelegate(Type declaringType, Type[] argumentTypes) : base(declaringType, argumentTypes) { }
		public HarmonyDelegate(Type declaringType, string methodName) : base(declaringType, methodName) { }
		public HarmonyDelegate(Type declaringType, string methodName, params Type[] argumentTypes) : base(declaringType, methodName, argumentTypes) { }
		public HarmonyDelegate(Type declaringType, string methodName, Type[] argumentTypes, ArgumentType[] variations) : base(declaringType, methodName, argumentTypes, variations) { }
		public HarmonyDelegate(Type declaringType, MethodDispatchType dispatch) : base(declaringType, MethodType.Normal) { info.nonVirtualDelegate = dispatch == MethodDispatchType.Call; }
		public HarmonyDelegate(Type declaringType, MethodDispatchType dispatch, params Type[] argumentTypes) : base(declaringType, MethodType.Normal, argumentTypes) { info.nonVirtualDelegate = dispatch == MethodDispatchType.Call; }
		public HarmonyDelegate(Type declaringType, MethodDispatchType dispatch, Type[] argumentTypes, ArgumentType[] variations) : base(declaringType, MethodType.Normal, argumentTypes, variations) { info.nonVirtualDelegate = dispatch == MethodDispatchType.Call; }
		public HarmonyDelegate(Type declaringType, string methodName, MethodDispatchType dispatch) : base(declaringType, methodName, MethodType.Normal) { info.nonVirtualDelegate = dispatch == MethodDispatchType.Call; }
		public HarmonyDelegate(string methodName) : base(methodName) { }
		public HarmonyDelegate(string methodName, params Type[] argumentTypes) : base(methodName, argumentTypes) { }
		public HarmonyDelegate(string methodName, Type[] argumentTypes, ArgumentType[] variations) : base(methodName, argumentTypes, variations) { }
		public HarmonyDelegate(string methodName, MethodDispatchType dispatch) : base(methodName, MethodType.Normal) { info.nonVirtualDelegate = dispatch == MethodDispatchType.Call; }
		public HarmonyDelegate(MethodDispatchType dispatch) { info.nonVirtualDelegate = dispatch == MethodDispatchType.Call; }
		public HarmonyDelegate(MethodDispatchType dispatch, params Type[] argumentTypes) : base(MethodType.Normal, argumentTypes) { info.nonVirtualDelegate = dispatch == MethodDispatchType.Call; }
		public HarmonyDelegate(MethodDispatchType dispatch, Type[] argumentTypes, ArgumentType[] variations) : base(MethodType.Normal, argumentTypes, variations) { info.nonVirtualDelegate = dispatch == MethodDispatchType.Call; }
		public HarmonyDelegate(Type[] argumentTypes) : base(argumentTypes) { }
		public HarmonyDelegate(Type[] argumentTypes, ArgumentType[] variations) : base(argumentTypes, variations) { }
	}

	public static class HarmonyMethodExtensions
	{
		public static void CopyTo(this HarmonyMethod from, HarmonyMethod to)
		{
			if (to == null) return;
			foreach (var name in HarmonyMethod.HarmonyFields())
			{
				var field = typeof(HarmonyMethod).GetField(name);
				var value = field.GetValue(from);
				if (value != null) field.SetValue(to, value);
			}
		}

		public static HarmonyMethod Clone(this HarmonyMethod original)
		{
			var result = new HarmonyMethod();
			original.CopyTo(result);
			return result;
		}

		public static HarmonyMethod Merge(this HarmonyMethod master, HarmonyMethod detail)
		{
			if (detail == null) return master;
			var result = new HarmonyMethod();
			foreach (var name in HarmonyMethod.HarmonyFields())
			{
				var field = typeof(HarmonyMethod).GetField(name);
				var baseValue = field.GetValue(master);
				var detailValue = field.GetValue(detail);
				if (name == nameof(HarmonyMethod.priority))
				{
					var a = (int)baseValue;
					var b = (int)detailValue;
					field.SetValue(result, a == -1 ? b : b == -1 ? a : Math.Max(a, b));
				}
				else if (detailValue != null || baseValue != null) field.SetValue(result, detailValue ?? baseValue);
			}
			return result;
		}

		private static List<HarmonyMethod> GetAttributes(ICustomAttributeProvider provider)
		{
			return provider.GetCustomAttributes(true).OfType<HarmonyAttribute>().Select(attribute => attribute.info.Clone()).ToList();
		}
		public static List<HarmonyMethod> GetFromType(Type type) { return GetAttributes(type); }
		public static HarmonyMethod GetMergedFromType(Type type) { return HarmonyMethod.Merge(GetFromType(type)); }
		public static List<HarmonyMethod> GetFromMethod(MethodBase method) { return GetAttributes(method); }
		public static HarmonyMethod GetMergedFromMethod(MethodBase method) { return HarmonyMethod.Merge(GetFromMethod(method)); }
	}

	[Serializable]
	public class Patch : IComparable
	{
		public readonly int index;
		public readonly string owner;
		public readonly int priority;
		public readonly string[] before;
		public readonly string[] after;
		public readonly bool debug;
		[NonSerialized] private MethodInfo patchMethod;
		private int methodToken;
		private string moduleGUID;
		public MethodInfo PatchMethod
		{
			get
			{
				if (patchMethod == null)
				{
					var module = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.FullName.StartsWith("Microsoft.VisualStudio")).SelectMany(a => a.GetLoadedModules()).First(m => m.ModuleVersionId.ToString() == moduleGUID);
					patchMethod = (MethodInfo)module.ResolveMethod(methodToken);
				}
				return patchMethod;
			}
			set { patchMethod = value; methodToken = value.MetadataToken; moduleGUID = value.Module.ModuleVersionId.ToString(); }
		}
		public Patch(MethodInfo patch, int index, string owner, int priority, string[] before, string[] after, bool debug)
		{
			if (patch is DynamicMethod) throw new Exception("Cannot directly reference a dynamic method in Harmony. Use a factory method instead.");
			this.index = index; this.owner = owner; this.priority = priority == -1 ? Priority.Normal : priority;
			this.before = before ?? Array.Empty<string>(); this.after = after ?? Array.Empty<string>(); this.debug = debug; PatchMethod = patch;
		}
		public Patch(HarmonyMethod method, int index, string owner) : this(method.method, index, owner, method.priority, method.before, method.after, method.debug ?? false) { }
		public MethodInfo GetMethod(MethodBase original)
		{
			var method = PatchMethod;
			if ((method.ReturnType != typeof(DynamicMethod) && method.ReturnType != typeof(MethodInfo)) || !method.IsStatic) return method;
			var parameters = method.GetParameters();
			return parameters.Length == 1 && parameters[0].ParameterType == typeof(MethodBase) ? method.Invoke(null, new object[] { original }) as MethodInfo : method;
		}
		public override bool Equals(object obj) { return obj is Patch patch && PatchMethod == patch.PatchMethod; }
		public override int GetHashCode() { return PatchMethod.GetHashCode(); }
		public int CompareTo(object obj)
		{
			var patch = (Patch)obj;
			return priority != patch.priority ? -priority.CompareTo(patch.priority) : index.CompareTo(patch.index);
		}
	}

	[Serializable]
	public class PatchInfo
	{
		public Patch[] prefixes = Array.Empty<Patch>();
		public Patch[] postfixes = Array.Empty<Patch>();
		public Patch[] transpilers = Array.Empty<Patch>();
		public Patch[] finalizers = Array.Empty<Patch>();
		public bool Debugging { get { return prefixes.Concat(postfixes).Concat(transpilers).Concat(finalizers).Any(p => p.debug); } }
		private static Patch[] Add(Patch[] current, MethodInfo method, string owner, int priority, string[] before, string[] after, bool debug) { return current.Concat(new[] { new Patch(method, current.Length, owner, priority, before, after, debug) }).ToArray(); }
		private static Patch[] Remove(Patch[] current, string owner) { return owner == "*" ? Array.Empty<Patch>() : current.Where(p => p.owner != owner).ToArray(); }
		[Obsolete("This method only exists for backwards compatibility since the class is public.")]
		public void AddPrefix(MethodInfo patch, string owner, int priority, string[] before, string[] after, bool debug) { prefixes = Add(prefixes, patch, owner, priority, before, after, debug); }
		[Obsolete("This method only exists for backwards compatibility since the class is public.")]
		public void AddPostfix(MethodInfo patch, string owner, int priority, string[] before, string[] after, bool debug) { postfixes = Add(postfixes, patch, owner, priority, before, after, debug); }
		[Obsolete("This method only exists for backwards compatibility since the class is public.")]
		public void AddTranspiler(MethodInfo patch, string owner, int priority, string[] before, string[] after, bool debug) { transpilers = Add(transpilers, patch, owner, priority, before, after, debug); }
		[Obsolete("This method only exists for backwards compatibility since the class is public.")]
		public void AddFinalizer(MethodInfo patch, string owner, int priority, string[] before, string[] after, bool debug) { finalizers = Add(finalizers, patch, owner, priority, before, after, debug); }
		public void RemovePrefix(string owner) { prefixes = Remove(prefixes, owner); }
		public void RemovePostfix(string owner) { postfixes = Remove(postfixes, owner); }
		public void RemoveTranspiler(string owner) { transpilers = Remove(transpilers, owner); }
		public void RemoveFinalizer(string owner) { finalizers = Remove(finalizers, owner); }
		public void RemovePatch(MethodInfo patch)
		{
			prefixes = prefixes.Where(p => p.PatchMethod != patch).ToArray(); postfixes = postfixes.Where(p => p.PatchMethod != patch).ToArray();
			transpilers = transpilers.Where(p => p.PatchMethod != patch).ToArray(); finalizers = finalizers.Where(p => p.PatchMethod != patch).ToArray();
		}
	}

	public class Patches
	{
		public readonly ReadOnlyCollection<Patch> Prefixes;
		public readonly ReadOnlyCollection<Patch> Postfixes;
		public readonly ReadOnlyCollection<Patch> Transpilers;
		public readonly ReadOnlyCollection<Patch> Finalizers;
		public ReadOnlyCollection<string> Owners { get { return Prefixes.Concat(Postfixes).Concat(Transpilers).Concat(Finalizers).Select(p => p.owner).Distinct().ToList().AsReadOnly(); } }
		public Patches(Patch[] prefixes, Patch[] postfixes, Patch[] transpilers, Patch[] finalizers)
		{
			Prefixes = (prefixes ?? Array.Empty<Patch>()).ToList().AsReadOnly(); Postfixes = (postfixes ?? Array.Empty<Patch>()).ToList().AsReadOnly();
			Transpilers = (transpilers ?? Array.Empty<Patch>()).ToList().AsReadOnly(); Finalizers = (finalizers ?? Array.Empty<Patch>()).ToList().AsReadOnly();
		}
	}
}
#endif
