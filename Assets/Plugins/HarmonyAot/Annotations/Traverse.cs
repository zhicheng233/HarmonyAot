using System;
using System.Collections.Generic;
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
			if (member is PropertyInfo property) return property.GetValue(root, arguments);
			if (method != null) return method.Invoke(root, arguments);
			return root ?? (object)type;
		}
		public T GetValue<T>() { object value = GetValue(); return value == null ? default(T) : (T)value; }
		public object GetValue(params object[] arguments) { if (method == null) throw new Exception("cannot get method value without method"); return method.Invoke(root, arguments); }
		public T GetValue<T>(params object[] arguments) => (T)GetValue(arguments);
		public Traverse SetValue(object value)
		{
			if (member is FieldInfo field) field.SetValue(root, value);
			if (member is PropertyInfo property) property.SetValue(root, value, arguments);
			if (method != null) throw new Exception("cannot set value of method " + method);
			return this;
		}
		public Type GetValueType() => member is FieldInfo field ? field.FieldType : member is PropertyInfo property ? property.PropertyType : null;
		public bool IsField => member is FieldInfo;
		public bool IsProperty => member is PropertyInfo;
		public bool IsWriteable => member is FieldInfo field ? !(field.IsStatic && (field.IsLiteral || field.IsInitOnly)) : member is PropertyInfo property && property.CanWrite;
		private Traverse Resolve()
		{
			if (root == null && member == null && method == null && type != null) return this;
			return new Traverse(GetValue());
		}
		public Traverse Type(string name) { if (name == null) throw new ArgumentNullException(nameof(name)); Type nested = AccessTools.Inner(type, name); return nested == null ? new Traverse() : new Traverse(nested); }
		public Traverse Field(string name)
		{
			if (name == null) throw new ArgumentNullException(nameof(name));
			Traverse resolved = Resolve(); FieldInfo field = AccessTools.Field(resolved.type, name);
			return field == null || (!field.IsStatic && resolved.root == null) ? new Traverse() : new Traverse(resolved.root, field, null);
		}
		public Traverse<T> Field<T>(string name) => new Traverse<T>(Field(name));
		public List<string> Fields() => AccessTools.GetFieldNames(Resolve().type);
		public Traverse Property(string name, object[] index = null)
		{
			if (name == null) throw new ArgumentNullException(nameof(name));
			Traverse resolved = Resolve(); PropertyInfo property = AccessTools.Property(resolved.type, name);
			return property == null ? new Traverse() : new Traverse(resolved.root, property, index);
		}
		public Traverse<T> Property<T>(string name, object[] index = null) => new Traverse<T>(Property(name, index));
		public List<string> Properties() => AccessTools.GetPropertyNames(Resolve().type);
		public Traverse Method(string name, params object[] arguments) => Method(name, AccessTools.GetTypes(arguments), arguments);
		public Traverse Method(string name, Type[] paramTypes, object[] arguments = null)
		{
			if (name == null) throw new ArgumentNullException(nameof(name));
			Traverse resolved = Resolve(); MethodInfo found = AccessTools.Method(resolved.type, name, paramTypes);
			return found == null ? new Traverse() : new Traverse(resolved.root, found, arguments);
		}
		public List<string> Methods() => AccessTools.GetMethodNames(Resolve().type);
		public bool FieldExists() => IsField;
		public bool PropertyExists() => IsProperty;
		public bool MethodExists() => method != null;
		public bool TypeExists() => type != null;
		public static void IterateFields(object source, Action<Traverse> action) { Traverse s = Create(source); foreach (string name in s.Fields()) action(s.Field(name)); }
		public static void IterateFields(object source, object target, Action<Traverse, Traverse> action) { Traverse s = Create(source), t = Create(target); foreach (string name in s.Fields()) action(s.Field(name), t.Field(name)); }
		public static void IterateFields(object source, object target, Action<string, Traverse, Traverse> action) { Traverse s = Create(source), t = Create(target); foreach (string name in s.Fields()) action(name, s.Field(name), t.Field(name)); }
		public static void IterateProperties(object source, Action<Traverse> action) { Traverse s = Create(source); foreach (string name in s.Properties()) action(s.Property(name)); }
		public static void IterateProperties(object source, object target, Action<Traverse, Traverse> action) { Traverse s = Create(source), t = Create(target); foreach (string name in s.Properties()) action(s.Property(name), t.Property(name)); }
		public static void IterateProperties(object source, object target, Action<string, Traverse, Traverse> action) { Traverse s = Create(source), t = Create(target); foreach (string name in s.Properties()) action(name, s.Property(name), t.Property(name)); }
		public static Action<Traverse, Traverse> CopyFields = (from, to) => { if (to.IsWriteable) to.SetValue(from.GetValue()); };
		public override string ToString() => (method ?? GetValue())?.ToString();
	}
}
#endif
