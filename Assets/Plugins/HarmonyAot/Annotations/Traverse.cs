using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Reflection;

#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE
namespace HarmonyLib
{
	public class Traverse<T>
	{
		private readonly Traverse traverse;
		public Traverse(Traverse traverse) { this.traverse = traverse; }
		public T Value { get => traverse.GetValue<T>(); set => traverse.SetValue(value); }
	}

	public class Traverse
	{
		private readonly Type type;
		private readonly object root;
		private readonly MemberInfo member;
		private readonly MethodInfo method;
		private readonly object[] arguments;
		private Traverse() { }
		public Traverse(Type type) { this.type = type; }
		public Traverse(object root) { this.root = root; type = root?.GetType(); }
		private Traverse(object root, MemberInfo member, object[] arguments) { this.root = root; this.member = member; this.arguments = arguments; type = root?.GetType() ?? (member is FieldInfo f ? f.FieldType : ((PropertyInfo)member).PropertyType); }
		private Traverse(object root, MethodInfo method, object[] arguments) { this.root = root; this.method = method; this.arguments = arguments; type = method.ReturnType; }
		public static Traverse Create(Type type) => new Traverse(type);
		public static Traverse Create<T>() => Create(typeof(T));
		public static Traverse Create(object root) => new Traverse(root);
		public static Traverse CreateWithType(string name) => Create(AccessTools.TypeByName(name));
		public object GetValue()
		{
			if (member is FieldInfo field) return field.GetValue(root);
			if (member is PropertyInfo property) return property.GetValue(root, AccessTools.all, null, arguments, CultureInfo.CurrentCulture);
			if (method != null) return method.Invoke(root, arguments);
			return root ?? (object)type;
		}
		public T GetValue<T>() { object value = GetValue(); return value == null ? default(T) : (T)value; }
		public object GetValue(params object[] arguments) { if (method == null) throw new Exception("cannot get method value without method"); return method.Invoke(root, arguments); }
		public T GetValue<T>(params object[] arguments) => (T)GetValue(arguments);
		public Traverse SetValue(object value)
		{
			if (member is FieldInfo field) field.SetValue(root, value, AccessTools.all, null, CultureInfo.CurrentCulture);
			if (member is PropertyInfo property) property.SetValue(root, value, AccessTools.all, null, arguments, CultureInfo.CurrentCulture);
			if (method != null) throw new Exception("cannot set value of method " + DescribeMethod(method));
			return this;
		}
		public Type GetValueType() => member is FieldInfo field ? field.FieldType : member is PropertyInfo property ? property.PropertyType : null;
		public bool IsField => member is FieldInfo;
		public bool IsProperty => member is PropertyInfo;
		public bool IsWriteable => member is FieldInfo field ? !(field.IsStatic && (field.IsLiteral || field.IsInitOnly)) : member is PropertyInfo property && property.CanWrite;
		private Traverse Resolve()
		{
			if (root == null)
			{
				if (member is FieldInfo field && field.IsStatic) return new Traverse(GetValue());
				if (member is PropertyInfo property && property.GetGetMethod().IsStatic) return new Traverse(GetValue());
				if (method != null && method.IsStatic) return new Traverse(GetValue());
				if (type != null) return this;
			}
			return new Traverse(GetValue());
		}
		public Traverse Type(string name) { if (name == null) throw new ArgumentNullException(nameof(name)); Type nested = AccessTools.Inner(type, name); return nested == null ? new Traverse() : new Traverse(nested); }
		public Traverse Field(string name)
		{
			if (name == null) throw new ArgumentNullException(nameof(name));
			Traverse resolved = Resolve();
			if (resolved.type == null) return new Traverse();
			FieldInfo field = AccessTools.DeclaredField(resolved.type, name) ?? AccessTools.Field(resolved.type, name);
			return field == null || (!field.IsStatic && resolved.root == null) ? new Traverse() : new Traverse(resolved.root, field, null);
		}
		public Traverse<T> Field<T>(string name) => new Traverse<T>(Field(name));
		public List<string> Fields() => AccessTools.GetFieldNames(Resolve().type);
		public Traverse Property(string name, object[] index = null)
		{
			if (name == null) throw new ArgumentNullException(nameof(name));
			Traverse resolved = Resolve();
			if (resolved.type == null) return new Traverse();
			PropertyInfo property = AccessTools.DeclaredProperty(resolved.type, name) ?? AccessTools.Property(resolved.type, name);
			return property == null ? new Traverse() : new Traverse(resolved.root, property, index);
		}
		public Traverse<T> Property<T>(string name, object[] index = null) => new Traverse<T>(Property(name, index));
		public List<string> Properties() => AccessTools.GetPropertyNames(Resolve().type);
		public Traverse Method(string name, params object[] arguments)
		{
			if (name == null) throw new ArgumentNullException(nameof(name));
			Traverse resolved = Resolve();
			if (resolved.type == null) return new Traverse();
			return resolved.FindMethod(name, AccessTools.GetTypes(arguments), arguments);
		}
		public Traverse Method(string name, Type[] paramTypes, object[] arguments = null)
		{
			if (name == null) throw new ArgumentNullException(nameof(name));
			Traverse resolved = Resolve();
			if (resolved.type == null) return new Traverse();
			return resolved.FindMethod(name, paramTypes, arguments);
		}
		private Traverse FindMethod(string name, Type[] paramTypes, object[] arguments)
		{
			if (paramTypes == null || paramTypes.Any(t => t == null)) throw new NullReferenceException();
			MethodInfo found = AccessTools.DeclaredMethod(type, name, paramTypes) ?? AccessTools.Method(type, name, paramTypes);
			return found == null ? new Traverse() : new Traverse(root, found, arguments);
		}
		private static string DescribeType(Type value)
		{
			if (value == null) return "null";
			string result = (string.IsNullOrEmpty(value.Namespace) ? "" : value.Namespace + ".") + value.Name;
			return value.IsGenericType ? result + "<" + string.Join(", ", value.GetGenericArguments().Select(DescribeType).ToArray()) + ">" : result;
		}
		private static string DescribeMethod(MethodBase value)
		{
			var result = new StringBuilder();
			if (value.IsStatic) result.Append("static ");
			if (value.IsAbstract) result.Append("abstract ");
			if (value.IsVirtual) result.Append("virtual ");
			result.Append(DescribeType(AccessTools.GetReturnedType(value))).Append(' ');
			if (value.DeclaringType != null) result.Append(DescribeType(value.DeclaringType)).Append("::");
			return result.Append(value.Name).Append('(').Append(string.Join(", ", value.GetParameters().Select(p => DescribeType(p.ParameterType) + " " + p.Name).ToArray())).Append(')').ToString();
		}
		public List<string> Methods() => AccessTools.GetMethodNames(Resolve().type);
		public bool FieldExists() => IsField;
		public bool PropertyExists() => IsProperty;
		public bool MethodExists() => method != null;
		public bool TypeExists() => type != null;
		public static void IterateFields(object source, Action<Traverse> action) { Traverse s = Create(source); foreach (string name in AccessTools.GetFieldNames(source)) action(s.Field(name)); }
		public static void IterateFields(object source, object target, Action<Traverse, Traverse> action) { Traverse s = Create(source), t = Create(target); foreach (string name in AccessTools.GetFieldNames(source)) action(s.Field(name), t.Field(name)); }
		public static void IterateFields(object source, object target, Action<string, Traverse, Traverse> action) { Traverse s = Create(source), t = Create(target); foreach (string name in AccessTools.GetFieldNames(source)) action(name, s.Field(name), t.Field(name)); }
		public static void IterateProperties(object source, Action<Traverse> action) { Traverse s = Create(source); foreach (string name in AccessTools.GetPropertyNames(source)) action(s.Property(name)); }
		public static void IterateProperties(object source, object target, Action<Traverse, Traverse> action) { Traverse s = Create(source), t = Create(target); foreach (string name in AccessTools.GetPropertyNames(source)) action(s.Property(name), t.Property(name)); }
		public static void IterateProperties(object source, object target, Action<string, Traverse, Traverse> action) { Traverse s = Create(source), t = Create(target); foreach (string name in AccessTools.GetPropertyNames(source)) action(name, s.Property(name), t.Property(name)); }
		public static Action<Traverse, Traverse> CopyFields = (from, to) => { if (to.IsWriteable) to.SetValue(from.GetValue()); };
		public override string ToString() => (method ?? GetValue())?.ToString();
	}
}
#endif
