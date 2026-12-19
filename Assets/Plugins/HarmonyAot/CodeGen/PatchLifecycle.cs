#if HARMONYAOT_WORKER
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Mono.Cecil;
using PatchMethod = HarmonyAot.CodeGen.HarmonyAotDirectoryWeaver.PatchMethod;

namespace HarmonyAot.CodeGen
{
	internal enum LifecycleRole { Prepare, Cleanup }

	internal sealed class PatchLifecycle : IDisposable
	{
		private readonly IEnumerable<string> _directories;
		private readonly Dictionary<string, BuildTimeLoadContext> _contexts = new Dictionary<string, BuildTimeLoadContext>(StringComparer.OrdinalIgnoreCase);

		internal PatchLifecycle(IEnumerable<string> directories)
		{
			_directories = directories.ToArray();
		}

		internal object Invoke(PatchMethod representative, string provider, MethodDefinition target, string targetPath, Exception failure, LifecycleRole role)
		{
			if (string.IsNullOrEmpty(provider)) return null;
			string purpose = role + " " + representative.PatchId;
			var definitions = representative.Method.DeclaringType.Methods.Where(item => item.Name == provider).ToArray();
			if (definitions.Length != 1) throw new InvalidOperationException(purpose + " must identify exactly one method.");
			BuildTimeLoadContext.ValidateExecutionMethod(representative.Assembly.Assembly, definitions[0], purpose);
			BuildTimeLoadContext.ValidatePureManaged(representative.Assembly.Assembly, purpose);
			if (!_contexts.TryGetValue(representative.Assembly.Path, out BuildTimeLoadContext context))
			{
				context = new BuildTimeLoadContext(_directories);
				_contexts.Add(representative.Assembly.Path, context);
			}
			Assembly assembly = FindOrLoad(context, representative.Assembly.Path, representative.Assembly.Assembly.Name.FullName);
			Type type = assembly.GetType(representative.Method.DeclaringType.FullName.Replace('/', '+'), true);
			MethodInfo method = type.Module.ResolveMethod(definitions[0].MetadataToken.ToInt32()) as MethodInfo;
			if (method == null || !method.IsStatic) throw new InvalidOperationException(purpose + " must be static.");
			if (role == LifecycleRole.Prepare && method.ReturnType != typeof(void) && method.ReturnType != typeof(bool))
				throw new InvalidOperationException(purpose + " must return void or bool.");
			if (role == LifecycleRole.Cleanup && method.ReturnType != typeof(void) && !typeof(Exception).IsAssignableFrom(method.ReturnType))
				throw new InvalidOperationException(purpose + " must return void or Exception.");

			MethodBase original = null;
			if (target != null)
			{
				Assembly targetAssembly = FindOrLoad(context, targetPath, target.Module.Assembly.Name.FullName);
				Module module = targetAssembly.GetModules().Single(item => item.ModuleVersionId == target.Module.Mvid);
				original = module.ResolveMethod(target.MetadataToken.ToInt32());
			}
			ParameterInfo[] parameters = method.GetParameters();
			object[] arguments = new object[parameters.Length];
			for (int i = 0; i < parameters.Length; i++)
			{
				Type parameterType = parameters[i].ParameterType;
				if (typeof(MethodBase).IsAssignableFrom(parameterType))
				{
					if (original != null && !parameterType.IsInstanceOfType(original)) throw new InvalidOperationException(purpose + " cannot bind " + parameters[i].Name + " to " + original + ".");
					arguments[i] = original;
				}
				else if (parameterType.FullName == "HarmonyLib.Harmony") arguments[i] = Activator.CreateInstance(parameterType, representative.OwnerId);
				else if (typeof(Exception).IsAssignableFrom(parameterType) && role == LifecycleRole.Cleanup)
				{
					if (failure != null && !parameterType.IsInstanceOfType(failure)) throw new InvalidOperationException(purpose + " cannot bind the current exception to " + parameters[i].Name + ".");
					arguments[i] = failure;
				}
				else throw new InvalidOperationException(purpose + " has an unsupported parameter: " + parameters[i] + ".");
			}
			try { return method.Invoke(null, arguments); }
			catch (TargetInvocationException exception) when (exception.InnerException != null)
			{
				ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
				throw;
			}
		}

		private static Assembly FindOrLoad(BuildTimeLoadContext context, string path, string name)
		{
			return context.Assemblies.FirstOrDefault(item => item.FullName == name) ?? context.LoadManaged(path);
		}

		public void Dispose()
		{
			foreach (BuildTimeLoadContext context in _contexts.Values) context.Dispose();
			_contexts.Clear();
		}
	}
}
#endif
