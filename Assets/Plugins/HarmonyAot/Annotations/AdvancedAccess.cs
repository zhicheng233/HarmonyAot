#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE
using System;
using System.Reflection;

namespace HarmonyLib
{
	public delegate ref T RefResult<T>();

	public static partial class AccessTools
	{
		public delegate ref F FieldRef<in T, F>(T instance = default);
		public delegate ref F StructFieldRef<T, F>(ref T instance) where T : struct;
		public delegate ref F FieldRef<F>();

		private static NotSupportedException AccessorNotGenerated() => new NotSupportedException("HarmonyAot field access requires a build-time generated accessor for this call site.");
		public static FieldRef<T, F> FieldRefAccess<T, F>(string fieldName) => throw AccessorNotGenerated();
		public static FieldRef<T, F> FieldRefAccess<T, F>(FieldInfo fieldInfo) => throw AccessorNotGenerated();
		public static ref F FieldRefAccess<T, F>(T instance, string fieldName) => throw AccessorNotGenerated();
		public static ref F FieldRefAccess<T, F>(T instance, FieldInfo fieldInfo) => throw AccessorNotGenerated();
		public static FieldRef<object, F> FieldRefAccess<F>(Type type, string fieldName) => throw AccessorNotGenerated();
		public static FieldRef<object, F> FieldRefAccess<F>(string typeColonName) => throw AccessorNotGenerated();
		public static StructFieldRef<T, F> StructFieldRefAccess<T, F>(string fieldName) where T : struct => throw AccessorNotGenerated();
		public static StructFieldRef<T, F> StructFieldRefAccess<T, F>(FieldInfo fieldInfo) where T : struct => throw AccessorNotGenerated();
		public static ref F StructFieldRefAccess<T, F>(ref T instance, string fieldName) where T : struct => throw AccessorNotGenerated();
		public static ref F StructFieldRefAccess<T, F>(ref T instance, FieldInfo fieldInfo) where T : struct => throw AccessorNotGenerated();
		public static ref F StaticFieldRefAccess<T, F>(string fieldName) => throw AccessorNotGenerated();
		public static ref F StaticFieldRefAccess<F>(Type type, string fieldName) => throw AccessorNotGenerated();
		public static ref F StaticFieldRefAccess<F>(string typeColonName) => throw AccessorNotGenerated();
		public static ref F StaticFieldRefAccess<T, F>(FieldInfo fieldInfo) => throw AccessorNotGenerated();
		public static FieldRef<F> StaticFieldRefAccess<F>(FieldInfo fieldInfo) => throw AccessorNotGenerated();

		public static TDelegate MethodDelegate<TDelegate>(MethodInfo method, object instance, bool virtualCall) where TDelegate : Delegate => MethodDelegate<TDelegate>(method, instance, virtualCall, null);
		public static TDelegate MethodDelegate<TDelegate>(MethodInfo method, object instance = null, bool virtualCall = true, Type[] delegateArgs = null) where TDelegate : Delegate
		{
			if (method == null) throw new ArgumentNullException(nameof(method));
			if (!virtualCall && method.IsVirtual) throw new NotSupportedException("Nonvirtual dispatch of virtual methods requires an AOT-generated bridge.");
			if (delegateArgs != null) throw new NotSupportedException("Custom delegate argument adaptation requires an AOT-generated bridge.");
			return (TDelegate)(instance == null ? Delegate.CreateDelegate(typeof(TDelegate), method) : Delegate.CreateDelegate(typeof(TDelegate), instance, method));
		}
		public static TDelegate MethodDelegate<TDelegate>(string typeColonName, object instance, bool virtualCall) where TDelegate : Delegate => MethodDelegate<TDelegate>(typeColonName, instance, virtualCall, null);
		public static TDelegate MethodDelegate<TDelegate>(string typeColonName, object instance = null, bool virtualCall = true, Type[] delegateArgs = null) where TDelegate : Delegate => MethodDelegate<TDelegate>(Method(typeColonName), instance, virtualCall, delegateArgs);
	}
}
#endif
