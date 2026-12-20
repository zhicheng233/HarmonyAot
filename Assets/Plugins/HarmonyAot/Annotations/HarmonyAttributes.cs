using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;

#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE
namespace HarmonyLib
{
	public enum MethodType
	{
		Normal,
		Getter,
		Setter,
		Constructor,
		StaticConstructor,
		Enumerator,
		Async
	}

	public enum ArgumentType
	{
		Normal,
		Ref,
		Out,
		Pointer
	}

	public static class Priority
	{
		public const int Last = 0;
		public const int VeryLow = 100;
		public const int Low = 200;
		public const int LowerThanNormal = 300;
		public const int Normal = 400;
		public const int HigherThanNormal = 500;
		public const int High = 600;
		public const int VeryHigh = 700;
		public const int First = 800;
	}

	public class HarmonyAttribute : Attribute { public HarmonyMethod info = new HarmonyMethod(); }

	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Delegate | AttributeTargets.Method, AllowMultiple = true)]
	public class HarmonyPatch : HarmonyAttribute
	{
		public HarmonyPatch() { }
		public HarmonyPatch(Type declaringType) { info.declaringType = declaringType; }
		public HarmonyPatch(Type declaringType, string methodName) : this(declaringType) { info.methodName = methodName; }
		public HarmonyPatch(Type declaringType, string methodName, params Type[] argumentTypes) : this(declaringType, methodName) { info.argumentTypes = argumentTypes; }
		public HarmonyPatch(Type declaringType, string methodName, Type[] argumentTypes, ArgumentType[] argumentVariations) : this(declaringType, methodName) { ParseSpecialArguments(argumentTypes, argumentVariations); }
		public HarmonyPatch(Type[] argumentTypes) { info.argumentTypes = argumentTypes; }
		public HarmonyPatch(Type declaringType, Type[] argumentTypes) : this(declaringType) { info.argumentTypes = argumentTypes; }
		public HarmonyPatch(Type declaringType, Type[] argumentTypes, ArgumentType[] argumentVariations) : this(declaringType) { ParseSpecialArguments(argumentTypes, argumentVariations); }
		public HarmonyPatch(string declaringTypeName, string methodName, params Type[] argumentTypes) : this(declaringTypeName, methodName) { info.argumentTypes = argumentTypes; }
		public HarmonyPatch(string declaringTypeName, string methodName, Type[] argumentTypes, ArgumentType[] argumentVariations) : this(declaringTypeName, methodName) { ParseSpecialArguments(argumentTypes, argumentVariations); }
		public HarmonyPatch(string methodName, params Type[] argumentTypes) : this(methodName) { info.argumentTypes = argumentTypes; }
		public HarmonyPatch(string methodName, Type[] argumentTypes, ArgumentType[] argumentVariations) : this(methodName) { ParseSpecialArguments(argumentTypes, argumentVariations); }
		public HarmonyPatch(Type declaringType, MethodType methodType) : this(declaringType) { info.methodType = methodType; }
		public HarmonyPatch(Type declaringType, MethodType methodType, params Type[] argumentTypes) : this(declaringType, methodType) { info.argumentTypes = argumentTypes; }
		public HarmonyPatch(Type declaringType, MethodType methodType, Type[] argumentTypes, ArgumentType[] argumentVariations) : this(declaringType, methodType) { ParseSpecialArguments(argumentTypes, argumentVariations); }
		public HarmonyPatch(Type declaringType, string methodName, MethodType methodType) : this(declaringType, methodName) { info.methodType = methodType; }
		public HarmonyPatch(string declaringTypeName, string methodName) : this(declaringTypeName, methodName, MethodType.Normal) { }
		public HarmonyPatch(string declaringTypeName, string methodName, MethodType methodType) { info.declaringType = AccessTools.TypeByName(declaringTypeName); info.methodName = methodName; info.methodType = methodType; }
		public HarmonyPatch(string methodName) { info.methodName = methodName; }
		public HarmonyPatch(string methodName, MethodType methodType) : this(methodName) { info.methodType = methodType; }
		public HarmonyPatch(MethodType methodType) { info.methodType = methodType; }
		public HarmonyPatch(MethodType methodType, params Type[] argumentTypes) : this(methodType) { info.argumentTypes = argumentTypes; }
		public HarmonyPatch(MethodType methodType, Type[] argumentTypes, ArgumentType[] argumentVariations) : this(methodType) { ParseSpecialArguments(argumentTypes, argumentVariations); }
		public HarmonyPatch(Type[] argumentTypes, ArgumentType[] argumentVariations) { ParseSpecialArguments(argumentTypes, argumentVariations); }
		private void ParseSpecialArguments(Type[] argumentTypes, ArgumentType[] argumentVariations)
		{
			if (argumentVariations == null || argumentVariations.Length == 0) { info.argumentTypes = argumentTypes; return; }
			if (argumentTypes.Length < argumentVariations.Length) throw new ArgumentException("argumentVariations contains more elements than argumentTypes", nameof(argumentVariations));
			var types = new Type[argumentTypes.Length];
			for (var i = 0; i < types.Length; i++)
			{
				var type = argumentTypes[i];
				switch (i < argumentVariations.Length ? argumentVariations[i] : ArgumentType.Normal)
				{
					case ArgumentType.Ref:
					case ArgumentType.Out: type = type.MakeByRefType(); break;
					case ArgumentType.Pointer: type = type.MakePointerType(); break;
				}
				types[i] = type;
			}
			info.argumentTypes = types;
		}
	}

	[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
	public sealed class HarmonyArgument : Attribute
	{
		public int Index { get; } = -1;
		public string OriginalName { get; }
		public string NewName { get; }

		public HarmonyArgument(int index)
		{
			Index = index;
		}

		public HarmonyArgument(string originalName)
		{
			OriginalName = originalName;
		}

		public HarmonyArgument(int index, string newName)
		{
			Index = index;
			NewName = newName;
		}

		public HarmonyArgument(string originalName, string newName)
		{
			OriginalName = originalName;
			NewName = newName;
		}
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class HarmonyPrefix : Attribute
	{
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class HarmonyPostfix : Attribute
	{
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class HarmonyTranspiler : Attribute
	{
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class HarmonyFinalizer : Attribute
	{
	}

	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
	public class HarmonyReversePatch : HarmonyAttribute
	{
		public HarmonyReversePatch(HarmonyReversePatchType type = HarmonyReversePatchType.Original) { info.reversePatchType = type; }
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class HarmonyPrepare : Attribute
	{
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class HarmonyCleanup : Attribute
	{
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class HarmonyTargetMethod : Attribute
	{
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class HarmonyTargetMethods : Attribute
	{
	}

	[AttributeUsage(AttributeTargets.Class)]
	public class HarmonyPatchAll : HarmonyAttribute
	{
		public HarmonyPatchAll()
		{
		}

		public HarmonyPatchAll(Type declaringType)
		{
		}

		public HarmonyPatchAll(string declaringTypeName)
		{
		}
	}

	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
	public class HarmonyPatchCategory : HarmonyAttribute { public HarmonyPatchCategory(string category) { info.category = category; } }
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
	public class HarmonyDebug : HarmonyAttribute { public HarmonyDebug() { info.debug = true; } }
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
	public class HarmonyPriority : HarmonyAttribute { public HarmonyPriority(int priority) { info.priority = priority; } }
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
	public class HarmonyBefore : HarmonyAttribute { public HarmonyBefore(params string[] before) { info.before = before; } }
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
	public class HarmonyAfter : HarmonyAttribute { public HarmonyAfter(params string[] after) { info.after = after; } }

	public enum HarmonyPatchType
	{
		All,
		Prefix,
		Postfix,
		Transpiler,
		Finalizer,
		ReversePatch
	}

	public enum HarmonyReversePatchType
	{
		Original,
		Snapshot
	}

	public class HarmonyMethod
	{
		public MethodInfo method;
		public string category;
		public Type declaringType;
		public string methodName;
		public MethodType? methodType;
		public Type[] argumentTypes;
		public int priority = -1;
		public string[] before;
		public string[] after;
		public HarmonyReversePatchType? reversePatchType;
		public bool? debug;
		public bool nonVirtualDelegate;
		public HarmonyMethod() { }
		public HarmonyMethod(MethodInfo method)
		{
			if (method == null) throw new ArgumentNullException(nameof(method));
			this.method = method;
			Merge(HarmonyMethodExtensions.GetFromMethod(method)).CopyTo(this);
		}
		public HarmonyMethod(Delegate method) : this(method.Method) { }
		public HarmonyMethod(MethodInfo method, int priority = -1, string[] before = null, string[] after = null, bool? debug = null) : this(method) { this.priority = priority; this.before = before; this.after = after; this.debug = debug; }
		public HarmonyMethod(Delegate method, int priority = -1, string[] before = null, string[] after = null, bool? debug = null) : this(method.Method, priority, before, after, debug) { }
		public HarmonyMethod(Type methodType, string methodName, Type[] argumentTypes = null) : this(AccessTools.Method(methodType, methodName, argumentTypes) ?? throw new ArgumentException("Cannot find method for type " + methodType + " and name " + methodName)) { }
		public static implicit operator HarmonyMethod(MethodInfo method) { return new HarmonyMethod(method); }
		public static implicit operator HarmonyMethod(Delegate method) { return new HarmonyMethod(method); }
		public static List<string> HarmonyFields() { return typeof(HarmonyMethod).GetFields(BindingFlags.Public | BindingFlags.Instance).Where(field => field.Name != "method").Select(field => field.Name).ToList(); }
		public static HarmonyMethod Merge(List<HarmonyMethod> methods)
		{
			var result = new HarmonyMethod();
			if (methods == null) return result;
			foreach (var item in methods)
				foreach (var field in typeof(HarmonyMethod).GetFields(BindingFlags.Public | BindingFlags.Instance))
				{
					if (field.Name == "method") continue;
					var value = field.GetValue(item);
					if (value != null && (field.Name != "priority" || (int)value != -1)) field.SetValue(result, value);
				}
			return result;
		}
		public override string ToString() { return "HarmonyMethod[" + string.Join(", ", HarmonyFields().Select(name => name + "=" + typeof(HarmonyMethod).GetField(name).GetValue(this))) + "]"; }
	}

	// Annotation patches are applied before the player runs.
	public class Harmony
	{
		public static bool DEBUG;
		public string Id { get; private set; }

		public Harmony(string id)
		{
			if (string.IsNullOrEmpty(id)) throw new ArgumentException("id cannot be null or empty");
			try
			{
				var value = Environment.GetEnvironmentVariable("HARMONY_DEBUG");
				if (!string.IsNullOrEmpty(value)) { value = value.Trim(); DEBUG = value == "1" || bool.Parse(value); }
			}
			catch (Exception) { }
			Id = id;
		}

		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		public void PatchAll() { PatchAll(Assembly.GetCallingAssembly()); }
		public void PatchAll(Assembly assembly) { SetAssembly(assembly, null, false, true); }
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		public void PatchCategory(string category) { PatchCategory(Assembly.GetCallingAssembly(), category); }
		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		public void PatchAllUncategorized() { PatchAllUncategorized(Assembly.GetCallingAssembly()); }
		public void PatchAllUncategorized(Assembly assembly) { SetAssembly(assembly, null, true, true); }
		public void PatchCategory(Assembly assembly, string category) { SetAssembly(assembly, category, true, true); }
		private void SetAssembly(Assembly assembly, string category, bool filterCategory, bool enabled)
		{
			if (assembly == null) throw new ArgumentNullException(nameof(assembly));
			HarmonyAot.PlayerPatchRegistry.Set((target, patch, owner, itemCategory, kind) => patch.DeclaringType.Assembly == assembly && owner == Id && (!filterCategory || (category == null ? string.IsNullOrEmpty(itemCategory) : itemCategory == category)), enabled);
		}
		public PatchProcessor CreateProcessor(MethodBase original) { return new PatchProcessor(this, original); }
		public PatchClassProcessor CreateClassProcessor(Type type) { return new PatchClassProcessor(this, type); }

		public ReversePatcher CreateReversePatcher(MethodBase original, HarmonyMethod standin)
		{
			throw RuntimePatchNotSupported("CreateReversePatcher");
		}

		public void UnpatchAll(string harmonyID = null) { HarmonyAot.PlayerPatchRegistry.Set((target, patch, owner, category, kind) => harmonyID == null || owner == harmonyID, false); }
		public void UnpatchSelf() { UnpatchAll(Id); }
		public void Unpatch(MethodBase original, HarmonyPatchType type, string harmonyID = "*")
		{
			HarmonyAot.PlayerPatchRegistry.Set((target, patch, owner, category, kind) => Equals(target, original) && (type == HarmonyPatchType.All || (int)type == kind) && (harmonyID == "*" || harmonyID == owner), false);
		}
		public void Unpatch(MethodBase original, MethodInfo patch) { HarmonyAot.PlayerPatchRegistry.Set((target, method, owner, category, kind) => Equals(target, original) && Equals(method, patch), false); }

		public MethodInfo Patch(MethodBase original, HarmonyMethod prefix = null, HarmonyMethod postfix = null, HarmonyMethod transpiler = null, HarmonyMethod finalizer = null)
		{
			throw RuntimePatchNotSupported("Patch");
		}

		public static MethodInfo ReversePatch(MethodBase original, HarmonyMethod standin, MethodInfo transpiler = null)
		{
			throw RuntimePatchNotSupported("ReversePatch");
		}

		[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
		public void UnpatchCategory(string category) { UnpatchCategory(Assembly.GetCallingAssembly(), category); }
		public void UnpatchCategory(Assembly assembly, string category)
		{
			if (assembly == null) throw new ArgumentNullException(nameof(assembly));
			HarmonyAot.PlayerPatchRegistry.Set((target, patch, owner, itemCategory, kind) => patch.DeclaringType.Assembly == assembly && itemCategory == category, false);
		}
		public static bool HasAnyPatches(string harmonyID) { return HarmonyAot.PlayerPatchRegistry.Patched(harmonyID).Length != 0; }
		public static Patches GetPatchInfo(MethodBase method) { return HarmonyAot.PlayerPatchRegistry.Info(method); }
		public IEnumerable<MethodBase> GetPatchedMethods() { return HarmonyAot.PlayerPatchRegistry.Patched(Id); }
		public static IEnumerable<MethodBase> GetAllPatchedMethods() { return HarmonyAot.PlayerPatchRegistry.Patched(); }
		public static MethodBase GetOriginalMethod(MethodInfo replacement)
		{
			if (replacement == null) throw new ArgumentNullException(nameof(replacement));
			return HarmonyAot.PlayerPatchRegistry.Original(replacement);
		}
		public static MethodBase GetMethodFromStackframe(System.Diagnostics.StackFrame frame) { return frame.GetMethod(); }
		public static MethodBase GetOriginalMethodFromStackframe(System.Diagnostics.StackFrame frame)
		{
			var method = frame.GetMethod();
			return method is MethodInfo info ? GetOriginalMethod(info) ?? method : method;
		}
		public static Dictionary<string, Version> VersionInfo(out Version currentVersion) { return HarmonyAot.PlayerPatchRegistry.Versions(out currentVersion); }
		public static Harmony CreateAndPatchAll(Assembly assembly, string harmonyID)
		{
			var harmony = new Harmony(harmonyID); harmony.PatchAll(assembly); return harmony;
		}

		private static NotSupportedException RuntimePatchNotSupported(string api)
		{
			return new NotSupportedException("HarmonyAot applies annotation patches during the build. Runtime Harmony." + api + " is not supported.");
		}
	}

	public class PatchProcessor
	{
		private readonly Harmony instance;
		private readonly MethodBase original;
		private HarmonyMethod prefix, postfix, transpiler, finalizer;
		public PatchProcessor(Harmony instance, MethodBase original) { this.instance = instance; this.original = original; }
		public PatchProcessor AddPrefix(HarmonyMethod value) { prefix = value; return this; }
		public PatchProcessor AddPrefix(MethodInfo value) { return AddPrefix(new HarmonyMethod(value)); }
		public PatchProcessor AddPostfix(HarmonyMethod value) { postfix = value; return this; }
		public PatchProcessor AddPostfix(MethodInfo value) { return AddPostfix(new HarmonyMethod(value)); }
		public PatchProcessor AddTranspiler(HarmonyMethod value) { transpiler = value; return this; }
		public PatchProcessor AddTranspiler(MethodInfo value) { return AddTranspiler(new HarmonyMethod(value)); }
		public PatchProcessor AddFinalizer(HarmonyMethod value) { finalizer = value; return this; }
		public PatchProcessor AddFinalizer(MethodInfo value) { return AddFinalizer(new HarmonyMethod(value)); }
		public MethodInfo Patch()
		{
			if (prefix != null || postfix != null || transpiler != null || finalizer != null) throw new NotSupportedException("Runtime patch installation is not supported.");
			throw new NotSupportedException("Runtime wrapper generation is not supported.");
		}
		public PatchProcessor Unpatch(HarmonyPatchType type, string harmonyID) { instance.Unpatch(original, type, harmonyID); return this; }
		public PatchProcessor Unpatch(MethodInfo patch) { instance.Unpatch(original, patch); return this; }
		public static IEnumerable<MethodBase> GetAllPatchedMethods() { return Harmony.GetAllPatchedMethods(); }
		public static Patches GetPatchInfo(MethodBase method) { return Harmony.GetPatchInfo(method); }
		public static Dictionary<string, Version> VersionInfo(out Version currentVersion) { return Harmony.VersionInfo(out currentVersion); }
	}
	public class PatchClassProcessor
	{
		private readonly Harmony instance;
		private readonly Type type;
		public string Category { get; set; }
		public PatchClassProcessor(Harmony instance, Type type)
		{
			this.instance = instance ?? throw new ArgumentNullException(nameof(instance));
			this.type = type ?? throw new ArgumentNullException(nameof(type));
			Category = HarmonyMethod.Merge(HarmonyMethodExtensions.GetFromType(type)).category;
		}
		public List<MethodInfo> Patch()
		{
			HarmonyAot.PlayerPatchRegistry.Set((target, patch, owner, category, kind) => patch.DeclaringType == type && owner == instance.Id, true);
			return HarmonyAot.PlayerPatchRegistry.Replacements(type, instance.Id).ToList();
		}
		public void Unpatch() { HarmonyAot.PlayerPatchRegistry.Set((target, patch, owner, category, kind) => patch.DeclaringType == type, false); }
	}
	public sealed class ReversePatcher { }

	public static partial class AccessTools
	{
		private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
		public static readonly BindingFlags all = Any | BindingFlags.GetField | BindingFlags.SetField | BindingFlags.GetProperty | BindingFlags.SetProperty;
		public static readonly BindingFlags allDeclared = all | BindingFlags.DeclaredOnly;
		private static Type[] typeCache;
		public static T FindIncludingBaseTypes<T>(Type type, Func<Type, T> func) where T : class
		{
			while (type != null) { T result = func(type); if (result != null) return result; type = type.BaseType; }
			return null;
		}
		public static T FindIncludingInnerTypes<T>(Type type, Func<Type, T> func) where T : class
		{
			T result = func(type);
			if (result != null) return result;
			foreach (Type nested in type.GetNestedTypes(all)) { result = FindIncludingInnerTypes(nested, func); if (result != null) return result; }
			return null;
		}
		public static IEnumerable<Type> InnerTypes(Type type) => type.GetNestedTypes(all);
		public static Type[] GetTypesFromAssembly(Assembly assembly)
		{
			try { return assembly.GetTypes(); }
			catch (ReflectionTypeLoadException ex) { return ex.Types.Where(type => type != null).ToArray(); }
		}
		public static void ClearTypeSearchCache() => typeCache = Array.Empty<Type>();
		public static List<FieldInfo> GetDeclaredFields(Type type) => type == null ? new List<FieldInfo>() : type.GetFields(allDeclared).ToList();
		public static List<PropertyInfo> GetDeclaredProperties(Type type) => type == null ? new List<PropertyInfo>() : type.GetProperties(allDeclared).ToList();
		public static List<MethodInfo> GetDeclaredMethods(Type type) => type == null ? new List<MethodInfo>() : type.GetMethods(allDeclared).ToList();
		public static List<ConstructorInfo> GetDeclaredConstructors(Type type, bool? searchForStatic = null) => GetConstructors(type, true, searchForStatic).ToList();
		public static List<string> GetFieldNames(Type type) => GetDeclaredFields(type).Select(f => f.Name).ToList();
		public static List<string> GetPropertyNames(Type type) => GetDeclaredProperties(type).Select(p => p.Name).ToList();
		public static List<string> GetMethodNames(Type type) => GetDeclaredMethods(type).Select(m => m.Name).ToList();
		public static List<string> GetFieldNames(object instance) => GetFieldNames(instance?.GetType());
		public static List<string> GetPropertyNames(object instance) => GetPropertyNames(instance?.GetType());
		public static List<string> GetMethodNames(object instance) => GetMethodNames(instance?.GetType());
		public static Type GetUnderlyingType(this MemberInfo member)
		{
			if (member is EventInfo eventInfo) return eventInfo.EventHandlerType;
			if (member is FieldInfo field) return field.FieldType;
			if (member is MethodInfo method) return method.ReturnType;
			if (member is PropertyInfo property) return property.PropertyType;
			throw new ArgumentException("Member must be of type EventInfo, FieldInfo, MethodInfo, or PropertyInfo");
		}
		public static bool IsDeclaredMember<T>(this T member) where T : MemberInfo => member.DeclaringType == member.ReflectedType;
		public static T GetDeclaredMember<T>(this T member) where T : MemberInfo
		{
			if (member.DeclaringType == null || member.IsDeclaredMember()) return member;
			foreach (MemberInfo other in member.DeclaringType.GetMembers(all)) if (other.MetadataToken == member.MetadataToken) return (T)other;
			return member;
		}
		public static Type GetReturnedType(MethodBase method) => method == null ? null : method is ConstructorInfo ? typeof(void) : ((MethodInfo)method).ReturnType;
		public static FieldInfo DeclaredField(Type type, int idx) => GetDeclaredFields(type).ElementAtOrDefault(idx);
		public static Type FirstInner(Type type, Func<Type, bool> predicate) => type == null || predicate == null ? null : type.GetNestedTypes(all).FirstOrDefault(predicate);
		public static MethodInfo FirstMethod(Type type, Func<MethodInfo, bool> predicate) => type == null || predicate == null ? null : type.GetMethods(allDeclared).FirstOrDefault(predicate);
		public static ConstructorInfo FirstConstructor(Type type, Func<ConstructorInfo, bool> predicate) => type == null || predicate == null ? null : type.GetConstructors(allDeclared).FirstOrDefault(predicate);
		public static PropertyInfo FirstProperty(Type type, Func<PropertyInfo, bool> predicate) => type == null || predicate == null ? null : type.GetProperties(allDeclared).FirstOrDefault(predicate);

		public static Type TypeByName(string name)
		{
			if (name == string.Empty) return null;
			Type found = Type.GetType(name, false) ?? AllAssemblies().Select(assembly => assembly.GetType(name, false)).FirstOrDefault(type => type != null);
			if (found != null) return found;
			Type[] types = AllTypes().ToArray();
			return types.FirstOrDefault(type => type.FullName == name) ?? types.FirstOrDefault(type => type.Name == name);
		}

		public static MethodInfo Method(Type type, string name)
		{
			if (type == null || string.IsNullOrEmpty(name)) return null;
			try { return FindIncludingBaseTypes(type, t => t.GetMethod(name, all)); }
			catch (AmbiguousMatchException ex)
			{
				MethodInfo method = FindIncludingBaseTypes(type, t => t.GetMethod(name, all, null, Type.EmptyTypes, null));
				if (method == null) throw new AmbiguousMatchException("Ambiguous match in Harmony patch for " + type + ":" + name, ex);
				return method;
			}
		}

		public static MethodInfo Method(Type type, string name, Type[] parameters)
		{
			return parameters == null ? Method(type, name) : type == null || string.IsNullOrEmpty(name) ? null : FindIncludingBaseTypes(type, t => t.GetMethod(name, all, null, parameters, null));
		}

		public static MethodInfo Method(Type type, string name, Type[] parameters, Type[] generics)
		{
			MethodInfo method = Method(type, name, parameters);
			return method == null || generics == null ? method : method.MakeGenericMethod(generics);
		}

		public static MethodInfo Method(string typeName, string name)
		{
			return Method(TypeByName(typeName), name);
		}

		public static MethodInfo Method(string typeAndMember)
		{
			SplitTypeAndMember(typeAndMember, out Type type, out string name);
			return Method(type, name);
		}

		public static MethodInfo Method(string typeName, string name, Type[] parameters, Type[] generics = null)
		{
			return Method(TypeByName(typeName), name, parameters, generics);
		}

		public static MethodInfo Method(string typeAndMember, Type[] parameters = null, Type[] generics = null)
		{
			SplitTypeAndMember(typeAndMember, out Type type, out string name);
			return Method(type, name, parameters, generics);
		}

		public static FieldInfo Field(Type type, string name)
		{
			return type == null || string.IsNullOrEmpty(name) ? null : FindIncludingBaseTypes(type, t => t.GetField(name, all));
		}

		public static FieldInfo Field(string typeName, string name)
		{
			return Field(TypeByName(typeName), name);
		}

		public static FieldInfo DeclaredField(string typeName, string name)
		{
			return DeclaredField(TypeByName(typeName), name);
		}

		public static FieldInfo DeclaredField(string typeAndMember)
		{
			SplitTypeAndMember(typeAndMember, out Type type, out string name);
			return DeclaredField(type, name);
		}

		public static PropertyInfo DeclaredProperty(Type type, string name)
		{
			return type?.GetProperty(name, Any | BindingFlags.DeclaredOnly);
		}

		public static PropertyInfo DeclaredProperty(string typeName, string name)
		{
			return DeclaredProperty(TypeByName(typeName), name);
		}

		public static MethodInfo DeclaredPropertyGetter(Type type, string name)
		{
			return DeclaredProperty(type, name)?.GetGetMethod(true);
		}

		public static MethodInfo DeclaredPropertyGetter(string typeName, string name)
		{
			return DeclaredPropertyGetter(TypeByName(typeName), name);
		}

		public static MethodInfo DeclaredPropertySetter(Type type, string name)
		{
			return DeclaredProperty(type, name)?.GetSetMethod(true);
		}

		public static MethodInfo DeclaredPropertySetter(string typeName, string name)
		{
			return DeclaredPropertySetter(TypeByName(typeName), name);
		}

		public static MethodInfo DeclaredMethod(Type type, string name, Type[] parameters = null)
		{
			if (type == null || string.IsNullOrEmpty(name)) return null;
			return parameters == null ? type.GetMethod(name, allDeclared) : type.GetMethod(name, allDeclared, null, parameters, null);
		}

		public static MethodInfo DeclaredMethod(Type type, string name, Type[] parameters, Type[] generics)
		{
			MethodInfo method = DeclaredMethod(type, name, parameters);
			return method == null || generics == null ? method : method.MakeGenericMethod(generics);
		}

		public static MethodInfo DeclaredMethod(string typeAndMethod, Type[] parameters = null, Type[] generics = null)
		{
			SplitTypeAndMember(typeAndMethod, out Type type, out string name);
			return DeclaredMethod(type, name, parameters, generics);
		}

		public static FieldInfo DeclaredField(Type type, string name)
		{
			return type?.GetField(name, Any | BindingFlags.DeclaredOnly);
		}

		public static MethodInfo PropertyGetter(Type type, string name)
		{
			return Property(type, name)?.GetGetMethod(true);
		}

		public static MethodInfo PropertySetter(Type type, string name)
		{
			return Property(type, name)?.GetSetMethod(true);
		}

		public static PropertyInfo Property(Type type, string name)
		{
			return type == null || string.IsNullOrEmpty(name) ? null : FindIncludingBaseTypes(type, t => t.GetProperty(name, all));
		}

		public static PropertyInfo Property(string typeName, string name)
		{
			return Property(TypeByName(typeName), name);
		}

		public static PropertyInfo Property(string typeAndMember)
		{
			SplitTypeAndMember(typeAndMember, out Type type, out string name);
			return Property(type, name);
		}

		public static MethodInfo PropertyGetter(string typeName, string name)
		{
			return PropertyGetter(TypeByName(typeName), name);
		}

		public static MethodInfo PropertyGetter(string typeAndMember)
		{
			SplitTypeAndMember(typeAndMember, out Type type, out string name);
			return PropertyGetter(type, name);
		}

		public static MethodInfo PropertySetter(string typeName, string name)
		{
			return PropertySetter(TypeByName(typeName), name);
		}

		public static MethodInfo PropertySetter(string typeAndMember)
		{
			SplitTypeAndMember(typeAndMember, out Type type, out string name);
			return PropertySetter(type, name);
		}

		public static ConstructorInfo Constructor(Type type, Type[] parameters = null)
		{
			return Constructor(type, parameters, false);
		}

		public static ConstructorInfo DeclaredConstructor(Type type, Type[] parameters = null, bool? isStatic = null)
		{
			if (type == null) return null;
			BindingFlags flags = allDeclared & ((isStatic ?? false) ? ~BindingFlags.Instance : ~BindingFlags.Static);
			return type.GetConstructor(flags, null, parameters ?? Type.EmptyTypes, null);
		}

		public static ConstructorInfo Constructor(Type type, Type[] parameters, bool? isStatic)
		{
			if (type == null) return null;
			BindingFlags flags = all & ((isStatic ?? false) ? ~BindingFlags.Instance : ~BindingFlags.Static);
			return FindIncludingBaseTypes(type, current => current.GetConstructor(flags, null, parameters ?? Type.EmptyTypes, null));
		}

		public static ConstructorInfo Constructor(Type type, Type[] parameters, bool searchForStatic) => Constructor(type, parameters, (bool?)searchForStatic);
		public static ConstructorInfo DeclaredConstructor(Type type, Type[] parameters, bool searchForStatic) => DeclaredConstructor(type, parameters, (bool?)searchForStatic);

		public static ConstructorInfo Constructor(string typeName, Type[] parameters = null, bool? isStatic = null)
		{
			return Constructor(TypeByName(typeName), parameters, isStatic);
		}

		public static PropertyInfo Indexer(Type type, Type[] parameters = null)
		{
			if (type == null) return null;
			try { return FindIncludingBaseTypes(type, t => parameters == null ? t.GetProperties(all).SingleOrDefault(p => p.GetIndexParameters().Length > 0) : t.GetProperties(all).FirstOrDefault(p => ParametersMatch(p.GetIndexParameters(), parameters))); }
			catch (InvalidOperationException ex) { throw new AmbiguousMatchException("Multiple possible indexers were found.", ex); }
		}

		public static MethodInfo IndexerGetter(Type type, Type[] parameters = null)
		{
			return Indexer(type, parameters)?.GetGetMethod(true);
		}

		public static MethodInfo IndexerSetter(Type type, Type[] parameters = null)
		{
			return Indexer(type, parameters)?.GetSetMethod(true);
		}

		public static MethodInfo EnumeratorMoveNext(MethodBase method)
		{
			var attribute = method?.GetCustomAttributes(typeof(System.Runtime.CompilerServices.IteratorStateMachineAttribute), false).FirstOrDefault() as System.Runtime.CompilerServices.IteratorStateMachineAttribute;
			return attribute == null ? IteratorBodyLookup.MoveNext(method) : Method(attribute.StateMachineType, "MoveNext");
		}

		public static MethodInfo AsyncMoveNext(MethodBase method)
		{
			var attribute = method?.GetCustomAttributes(typeof(System.Runtime.CompilerServices.AsyncStateMachineAttribute), false).FirstOrDefault() as System.Runtime.CompilerServices.AsyncStateMachineAttribute;
			return attribute == null ? null : DeclaredMethod(attribute.StateMachineType, "MoveNext");
		}

		public static IEnumerable<Assembly> AllAssemblies()
		{
			return AppDomain.CurrentDomain.GetAssemblies().Where(assembly => !assembly.FullName.StartsWith("Microsoft.VisualStudio"));
		}

		public static IEnumerable<Type> AllTypes()
		{
			return AllAssemblies().SelectMany(GetTypesFromAssembly);
		}

		public static Type TypeSearch(Regex regex, bool invalidateCache = false)
		{
			if (typeCache == null || invalidateCache) typeCache = AllTypes().ToArray();
			return typeCache.FirstOrDefault(type => type.FullName != null && regex.IsMatch(type.FullName)) ?? typeCache.FirstOrDefault(type => regex.IsMatch(type.Name));
		}

		public static Type Inner(Type type, string name)
		{
			return type == null || string.IsNullOrEmpty(name) ? null : FindIncludingBaseTypes(type, t => t.GetNestedType(name, all));
		}

		public static Type[] GetTypes(object[] objects)
		{
			return (objects ?? Array.Empty<object>()).Select(value => value?.GetType() ?? typeof(object)).ToArray();
		}

		private static IEnumerable<ConstructorInfo> GetConstructors(Type type, bool declaredOnly, bool? isStatic)
		{
			if (type == null) return Enumerable.Empty<ConstructorInfo>();
			BindingFlags flags = Any | (declaredOnly ? BindingFlags.DeclaredOnly : 0);
			return type.GetConstructors(flags).Where(constructor => !isStatic.HasValue || constructor.IsStatic == isStatic.Value);
		}

		private static bool ParametersMatch(ParameterInfo[] actual, Type[] expected)
		{
			if (expected == null) return true;
			return actual.Length == expected.Length && actual.Select(parameter => parameter.ParameterType).SequenceEqual(expected);
		}

		private static void SplitTypeAndMember(string value, out Type type, out string member)
		{
			type = null;
			member = value;
			if (string.IsNullOrEmpty(value)) return;
			int separator = value.LastIndexOf(':');
			if (separator < 0) separator = value.LastIndexOf('.');
			if (separator > 0)
			{
				type = TypeByName(value.Substring(0, separator));
				member = value.Substring(separator + 1);
			}
		}
	}

	public enum ExceptionBlockType
	{
		BeginExceptionBlock,
		BeginCatchBlock,
		BeginExceptFilterBlock,
		BeginFinallyBlock,
		BeginFaultBlock,
		EndExceptionBlock
	}

	public readonly struct ExceptionBlock
	{
		public ExceptionBlockType blockType { get; }
		public Type catchType { get; }

		public ExceptionBlock(ExceptionBlockType blockType, Type catchType = null)
		{
			this.blockType = blockType;
			this.catchType = catchType;
		}
	}

	public class CodeInstruction
	{
		public OpCode opcode;
		public object operand;
		public List<Label> labels;
		public List<ExceptionBlock> blocks;

		public CodeInstruction(OpCode opcode, object operand = null)
		{
			this.opcode = opcode;
			this.operand = operand;
			labels = new List<Label>();
			blocks = new List<ExceptionBlock>();
		}

		public CodeInstruction(CodeInstruction instruction)
		{
			opcode = instruction.opcode;
			operand = instruction.operand;
			labels = new List<Label>(instruction.labels ?? new List<Label>());
			blocks = new List<ExceptionBlock>(instruction.blocks ?? new List<ExceptionBlock>());
		}

		public CodeInstruction Clone()
		{
			return new CodeInstruction(opcode, operand);
		}

		public CodeInstruction Clone(OpCode newOpcode)
		{
			CodeInstruction clone = Clone();
			clone.opcode = newOpcode;
			return clone;
		}

		public CodeInstruction Clone(object newOperand)
		{
			CodeInstruction clone = Clone();
			clone.operand = newOperand;
			return clone;
		}

		public static CodeInstruction Call(Type type, string name, Type[] parameters = null, Type[] generics = null)
		{
			MethodInfo method = AccessTools.Method(type, name, parameters, generics);
			if (method == null) throw new ArgumentException("No method found for " + type + ":" + name);
			return new CodeInstruction(OpCodes.Call, method);
		}

		public static CodeInstruction Call(string typeName, Type[] parameters = null, Type[] generics = null)
		{
			MethodInfo method = AccessTools.Method(typeName, parameters, generics);
			if (method == null) throw new ArgumentException("No method found for " + typeName);
			return new CodeInstruction(OpCodes.Call, method);
		}

		public static CodeInstruction Call(LambdaExpression expression)
		{
			return new CodeInstruction(OpCodes.Call, ExtractMethod(expression));
		}

		public static CodeInstruction Call(Expression<Action> expression)
		{
			return Call((LambdaExpression)expression);
		}

		public static CodeInstruction Call<T>(Expression<Action<T>> expression)
		{
			return Call((LambdaExpression)expression);
		}

		public static CodeInstruction Call<T, TResult>(Expression<Func<T, TResult>> expression)
		{
			return Call((LambdaExpression)expression);
		}

		public static CodeInstruction CallClosure<T>(T closure)
		{
			Delegate target = closure as Delegate;
			if (target == null) throw new ArgumentException("A delegate is required.", nameof(closure));
			if (target.GetInvocationList().Length != 1) throw new NotSupportedException("HarmonyAot CallClosure requires a single delegate target.");
			return new CodeInstruction(OpCodes.Call, target.Method.IsStatic && target.Target == null ? (object)target.Method : target);
		}

		public static CodeInstruction LoadField(Type type, string name, bool useAddress = false)
		{
			FieldInfo field = AccessTools.Field(type, name);
			if (field == null) throw new ArgumentException("No field found for " + type + " and " + name);
			return new CodeInstruction(useAddress ? (field.IsStatic ? OpCodes.Ldsflda : OpCodes.Ldflda) : (field.IsStatic ? OpCodes.Ldsfld : OpCodes.Ldfld), field);
		}

		public static CodeInstruction StoreField(Type type, string name)
		{
			FieldInfo field = AccessTools.Field(type, name);
			if (field == null) throw new ArgumentException("No field found for " + type + " and " + name);
			return new CodeInstruction(field.IsStatic ? OpCodes.Stsfld : OpCodes.Stfld, field);
		}

		public static CodeInstruction LoadLocal(int index, bool useAddress = false)
		{
			if (useAddress) return index < 256 ? new CodeInstruction(OpCodes.Ldloca_S, Convert.ToByte(index)) : new CodeInstruction(OpCodes.Ldloca, index);
			switch (index) { case 0: return new CodeInstruction(OpCodes.Ldloc_0); case 1: return new CodeInstruction(OpCodes.Ldloc_1); case 2: return new CodeInstruction(OpCodes.Ldloc_2); case 3: return new CodeInstruction(OpCodes.Ldloc_3); }
			return index < 256 ? new CodeInstruction(OpCodes.Ldloc_S, Convert.ToByte(index)) : new CodeInstruction(OpCodes.Ldloc, index);
		}

		public static CodeInstruction StoreLocal(int index)
		{
			switch (index) { case 0: return new CodeInstruction(OpCodes.Stloc_0); case 1: return new CodeInstruction(OpCodes.Stloc_1); case 2: return new CodeInstruction(OpCodes.Stloc_2); case 3: return new CodeInstruction(OpCodes.Stloc_3); }
			return index < 256 ? new CodeInstruction(OpCodes.Stloc_S, Convert.ToByte(index)) : new CodeInstruction(OpCodes.Stloc, index);
		}

		public static CodeInstruction LoadArgument(int index, bool useAddress = false)
		{
			if (useAddress) return index < 256 ? new CodeInstruction(OpCodes.Ldarga_S, Convert.ToByte(index)) : new CodeInstruction(OpCodes.Ldarga, index);
			switch (index) { case 0: return new CodeInstruction(OpCodes.Ldarg_0); case 1: return new CodeInstruction(OpCodes.Ldarg_1); case 2: return new CodeInstruction(OpCodes.Ldarg_2); case 3: return new CodeInstruction(OpCodes.Ldarg_3); }
			return index < 256 ? new CodeInstruction(OpCodes.Ldarg_S, Convert.ToByte(index)) : new CodeInstruction(OpCodes.Ldarg, index);
		}

		public static CodeInstruction StoreArgument(int index)
		{
			return index < 256 ? new CodeInstruction(OpCodes.Starg_S, Convert.ToByte(index)) : new CodeInstruction(OpCodes.Starg, index);
		}

		private static MethodInfo ExtractMethod(LambdaExpression expression)
		{
			return (expression?.Body as MethodCallExpression)?.Method;
		}

		public CodeInstruction MoveLabelsFrom(CodeInstruction instruction)
		{
			if (instruction?.labels != null)
			{
				labels.AddRange(instruction.labels);
				instruction.labels.Clear();
			}
			return this;
		}

		public CodeInstruction MoveLabelsTo(CodeInstruction instruction)
		{
			if (instruction != null)
			{
				instruction.MoveLabelsFrom(this);
			}
			return this;
		}

		public CodeInstruction MoveBlocksFrom(CodeInstruction instruction)
		{
			if (instruction?.blocks != null)
			{
				blocks.AddRange(instruction.blocks);
				instruction.blocks.Clear();
			}
			return this;
		}

		public CodeInstruction MoveBlocksTo(CodeInstruction instruction)
		{
			if (instruction != null)
			{
				instruction.MoveBlocksFrom(this);
			}
			return this;
		}

		public bool Is(OpCode code)
		{
			return opcode == code;
		}

		public bool Is(OpCode code, object value)
		{
			return opcode == code && Equals(operand, value);
		}

		public bool Is(OpCode code, MemberInfo member)
		{
			return opcode == code && Equals(operand, member);
		}

		public bool OperandIs(object value)
		{
			return Equals(operand, value);
		}

		public bool OperandIs(MemberInfo member)
		{
			return Equals(operand, member);
		}

		public bool IsValid()
		{
			return opcode.Size > 0;
		}

		public bool Calls(MethodInfo method)
		{
			if (method == null) throw new ArgumentNullException(nameof(method));
			return (opcode == OpCodes.Call || opcode == OpCodes.Callvirt) && Equals(operand, method);
		}

		public bool LoadsField(FieldInfo field)
		{
			return (opcode == OpCodes.Ldfld || opcode == OpCodes.Ldflda || opcode == OpCodes.Ldsfld || opcode == OpCodes.Ldsflda) && Equals(operand, field);
		}

		public bool LoadsField(FieldInfo field, bool useAddress)
		{
			return LoadsField(field) && (useAddress ? opcode == OpCodes.Ldflda || opcode == OpCodes.Ldsflda : opcode == OpCodes.Ldfld || opcode == OpCodes.Ldsfld);
		}

		public bool StoresField(FieldInfo field)
		{
			return (opcode == OpCodes.Stfld || opcode == OpCodes.Stsfld) && Equals(operand, field);
		}

		public bool Branches(Label label)
		{
			return (opcode.FlowControl == FlowControl.Branch || opcode.FlowControl == FlowControl.Cond_Branch) && operand is Label target && target.Equals(label);
		}

		public bool Branches(out Label? label)
		{
			if ((opcode.FlowControl == FlowControl.Branch || opcode.FlowControl == FlowControl.Cond_Branch) && operand is Label branch)
			{
				label = branch;
				return true;
			}
			label = null;
			return false;
		}

		public CodeInstruction WithLabels(params Label[] values)
		{
			if (values != null)
			{
				labels.AddRange(values);
			}
			return this;
		}

		public CodeInstruction WithLabels(IEnumerable<Label> values)
		{
			if (values != null) labels.AddRange(values);
			return this;
		}

		public CodeInstruction WithBlocks(params ExceptionBlock[] values)
		{
			if (values != null) blocks.AddRange(values);
			return this;
		}

		public CodeInstruction WithBlocks(IEnumerable<ExceptionBlock> values)
		{
			if (values != null) blocks.AddRange(values);
			return this;
		}

		public List<Label> ExtractLabels()
		{
			List<Label> result = new List<Label>(labels);
			labels.Clear();
			return result;
		}

		public List<ExceptionBlock> ExtractBlocks()
		{
			List<ExceptionBlock> result = new List<ExceptionBlock>(blocks);
			blocks.Clear();
			return result;
		}

		public CodeInstruction MoveLabelsFrom(CodeInstruction instruction, bool clearSource)
		{
			MoveLabelsFrom(instruction);
			if (clearSource && instruction != null) instruction.labels.Clear();
			return this;
		}

		public bool LoadsConstant(object value)
		{
			if (operand != null && Equals(operand, value))
			{
				return true;
			}
			if (value is int integer)
			{
				return integer == -1 && opcode == OpCodes.Ldc_I4_M1 ||
					integer == 0 && opcode == OpCodes.Ldc_I4_0 ||
					integer == 1 && opcode == OpCodes.Ldc_I4_1 ||
					integer == 2 && opcode == OpCodes.Ldc_I4_2 ||
					integer == 3 && opcode == OpCodes.Ldc_I4_3 ||
					integer == 4 && opcode == OpCodes.Ldc_I4_4 ||
					integer == 5 && opcode == OpCodes.Ldc_I4_5 ||
					integer == 6 && opcode == OpCodes.Ldc_I4_6 ||
					integer == 7 && opcode == OpCodes.Ldc_I4_7 ||
					integer == 8 && opcode == OpCodes.Ldc_I4_8;
			}
			return false;
		}

		public bool LoadsConstant() => opcode == OpCodes.Ldstr || (opcode.Name != null && opcode.Name.StartsWith("ldc.", StringComparison.Ordinal));
		public bool LoadsConstant(long value)
		{
			if (value == -1 && opcode == OpCodes.Ldc_I4_M1 || value == 0 && opcode == OpCodes.Ldc_I4_0 || value == 1 && opcode == OpCodes.Ldc_I4_1 || value == 2 && opcode == OpCodes.Ldc_I4_2 || value == 3 && opcode == OpCodes.Ldc_I4_3 || value == 4 && opcode == OpCodes.Ldc_I4_4 || value == 5 && opcode == OpCodes.Ldc_I4_5 || value == 6 && opcode == OpCodes.Ldc_I4_6 || value == 7 && opcode == OpCodes.Ldc_I4_7 || value == 8 && opcode == OpCodes.Ldc_I4_8) return true;
			return (opcode == OpCodes.Ldc_I4 || opcode == OpCodes.Ldc_I4_S || opcode == OpCodes.Ldc_I8) && Convert.ToInt64(operand) == value;
		}
		public bool LoadsConstant(double value) => (opcode == OpCodes.Ldc_R4 || opcode == OpCodes.Ldc_R8) && Convert.ToDouble(operand) == value;
		public bool LoadsConstant(Enum value) => LoadsConstant(Convert.ToInt64(value));
		public bool LoadsConstant(string value) => opcode == OpCodes.Ldstr && Convert.ToString(operand) == value;
	}

	public static class CodeInstructionExtensions
	{
		public static bool IsValid(this OpCode opcode) => opcode.Size > 0;
		public static bool OperandIs(CodeInstruction instruction, object value) => instruction != null && instruction.OperandIs(value);
		public static bool OperandIs(CodeInstruction instruction, MemberInfo value) => instruction != null && instruction.OperandIs(value);
		public static bool Is(CodeInstruction instruction, OpCode opcode, object value) => instruction != null && instruction.Is(opcode, value);
		public static bool Is(CodeInstruction instruction, OpCode opcode, MemberInfo value) => instruction != null && instruction.Is(opcode, value);
		public static bool Calls(CodeInstruction instruction, MethodInfo method) => instruction != null && instruction.Calls(method);
		public static bool LoadsConstant(CodeInstruction instruction) => instruction != null && instruction.LoadsConstant();
		public static bool LoadsConstant(CodeInstruction instruction, long value) => instruction != null && instruction.LoadsConstant(value);
		public static bool LoadsConstant(CodeInstruction instruction, double value) => instruction != null && instruction.LoadsConstant(value);
		public static bool LoadsConstant(CodeInstruction instruction, Enum value) => instruction != null && instruction.LoadsConstant(value);
		public static bool LoadsConstant(CodeInstruction instruction, string value) => instruction != null && instruction.LoadsConstant(value);
		public static bool LoadsField(CodeInstruction instruction, FieldInfo field, bool useAddress = false) => instruction != null && instruction.LoadsField(field, useAddress);
		public static bool StoresField(CodeInstruction instruction, FieldInfo field) => instruction != null && instruction.StoresField(field);
		public static bool Branches(this CodeInstruction instruction, out Label? label) => instruction.Branches(out label);
		public static CodeInstruction WithLabels(CodeInstruction instruction, IEnumerable<Label> labels) => instruction?.WithLabels(labels);
		public static CodeInstruction WithBlocks(CodeInstruction instruction, IEnumerable<ExceptionBlock> blocks) => instruction?.WithBlocks(blocks);
		public static List<Label> ExtractLabels(CodeInstruction instruction) => instruction?.ExtractLabels() ?? new List<Label>();
		public static List<ExceptionBlock> ExtractBlocks(CodeInstruction instruction) => instruction?.ExtractBlocks() ?? new List<ExceptionBlock>();
		public static CodeInstruction MoveLabelsTo(CodeInstruction source, CodeInstruction destination) => source?.MoveLabelsTo(destination);
		public static CodeInstruction MoveLabelsFrom(CodeInstruction destination, CodeInstruction source) => destination?.MoveLabelsFrom(source);
		public static CodeInstruction MoveBlocksTo(CodeInstruction source, CodeInstruction destination) => source?.MoveBlocksTo(destination);
		public static CodeInstruction MoveBlocksFrom(CodeInstruction destination, CodeInstruction source) => destination?.MoveBlocksFrom(source);
	}

	public static class CodeInstructionsExtensions
	{
		public static bool Matches(IEnumerable<CodeInstruction> instructions, params CodeMatch[] matches)
		{
			List<CodeInstruction> values = (instructions ?? Enumerable.Empty<CodeInstruction>()).ToList();
			if (values.Count != (matches?.Length ?? 0)) return false;
			for (int i = 0; i < values.Count; i++) if (matches[i] == null || !matches[i].Matches(values, values[i])) return false;
			return true;
		}
	}

	// Adapted from Harmony 2.3.6.0, Copyright Andreas Pardeike, MIT license.
	public class CodeMatch : CodeInstruction
	{
		public Func<CodeInstruction, bool> predicate;
		public string name;
		public HashSet<OpCode> opcodeSet = new HashSet<OpCode>();
		public List<object> operands = new List<object>();
		public List<int> jumpsFrom = new List<int>();
		public List<int> jumpsTo = new List<int>();

		public List<OpCode> opcodes
		{
			get { return (opcodeSet ?? new HashSet<OpCode>()).ToList(); }
			set { opcodeSet = value == null ? null : new HashSet<OpCode>(value); }
		}

		public CodeMatch(OpCode? opcode = null, object operand = null, string name = null) : base(opcode ?? default(OpCode), operand)
		{
			if (opcode.HasValue) opcodeSet.Add(opcode.Value);
			if (operand != null) operands.Add(operand);
			this.name = name;
		}

		public CodeMatch(CodeInstruction instruction, string name = null)
			: this(instruction?.opcode, instruction?.operand, name)
		{
		}

		public CodeMatch(Func<CodeInstruction, bool> predicate, string name = null) : base(default(OpCode))
		{
			this.predicate = predicate;
			this.name = name;
		}

		public CodeMatch(Expression<Action> expression, string name = null) : base(default(OpCode))
		{
			this.name = name;
			MethodInfo method = CallsMethod(expression);
			predicate = instruction => instruction != null && instruction.Calls(method);
		}

		public CodeMatch(LambdaExpression expression, string name = null) : base(default(OpCode))
		{
			this.name = name;
			MethodInfo method = CallsMethod(expression);
			predicate = instruction => instruction != null && instruction.Calls(method);
		}

		public static CodeMatch WithOpcodes(HashSet<OpCode> opcodes, object operand = null, string name = null)
		{
			return new CodeMatch(null, operand, name) { opcodeSet = opcodes };
		}

		public static CodeMatch IsLdarg(int? index = null)
		{
			return MatchLoadStore(index, false, false);
		}

		public static CodeMatch IsLdarga(int? index = null)
		{
			return MatchLoadStore(index, false, true);
		}

		public static CodeMatch IsStarg(int? index = null)
		{
			return MatchLoadStore(index, true, false);
		}

		public static CodeMatch IsLdloc(LocalBuilder local = null)
		{
			return new CodeMatch(instruction => IsLocalOpcode(instruction.opcode, false, false) && (local == null || InstructionIndex(instruction) == local.LocalIndex));
		}

		public static CodeMatch IsStloc(LocalBuilder local = null)
		{
			return new CodeMatch(instruction => IsLocalOpcode(instruction.opcode, true, false) && (local == null || InstructionIndex(instruction) == local.LocalIndex));
		}

		public new static CodeMatch Calls(MethodInfo method)
		{
			return new CodeMatch(instruction => instruction != null && instruction.Calls(method));
		}

		public static CodeMatch Calls(Expression<Action> expression)
		{
			return Calls(CallsMethod(expression));
		}

		public static CodeMatch Calls(LambdaExpression expression)
		{
			return Calls(CallsMethod(expression));
		}

		public new static CodeMatch LoadsConstant()
		{
			return new CodeMatch(instruction => instruction != null && instruction.LoadsConstant());
		}

		public new static CodeMatch LoadsConstant(long value)
		{
			return new CodeMatch(instruction => instruction != null && instruction.LoadsConstant(value));
		}

		public new static CodeMatch LoadsConstant(double value)
		{
			return new CodeMatch(instruction => instruction != null && instruction.LoadsConstant(value));
		}

		public new static CodeMatch LoadsConstant(Enum value)
		{
			return new CodeMatch(instruction => instruction != null && instruction.LoadsConstant(value));
		}

		public new static CodeMatch LoadsConstant(string value)
		{
			return new CodeMatch(instruction => instruction != null && instruction.LoadsConstant(value));
		}

		public new static CodeMatch LoadsField(FieldInfo field, bool useAddress = false)
		{
			return new CodeMatch(instruction => instruction != null && instruction.LoadsField(field, useAddress));
		}

		public new static CodeMatch StoresField(FieldInfo field)
		{
			return new CodeMatch(instruction => instruction != null && instruction.StoresField(field));
		}

		public static CodeMatch LoadsLocal(bool useAddress = false, string name = null)
		{
			return new CodeMatch(instruction => instruction != null && IsLocalOpcode(instruction.opcode, false, useAddress), name);
		}

		public static CodeMatch StoresLocal(string name = null)
		{
			return new CodeMatch(instruction => instruction != null && IsLocalOpcode(instruction.opcode, true, false), name);
		}

		public static CodeMatch LoadsArgument(bool useAddress = false, string name = null)
		{
			return new CodeMatch(instruction => instruction != null && IsArgumentOpcode(instruction.opcode, false, useAddress), name);
		}

		public static CodeMatch StoresArgument(string name = null)
		{
			return new CodeMatch(instruction => instruction != null && IsArgumentOpcode(instruction.opcode, true, false), name);
		}

		public static CodeMatch Branches(string name = null)
		{
			return new CodeMatch(instruction => instruction != null && (instruction.opcode.FlowControl == FlowControl.Branch || instruction.opcode.FlowControl == FlowControl.Cond_Branch) && instruction.opcode != OpCodes.Switch, name);
		}

		public bool Matches(CodeInstruction instruction) => Matches(new List<CodeInstruction> { instruction }, instruction);

		internal bool Matches(List<CodeInstruction> codes, CodeInstruction instruction)
		{
			if (predicate != null) return predicate(instruction);
			if (opcodeSet.Count > 0 && !opcodeSet.Contains(instruction.opcode)) return false;
			if (operands.Count > 0 && !operands.Contains(instruction.operand)) return false;
			if (labels.Count > 0 && !labels.Intersect(instruction.labels).Any()) return false;
			if (blocks.Count > 0 && !blocks.Intersect(instruction.blocks).Any()) return false;
			if (jumpsFrom.Count > 0 && !jumpsFrom.Select(index => codes[index].operand).OfType<Label>().Intersect(instruction.labels).Any()) return false;
			if (jumpsTo.Count > 0 && (!(instruction.operand is Label) || !jumpsTo.Any(index => codes[index].labels.Contains((Label)instruction.operand)))) return false;
			return true;
		}

		private static CodeMatch MatchLoadStore(int? index, bool store, bool address)
		{
			return new CodeMatch(instruction => instruction != null && IsArgumentOpcode(instruction.opcode, store, address) && (!index.HasValue || InstructionIndex(instruction) == index.Value));
		}

		private static int InstructionIndex(CodeInstruction instruction)
		{
			string op = instruction.opcode.Name;
			if (op.EndsWith(".0", StringComparison.Ordinal)) return 0;
			if (op.EndsWith(".1", StringComparison.Ordinal)) return 1;
			if (op.EndsWith(".2", StringComparison.Ordinal)) return 2;
			if (op.EndsWith(".3", StringComparison.Ordinal)) return 3;
			if (instruction.operand is LocalBuilder local) return local.LocalIndex;
			if (instruction.operand is ParameterInfo parameter) return parameter.Position;
			return Convert.ToInt32(instruction.operand);
		}

		private static MethodInfo CallsMethod(LambdaExpression expression)
		{
			return (expression?.Body as MethodCallExpression)?.Method;
		}

		private static bool IsLocalOpcode(OpCode opcode, bool store, bool address)
		{
			string name = opcode.Name ?? string.Empty;
			return name.StartsWith(store ? "stloc" : address ? "ldloca" : "ldloc", StringComparison.Ordinal) && (store || address || !name.StartsWith("ldloca", StringComparison.Ordinal));
		}

		private static bool IsArgumentOpcode(OpCode opcode, bool store, bool address)
		{
			string name = opcode.Name ?? string.Empty;
			return name.StartsWith(store ? "starg" : address ? "ldarga" : "ldarg", StringComparison.Ordinal) && (store || address || !name.StartsWith("ldarga", StringComparison.Ordinal));
		}
	}

	public sealed class CodeMatcher
	{
		private readonly List<CodeInstruction> _instructions;
		private readonly ILGenerator _generator;
		private int _pos;
		private Dictionary<string, CodeInstruction> _matches = new Dictionary<string, CodeInstruction>();
		private Func<CodeMatcher> _lastMatch;
		private string _lastError;
		public CodeMatcher() { _instructions = new List<CodeInstruction>(); _pos = -1; }

		public CodeMatcher(IEnumerable<CodeInstruction> instructions)
			: this(instructions, null)
		{
		}

		public CodeMatcher(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
		{
			_instructions = instructions.Select(instruction => new CodeInstruction(instruction)).ToList();
			_generator = generator;
			_pos = -1;
		}

		public int Pos => _pos;
		public int Length => _instructions.Count;
		public int Remaining => _instructions.Count - Math.Max(0, _pos);
		public bool IsValid => _pos >= 0 && _pos < _instructions.Count;
		public bool IsInvalid => !IsValid;
		public CodeInstruction Instruction => _instructions[_pos];
		public ref OpCode Opcode => ref _instructions[_pos].opcode;
		public ref object Operand => ref _instructions[_pos].operand;
		public ref List<Label> Labels => ref _instructions[_pos].labels;
		public ref List<ExceptionBlock> Blocks => ref _instructions[_pos].blocks;
		public List<CodeInstruction> Instructions() => _instructions;
		public CodeInstruction InstructionAt(int offset) => _instructions[_pos + offset];
		public IEnumerable<CodeInstruction> InstructionEnumeration() => _instructions;
		public List<CodeInstruction> Instructions(int count)
		{
			if (_pos < 0 || _pos + count > Length) throw new InvalidOperationException("Cannot retrieve instructions: range is out-of-bounds.");
			return _instructions.GetRange(_pos, count).Select(instruction => new CodeInstruction(instruction)).ToList();
		}
		public List<CodeInstruction> InstructionsInRange(int start, int end)
		{
			if (start > end) { int temp = start; start = end; end = temp; }
			if (start < 0 || end >= Length) throw new InvalidOperationException("Cannot retrieve instructions: range is out-of-bounds.");
			return _instructions.GetRange(start, end - start + 1).Select(instruction => new CodeInstruction(instruction)).ToList();
		}
		public List<CodeInstruction> InstructionsWithOffsets(int start, int end) => InstructionsInRange(_pos + start, _pos + end);

		public CodeMatcher Clone()
		{
			CodeMatcher clone = new CodeMatcher(_instructions, _generator);
			clone._pos = _pos;
			clone._matches = _matches;
			clone._lastMatch = _lastMatch;
			clone._lastError = _lastError;
			return clone;
		}

		public CodeMatcher Start()
		{
			_pos = 0;
			return this;
		}

		public CodeMatcher End()
		{
			_pos = _instructions.Count - 1;
			return this;
		}

		public CodeMatcher Advance(int count)
		{
			_pos += count;
			if (IsInvalid) _pos = count > 0 ? Length : -1;
			return this;
		}

		public CodeMatcher MatchForward(bool useEnd, params CodeMatch[] matches) => Match(matches, 1, useEnd, false);

		public CodeMatcher MatchStartForward(params CodeMatch[] matches)
		{
			return MatchForward(false, matches);
		}

		public CodeMatcher MatchEndForward(params CodeMatch[] matches)
		{
			return MatchForward(true, matches);
		}

		public CodeMatcher SearchForward(Func<CodeInstruction, bool> predicate)
		{
			for (int i = Math.Max(0, _pos); i < _instructions.Count; i++)
			{
				if (predicate != null && predicate(_instructions[i]))
				{
					_pos = i;
					return this;
				}
			}
			_pos = _instructions.Count;
			return this;
		}

		public CodeMatcher SearchBackwards(Func<CodeInstruction, bool> predicate)
		{
			for (int i = Math.Min(_instructions.Count - 1, _pos); i >= 0; i--)
			{
				if (predicate != null && predicate(_instructions[i]))
				{
					_pos = i;
					return this;
				}
			}
			_pos = -1;
			return this;
		}

		public CodeMatcher MatchStartBackwards(params CodeMatch[] matches)
		{
			return Match(matches, -1, false, false);
		}

		public CodeMatcher MatchEndBackwards(params CodeMatch[] matches)
		{
			return Match(matches, -1, true, false);
		}
		public CodeMatcher PrepareMatchStartForward(params CodeMatch[] matches) => Match(matches, 1, false, true);
		public CodeMatcher PrepareMatchEndForward(params CodeMatch[] matches) => Match(matches, 1, true, true);
		public CodeMatcher PrepareMatchStartBackwards(params CodeMatch[] matches) => Match(matches, -1, false, true);
		public CodeMatcher PrepareMatchEndBackwards(params CodeMatch[] matches) => Match(matches, -1, true, true);

		public CodeMatcher ThrowIfInvalid(string explanation = null)
		{
			if (IsInvalid)
			{
				throw new InvalidOperationException(explanation ?? "CodeMatcher did not find a matching instruction.");
			}
			return this;
		}

		public CodeMatcher ThrowIfNotMatchForward(string explanation, params CodeMatch[] matches)
		{
			return ThrowIfNotMatchDirection(explanation, 1, matches);
		}

		public CodeMatcher ThrowIfNotMatch(string explanation, params CodeMatch[] matches)
		{
			ThrowIfInvalid(explanation);
			if (!MatchSequence(_pos, matches)) throw new InvalidOperationException(explanation + " - Match failed");
			return this;
		}

		public CodeMatcher ThrowIfNotMatchBack(string explanation, params CodeMatch[] matches)
		{
			return ThrowIfNotMatchDirection(explanation, -1, matches);
		}

		public CodeMatcher ThrowIfFalse(string explanation, Func<CodeMatcher, bool> condition)
		{
			if (condition == null || !condition(this)) throw new InvalidOperationException(explanation);
			return this;
		}

		public bool ReportFailure(MethodBase original, Action<string> logger = null)
		{
			if (IsValid) return false;
			logger?.Invoke("CodeMatcher did not find a matching instruction in " + original + ".");
			return true;
		}

		public CodeMatcher SetInstruction(CodeInstruction instruction)
		{
			if (IsInvalid) throw new InvalidOperationException("Cannot set instruction at invalid position.");
			_instructions[_pos] = instruction;
			return this;
		}

		public CodeMatcher SetInstructionAndAdvance(CodeInstruction instruction)
		{
			SetInstruction(instruction);
			_pos++;
			return this;
		}

		public CodeMatcher Set(OpCode opcode, object operand)
		{
			if (IsInvalid) throw new InvalidOperationException("Cannot set values at invalid position.");
			_instructions[_pos].opcode = opcode;
			_instructions[_pos].operand = operand;
			return this;
		}

		public CodeMatcher SetAndAdvance(OpCode opcode, object operand)
		{
			Set(opcode, operand);
			_pos++;
			return this;
		}

		public CodeMatcher SetOpcodeAndAdvance(OpCode opcode)
		{
			if (IsInvalid) throw new InvalidOperationException("Cannot set values at invalid position.");
			Opcode = opcode;
			_pos++;
			return this;
		}

		public CodeMatcher SetOperandAndAdvance(object operand)
		{
			if (IsInvalid) throw new InvalidOperationException("Cannot set values at invalid position.");
			Operand = operand;
			_pos++;
			return this;
		}

		public CodeMatcher Insert(params CodeInstruction[] instructions)
		{
			if (IsInvalid) throw new InvalidOperationException("Cannot insert instructions at invalid position.");
			_instructions.InsertRange(_pos, instructions);
			return this;
		}

		public CodeMatcher Insert(IEnumerable<CodeInstruction> instructions)
		{
			return Insert((instructions ?? Enumerable.Empty<CodeInstruction>()).ToArray());
		}

		public CodeMatcher InsertAndAdvance(params CodeInstruction[] instructions)
		{
			Insert(instructions);
			_pos += instructions.Length;
			return this;
		}

		public CodeMatcher InsertAndAdvance(IEnumerable<CodeInstruction> instructions)
		{
			foreach (CodeInstruction instruction in instructions) { Insert(instruction); _pos++; }
			return this;
		}

		public CodeMatcher InsertAfter(params CodeInstruction[] instructions)
		{
			if (IsInvalid) throw new InvalidOperationException("Cannot insert instructions at invalid position.");
			_instructions.InsertRange(_pos + 1, instructions);
			return this;
		}

		public CodeMatcher InsertAfter(IEnumerable<CodeInstruction> instructions)
		{
			return InsertAfter((instructions ?? Enumerable.Empty<CodeInstruction>()).ToArray());
		}

		public CodeMatcher InsertAfterAndAdvance(params CodeInstruction[] instructions)
		{
			int count = instructions?.Length ?? 0;
			InsertAfter(instructions);
			_pos += count;
			return this;
		}

		public CodeMatcher InsertAfterAndAdvance(IEnumerable<CodeInstruction> instructions)
		{
			return InsertAfterAndAdvance((instructions ?? Enumerable.Empty<CodeInstruction>()).ToArray());
		}

		public CodeMatcher InsertBranch(OpCode opcode, int destination)
		{
			CreateLabelAt(destination, out Label label);
			return Insert(new CodeInstruction(opcode, label));
		}

		public CodeMatcher InsertBranchAndAdvance(OpCode opcode, int destination)
		{
			InsertBranch(opcode, destination);
			_pos++;
			return this;
		}

		public CodeMatcher InsertBranchAfter(OpCode opcode, int destination)
		{
			if (IsInvalid) throw new InvalidOperationException("Cannot insert instructions at invalid position.");
			CreateLabelAt(destination, out Label label);
			return InsertAfter(new CodeInstruction(opcode, label));
		}

		public CodeMatcher InsertBranchAfterAndAdvance(OpCode opcode, int destination)
		{
			InsertBranchAfter(opcode, destination);
			_pos++;
			return this;
		}

		public CodeMatcher RemoveInstructions(int count)
		{
			if (IsInvalid || _pos + count > Length) throw new InvalidOperationException("Cannot remove instructions from an invalid or out-of-range position.");
			_instructions.RemoveRange(_pos, count);
			return this;
		}

		public CodeMatcher RemoveInstruction()
		{
			return RemoveInstructions(1);
		}

		public CodeMatcher RemoveInstructionsInRange(int startInclusive, int endExclusive)
		{
			if (startInclusive > endExclusive) { int temp = startInclusive; startInclusive = endExclusive; endExclusive = temp; }
			_instructions.RemoveRange(startInclusive, endExclusive - startInclusive + 1);
			return this;
		}

		public CodeMatcher RemoveInstructionsWithOffsets(int startInclusive, int endExclusive)
		{
			return RemoveInstructionsInRange(_pos + startInclusive, _pos + endExclusive);
		}

		public CodeMatcher AddLabels(IEnumerable<Label> values)
		{
			Labels.AddRange(values);
			return this;
		}

		public CodeMatcher AddLabelsAt(int index, IEnumerable<Label> values)
		{
			if (index < 0 || index >= Length) throw new InvalidOperationException("Cannot add labels at invalid position.");
			_instructions[index].labels.AddRange(values);
			return this;
		}

		public CodeMatcher DefineLabel(out Label label)
		{
			if (_generator == null) throw new InvalidOperationException("Generator must be provided to use this method");
			label = _generator.DefineLabel();
			return this;
		}

		public CodeMatcher CreateLabel(out Label label)
		{
			DefineLabel(out label);
			Labels.Add(label);
			return this;
		}

		public CodeMatcher CreateLabelAt(int index, out Label label)
		{
			DefineLabel(out label);
			AddLabelsAt(index, new[] { label });
			return this;
		}

		public CodeMatcher CreateLabelWithOffsets(int index, out Label label)
		{
			return CreateLabelAt(_pos + index, out label);
		}

		public CodeMatcher SetJumpTo(OpCode opcode, int destination, out Label label)
		{
			CreateLabelAt(destination, out label);
			return Set(opcode, label);
		}

		public CodeMatcher DeclareLocal(Type type, out LocalBuilder local)
		{
			if (_generator == null) throw new InvalidOperationException("Generator must be provided to use this method");
			local = _generator.DeclareLocal(type);
			return this;
		}

		public CodeMatcher Repeat(Action<CodeMatcher> action, Action<string> onError = null)
		{
			if (_lastMatch == null) throw new InvalidOperationException("No previous Match operation - cannot repeat");
			int count = 0;
			while (IsValid) { action(this); _lastMatch(); count++; }
			_lastMatch = null;
			if (count == 0 && onError != null) onError(_lastError);
			return this;
		}

		public List<Label> DistinctLabels(IEnumerable<CodeInstruction> instructions)
		{
			return (instructions ?? Enumerable.Empty<CodeInstruction>()).SelectMany(instruction => instruction.labels ?? new List<Label>()).Distinct().ToList();
		}

		public CodeInstruction NamedMatch(string name) => _matches[name];
		private bool MatchSequence(int start, CodeMatch[] matches)
		{
			if (start < 0) return false;
			_matches = new Dictionary<string, CodeInstruction>();
			foreach (CodeMatch match in matches)
			{
				if (start >= Length || !match.Matches(_instructions, _instructions[start])) return false;
				if (match.name != null) _matches.Add(match.name, _instructions[start]);
				start++;
			}
			return true;
		}
		private CodeMatcher Match(CodeMatch[] matches, int direction, bool useEnd, bool prepare)
		{
			_lastMatch = () => {
				while (IsValid) { if (MatchSequence(_pos, matches)) { if (useEnd) _pos += matches.Length - 1; break; } _pos += direction; }
				_lastError = IsInvalid ? "Cannot find matching sequence" : null;
				return this;
			};
			if (prepare) return this;
			_pos = Math.Max(0, _pos);
			return _lastMatch();
		}
		private CodeMatcher ThrowIfNotMatchDirection(string explanation, int direction, CodeMatch[] matches)
		{
			ThrowIfInvalid(explanation);
			int position = _pos;
			try { if (Match(matches, direction, false, false).IsInvalid) throw new InvalidOperationException(explanation + " - Match failed"); }
			finally { _pos = position; }
			return this;
		}


		public List<CodeInstruction> ToList()
		{
			return _instructions;
		}
	}

	public static class Transpilers
	{
		public static IEnumerable<CodeInstruction> NoOp(IEnumerable<CodeInstruction> instructions)
		{
			return instructions;
		}

		public static IEnumerable<CodeInstruction> MethodReplacer(this IEnumerable<CodeInstruction> instructions, MethodBase from, MethodBase to)
		{
			if (from == null) throw new ArgumentException("Unexpected null argument", nameof(from));
			if (to == null) throw new ArgumentException("Unexpected null argument", nameof(to));
			foreach (CodeInstruction instruction in instructions)
			{
				if (instruction.operand as MethodBase == from) { instruction.opcode = to.IsConstructor ? OpCodes.Newobj : OpCodes.Call; instruction.operand = to; }
				yield return instruction;
			}
		}

		public static IEnumerable<CodeInstruction> Manipulator(this IEnumerable<CodeInstruction> instructions, Func<CodeInstruction, bool> predicate, Action<CodeInstruction> action)
		{
			if (predicate == null) throw new ArgumentNullException(nameof(predicate));
			if (action == null) throw new ArgumentNullException(nameof(action));
			return instructions.Select(instruction => { if (predicate(instruction)) action(instruction); return instruction; });
		}

		public static IEnumerable<CodeInstruction> DebugLogger(this IEnumerable<CodeInstruction> instructions, string text)
		{
			yield return new CodeInstruction(OpCodes.Ldstr, text);
			yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(FileLog), nameof(FileLog.Debug)));
			foreach (CodeInstruction instruction in instructions) yield return instruction;
		}
	}

	public static class FileLog
	{
		private static readonly object sync = new object();
		private static bool logPathInitialized;
		private static string logPath;
		private static List<string> buffer = new List<string>();
		public static System.IO.StreamWriter LogWriter { get; set; }
		public static char indentChar = '\t';
		public static int indentLevel;
		public static string LogPath
		{
			get
			{
				lock (sync)
				{
					if (!logPathInitialized)
					{
						logPathInitialized = true;
						if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HARMONY_NO_LOG"))) return null;
						logPath = Environment.GetEnvironmentVariable("HARMONY_LOG_FILE");
						if (string.IsNullOrEmpty(logPath))
						{
							string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
							System.IO.Directory.CreateDirectory(desktop);
							logPath = System.IO.Path.Combine(desktop, "harmony.log.txt");
						}
					}
					return logPath;
				}
			}
		}
		private static string IndentString() => new string(indentChar, indentLevel);
		public static void ChangeIndent(int delta) { lock (sync) indentLevel = Math.Max(0, indentLevel + delta); }
		public static void LogBuffered(string str) { lock (sync) buffer.Add(IndentString() + str); }
		public static void LogBuffered(List<string> strings) { lock (sync) buffer.AddRange(strings); }
		public static List<string> GetBuffer(bool clear)
		{
			lock (sync) { List<string> result = buffer; if (clear) buffer = new List<string>(); return result; }
		}
		public static void SetBuffer(List<string> buffer) { lock (sync) FileLog.buffer = buffer; }
		public static void FlushBuffer()
		{
			if (LogWriter != null) { foreach (string line in buffer) LogWriter.WriteLine(line); buffer.Clear(); return; }
			if (LogPath == null) return;
			lock (sync)
			{
				if (buffer.Count == 0) return;
				using (System.IO.StreamWriter writer = System.IO.File.AppendText(LogPath)) foreach (string line in buffer) writer.WriteLine(line);
				buffer.Clear();
			}
		}
		public static void Log(string str)
		{
			if (LogWriter != null) { LogWriter.WriteLine(IndentString() + str); return; }
			if (LogPath == null) return;
			lock (sync) using (System.IO.StreamWriter writer = System.IO.File.AppendText(LogPath)) writer.WriteLine(IndentString() + str);
		}
		public static void Debug(string str) { if (Harmony.DEBUG) Log(str); }
		public static void Reset()
		{
			lock (sync) System.IO.File.Delete(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "harmony.log.txt"));
		}
		public static void LogBytes(long ptr, int len)
		{
			lock (sync)
			{
				byte[] bytes = new byte[len];
				System.Runtime.InteropServices.Marshal.Copy(new IntPtr(ptr), bytes, 0, len);
				string line = "";
				for (int i = 1; i <= len; i++)
				{
					if (line.Length == 0) line = "#  ";
					line += bytes[i - 1].ToString("X2") + " ";
					if (i > 1 || len == 1)
					{
						if (i % 8 == 0 || i == len) { Log(line); line = ""; }
						else if (i % 4 == 0) line += " ";
					}
				}
				using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
				{
					var hash = new System.Text.StringBuilder();
					foreach (byte value in md5.ComputeHash(bytes)) hash.Append(value.ToString("X2"));
					Log("HASH: " + hash);
				}
			}
		}
	}
}

#endif

namespace HarmonyAot
{
	[AttributeUsage(AttributeTargets.Assembly)]
	public sealed class HarmonyAotPatchAssemblyAttribute : Attribute
	{
		public string Id { get; }

		public HarmonyAotPatchAssemblyAttribute(string id)
		{
			Id = id ?? string.Empty;
		}
	}

	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
	public sealed class HarmonyAotOptionalAttribute : Attribute
	{
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class HarmonyAotTargetParameterTypesAttribute : Attribute
	{
		public HarmonyAotTargetParameterTypesAttribute(params string[] parameterTypeNames)
		{
		}
	}

	[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
	public sealed class HarmonyAotReplaceCallAttribute : Attribute
	{
		public HarmonyAotReplaceCallAttribute(string scopeAssembly, string declaringType, string methodName, params string[] parameterTypeNames)
		{
		}
	}

	[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
	public sealed class HarmonyAotReplaceFieldStoreAttribute : Attribute
	{
		public HarmonyAotReplaceFieldStoreAttribute(string scopeAssembly, string declaringType, string fieldName)
		{
		}
	}
}
