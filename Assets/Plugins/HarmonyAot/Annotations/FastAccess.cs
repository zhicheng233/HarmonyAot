#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace HarmonyLib
{
	[Obsolete("Use AccessTools.FieldRefAccess<T, S> for fields and AccessTools.MethodDelegate<Func<T, S>> for property getters")]
	[EditorBrowsable(EditorBrowsableState.Never)]
	public delegate S GetterHandler<in T, out S>(T source);
	[Obsolete("Use AccessTools.FieldRefAccess<T, S> for fields and AccessTools.MethodDelegate<Action<T, S>> for property setters")]
	[EditorBrowsable(EditorBrowsableState.Never)]
	public delegate void SetterHandler<in T, in S>(T source, S value);
	public delegate T InstantiationHandler<out T>();
	public delegate object FastInvokeHandler(object target, params object[] parameters);

	internal static class ReflectionInvocation
	{
		internal static object Invoke(MethodBase method, object target, object[] arguments)
		{
			try { return method is ConstructorInfo constructor ? constructor.Invoke(arguments) : method.Invoke(target, arguments); }
			catch (TargetInvocationException exception) when (exception.InnerException != null)
			{
				ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
				throw;
			}
		}
	}

	public static class MethodInvoker
	{
		public static FastInvokeHandler GetHandler(MethodInfo methodInfo, bool directBoxValueAccess = false)
		{
			if (methodInfo == null) throw new ArgumentNullException(nameof(methodInfo));
			if (methodInfo.ContainsGenericParameters || methodInfo.ReturnType.IsByRef || methodInfo.ReturnType.IsPointer)
				throw new NotSupportedException("Open generic, reference-returning and pointer-returning methods require a generated invoker.");
			if (!methodInfo.IsStatic && methodInfo.DeclaringType.IsValueType)
				throw new NotSupportedException("Value-type instance methods require a generated invoker.");
			foreach (var parameter in methodInfo.GetParameters())
			{
				var type = parameter.ParameterType;
				if (type.IsByRef) type = type.GetElementType();
				if (type.IsPointer || type.IsByRefLike)
					throw new NotSupportedException("Pointer and byref-like arguments require a generated invoker.");
				if (directBoxValueAccess && parameter.ParameterType.IsByRef && type.IsValueType)
					throw new NotSupportedException("Direct mutation of boxed reference arguments requires a generated invoker.");
			}
			return (target, parameters) => ReflectionInvocation.Invoke(methodInfo, target, parameters);
		}
	}

	public static class FastAccess
	{
		public static InstantiationHandler<T> CreateInstantiationHandler<T>()
		{
			var constructor = typeof(T).GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
			if (constructor == null) throw new ApplicationException(string.Format("The type {0} must declare an empty constructor (the constructor may be private, internal, protected, protected internal, or public).", typeof(T)));
			return () => (T)ReflectionInvocation.Invoke(constructor, null, null);
		}

		[Obsolete("Use AccessTools.MethodDelegate<Func<T, S>>(PropertyInfo.GetGetMethod(true))")]
		[EditorBrowsable(EditorBrowsableState.Never)]
		public static GetterHandler<T, S> CreateGetterHandler<T, S>(PropertyInfo propertyInfo)
		{
			if (propertyInfo == null) throw new ArgumentNullException(nameof(propertyInfo));
			var getter = propertyInfo.GetGetMethod(true) ?? throw new ArgumentException("Property has no getter.", nameof(propertyInfo));
			ValidateProperty(getter, propertyInfo, false);
			return source => (S)ReflectionInvocation.Invoke(getter, source, null);
		}

		[Obsolete("Use AccessTools.FieldRefAccess<T, S>(fieldInfo)")]
		[EditorBrowsable(EditorBrowsableState.Never)]
		public static GetterHandler<T, S> CreateGetterHandler<T, S>(FieldInfo fieldInfo)
		{
			ValidateField(fieldInfo, false);
			return source => (S)fieldInfo.GetValue(source);
		}

		[Obsolete("Use AccessTools.FieldRefAccess<T, S>(name) for fields and AccessTools.MethodDelegate<Func<T, S>>(AccessTools.PropertyGetter(typeof(T), name)) for properties")]
		[EditorBrowsable(EditorBrowsableState.Never)]
		public static GetterHandler<T, S> CreateFieldGetter<T, S>(params string[] names)
		{
			foreach (var name in names)
			{
				var field = typeof(T).GetField(name, AccessTools.all);
				if (field != null) return CreateGetterHandler<T, S>(field);
				var property = typeof(T).GetProperty(name, AccessTools.all);
				if (property != null) return CreateGetterHandler<T, S>(property);
			}
			return null;
		}

		[Obsolete("Use AccessTools.MethodDelegate<Action<T, S>>(PropertyInfo.GetSetMethod(true))")]
		[EditorBrowsable(EditorBrowsableState.Never)]
		public static SetterHandler<T, S> CreateSetterHandler<T, S>(PropertyInfo propertyInfo)
		{
			if (propertyInfo == null) throw new ArgumentNullException(nameof(propertyInfo));
			var setter = propertyInfo.GetSetMethod(true) ?? throw new ArgumentException("Property has no setter.", nameof(propertyInfo));
			ValidateProperty(setter, propertyInfo, true);
			return (source, value) => ReflectionInvocation.Invoke(setter, source, new object[] { value });
		}

		[Obsolete("Use AccessTools.FieldRefAccess<T, S>(fieldInfo)")]
		[EditorBrowsable(EditorBrowsableState.Never)]
		public static SetterHandler<T, S> CreateSetterHandler<T, S>(FieldInfo fieldInfo)
		{
			ValidateField(fieldInfo, true);
			return (source, value) => fieldInfo.SetValue(source, value);
		}

		private static void ValidateField(FieldInfo field, bool setter)
		{
			if (field == null) throw new ArgumentNullException(nameof(field));
			if (field.IsStatic || field.FieldType.IsPointer || (setter && (field.IsInitOnly || field.DeclaringType.IsValueType)))
				throw new NotSupportedException("This field access requires a generated accessor.");
		}

		private static void ValidateProperty(MethodInfo accessor, PropertyInfo property, bool setter)
		{
			if (accessor.IsStatic || accessor.IsVirtual || property.GetIndexParameters().Length != 0 || property.PropertyType.IsByRef || property.PropertyType.IsPointer || (setter && property.DeclaringType.IsValueType))
				throw new NotSupportedException("This property access requires a generated accessor.");
		}
	}

	public class DelegateTypeFactory
	{
		private static readonly List<Type> registeredTypes = new List<Type>();

		public static void RegisterDelegateType(Type delegateType)
		{
			if (delegateType == null) throw new ArgumentNullException(nameof(delegateType));
			if (!typeof(MulticastDelegate).IsAssignableFrom(delegateType) || delegateType.ContainsGenericParameters || delegateType == typeof(MulticastDelegate))
				throw new ArgumentException("A closed delegate type is required.", nameof(delegateType));
			lock (registeredTypes) if (!registeredTypes.Contains(delegateType)) registeredTypes.Add(delegateType);
		}

		public Type CreateDelegateType(MethodInfo method)
		{
			if (method == null) throw new ArgumentNullException(nameof(method));
			var parameters = method.GetParameters();
			lock (registeredTypes)
			{
				foreach (var type in registeredTypes)
				{
					var invoke = type.GetMethod("Invoke");
					var candidate = invoke.GetParameters();
					if (invoke.ReturnType != method.ReturnType || candidate.Length != parameters.Length) continue;
					var matches = true;
					for (int i = 0; i < candidate.Length; i++) if (candidate[i].ParameterType != parameters[i].ParameterType) { matches = false; break; }
					if (matches) return type;
				}
			}
			if (method.ContainsGenericParameters || parameters.Length > 16 || method.ReturnType.IsByRef || method.ReturnType.IsPointer || method.ReturnType.IsByRefLike)
				throw new NotSupportedException("This delegate signature requires a registered AOT delegate type.");
			var isVoid = method.ReturnType == typeof(void);
			if (parameters.Length == 0 && isVoid) return typeof(Action);
			var types = new Type[parameters.Length + (isVoid ? 0 : 1)];
			for (int i = 0; i < parameters.Length; i++)
			{
				var type = parameters[i].ParameterType;
				if (type.IsByRef || type.IsPointer || type.IsByRefLike) throw new NotSupportedException("This delegate signature requires a registered AOT delegate type.");
				types[i] = type;
			}
			if (!isVoid) types[types.Length - 1] = method.ReturnType;
			var definition = typeof(Action).Assembly.GetType("System." + (isVoid ? "Action`" : "Func`") + types.Length);
			if (definition == null) throw new NotSupportedException("No predefined delegate exists for this signature.");
			return definition.MakeGenericType(types);
		}
	}
}
#endif
