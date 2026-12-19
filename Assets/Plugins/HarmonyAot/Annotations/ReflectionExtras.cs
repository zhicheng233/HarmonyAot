using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE
namespace HarmonyLib
{
	internal static class IteratorBodyLookup
	{
		private static readonly System.Collections.Generic.Dictionary<short, System.Reflection.Emit.OpCode> opcodes = typeof(System.Reflection.Emit.OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
			.Where(field => field.FieldType == typeof(System.Reflection.Emit.OpCode)).Select(field => (System.Reflection.Emit.OpCode)field.GetValue(null)).GroupBy(opcode => opcode.Value).ToDictionary(group => group.Key, group => group.First());
		internal static MethodInfo MoveNext(MethodBase method)
		{
			byte[] il = method?.GetMethodBody()?.GetILAsByteArray();
			if (il == null) return null;
			ConstructorInfo constructor = null;
			for (int offset = 0; offset < il.Length;)
			{
				short value = il[offset++];
				if (value == 0xfe) value = unchecked((short)(0xfe00 | il[offset++]));
				if (!opcodes.TryGetValue(value, out System.Reflection.Emit.OpCode opcode)) return null;
				int size;
				switch (opcode.OperandType)
				{
					case System.Reflection.Emit.OperandType.InlineNone: size = 0; break;
					case System.Reflection.Emit.OperandType.ShortInlineBrTarget:
					case System.Reflection.Emit.OperandType.ShortInlineI:
					case System.Reflection.Emit.OperandType.ShortInlineVar: size = 1; break;
					case System.Reflection.Emit.OperandType.InlineVar: size = 2; break;
					case System.Reflection.Emit.OperandType.InlineI8:
					case System.Reflection.Emit.OperandType.InlineR: size = 8; break;
					case System.Reflection.Emit.OperandType.InlineSwitch: size = 4 + 4 * BitConverter.ToInt32(il, offset); break;
					default: size = 4; break;
				}
				if (opcode == System.Reflection.Emit.OpCodes.Newobj)
				{
					if (constructor != null) return null;
					constructor = method.Module.ResolveMethod(BitConverter.ToInt32(il, offset), method.DeclaringType?.GetGenericArguments(), method.IsGenericMethod ? method.GetGenericArguments() : null) as ConstructorInfo;
					if (constructor == null) return null;
				}
				offset += size;
			}
			return constructor == null ? null : AccessTools.Method(constructor.DeclaringType, "MoveNext");
		}
	}

	public static class SymbolExtensions
	{
		public static MethodInfo GetMethodInfo(Expression<Action> expression) => GetMethodInfo((LambdaExpression)expression);
		public static MethodInfo GetMethodInfo<T>(Expression<Action<T>> expression) => GetMethodInfo((LambdaExpression)expression);
		public static MethodInfo GetMethodInfo<T, TResult>(Expression<Func<T, TResult>> expression) => GetMethodInfo((LambdaExpression)expression);
		public static MethodInfo GetMethodInfo(LambdaExpression expression)
		{
			if (expression.Body is MethodCallExpression call) return call.Method;
			if (expression.Body is UnaryExpression unary && unary.Operand is MethodCallExpression inner && inner.Object is ConstantExpression constant && constant.Value is MethodInfo method) return method;
			throw new ArgumentException("Invalid Expression. Expression should consist of a Method call only.");
		}
	}

	public static class AccessToolsExtensions
	{
		public static FieldInfo DeclaredField(this Type type, string name) => AccessTools.DeclaredField(type, name);
		public static FieldInfo DeclaredField(this Type type, int index) => AccessTools.DeclaredField(type, index);
		public static FieldInfo Field(this Type type, string name) => AccessTools.Field(type, name);
		public static PropertyInfo DeclaredProperty(this Type type, string name) => AccessTools.DeclaredProperty(type, name);
		public static PropertyInfo Property(this Type type, string name) => AccessTools.Property(type, name);
		public static MethodInfo DeclaredPropertyGetter(this Type type, string name) => AccessTools.DeclaredPropertyGetter(type, name);
		public static MethodInfo DeclaredPropertySetter(this Type type, string name) => AccessTools.DeclaredPropertySetter(type, name);
		public static MethodInfo PropertyGetter(this Type type, string name) => AccessTools.PropertyGetter(type, name);
		public static MethodInfo PropertySetter(this Type type, string name) => AccessTools.PropertySetter(type, name);
		public static PropertyInfo Indexer(this Type type, Type[] parameters = null) => AccessTools.Indexer(type, parameters);
		public static MethodInfo IndexerGetter(this Type type, Type[] parameters = null) => AccessTools.IndexerGetter(type, parameters);
		public static MethodInfo IndexerSetter(this Type type, Type[] parameters = null) => AccessTools.IndexerSetter(type, parameters);
		public static MethodInfo Method(this Type type, string name, Type[] parameters = null, Type[] generics = null) => AccessTools.Method(type, name, parameters, generics);
		public static MethodInfo DeclaredMethod(this Type type, string name, Type[] parameters = null, Type[] generics = null) => AccessTools.DeclaredMethod(type, name, parameters, generics);
		public static ConstructorInfo Constructor(this Type type, Type[] parameters = null, bool? searchForStatic = null) => AccessTools.Constructor(type, parameters, searchForStatic);
		public static ConstructorInfo DeclaredConstructor(this Type type, Type[] parameters = null, bool? searchForStatic = null) => AccessTools.DeclaredConstructor(type, parameters, searchForStatic);
		public static Type Inner(this Type type, string name) => AccessTools.Inner(type, name);
	}
}
#endif
