using System;

namespace UnityEngine
{
	public enum RuntimeInitializeLoadType
	{
		BeforeSceneLoad
	}

	[AttributeUsage(AttributeTargets.Method)]
	public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute
	{
		public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType)
		{
		}
	}

	public static class Debug
	{
		public static void Log(object message) { }
		public static void LogError(object message) { }
		public static void LogWarning(object message) { }
	}
}
