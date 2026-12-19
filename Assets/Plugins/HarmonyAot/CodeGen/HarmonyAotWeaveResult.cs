#if HARMONYAOT_WORKER
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HarmonyAot.CodeGen
{
	public sealed class HarmonyAotWeaveEntry
	{
		public string PatchId;
		public string Kind;
		public string Source;
		public string Target;
		public string Status;
		public int MatchCount;
		public string Message;
		public string Configuration;
		public bool? Enabled;
	}

	public sealed class HarmonyAotWeaveResult
	{
		public readonly List<HarmonyAotWeaveEntry> Entries = new List<HarmonyAotWeaveEntry>();
		public readonly List<string> Warnings = new List<string>();
		public readonly List<string> Errors = new List<string>();
		public readonly HashSet<string> ChangedAssemblies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		public bool Success
		{
			get { return Errors.Count == 0; }
		}

		public void WriteJson(string path)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			StringBuilder builder = new StringBuilder();
			builder.Append("{\n  \"success\": ").Append(Success ? "true" : "false").Append(",\n");
			AppendStrings(builder, "changedAssemblies", ChangedAssemblies);
			builder.Append(",\n");
			AppendStrings(builder, "warnings", Warnings);
			builder.Append(",\n");
			AppendStrings(builder, "errors", Errors);
			builder.Append(",\n  \"entries\": [");
			for (int i = 0; i < Entries.Count; i++)
			{
				HarmonyAotWeaveEntry entry = Entries[i];
				if (i != 0)
				{
					builder.Append(',');
				}
				builder.Append("\n    {")
					.Append("\"patchId\":\"").Append(Escape(entry.PatchId)).Append("\",")
					.Append("\"kind\":\"").Append(Escape(entry.Kind)).Append("\",")
					.Append("\"source\":\"").Append(Escape(entry.Source)).Append("\",")
					.Append("\"target\":\"").Append(Escape(entry.Target)).Append("\",")
					.Append("\"status\":\"").Append(Escape(entry.Status)).Append("\",")
					.Append("\"matchCount\":").Append(entry.MatchCount).Append(',')
					.Append("\"message\":\"").Append(Escape(entry.Message)).Append("\",")
					.Append("\"configuration\":\"").Append(Escape(entry.Configuration)).Append("\",")
					.Append("\"enabled\":").Append(entry.Enabled == true ? "true" : entry.Enabled == false ? "false" : "null").Append('}');
			}
			builder.Append("\n  ]\n}\n");
			File.WriteAllText(path, builder.ToString());
		}

		private static void AppendStrings(StringBuilder builder, string name, IEnumerable<string> values)
		{
			builder.Append("  \"").Append(name).Append("\": [");
			bool first = true;
			foreach (string value in values)
			{
				if (!first)
				{
					builder.Append(',');
				}
				builder.Append("\n    \"").Append(Escape(value)).Append('"');
				first = false;
			}
			if (!first)
			{
				builder.Append('\n').Append("  ");
			}
			builder.Append(']');
		}

		private static string Escape(string value)
		{
			return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
		}
	}
}
#endif
