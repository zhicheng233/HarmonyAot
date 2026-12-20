using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Compatibility
{
	internal static class ApiSurface
	{
		private const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

		private static string TypeName(Type type)
		{
			if (type == null) return "<null>";
			if (type.IsByRef) return TypeName(type.GetElementType()) + "&";
			if (type.IsPointer) return TypeName(type.GetElementType()) + "*";
			if (type.IsArray) return TypeName(type.GetElementType()) + "[" + new string(',', type.GetArrayRank() - 1) + "]";
			if (type.IsGenericParameter) return (type.DeclaringMethod == null ? "!" : "!!") + type.GenericParameterPosition;
			if (type.IsGenericType) return type.GetGenericTypeDefinition().FullName + "<" + string.Join(",", type.GetGenericArguments().Select(TypeName).ToArray()) + ">";
			return type.FullName ?? type.Name;
		}

		private static string GenericParameters(Type[] parameters)
		{
			return string.Join(";", parameters.Where(t => t.IsGenericParameter).Select(t => TypeName(t) + ":" + (int)t.GenericParameterAttributes + ":" + string.Join(",", t.GetGenericParameterConstraints().Select(TypeName).OrderBy(s => s, StringComparer.Ordinal).ToArray())).ToArray());
		}

		private static string Value(object value)
		{
			if (value == null) return "null";
			if (value == DBNull.Value) return "DBNull";
			if (value == Missing.Value) return "Missing";
			if (value is Type) return "type:" + TypeName((Type)value);
			return TypeName(value.GetType()) + ":" + Convert.ToString(value, CultureInfo.InvariantCulture);
		}

		private static string Parameter(ParameterInfo p)
		{
			return TypeName(p.ParameterType) + " name=" + p.Name + " flags=" + (int)p.Attributes + " default=" + (p.HasDefaultValue ? Value(p.DefaultValue) : "<none>") + " modreq=" + string.Join(",", p.GetRequiredCustomModifiers().Select(TypeName).ToArray()) + " modopt=" + string.Join(",", p.GetOptionalCustomModifiers().Select(TypeName).ToArray()) + " params=" + p.IsDefined(typeof(ParamArrayAttribute), false);
		}

		private static string Parameters(IEnumerable<ParameterInfo> parameters) => string.Join(";", parameters.Select(Parameter).ToArray());
		private static string Access(MethodBase method) => method == null ? "-" : ((int)(method.Attributes & (MethodAttributes.MemberAccessMask | MethodAttributes.Static | MethodAttributes.Abstract | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.NewSlot))).ToString(CultureInfo.InvariantCulture);
		private static void Emit(string value) => Console.WriteLine("API " + Convert.ToBase64String(Encoding.UTF8.GetBytes(value)));

		public static void Run()
		{
			foreach (var type in typeof(Harmony).Assembly.GetExportedTypes().Where(t => t.Namespace == "HarmonyLib").OrderBy(TypeName, StringComparer.Ordinal))
			{
				string owner = TypeName(type);
				Emit("type " + owner + " flags=" + (int)type.Attributes + " base=" + TypeName(type.BaseType) + " interfaces=" + string.Join(",", type.GetInterfaces().Select(TypeName).OrderBy(s => s, StringComparer.Ordinal).ToArray()) + " generic=" + GenericParameters(type.GetGenericArguments()));
				foreach (var field in type.GetFields(Declared))
					Emit("field " + owner + "." + field.Name + " type=" + TypeName(field.FieldType) + " flags=" + (int)field.Attributes + (field.IsLiteral ? " value=" + Value(field.GetRawConstantValue()) : ""));
				foreach (var ctor in type.GetConstructors(Declared))
					Emit("constructor " + owner + " flags=" + Access(ctor) + " (" + Parameters(ctor.GetParameters()) + ")");
				foreach (var method in type.GetMethods(Declared).Where(m => !m.IsSpecialName))
					Emit("method " + owner + "." + method.Name + " flags=" + Access(method) + " return=" + Parameter(method.ReturnParameter) + " generic=" + GenericParameters(method.GetGenericArguments()) + " extension=" + method.IsDefined(typeof(ExtensionAttribute), false) + " (" + Parameters(method.GetParameters()) + ")");
				foreach (var method in type.GetMethods(Declared).Where(m => m.IsSpecialName && !m.Name.StartsWith("get_") && !m.Name.StartsWith("set_") && !m.Name.StartsWith("add_") && !m.Name.StartsWith("remove_")))
					Emit("operator " + owner + "." + method.Name + " flags=" + Access(method) + " return=" + Parameter(method.ReturnParameter) + " generic=" + GenericParameters(method.GetGenericArguments()) + " extension=" + method.IsDefined(typeof(ExtensionAttribute), false) + " (" + Parameters(method.GetParameters()) + ")");
				foreach (var property in type.GetProperties(Declared))
					Emit("property " + owner + "." + property.Name + " type=" + TypeName(property.PropertyType) + " flags=" + (int)property.Attributes + " get=" + Access(property.GetGetMethod(true)) + " set=" + Access(property.GetSetMethod(true)) + " (" + Parameters(property.GetIndexParameters()) + ")");
				foreach (var ev in type.GetEvents(Declared))
					Emit("event " + owner + "." + ev.Name + " type=" + TypeName(ev.EventHandlerType) + " flags=" + (int)ev.Attributes + " add=" + Access(ev.GetAddMethod(true)) + " remove=" + Access(ev.GetRemoveMethod(true)));
			}
			ReflectionCases.Run();
		}
	}

	internal static class ReflectionCases
	{
		private class Base
		{
			private int hidden = 7;
			private string Secret() => "base";
		}
		private class Derived : Base
		{
			public string Overload() => "empty";
			public string Overload(int value) => value.ToString(CultureInfo.InvariantCulture);
		}
		private class TraverseChild { public int Number = 3; }
		private class TraverseFixture
		{
			public static TraverseChild StaticField = new TraverseChild();
			public static TraverseChild StaticProperty { get; set; } = new TraverseChild();
			public static TraverseChild Factory() => StaticField;
			public TraverseChild InstanceField = new TraverseChild();
			public TraverseChild InstanceProperty { get; set; } = new TraverseChild();
			public TraverseChild InstanceMethod() => InstanceField;
			public static TraverseChild PrivateGetter { private get; set; }
			public static TraverseChild NoGetter { set { } }
			public int this[int index] { get => index + InstanceField.Number; set => InstanceField.Number = value - index; }
			public class Nested { }
			public string Choose() => "empty";
			public string Choose(object value) => "object";
			public string Choose(string value) => "string:" + value;
			public void Change(ref int value) { value++; }
			public void Fail() { throw new InvalidOperationException("inner"); }
			public int Calls;
			public string Count() { Calls++; return "count"; }
		}
		private class HiddenBase { private int hidden = 4; private string Secret() => "private"; public int Same = 5; }
		private class HiddenDerived : HiddenBase { public new string Same = "derived"; }
		private class CopySource { public int Writable { get { Reads++; return 9; } } public int ReadOnly { get { Reads++; return 10; } } public int Reads; }
		private class CopyTarget { public int Writable { get; set; } public int ReadOnly => 0; }
		private class WriteabilityFixture { public readonly int InstanceReadonly = 1; public static readonly int StaticReadonly = 2; public const int Constant = 3; public int Writable; }
		private static string ExceptionDetail(Action action)
		{
			try { action(); return "none"; }
			catch (Exception e) { string message = e.Message; return e.GetType().Name + ":" + (e.InnerException == null ? "-" : e.InnerException.GetType().Name) + ":" + (e is ArgumentException a ? a.ParamName : "-") + ":" + (message.StartsWith("cannot get method value without method", StringComparison.Ordinal) || message.StartsWith("cannot set value of method ", StringComparison.Ordinal) ? message : "-"); }
		}
		private static System.Collections.Generic.IEnumerable<int> FirstIterator() { yield return 1; }
		private static System.Collections.Generic.IEnumerable<int> SecondIterator() { yield return 2; }
		private static async System.Threading.Tasks.Task<int> FirstAsync() { await System.Threading.Tasks.Task.Yield(); return 1; }
		private static async System.Threading.Tasks.Task<int> SecondAsync() { await System.Threading.Tasks.Task.Yield(); return 2; }

		private static string StateMachines(string first, string second, Func<MethodBase, MethodInfo> resolve)
		{
			const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
			var a = resolve(typeof(ReflectionCases).GetMethod(first, flags));
			var b = resolve(typeof(ReflectionCases).GetMethod(second, flags));
			return (a?.DeclaringType.Name.Contains(first) == true) + ":" +
				(b?.DeclaringType.Name.Contains(second) == true) + ":" + (a != b);
		}
		private static void Observe(string name, Func<string> action)
		{
			try { Console.WriteLine("PARITY Reflection " + name + "=" + action()); }
			catch (Exception e) { Console.WriteLine("PARITY Reflection " + name + "=exception:" + (e is TargetInvocationException && e.InnerException != null ? e.InnerException : e).GetType().Name); }
		}
		public static void Run()
		{
			Observe("inherited-field", () => { var f = AccessTools.Field(typeof(Derived), "hidden"); return f == null ? "null" : f.DeclaringType.Name + ":" + f.GetValue(new Derived()); });
			Observe("inherited-method", () => { var m = AccessTools.Method(typeof(Derived), "Secret", Type.EmptyTypes); return m == null ? "null" : m.DeclaringType.Name + ":" + m.Invoke(new Derived(), null); });
			Observe("overload-unspecified", () => { var m = AccessTools.Method(typeof(Derived), "Overload"); return m == null ? "null" : m.GetParameters().Length.ToString(); });
			Observe("overload-empty", () => { var m = AccessTools.Method(typeof(Derived), "Overload", Type.EmptyTypes); return m == null ? "null" : (string)m.Invoke(new Derived(), null); });
			Observe("harmony-merge", () => {
				var first = new HarmonyMethod { methodName = "first", priority = 123, before = new[] { "one" } };
				var second = new HarmonyMethod { methodName = "second", after = new[] { "two" } };
				var extensions = typeof(HarmonyMethod).Assembly.GetType("HarmonyLib.HarmonyMethodExtensions");
				var merge = extensions == null ? null : extensions.GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(m => m.Name == "Merge" && m.GetParameters().Length == 2 && m.GetParameters().All(p => p.ParameterType == typeof(HarmonyMethod)));
				if (merge == null) return "missing";
				var result = (HarmonyMethod)merge.Invoke(null, new object[] { first, second });
				return result.methodName + ":" + result.priority + ":" + string.Join(",", result.before ?? new string[0]) + ":" + string.Join(",", result.after ?? new string[0]);
			});
			Observe("traverse-field", () => Traverse.Create(new Derived()).Field("hidden").GetValue<int>().ToString(CultureInfo.InvariantCulture));
			Observe("traverse-type-lookup", () => {
				string name = typeof(TraverseFixture).FullName;
#if NETFRAMEWORK
				bool fieldFound = AccessTools.Field(name + ":StaticField") != null;
#else
				bool fieldFound = AccessTools.Field(name, "StaticField") != null;
#endif
				// The CodeGen harness can load both clean and woven copies in separate load contexts.
				return (AccessTools.TypeByName(name) == typeof(TraverseFixture)) + ":" + (AccessTools.TypeByName("TraverseFixture")?.FullName == name) + ":" + (AccessTools.TypeByName("NoSuchHarmonyAotType") == null) + ":" + ExceptionDetail(() => AccessTools.TypeByName(null)) + ":" + (Traverse.CreateWithType(name).TypeExists()) + ":" + (new HarmonyPatch(name, "Factory", MethodType.Normal).info.declaringType == typeof(TraverseFixture)) + ":" + fieldFound + ":" + (AccessTools.Method(name + ":Factory") != null);
			});
			Observe("traverse-static-chain", () => {
				TraverseFixture.StaticField = new TraverseChild(); TraverseFixture.StaticProperty = new TraverseChild();
				Traverse.Create(typeof(TraverseFixture)).Field("StaticField").Field("Number").SetValue(11);
				Traverse.Create(new TraverseFixture()).Property("StaticProperty").Field("Number").SetValue(12);
				Traverse.Create<TraverseFixture>().Method("Factory").Field("Number").SetValue(13);
				return TraverseFixture.StaticField.Number + ":" + TraverseFixture.StaticProperty.Number;
			});
			Observe("traverse-type-instance", () => { var t = Traverse.Create<TraverseFixture>(); return t.Field("InstanceField").FieldExists() + ":" + t.Property("InstanceProperty").PropertyExists() + ":" + t.Method("InstanceMethod").MethodExists() + ":" + ExceptionDetail(() => t.Method("InstanceMethod").GetValue()) + ":" + ExceptionDetail(() => t.Property("InstanceProperty").GetValue()); });
			Observe("traverse-getters", () => { var t = Traverse.Create<TraverseFixture>(); return ExceptionDetail(() => t.Property("PrivateGetter").Field("Number")) + "|" + ExceptionDetail(() => t.Property("NoGetter").Field("Number")); });
			Observe("traverse-nested-hidden", () => { var t = Traverse.Create(new HiddenDerived()); return Traverse.Create<TraverseFixture>().Type("Nested").TypeExists() + ":" + t.Field("Same").GetValue() + ":" + t.Field("hidden").GetValue() + ":" + t.Method("Secret").GetValue(); });
			Observe("traverse-index-generic", () => { var f = new TraverseFixture(); var t = Traverse.Create(f); t.Property<int>("Item", new object[] { 2 }).Value = 12; t.Field<TraverseChild>("InstanceField").Value = new TraverseChild { Number = 7 }; return t.Property<int>("Item", new object[] { 2 }).Value + ":" + t.Field<TraverseChild>("InstanceField").Value.Number; });
			Observe("traverse-method-arguments", () => { var t = Traverse.Create(new TraverseFixture()); var args = new object[] { 4 }; var m = t.Method("Choose", new[] { typeof(string) }, new object[] { "saved" }); var r = t.Method("Change", new[] { typeof(int).MakeByRefType() }, args); r.GetValue(); return t.Method("Choose", (object[])null).GetValue() + ":" + t.Method("Choose", new object[] { null }).GetValue() + ":" + m.GetValue() + ":" + m.GetValue("temporary") + ":" + args[0]; });
			Observe("traverse-null-signatures", () => { var t = Traverse.Create(new TraverseFixture()); var empty = Traverse.Create((object)null); return ExceptionDetail(() => t.Method("Choose", (Type[])null)) + "|" + ExceptionDetail(() => t.Method("Choose", new Type[] { null })) + "|" + empty.Method("Choose", (Type[])null).MethodExists(); });
			Observe("traverse-null-names", () => { var t = Traverse.Create((object)null); return ExceptionDetail(() => t.Type(null)) + "|" + ExceptionDetail(() => t.Field(null)) + "|" + ExceptionDetail(() => t.Property(null)) + "|" + ExceptionDetail(() => t.Method(null, (object[])null)); });
			Observe("traverse-empty", () => { var t = Traverse.Create((object)null); return t.Field("x").FieldExists() + ":" + t.Property("x").PropertyExists() + ":" + t.Method("x").MethodExists() + ":" + t.Type("x").TypeExists() + ":" + (t.GetValueType() == null) + ":" + t.GetValue<int>() + ":" + ExceptionDetail(() => t.GetValue<int>(new object[0])); });
			Observe("traverse-method-errors", () => { var t = Traverse.Create(new TraverseFixture()); return ExceptionDetail(() => t.Method("Fail").GetValue()) + "|" + ExceptionDetail(() => t.Method("Choose", new[] { typeof(string) }).SetValue(null)); });
			Observe("traverse-enumeration", () => { var t = Traverse.Create(new TraverseFixture()); return t.Fields().Count(n => n == "Calls") + ":" + t.Properties().Count(n => n == "Item") + ":" + t.Methods().Count(n => n == "Choose"); });
			Observe("traverse-iteration", () => { var s = new CopySource(); var d = new CopyTarget(); int a = 0, b = 0, c = 0, x = 0, y = 0, z = 0; Traverse.IterateFields(s, v => a++); Traverse.IterateFields(s, d, (v, w) => b++); Traverse.IterateFields(s, d, (n, v, w) => c++); Traverse.IterateProperties(s, v => x++); Traverse.IterateProperties(s, d, (v, w) => y++); Traverse.IterateProperties(s, d, (n, v, w) => { z++; Traverse.CopyFields(v, w); }); return a + ":" + b + ":" + c + ":" + x + ":" + y + ":" + z + ":" + s.Reads + ":" + d.Writable; });
			Observe("traverse-writeability", () => { var t = Traverse.Create(new WriteabilityFixture()); return t.Field("InstanceReadonly").IsWriteable + ":" + t.Field("StaticReadonly").IsWriteable + ":" + t.Field("Constant").IsWriteable + ":" + t.Field("Writable").IsWriteable + ":" + (t.Field("Writable").GetValueType() == typeof(int)) + ":" + (t.Method("ToString").GetValueType() == null); });
			Observe("traverse-method-tostring", () => { var f = new TraverseFixture(); var text = Traverse.Create(f).Method("Count").ToString(); return text + ":" + f.Calls; });
			Observe("iterators", () => StateMachines(nameof(FirstIterator), nameof(SecondIterator), AccessTools.EnumeratorMoveNext));
			Observe("async", () => StateMachines(nameof(FirstAsync), nameof(SecondAsync), AccessTools.AsyncMoveNext));
		}
	}
}
