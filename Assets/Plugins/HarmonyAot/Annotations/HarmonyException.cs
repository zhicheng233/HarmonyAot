using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE
namespace HarmonyLib
{
	[Serializable]
	public class HarmonyException : Exception
	{
		private Dictionary<int, CodeInstruction> instructions;
		private int errorOffset;
		internal HarmonyException() { }
		internal HarmonyException(string message) : base(message) { }
		internal HarmonyException(string message, Exception innerException) : base(message, innerException) { }
		protected HarmonyException(SerializationInfo serializationInfo, StreamingContext streamingContext) { throw new NotImplementedException(); }
		internal HarmonyException(Exception innerException, Dictionary<int, CodeInstruction> instructions, int errorOffset) : base("IL Compile Error", innerException)
		{
			this.instructions = instructions;
			this.errorOffset = errorOffset;
		}
		internal static Exception Create(Exception exception, Dictionary<int, CodeInstruction> finalInstructions)
		{
			Match match = Regex.Match(exception.Message.TrimEnd(), @"Reason: Invalid IL code in.+: IL_(\d{4}): (.+)$");
			if (!match.Success) return exception;
			int offset = int.Parse(match.Groups[1].Value, System.Globalization.NumberStyles.HexNumber);
			if (exception is HarmonyException existing) { existing.instructions = finalInstructions; existing.errorOffset = offset; return existing; }
			return new HarmonyException(exception, finalInstructions, offset);
		}
		public List<KeyValuePair<int, CodeInstruction>> GetInstructionsWithOffsets() => instructions.OrderBy(pair => pair.Key).ToList();
		public List<CodeInstruction> GetInstructions() => instructions.OrderBy(pair => pair.Key).Select(pair => pair.Value).ToList();
		public int GetErrorOffset() => errorOffset;
		public int GetErrorIndex() => instructions.TryGetValue(errorOffset, out CodeInstruction instruction) ? GetInstructions().IndexOf(instruction) : -1;
	}
}
#endif
