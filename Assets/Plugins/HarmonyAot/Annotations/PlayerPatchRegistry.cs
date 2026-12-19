#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace HarmonyAot
{
	// UnityLinker recognizes this simple name without an engine assembly reference.
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Constructor | AttributeTargets.Method)]
	internal sealed class PreserveAttribute : Attribute
	{
		public PreserveAttribute() { }
	}

	[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
	public sealed class PlayerPatchManifestAttribute : Attribute
	{
		public Type Provider { get; }
		[Preserve]
		public PlayerPatchManifestAttribute(Type provider) { Provider = provider; }
	}

	public static class PlayerPatchRegistry
	{
		private sealed class Entry
		{
			internal MethodBase Target, Replacement;
			internal MethodInfo Method;
			internal string Id, Owner, Category;
			internal int Kind, Priority, Order, Switch;
			internal string[] Before, After;
		}
		private static readonly object gate = new object();
		private static readonly List<Entry> entries = new List<Entry>();
		private static readonly HashSet<Assembly> loaded = new HashSet<Assembly>();
		private static bool[] snapshot;

		// Generated wrappers only read this published array; updates always publish a copy.
		public static bool[] Capture() { return Volatile.Read(ref snapshot); }

		public static void Register(MethodBase target, MethodInfo patch, MethodBase replacement, string patchId, string owner, string category, int kind, int priority, int order, string[] before, string[] after, int switchIndex)
		{
			lock (gate)
			{
				entries.Add(new Entry { Target = target, Method = patch, Replacement = replacement, Id = patchId, Owner = owner, Category = category, Kind = kind, Priority = priority, Order = order, Before = before == null ? null : (string[])before.Clone(), After = after == null ? null : (string[])after.Clone(), Switch = switchIndex });
				if (switchIndex >= 0 && (snapshot == null || switchIndex >= snapshot.Length))
				{
					var next = new bool[switchIndex + 1];
					for (int i = 0; i < next.Length; i++) next[i] = true;
					if (snapshot != null) Array.Copy(snapshot, next, snapshot.Length);
					Volatile.Write(ref snapshot, next);
				}
			}
		}

		private static void Load()
		{
			lock (gate)
			{
				foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
				{
					if (loaded.Contains(assembly)) continue;
					var manifests = (PlayerPatchManifestAttribute[])assembly.GetCustomAttributes(typeof(PlayerPatchManifestAttribute), false);
					int start = entries.Count;
					var previous = snapshot;
					try
					{
						foreach (var manifest in manifests)
						{
							var register = manifest.Provider.GetMethod("Register", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
							if (register == null) throw new InvalidOperationException("Player patch manifest has no public static Register method: " + manifest.Provider);
							register.Invoke(null, null);
						}
					}
					catch
					{
						entries.RemoveRange(start, entries.Count - start);
						Volatile.Write(ref snapshot, previous);
						throw;
					}
					loaded.Add(assembly);
				}
			}
		}
		private static bool Enabled(Entry entry, bool[] state) { return entry.Switch < 0 || state == null || state[entry.Switch]; }
		private static Entry[] Active()
		{
			Load();
			lock (gate) { var state = snapshot; return entries.Where(e => Enabled(e, state)).ToArray(); }
		}
		internal static void Set(Func<MethodBase, MethodInfo, string, string, int, bool> match, bool enabled)
		{
			Load();
			lock (gate)
			{
				var selected = entries.Where(e => match(e.Target, e.Method, e.Owner, e.Category, e.Kind)).ToArray();
				var state = snapshot;
				if (selected.Any(e => e.Switch < 0 && Enabled(e, state) != enabled))
					throw new NotSupportedException("A build-time fixed patch cannot be changed at runtime.");
				if (selected.Any(e => e.Switch >= 0 && Enabled(e, state) != enabled))
				{
					if (entries.Any(e => e.Switch >= 0 && selected.Any(s => s.Switch == e.Switch) && !selected.Contains(e) && Enabled(e, state) != enabled))
						throw new NotSupportedException("A shared build-time patch group cannot be partially changed.");
					var next = (bool[])state.Clone();
					foreach (var e in selected) if (e.Switch >= 0) next[e.Switch] = enabled;
					Volatile.Write(ref snapshot, next);
				}
			}
		}
		internal static Patches Info(MethodBase target)
		{
			var selected = Active().Where(e => Equals(e.Target, target)).ToArray();
			if (selected.Length == 0) return null;
			Func<int, Patch[]> get = kind => selected.Where(e => e.Kind == kind).Select(e => new Patch(e.Method, e.Order, e.Owner, e.Priority, e.Before == null ? null : (string[])e.Before.Clone(), e.After == null ? null : (string[])e.After.Clone(), false)).ToArray();
			return new Patches(get(1), get(2), get(3), get(4));
		}
		internal static MethodBase[] Patched(string owner = null) { return Active().Where(e => owner == null || e.Owner == owner).Select(e => e.Target).Distinct().ToArray(); }
		internal static MethodBase Original(MethodInfo replacement) { Load(); lock (gate) return entries.Where(e => Equals(e.Replacement, replacement)).Select(e => e.Target).FirstOrDefault(); }
		internal static MethodInfo[] Replacements(Type type, string owner) { return Active().Where(e => e.Method.DeclaringType == type && e.Owner == owner).Select(e => e.Replacement as MethodInfo).Where(m => m != null).Distinct().ToArray(); }
		internal static Dictionary<string, Version> Versions(out Version current)
		{
			current = typeof(Harmony).Assembly.GetName().Version;
			var result = new Dictionary<string, Version>();
			foreach (var entry in Active())
			{
				var name = entry.Method.DeclaringType.Assembly.GetReferencedAssemblies().FirstOrDefault(a => a.Name == "0Harmony");
				if (name != null) result[entry.Owner] = name.Version;
			}
			return result;
		}
	}
}
#endif
