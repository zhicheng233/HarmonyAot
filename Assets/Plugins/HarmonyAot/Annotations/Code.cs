using System.Reflection.Emit;

#if UNITY_ANDROID || UNITY_IOS || HARMONYAOT_STANDALONE_FACADE
namespace HarmonyLib
{
	public static class Code
	{
		public static Operand_ Operand => new Operand_();
		public class Operand_ : CodeMatch
		{
			public Operand_ this[object operand = null, string name = null] { get { operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Nop_ Nop => new Nop_(OpCodes.Nop);
		public class Nop_ : CodeMatch
		{
			public Nop_(OpCode opcode) : base(opcode) { }
			public Nop_ this[object operand = null, string name = null] { get { opcode = OpCodes.Nop; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Break_ Break => new Break_(OpCodes.Break);
		public class Break_ : CodeMatch
		{
			public Break_(OpCode opcode) : base(opcode) { }
			public Break_ this[object operand = null, string name = null] { get { opcode = OpCodes.Break; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldarg_0_ Ldarg_0 => new Ldarg_0_(OpCodes.Ldarg_0);
		public class Ldarg_0_ : CodeMatch
		{
			public Ldarg_0_(OpCode opcode) : base(opcode) { }
			public Ldarg_0_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldarg_0; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldarg_1_ Ldarg_1 => new Ldarg_1_(OpCodes.Ldarg_1);
		public class Ldarg_1_ : CodeMatch
		{
			public Ldarg_1_(OpCode opcode) : base(opcode) { }
			public Ldarg_1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldarg_1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldarg_2_ Ldarg_2 => new Ldarg_2_(OpCodes.Ldarg_2);
		public class Ldarg_2_ : CodeMatch
		{
			public Ldarg_2_(OpCode opcode) : base(opcode) { }
			public Ldarg_2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldarg_2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldarg_3_ Ldarg_3 => new Ldarg_3_(OpCodes.Ldarg_3);
		public class Ldarg_3_ : CodeMatch
		{
			public Ldarg_3_(OpCode opcode) : base(opcode) { }
			public Ldarg_3_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldarg_3; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldloc_0_ Ldloc_0 => new Ldloc_0_(OpCodes.Ldloc_0);
		public class Ldloc_0_ : CodeMatch
		{
			public Ldloc_0_(OpCode opcode) : base(opcode) { }
			public Ldloc_0_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldloc_0; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldloc_1_ Ldloc_1 => new Ldloc_1_(OpCodes.Ldloc_1);
		public class Ldloc_1_ : CodeMatch
		{
			public Ldloc_1_(OpCode opcode) : base(opcode) { }
			public Ldloc_1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldloc_1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldloc_2_ Ldloc_2 => new Ldloc_2_(OpCodes.Ldloc_2);
		public class Ldloc_2_ : CodeMatch
		{
			public Ldloc_2_(OpCode opcode) : base(opcode) { }
			public Ldloc_2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldloc_2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldloc_3_ Ldloc_3 => new Ldloc_3_(OpCodes.Ldloc_3);
		public class Ldloc_3_ : CodeMatch
		{
			public Ldloc_3_(OpCode opcode) : base(opcode) { }
			public Ldloc_3_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldloc_3; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stloc_0_ Stloc_0 => new Stloc_0_(OpCodes.Stloc_0);
		public class Stloc_0_ : CodeMatch
		{
			public Stloc_0_(OpCode opcode) : base(opcode) { }
			public Stloc_0_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stloc_0; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stloc_1_ Stloc_1 => new Stloc_1_(OpCodes.Stloc_1);
		public class Stloc_1_ : CodeMatch
		{
			public Stloc_1_(OpCode opcode) : base(opcode) { }
			public Stloc_1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stloc_1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stloc_2_ Stloc_2 => new Stloc_2_(OpCodes.Stloc_2);
		public class Stloc_2_ : CodeMatch
		{
			public Stloc_2_(OpCode opcode) : base(opcode) { }
			public Stloc_2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stloc_2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stloc_3_ Stloc_3 => new Stloc_3_(OpCodes.Stloc_3);
		public class Stloc_3_ : CodeMatch
		{
			public Stloc_3_(OpCode opcode) : base(opcode) { }
			public Stloc_3_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stloc_3; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldarg_S_ Ldarg_S => new Ldarg_S_(OpCodes.Ldarg_S);
		public class Ldarg_S_ : CodeMatch
		{
			public Ldarg_S_(OpCode opcode) : base(opcode) { }
			public Ldarg_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldarg_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldarga_S_ Ldarga_S => new Ldarga_S_(OpCodes.Ldarga_S);
		public class Ldarga_S_ : CodeMatch
		{
			public Ldarga_S_(OpCode opcode) : base(opcode) { }
			public Ldarga_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldarga_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Starg_S_ Starg_S => new Starg_S_(OpCodes.Starg_S);
		public class Starg_S_ : CodeMatch
		{
			public Starg_S_(OpCode opcode) : base(opcode) { }
			public Starg_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Starg_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldloc_S_ Ldloc_S => new Ldloc_S_(OpCodes.Ldloc_S);
		public class Ldloc_S_ : CodeMatch
		{
			public Ldloc_S_(OpCode opcode) : base(opcode) { }
			public Ldloc_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldloc_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldloca_S_ Ldloca_S => new Ldloca_S_(OpCodes.Ldloca_S);
		public class Ldloca_S_ : CodeMatch
		{
			public Ldloca_S_(OpCode opcode) : base(opcode) { }
			public Ldloca_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldloca_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stloc_S_ Stloc_S => new Stloc_S_(OpCodes.Stloc_S);
		public class Stloc_S_ : CodeMatch
		{
			public Stloc_S_(OpCode opcode) : base(opcode) { }
			public Stloc_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stloc_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldnull_ Ldnull => new Ldnull_(OpCodes.Ldnull);
		public class Ldnull_ : CodeMatch
		{
			public Ldnull_(OpCode opcode) : base(opcode) { }
			public Ldnull_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldnull; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_M1_ Ldc_I4_M1 => new Ldc_I4_M1_(OpCodes.Ldc_I4_M1);
		public class Ldc_I4_M1_ : CodeMatch
		{
			public Ldc_I4_M1_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_M1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_M1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_0_ Ldc_I4_0 => new Ldc_I4_0_(OpCodes.Ldc_I4_0);
		public class Ldc_I4_0_ : CodeMatch
		{
			public Ldc_I4_0_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_0_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_0; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_1_ Ldc_I4_1 => new Ldc_I4_1_(OpCodes.Ldc_I4_1);
		public class Ldc_I4_1_ : CodeMatch
		{
			public Ldc_I4_1_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_2_ Ldc_I4_2 => new Ldc_I4_2_(OpCodes.Ldc_I4_2);
		public class Ldc_I4_2_ : CodeMatch
		{
			public Ldc_I4_2_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_3_ Ldc_I4_3 => new Ldc_I4_3_(OpCodes.Ldc_I4_3);
		public class Ldc_I4_3_ : CodeMatch
		{
			public Ldc_I4_3_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_3_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_3; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_4_ Ldc_I4_4 => new Ldc_I4_4_(OpCodes.Ldc_I4_4);
		public class Ldc_I4_4_ : CodeMatch
		{
			public Ldc_I4_4_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_5_ Ldc_I4_5 => new Ldc_I4_5_(OpCodes.Ldc_I4_5);
		public class Ldc_I4_5_ : CodeMatch
		{
			public Ldc_I4_5_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_5_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_5; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_6_ Ldc_I4_6 => new Ldc_I4_6_(OpCodes.Ldc_I4_6);
		public class Ldc_I4_6_ : CodeMatch
		{
			public Ldc_I4_6_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_6_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_6; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_7_ Ldc_I4_7 => new Ldc_I4_7_(OpCodes.Ldc_I4_7);
		public class Ldc_I4_7_ : CodeMatch
		{
			public Ldc_I4_7_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_7_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_7; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_8_ Ldc_I4_8 => new Ldc_I4_8_(OpCodes.Ldc_I4_8);
		public class Ldc_I4_8_ : CodeMatch
		{
			public Ldc_I4_8_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_S_ Ldc_I4_S => new Ldc_I4_S_(OpCodes.Ldc_I4_S);
		public class Ldc_I4_S_ : CodeMatch
		{
			public Ldc_I4_S_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I4_ Ldc_I4 => new Ldc_I4_(OpCodes.Ldc_I4);
		public class Ldc_I4_ : CodeMatch
		{
			public Ldc_I4_(OpCode opcode) : base(opcode) { }
			public Ldc_I4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_I8_ Ldc_I8 => new Ldc_I8_(OpCodes.Ldc_I8);
		public class Ldc_I8_ : CodeMatch
		{
			public Ldc_I8_(OpCode opcode) : base(opcode) { }
			public Ldc_I8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_I8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_R4_ Ldc_R4 => new Ldc_R4_(OpCodes.Ldc_R4);
		public class Ldc_R4_ : CodeMatch
		{
			public Ldc_R4_(OpCode opcode) : base(opcode) { }
			public Ldc_R4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_R4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldc_R8_ Ldc_R8 => new Ldc_R8_(OpCodes.Ldc_R8);
		public class Ldc_R8_ : CodeMatch
		{
			public Ldc_R8_(OpCode opcode) : base(opcode) { }
			public Ldc_R8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldc_R8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Dup_ Dup => new Dup_(OpCodes.Dup);
		public class Dup_ : CodeMatch
		{
			public Dup_(OpCode opcode) : base(opcode) { }
			public Dup_ this[object operand = null, string name = null] { get { opcode = OpCodes.Dup; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Pop_ Pop => new Pop_(OpCodes.Pop);
		public class Pop_ : CodeMatch
		{
			public Pop_(OpCode opcode) : base(opcode) { }
			public Pop_ this[object operand = null, string name = null] { get { opcode = OpCodes.Pop; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Jmp_ Jmp => new Jmp_(OpCodes.Jmp);
		public class Jmp_ : CodeMatch
		{
			public Jmp_(OpCode opcode) : base(opcode) { }
			public Jmp_ this[object operand = null, string name = null] { get { opcode = OpCodes.Jmp; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Call_ Call => new Call_(OpCodes.Call);
		public class Call_ : CodeMatch
		{
			public Call_(OpCode opcode) : base(opcode) { }
			public Call_ this[object operand = null, string name = null] { get { opcode = OpCodes.Call; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Calli_ Calli => new Calli_(OpCodes.Calli);
		public class Calli_ : CodeMatch
		{
			public Calli_(OpCode opcode) : base(opcode) { }
			public Calli_ this[object operand = null, string name = null] { get { opcode = OpCodes.Calli; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ret_ Ret => new Ret_(OpCodes.Ret);
		public class Ret_ : CodeMatch
		{
			public Ret_(OpCode opcode) : base(opcode) { }
			public Ret_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ret; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Br_S_ Br_S => new Br_S_(OpCodes.Br_S);
		public class Br_S_ : CodeMatch
		{
			public Br_S_(OpCode opcode) : base(opcode) { }
			public Br_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Br_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Brfalse_S_ Brfalse_S => new Brfalse_S_(OpCodes.Brfalse_S);
		public class Brfalse_S_ : CodeMatch
		{
			public Brfalse_S_(OpCode opcode) : base(opcode) { }
			public Brfalse_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Brfalse_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Brtrue_S_ Brtrue_S => new Brtrue_S_(OpCodes.Brtrue_S);
		public class Brtrue_S_ : CodeMatch
		{
			public Brtrue_S_(OpCode opcode) : base(opcode) { }
			public Brtrue_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Brtrue_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Beq_S_ Beq_S => new Beq_S_(OpCodes.Beq_S);
		public class Beq_S_ : CodeMatch
		{
			public Beq_S_(OpCode opcode) : base(opcode) { }
			public Beq_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Beq_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bge_S_ Bge_S => new Bge_S_(OpCodes.Bge_S);
		public class Bge_S_ : CodeMatch
		{
			public Bge_S_(OpCode opcode) : base(opcode) { }
			public Bge_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bge_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bgt_S_ Bgt_S => new Bgt_S_(OpCodes.Bgt_S);
		public class Bgt_S_ : CodeMatch
		{
			public Bgt_S_(OpCode opcode) : base(opcode) { }
			public Bgt_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bgt_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ble_S_ Ble_S => new Ble_S_(OpCodes.Ble_S);
		public class Ble_S_ : CodeMatch
		{
			public Ble_S_(OpCode opcode) : base(opcode) { }
			public Ble_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ble_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Blt_S_ Blt_S => new Blt_S_(OpCodes.Blt_S);
		public class Blt_S_ : CodeMatch
		{
			public Blt_S_(OpCode opcode) : base(opcode) { }
			public Blt_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Blt_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bne_Un_S_ Bne_Un_S => new Bne_Un_S_(OpCodes.Bne_Un_S);
		public class Bne_Un_S_ : CodeMatch
		{
			public Bne_Un_S_(OpCode opcode) : base(opcode) { }
			public Bne_Un_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bne_Un_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bge_Un_S_ Bge_Un_S => new Bge_Un_S_(OpCodes.Bge_Un_S);
		public class Bge_Un_S_ : CodeMatch
		{
			public Bge_Un_S_(OpCode opcode) : base(opcode) { }
			public Bge_Un_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bge_Un_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bgt_Un_S_ Bgt_Un_S => new Bgt_Un_S_(OpCodes.Bgt_Un_S);
		public class Bgt_Un_S_ : CodeMatch
		{
			public Bgt_Un_S_(OpCode opcode) : base(opcode) { }
			public Bgt_Un_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bgt_Un_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ble_Un_S_ Ble_Un_S => new Ble_Un_S_(OpCodes.Ble_Un_S);
		public class Ble_Un_S_ : CodeMatch
		{
			public Ble_Un_S_(OpCode opcode) : base(opcode) { }
			public Ble_Un_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ble_Un_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Blt_Un_S_ Blt_Un_S => new Blt_Un_S_(OpCodes.Blt_Un_S);
		public class Blt_Un_S_ : CodeMatch
		{
			public Blt_Un_S_(OpCode opcode) : base(opcode) { }
			public Blt_Un_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Blt_Un_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Br_ Br => new Br_(OpCodes.Br);
		public class Br_ : CodeMatch
		{
			public Br_(OpCode opcode) : base(opcode) { }
			public Br_ this[object operand = null, string name = null] { get { opcode = OpCodes.Br; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Brfalse_ Brfalse => new Brfalse_(OpCodes.Brfalse);
		public class Brfalse_ : CodeMatch
		{
			public Brfalse_(OpCode opcode) : base(opcode) { }
			public Brfalse_ this[object operand = null, string name = null] { get { opcode = OpCodes.Brfalse; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Brtrue_ Brtrue => new Brtrue_(OpCodes.Brtrue);
		public class Brtrue_ : CodeMatch
		{
			public Brtrue_(OpCode opcode) : base(opcode) { }
			public Brtrue_ this[object operand = null, string name = null] { get { opcode = OpCodes.Brtrue; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Beq_ Beq => new Beq_(OpCodes.Beq);
		public class Beq_ : CodeMatch
		{
			public Beq_(OpCode opcode) : base(opcode) { }
			public Beq_ this[object operand = null, string name = null] { get { opcode = OpCodes.Beq; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bge_ Bge => new Bge_(OpCodes.Bge);
		public class Bge_ : CodeMatch
		{
			public Bge_(OpCode opcode) : base(opcode) { }
			public Bge_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bge; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bgt_ Bgt => new Bgt_(OpCodes.Bgt);
		public class Bgt_ : CodeMatch
		{
			public Bgt_(OpCode opcode) : base(opcode) { }
			public Bgt_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bgt; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ble_ Ble => new Ble_(OpCodes.Ble);
		public class Ble_ : CodeMatch
		{
			public Ble_(OpCode opcode) : base(opcode) { }
			public Ble_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ble; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Blt_ Blt => new Blt_(OpCodes.Blt);
		public class Blt_ : CodeMatch
		{
			public Blt_(OpCode opcode) : base(opcode) { }
			public Blt_ this[object operand = null, string name = null] { get { opcode = OpCodes.Blt; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bne_Un_ Bne_Un => new Bne_Un_(OpCodes.Bne_Un);
		public class Bne_Un_ : CodeMatch
		{
			public Bne_Un_(OpCode opcode) : base(opcode) { }
			public Bne_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bne_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bge_Un_ Bge_Un => new Bge_Un_(OpCodes.Bge_Un);
		public class Bge_Un_ : CodeMatch
		{
			public Bge_Un_(OpCode opcode) : base(opcode) { }
			public Bge_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bge_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Bgt_Un_ Bgt_Un => new Bgt_Un_(OpCodes.Bgt_Un);
		public class Bgt_Un_ : CodeMatch
		{
			public Bgt_Un_(OpCode opcode) : base(opcode) { }
			public Bgt_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Bgt_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ble_Un_ Ble_Un => new Ble_Un_(OpCodes.Ble_Un);
		public class Ble_Un_ : CodeMatch
		{
			public Ble_Un_(OpCode opcode) : base(opcode) { }
			public Ble_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ble_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Blt_Un_ Blt_Un => new Blt_Un_(OpCodes.Blt_Un);
		public class Blt_Un_ : CodeMatch
		{
			public Blt_Un_(OpCode opcode) : base(opcode) { }
			public Blt_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Blt_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Switch_ Switch => new Switch_(OpCodes.Switch);
		public class Switch_ : CodeMatch
		{
			public Switch_(OpCode opcode) : base(opcode) { }
			public Switch_ this[object operand = null, string name = null] { get { opcode = OpCodes.Switch; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_I1_ Ldind_I1 => new Ldind_I1_(OpCodes.Ldind_I1);
		public class Ldind_I1_ : CodeMatch
		{
			public Ldind_I1_(OpCode opcode) : base(opcode) { }
			public Ldind_I1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_I1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_U1_ Ldind_U1 => new Ldind_U1_(OpCodes.Ldind_U1);
		public class Ldind_U1_ : CodeMatch
		{
			public Ldind_U1_(OpCode opcode) : base(opcode) { }
			public Ldind_U1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_U1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_I2_ Ldind_I2 => new Ldind_I2_(OpCodes.Ldind_I2);
		public class Ldind_I2_ : CodeMatch
		{
			public Ldind_I2_(OpCode opcode) : base(opcode) { }
			public Ldind_I2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_I2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_U2_ Ldind_U2 => new Ldind_U2_(OpCodes.Ldind_U2);
		public class Ldind_U2_ : CodeMatch
		{
			public Ldind_U2_(OpCode opcode) : base(opcode) { }
			public Ldind_U2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_U2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_I4_ Ldind_I4 => new Ldind_I4_(OpCodes.Ldind_I4);
		public class Ldind_I4_ : CodeMatch
		{
			public Ldind_I4_(OpCode opcode) : base(opcode) { }
			public Ldind_I4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_I4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_U4_ Ldind_U4 => new Ldind_U4_(OpCodes.Ldind_U4);
		public class Ldind_U4_ : CodeMatch
		{
			public Ldind_U4_(OpCode opcode) : base(opcode) { }
			public Ldind_U4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_U4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_I8_ Ldind_I8 => new Ldind_I8_(OpCodes.Ldind_I8);
		public class Ldind_I8_ : CodeMatch
		{
			public Ldind_I8_(OpCode opcode) : base(opcode) { }
			public Ldind_I8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_I8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_I_ Ldind_I => new Ldind_I_(OpCodes.Ldind_I);
		public class Ldind_I_ : CodeMatch
		{
			public Ldind_I_(OpCode opcode) : base(opcode) { }
			public Ldind_I_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_I; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_R4_ Ldind_R4 => new Ldind_R4_(OpCodes.Ldind_R4);
		public class Ldind_R4_ : CodeMatch
		{
			public Ldind_R4_(OpCode opcode) : base(opcode) { }
			public Ldind_R4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_R4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_R8_ Ldind_R8 => new Ldind_R8_(OpCodes.Ldind_R8);
		public class Ldind_R8_ : CodeMatch
		{
			public Ldind_R8_(OpCode opcode) : base(opcode) { }
			public Ldind_R8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_R8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldind_Ref_ Ldind_Ref => new Ldind_Ref_(OpCodes.Ldind_Ref);
		public class Ldind_Ref_ : CodeMatch
		{
			public Ldind_Ref_(OpCode opcode) : base(opcode) { }
			public Ldind_Ref_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldind_Ref; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stind_Ref_ Stind_Ref => new Stind_Ref_(OpCodes.Stind_Ref);
		public class Stind_Ref_ : CodeMatch
		{
			public Stind_Ref_(OpCode opcode) : base(opcode) { }
			public Stind_Ref_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stind_Ref; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stind_I1_ Stind_I1 => new Stind_I1_(OpCodes.Stind_I1);
		public class Stind_I1_ : CodeMatch
		{
			public Stind_I1_(OpCode opcode) : base(opcode) { }
			public Stind_I1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stind_I1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stind_I2_ Stind_I2 => new Stind_I2_(OpCodes.Stind_I2);
		public class Stind_I2_ : CodeMatch
		{
			public Stind_I2_(OpCode opcode) : base(opcode) { }
			public Stind_I2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stind_I2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stind_I4_ Stind_I4 => new Stind_I4_(OpCodes.Stind_I4);
		public class Stind_I4_ : CodeMatch
		{
			public Stind_I4_(OpCode opcode) : base(opcode) { }
			public Stind_I4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stind_I4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stind_I8_ Stind_I8 => new Stind_I8_(OpCodes.Stind_I8);
		public class Stind_I8_ : CodeMatch
		{
			public Stind_I8_(OpCode opcode) : base(opcode) { }
			public Stind_I8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stind_I8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stind_R4_ Stind_R4 => new Stind_R4_(OpCodes.Stind_R4);
		public class Stind_R4_ : CodeMatch
		{
			public Stind_R4_(OpCode opcode) : base(opcode) { }
			public Stind_R4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stind_R4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stind_R8_ Stind_R8 => new Stind_R8_(OpCodes.Stind_R8);
		public class Stind_R8_ : CodeMatch
		{
			public Stind_R8_(OpCode opcode) : base(opcode) { }
			public Stind_R8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stind_R8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Add_ Add => new Add_(OpCodes.Add);
		public class Add_ : CodeMatch
		{
			public Add_(OpCode opcode) : base(opcode) { }
			public Add_ this[object operand = null, string name = null] { get { opcode = OpCodes.Add; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Sub_ Sub => new Sub_(OpCodes.Sub);
		public class Sub_ : CodeMatch
		{
			public Sub_(OpCode opcode) : base(opcode) { }
			public Sub_ this[object operand = null, string name = null] { get { opcode = OpCodes.Sub; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Mul_ Mul => new Mul_(OpCodes.Mul);
		public class Mul_ : CodeMatch
		{
			public Mul_(OpCode opcode) : base(opcode) { }
			public Mul_ this[object operand = null, string name = null] { get { opcode = OpCodes.Mul; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Div_ Div => new Div_(OpCodes.Div);
		public class Div_ : CodeMatch
		{
			public Div_(OpCode opcode) : base(opcode) { }
			public Div_ this[object operand = null, string name = null] { get { opcode = OpCodes.Div; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Div_Un_ Div_Un => new Div_Un_(OpCodes.Div_Un);
		public class Div_Un_ : CodeMatch
		{
			public Div_Un_(OpCode opcode) : base(opcode) { }
			public Div_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Div_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Rem_ Rem => new Rem_(OpCodes.Rem);
		public class Rem_ : CodeMatch
		{
			public Rem_(OpCode opcode) : base(opcode) { }
			public Rem_ this[object operand = null, string name = null] { get { opcode = OpCodes.Rem; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Rem_Un_ Rem_Un => new Rem_Un_(OpCodes.Rem_Un);
		public class Rem_Un_ : CodeMatch
		{
			public Rem_Un_(OpCode opcode) : base(opcode) { }
			public Rem_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Rem_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static And_ And => new And_(OpCodes.And);
		public class And_ : CodeMatch
		{
			public And_(OpCode opcode) : base(opcode) { }
			public And_ this[object operand = null, string name = null] { get { opcode = OpCodes.And; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Or_ Or => new Or_(OpCodes.Or);
		public class Or_ : CodeMatch
		{
			public Or_(OpCode opcode) : base(opcode) { }
			public Or_ this[object operand = null, string name = null] { get { opcode = OpCodes.Or; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Xor_ Xor => new Xor_(OpCodes.Xor);
		public class Xor_ : CodeMatch
		{
			public Xor_(OpCode opcode) : base(opcode) { }
			public Xor_ this[object operand = null, string name = null] { get { opcode = OpCodes.Xor; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Shl_ Shl => new Shl_(OpCodes.Shl);
		public class Shl_ : CodeMatch
		{
			public Shl_(OpCode opcode) : base(opcode) { }
			public Shl_ this[object operand = null, string name = null] { get { opcode = OpCodes.Shl; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Shr_ Shr => new Shr_(OpCodes.Shr);
		public class Shr_ : CodeMatch
		{
			public Shr_(OpCode opcode) : base(opcode) { }
			public Shr_ this[object operand = null, string name = null] { get { opcode = OpCodes.Shr; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Shr_Un_ Shr_Un => new Shr_Un_(OpCodes.Shr_Un);
		public class Shr_Un_ : CodeMatch
		{
			public Shr_Un_(OpCode opcode) : base(opcode) { }
			public Shr_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Shr_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Neg_ Neg => new Neg_(OpCodes.Neg);
		public class Neg_ : CodeMatch
		{
			public Neg_(OpCode opcode) : base(opcode) { }
			public Neg_ this[object operand = null, string name = null] { get { opcode = OpCodes.Neg; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Not_ Not => new Not_(OpCodes.Not);
		public class Not_ : CodeMatch
		{
			public Not_(OpCode opcode) : base(opcode) { }
			public Not_ this[object operand = null, string name = null] { get { opcode = OpCodes.Not; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_I1_ Conv_I1 => new Conv_I1_(OpCodes.Conv_I1);
		public class Conv_I1_ : CodeMatch
		{
			public Conv_I1_(OpCode opcode) : base(opcode) { }
			public Conv_I1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_I1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_I2_ Conv_I2 => new Conv_I2_(OpCodes.Conv_I2);
		public class Conv_I2_ : CodeMatch
		{
			public Conv_I2_(OpCode opcode) : base(opcode) { }
			public Conv_I2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_I2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_I4_ Conv_I4 => new Conv_I4_(OpCodes.Conv_I4);
		public class Conv_I4_ : CodeMatch
		{
			public Conv_I4_(OpCode opcode) : base(opcode) { }
			public Conv_I4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_I4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_I8_ Conv_I8 => new Conv_I8_(OpCodes.Conv_I8);
		public class Conv_I8_ : CodeMatch
		{
			public Conv_I8_(OpCode opcode) : base(opcode) { }
			public Conv_I8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_I8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_R4_ Conv_R4 => new Conv_R4_(OpCodes.Conv_R4);
		public class Conv_R4_ : CodeMatch
		{
			public Conv_R4_(OpCode opcode) : base(opcode) { }
			public Conv_R4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_R4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_R8_ Conv_R8 => new Conv_R8_(OpCodes.Conv_R8);
		public class Conv_R8_ : CodeMatch
		{
			public Conv_R8_(OpCode opcode) : base(opcode) { }
			public Conv_R8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_R8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_U4_ Conv_U4 => new Conv_U4_(OpCodes.Conv_U4);
		public class Conv_U4_ : CodeMatch
		{
			public Conv_U4_(OpCode opcode) : base(opcode) { }
			public Conv_U4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_U4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_U8_ Conv_U8 => new Conv_U8_(OpCodes.Conv_U8);
		public class Conv_U8_ : CodeMatch
		{
			public Conv_U8_(OpCode opcode) : base(opcode) { }
			public Conv_U8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_U8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Callvirt_ Callvirt => new Callvirt_(OpCodes.Callvirt);
		public class Callvirt_ : CodeMatch
		{
			public Callvirt_(OpCode opcode) : base(opcode) { }
			public Callvirt_ this[object operand = null, string name = null] { get { opcode = OpCodes.Callvirt; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Cpobj_ Cpobj => new Cpobj_(OpCodes.Cpobj);
		public class Cpobj_ : CodeMatch
		{
			public Cpobj_(OpCode opcode) : base(opcode) { }
			public Cpobj_ this[object operand = null, string name = null] { get { opcode = OpCodes.Cpobj; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldobj_ Ldobj => new Ldobj_(OpCodes.Ldobj);
		public class Ldobj_ : CodeMatch
		{
			public Ldobj_(OpCode opcode) : base(opcode) { }
			public Ldobj_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldobj; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldstr_ Ldstr => new Ldstr_(OpCodes.Ldstr);
		public class Ldstr_ : CodeMatch
		{
			public Ldstr_(OpCode opcode) : base(opcode) { }
			public Ldstr_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldstr; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Newobj_ Newobj => new Newobj_(OpCodes.Newobj);
		public class Newobj_ : CodeMatch
		{
			public Newobj_(OpCode opcode) : base(opcode) { }
			public Newobj_ this[object operand = null, string name = null] { get { opcode = OpCodes.Newobj; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Castclass_ Castclass => new Castclass_(OpCodes.Castclass);
		public class Castclass_ : CodeMatch
		{
			public Castclass_(OpCode opcode) : base(opcode) { }
			public Castclass_ this[object operand = null, string name = null] { get { opcode = OpCodes.Castclass; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Isinst_ Isinst => new Isinst_(OpCodes.Isinst);
		public class Isinst_ : CodeMatch
		{
			public Isinst_(OpCode opcode) : base(opcode) { }
			public Isinst_ this[object operand = null, string name = null] { get { opcode = OpCodes.Isinst; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_R_Un_ Conv_R_Un => new Conv_R_Un_(OpCodes.Conv_R_Un);
		public class Conv_R_Un_ : CodeMatch
		{
			public Conv_R_Un_(OpCode opcode) : base(opcode) { }
			public Conv_R_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_R_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Unbox_ Unbox => new Unbox_(OpCodes.Unbox);
		public class Unbox_ : CodeMatch
		{
			public Unbox_(OpCode opcode) : base(opcode) { }
			public Unbox_ this[object operand = null, string name = null] { get { opcode = OpCodes.Unbox; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Throw_ Throw => new Throw_(OpCodes.Throw);
		public class Throw_ : CodeMatch
		{
			public Throw_(OpCode opcode) : base(opcode) { }
			public Throw_ this[object operand = null, string name = null] { get { opcode = OpCodes.Throw; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldfld_ Ldfld => new Ldfld_(OpCodes.Ldfld);
		public class Ldfld_ : CodeMatch
		{
			public Ldfld_(OpCode opcode) : base(opcode) { }
			public Ldfld_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldfld; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldflda_ Ldflda => new Ldflda_(OpCodes.Ldflda);
		public class Ldflda_ : CodeMatch
		{
			public Ldflda_(OpCode opcode) : base(opcode) { }
			public Ldflda_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldflda; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stfld_ Stfld => new Stfld_(OpCodes.Stfld);
		public class Stfld_ : CodeMatch
		{
			public Stfld_(OpCode opcode) : base(opcode) { }
			public Stfld_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stfld; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldsfld_ Ldsfld => new Ldsfld_(OpCodes.Ldsfld);
		public class Ldsfld_ : CodeMatch
		{
			public Ldsfld_(OpCode opcode) : base(opcode) { }
			public Ldsfld_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldsfld; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldsflda_ Ldsflda => new Ldsflda_(OpCodes.Ldsflda);
		public class Ldsflda_ : CodeMatch
		{
			public Ldsflda_(OpCode opcode) : base(opcode) { }
			public Ldsflda_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldsflda; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stsfld_ Stsfld => new Stsfld_(OpCodes.Stsfld);
		public class Stsfld_ : CodeMatch
		{
			public Stsfld_(OpCode opcode) : base(opcode) { }
			public Stsfld_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stsfld; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stobj_ Stobj => new Stobj_(OpCodes.Stobj);
		public class Stobj_ : CodeMatch
		{
			public Stobj_(OpCode opcode) : base(opcode) { }
			public Stobj_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stobj; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I1_Un_ Conv_Ovf_I1_Un => new Conv_Ovf_I1_Un_(OpCodes.Conv_Ovf_I1_Un);
		public class Conv_Ovf_I1_Un_ : CodeMatch
		{
			public Conv_Ovf_I1_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I1_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I1_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I2_Un_ Conv_Ovf_I2_Un => new Conv_Ovf_I2_Un_(OpCodes.Conv_Ovf_I2_Un);
		public class Conv_Ovf_I2_Un_ : CodeMatch
		{
			public Conv_Ovf_I2_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I2_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I2_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I4_Un_ Conv_Ovf_I4_Un => new Conv_Ovf_I4_Un_(OpCodes.Conv_Ovf_I4_Un);
		public class Conv_Ovf_I4_Un_ : CodeMatch
		{
			public Conv_Ovf_I4_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I4_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I4_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I8_Un_ Conv_Ovf_I8_Un => new Conv_Ovf_I8_Un_(OpCodes.Conv_Ovf_I8_Un);
		public class Conv_Ovf_I8_Un_ : CodeMatch
		{
			public Conv_Ovf_I8_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I8_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I8_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U1_Un_ Conv_Ovf_U1_Un => new Conv_Ovf_U1_Un_(OpCodes.Conv_Ovf_U1_Un);
		public class Conv_Ovf_U1_Un_ : CodeMatch
		{
			public Conv_Ovf_U1_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U1_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U1_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U2_Un_ Conv_Ovf_U2_Un => new Conv_Ovf_U2_Un_(OpCodes.Conv_Ovf_U2_Un);
		public class Conv_Ovf_U2_Un_ : CodeMatch
		{
			public Conv_Ovf_U2_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U2_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U2_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U4_Un_ Conv_Ovf_U4_Un => new Conv_Ovf_U4_Un_(OpCodes.Conv_Ovf_U4_Un);
		public class Conv_Ovf_U4_Un_ : CodeMatch
		{
			public Conv_Ovf_U4_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U4_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U4_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U8_Un_ Conv_Ovf_U8_Un => new Conv_Ovf_U8_Un_(OpCodes.Conv_Ovf_U8_Un);
		public class Conv_Ovf_U8_Un_ : CodeMatch
		{
			public Conv_Ovf_U8_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U8_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U8_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I_Un_ Conv_Ovf_I_Un => new Conv_Ovf_I_Un_(OpCodes.Conv_Ovf_I_Un);
		public class Conv_Ovf_I_Un_ : CodeMatch
		{
			public Conv_Ovf_I_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U_Un_ Conv_Ovf_U_Un => new Conv_Ovf_U_Un_(OpCodes.Conv_Ovf_U_Un);
		public class Conv_Ovf_U_Un_ : CodeMatch
		{
			public Conv_Ovf_U_Un_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Box_ Box => new Box_(OpCodes.Box);
		public class Box_ : CodeMatch
		{
			public Box_(OpCode opcode) : base(opcode) { }
			public Box_ this[object operand = null, string name = null] { get { opcode = OpCodes.Box; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Newarr_ Newarr => new Newarr_(OpCodes.Newarr);
		public class Newarr_ : CodeMatch
		{
			public Newarr_(OpCode opcode) : base(opcode) { }
			public Newarr_ this[object operand = null, string name = null] { get { opcode = OpCodes.Newarr; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldlen_ Ldlen => new Ldlen_(OpCodes.Ldlen);
		public class Ldlen_ : CodeMatch
		{
			public Ldlen_(OpCode opcode) : base(opcode) { }
			public Ldlen_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldlen; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelema_ Ldelema => new Ldelema_(OpCodes.Ldelema);
		public class Ldelema_ : CodeMatch
		{
			public Ldelema_(OpCode opcode) : base(opcode) { }
			public Ldelema_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelema; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_I1_ Ldelem_I1 => new Ldelem_I1_(OpCodes.Ldelem_I1);
		public class Ldelem_I1_ : CodeMatch
		{
			public Ldelem_I1_(OpCode opcode) : base(opcode) { }
			public Ldelem_I1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_I1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_U1_ Ldelem_U1 => new Ldelem_U1_(OpCodes.Ldelem_U1);
		public class Ldelem_U1_ : CodeMatch
		{
			public Ldelem_U1_(OpCode opcode) : base(opcode) { }
			public Ldelem_U1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_U1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_I2_ Ldelem_I2 => new Ldelem_I2_(OpCodes.Ldelem_I2);
		public class Ldelem_I2_ : CodeMatch
		{
			public Ldelem_I2_(OpCode opcode) : base(opcode) { }
			public Ldelem_I2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_I2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_U2_ Ldelem_U2 => new Ldelem_U2_(OpCodes.Ldelem_U2);
		public class Ldelem_U2_ : CodeMatch
		{
			public Ldelem_U2_(OpCode opcode) : base(opcode) { }
			public Ldelem_U2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_U2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_I4_ Ldelem_I4 => new Ldelem_I4_(OpCodes.Ldelem_I4);
		public class Ldelem_I4_ : CodeMatch
		{
			public Ldelem_I4_(OpCode opcode) : base(opcode) { }
			public Ldelem_I4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_I4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_U4_ Ldelem_U4 => new Ldelem_U4_(OpCodes.Ldelem_U4);
		public class Ldelem_U4_ : CodeMatch
		{
			public Ldelem_U4_(OpCode opcode) : base(opcode) { }
			public Ldelem_U4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_U4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_I8_ Ldelem_I8 => new Ldelem_I8_(OpCodes.Ldelem_I8);
		public class Ldelem_I8_ : CodeMatch
		{
			public Ldelem_I8_(OpCode opcode) : base(opcode) { }
			public Ldelem_I8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_I8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_I_ Ldelem_I => new Ldelem_I_(OpCodes.Ldelem_I);
		public class Ldelem_I_ : CodeMatch
		{
			public Ldelem_I_(OpCode opcode) : base(opcode) { }
			public Ldelem_I_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_I; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_R4_ Ldelem_R4 => new Ldelem_R4_(OpCodes.Ldelem_R4);
		public class Ldelem_R4_ : CodeMatch
		{
			public Ldelem_R4_(OpCode opcode) : base(opcode) { }
			public Ldelem_R4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_R4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_R8_ Ldelem_R8 => new Ldelem_R8_(OpCodes.Ldelem_R8);
		public class Ldelem_R8_ : CodeMatch
		{
			public Ldelem_R8_(OpCode opcode) : base(opcode) { }
			public Ldelem_R8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_R8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_Ref_ Ldelem_Ref => new Ldelem_Ref_(OpCodes.Ldelem_Ref);
		public class Ldelem_Ref_ : CodeMatch
		{
			public Ldelem_Ref_(OpCode opcode) : base(opcode) { }
			public Ldelem_Ref_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem_Ref; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stelem_I_ Stelem_I => new Stelem_I_(OpCodes.Stelem_I);
		public class Stelem_I_ : CodeMatch
		{
			public Stelem_I_(OpCode opcode) : base(opcode) { }
			public Stelem_I_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stelem_I; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stelem_I1_ Stelem_I1 => new Stelem_I1_(OpCodes.Stelem_I1);
		public class Stelem_I1_ : CodeMatch
		{
			public Stelem_I1_(OpCode opcode) : base(opcode) { }
			public Stelem_I1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stelem_I1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stelem_I2_ Stelem_I2 => new Stelem_I2_(OpCodes.Stelem_I2);
		public class Stelem_I2_ : CodeMatch
		{
			public Stelem_I2_(OpCode opcode) : base(opcode) { }
			public Stelem_I2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stelem_I2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stelem_I4_ Stelem_I4 => new Stelem_I4_(OpCodes.Stelem_I4);
		public class Stelem_I4_ : CodeMatch
		{
			public Stelem_I4_(OpCode opcode) : base(opcode) { }
			public Stelem_I4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stelem_I4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stelem_I8_ Stelem_I8 => new Stelem_I8_(OpCodes.Stelem_I8);
		public class Stelem_I8_ : CodeMatch
		{
			public Stelem_I8_(OpCode opcode) : base(opcode) { }
			public Stelem_I8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stelem_I8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stelem_R4_ Stelem_R4 => new Stelem_R4_(OpCodes.Stelem_R4);
		public class Stelem_R4_ : CodeMatch
		{
			public Stelem_R4_(OpCode opcode) : base(opcode) { }
			public Stelem_R4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stelem_R4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stelem_R8_ Stelem_R8 => new Stelem_R8_(OpCodes.Stelem_R8);
		public class Stelem_R8_ : CodeMatch
		{
			public Stelem_R8_(OpCode opcode) : base(opcode) { }
			public Stelem_R8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stelem_R8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stelem_Ref_ Stelem_Ref => new Stelem_Ref_(OpCodes.Stelem_Ref);
		public class Stelem_Ref_ : CodeMatch
		{
			public Stelem_Ref_(OpCode opcode) : base(opcode) { }
			public Stelem_Ref_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stelem_Ref; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldelem_ Ldelem => new Ldelem_(OpCodes.Ldelem);
		public class Ldelem_ : CodeMatch
		{
			public Ldelem_(OpCode opcode) : base(opcode) { }
			public Ldelem_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldelem; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stelem_ Stelem => new Stelem_(OpCodes.Stelem);
		public class Stelem_ : CodeMatch
		{
			public Stelem_(OpCode opcode) : base(opcode) { }
			public Stelem_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stelem; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Unbox_Any_ Unbox_Any => new Unbox_Any_(OpCodes.Unbox_Any);
		public class Unbox_Any_ : CodeMatch
		{
			public Unbox_Any_(OpCode opcode) : base(opcode) { }
			public Unbox_Any_ this[object operand = null, string name = null] { get { opcode = OpCodes.Unbox_Any; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I1_ Conv_Ovf_I1 => new Conv_Ovf_I1_(OpCodes.Conv_Ovf_I1);
		public class Conv_Ovf_I1_ : CodeMatch
		{
			public Conv_Ovf_I1_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U1_ Conv_Ovf_U1 => new Conv_Ovf_U1_(OpCodes.Conv_Ovf_U1);
		public class Conv_Ovf_U1_ : CodeMatch
		{
			public Conv_Ovf_U1_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I2_ Conv_Ovf_I2 => new Conv_Ovf_I2_(OpCodes.Conv_Ovf_I2);
		public class Conv_Ovf_I2_ : CodeMatch
		{
			public Conv_Ovf_I2_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U2_ Conv_Ovf_U2 => new Conv_Ovf_U2_(OpCodes.Conv_Ovf_U2);
		public class Conv_Ovf_U2_ : CodeMatch
		{
			public Conv_Ovf_U2_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I4_ Conv_Ovf_I4 => new Conv_Ovf_I4_(OpCodes.Conv_Ovf_I4);
		public class Conv_Ovf_I4_ : CodeMatch
		{
			public Conv_Ovf_I4_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U4_ Conv_Ovf_U4 => new Conv_Ovf_U4_(OpCodes.Conv_Ovf_U4);
		public class Conv_Ovf_U4_ : CodeMatch
		{
			public Conv_Ovf_U4_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I8_ Conv_Ovf_I8 => new Conv_Ovf_I8_(OpCodes.Conv_Ovf_I8);
		public class Conv_Ovf_I8_ : CodeMatch
		{
			public Conv_Ovf_I8_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U8_ Conv_Ovf_U8 => new Conv_Ovf_U8_(OpCodes.Conv_Ovf_U8);
		public class Conv_Ovf_U8_ : CodeMatch
		{
			public Conv_Ovf_U8_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U8_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U8; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Refanyval_ Refanyval => new Refanyval_(OpCodes.Refanyval);
		public class Refanyval_ : CodeMatch
		{
			public Refanyval_(OpCode opcode) : base(opcode) { }
			public Refanyval_ this[object operand = null, string name = null] { get { opcode = OpCodes.Refanyval; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ckfinite_ Ckfinite => new Ckfinite_(OpCodes.Ckfinite);
		public class Ckfinite_ : CodeMatch
		{
			public Ckfinite_(OpCode opcode) : base(opcode) { }
			public Ckfinite_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ckfinite; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Mkrefany_ Mkrefany => new Mkrefany_(OpCodes.Mkrefany);
		public class Mkrefany_ : CodeMatch
		{
			public Mkrefany_(OpCode opcode) : base(opcode) { }
			public Mkrefany_ this[object operand = null, string name = null] { get { opcode = OpCodes.Mkrefany; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldtoken_ Ldtoken => new Ldtoken_(OpCodes.Ldtoken);
		public class Ldtoken_ : CodeMatch
		{
			public Ldtoken_(OpCode opcode) : base(opcode) { }
			public Ldtoken_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldtoken; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_U2_ Conv_U2 => new Conv_U2_(OpCodes.Conv_U2);
		public class Conv_U2_ : CodeMatch
		{
			public Conv_U2_(OpCode opcode) : base(opcode) { }
			public Conv_U2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_U2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_U1_ Conv_U1 => new Conv_U1_(OpCodes.Conv_U1);
		public class Conv_U1_ : CodeMatch
		{
			public Conv_U1_(OpCode opcode) : base(opcode) { }
			public Conv_U1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_U1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_I_ Conv_I => new Conv_I_(OpCodes.Conv_I);
		public class Conv_I_ : CodeMatch
		{
			public Conv_I_(OpCode opcode) : base(opcode) { }
			public Conv_I_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_I; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_I_ Conv_Ovf_I => new Conv_Ovf_I_(OpCodes.Conv_Ovf_I);
		public class Conv_Ovf_I_ : CodeMatch
		{
			public Conv_Ovf_I_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_I_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_I; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_Ovf_U_ Conv_Ovf_U => new Conv_Ovf_U_(OpCodes.Conv_Ovf_U);
		public class Conv_Ovf_U_ : CodeMatch
		{
			public Conv_Ovf_U_(OpCode opcode) : base(opcode) { }
			public Conv_Ovf_U_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_Ovf_U; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Add_Ovf_ Add_Ovf => new Add_Ovf_(OpCodes.Add_Ovf);
		public class Add_Ovf_ : CodeMatch
		{
			public Add_Ovf_(OpCode opcode) : base(opcode) { }
			public Add_Ovf_ this[object operand = null, string name = null] { get { opcode = OpCodes.Add_Ovf; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Add_Ovf_Un_ Add_Ovf_Un => new Add_Ovf_Un_(OpCodes.Add_Ovf_Un);
		public class Add_Ovf_Un_ : CodeMatch
		{
			public Add_Ovf_Un_(OpCode opcode) : base(opcode) { }
			public Add_Ovf_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Add_Ovf_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Mul_Ovf_ Mul_Ovf => new Mul_Ovf_(OpCodes.Mul_Ovf);
		public class Mul_Ovf_ : CodeMatch
		{
			public Mul_Ovf_(OpCode opcode) : base(opcode) { }
			public Mul_Ovf_ this[object operand = null, string name = null] { get { opcode = OpCodes.Mul_Ovf; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Mul_Ovf_Un_ Mul_Ovf_Un => new Mul_Ovf_Un_(OpCodes.Mul_Ovf_Un);
		public class Mul_Ovf_Un_ : CodeMatch
		{
			public Mul_Ovf_Un_(OpCode opcode) : base(opcode) { }
			public Mul_Ovf_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Mul_Ovf_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Sub_Ovf_ Sub_Ovf => new Sub_Ovf_(OpCodes.Sub_Ovf);
		public class Sub_Ovf_ : CodeMatch
		{
			public Sub_Ovf_(OpCode opcode) : base(opcode) { }
			public Sub_Ovf_ this[object operand = null, string name = null] { get { opcode = OpCodes.Sub_Ovf; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Sub_Ovf_Un_ Sub_Ovf_Un => new Sub_Ovf_Un_(OpCodes.Sub_Ovf_Un);
		public class Sub_Ovf_Un_ : CodeMatch
		{
			public Sub_Ovf_Un_(OpCode opcode) : base(opcode) { }
			public Sub_Ovf_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Sub_Ovf_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Endfinally_ Endfinally => new Endfinally_(OpCodes.Endfinally);
		public class Endfinally_ : CodeMatch
		{
			public Endfinally_(OpCode opcode) : base(opcode) { }
			public Endfinally_ this[object operand = null, string name = null] { get { opcode = OpCodes.Endfinally; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Leave_ Leave => new Leave_(OpCodes.Leave);
		public class Leave_ : CodeMatch
		{
			public Leave_(OpCode opcode) : base(opcode) { }
			public Leave_ this[object operand = null, string name = null] { get { opcode = OpCodes.Leave; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Leave_S_ Leave_S => new Leave_S_(OpCodes.Leave_S);
		public class Leave_S_ : CodeMatch
		{
			public Leave_S_(OpCode opcode) : base(opcode) { }
			public Leave_S_ this[object operand = null, string name = null] { get { opcode = OpCodes.Leave_S; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stind_I_ Stind_I => new Stind_I_(OpCodes.Stind_I);
		public class Stind_I_ : CodeMatch
		{
			public Stind_I_(OpCode opcode) : base(opcode) { }
			public Stind_I_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stind_I; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Conv_U_ Conv_U => new Conv_U_(OpCodes.Conv_U);
		public class Conv_U_ : CodeMatch
		{
			public Conv_U_(OpCode opcode) : base(opcode) { }
			public Conv_U_ this[object operand = null, string name = null] { get { opcode = OpCodes.Conv_U; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Prefix7_ Prefix7 => new Prefix7_(OpCodes.Prefix7);
		public class Prefix7_ : CodeMatch
		{
			public Prefix7_(OpCode opcode) : base(opcode) { }
			public Prefix7_ this[object operand = null, string name = null] { get { opcode = OpCodes.Prefix7; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Prefix6_ Prefix6 => new Prefix6_(OpCodes.Prefix6);
		public class Prefix6_ : CodeMatch
		{
			public Prefix6_(OpCode opcode) : base(opcode) { }
			public Prefix6_ this[object operand = null, string name = null] { get { opcode = OpCodes.Prefix6; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Prefix5_ Prefix5 => new Prefix5_(OpCodes.Prefix5);
		public class Prefix5_ : CodeMatch
		{
			public Prefix5_(OpCode opcode) : base(opcode) { }
			public Prefix5_ this[object operand = null, string name = null] { get { opcode = OpCodes.Prefix5; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Prefix4_ Prefix4 => new Prefix4_(OpCodes.Prefix4);
		public class Prefix4_ : CodeMatch
		{
			public Prefix4_(OpCode opcode) : base(opcode) { }
			public Prefix4_ this[object operand = null, string name = null] { get { opcode = OpCodes.Prefix4; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Prefix3_ Prefix3 => new Prefix3_(OpCodes.Prefix3);
		public class Prefix3_ : CodeMatch
		{
			public Prefix3_(OpCode opcode) : base(opcode) { }
			public Prefix3_ this[object operand = null, string name = null] { get { opcode = OpCodes.Prefix3; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Prefix2_ Prefix2 => new Prefix2_(OpCodes.Prefix2);
		public class Prefix2_ : CodeMatch
		{
			public Prefix2_(OpCode opcode) : base(opcode) { }
			public Prefix2_ this[object operand = null, string name = null] { get { opcode = OpCodes.Prefix2; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Prefix1_ Prefix1 => new Prefix1_(OpCodes.Prefix1);
		public class Prefix1_ : CodeMatch
		{
			public Prefix1_(OpCode opcode) : base(opcode) { }
			public Prefix1_ this[object operand = null, string name = null] { get { opcode = OpCodes.Prefix1; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Prefixref_ Prefixref => new Prefixref_(OpCodes.Prefixref);
		public class Prefixref_ : CodeMatch
		{
			public Prefixref_(OpCode opcode) : base(opcode) { }
			public Prefixref_ this[object operand = null, string name = null] { get { opcode = OpCodes.Prefixref; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Arglist_ Arglist => new Arglist_(OpCodes.Arglist);
		public class Arglist_ : CodeMatch
		{
			public Arglist_(OpCode opcode) : base(opcode) { }
			public Arglist_ this[object operand = null, string name = null] { get { opcode = OpCodes.Arglist; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ceq_ Ceq => new Ceq_(OpCodes.Ceq);
		public class Ceq_ : CodeMatch
		{
			public Ceq_(OpCode opcode) : base(opcode) { }
			public Ceq_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ceq; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Cgt_ Cgt => new Cgt_(OpCodes.Cgt);
		public class Cgt_ : CodeMatch
		{
			public Cgt_(OpCode opcode) : base(opcode) { }
			public Cgt_ this[object operand = null, string name = null] { get { opcode = OpCodes.Cgt; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Cgt_Un_ Cgt_Un => new Cgt_Un_(OpCodes.Cgt_Un);
		public class Cgt_Un_ : CodeMatch
		{
			public Cgt_Un_(OpCode opcode) : base(opcode) { }
			public Cgt_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Cgt_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Clt_ Clt => new Clt_(OpCodes.Clt);
		public class Clt_ : CodeMatch
		{
			public Clt_(OpCode opcode) : base(opcode) { }
			public Clt_ this[object operand = null, string name = null] { get { opcode = OpCodes.Clt; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Clt_Un_ Clt_Un => new Clt_Un_(OpCodes.Clt_Un);
		public class Clt_Un_ : CodeMatch
		{
			public Clt_Un_(OpCode opcode) : base(opcode) { }
			public Clt_Un_ this[object operand = null, string name = null] { get { opcode = OpCodes.Clt_Un; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldftn_ Ldftn => new Ldftn_(OpCodes.Ldftn);
		public class Ldftn_ : CodeMatch
		{
			public Ldftn_(OpCode opcode) : base(opcode) { }
			public Ldftn_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldftn; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldvirtftn_ Ldvirtftn => new Ldvirtftn_(OpCodes.Ldvirtftn);
		public class Ldvirtftn_ : CodeMatch
		{
			public Ldvirtftn_(OpCode opcode) : base(opcode) { }
			public Ldvirtftn_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldvirtftn; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldarg_ Ldarg => new Ldarg_(OpCodes.Ldarg);
		public class Ldarg_ : CodeMatch
		{
			public Ldarg_(OpCode opcode) : base(opcode) { }
			public Ldarg_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldarg; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldarga_ Ldarga => new Ldarga_(OpCodes.Ldarga);
		public class Ldarga_ : CodeMatch
		{
			public Ldarga_(OpCode opcode) : base(opcode) { }
			public Ldarga_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldarga; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Starg_ Starg => new Starg_(OpCodes.Starg);
		public class Starg_ : CodeMatch
		{
			public Starg_(OpCode opcode) : base(opcode) { }
			public Starg_ this[object operand = null, string name = null] { get { opcode = OpCodes.Starg; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldloc_ Ldloc => new Ldloc_(OpCodes.Ldloc);
		public class Ldloc_ : CodeMatch
		{
			public Ldloc_(OpCode opcode) : base(opcode) { }
			public Ldloc_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldloc; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Ldloca_ Ldloca => new Ldloca_(OpCodes.Ldloca);
		public class Ldloca_ : CodeMatch
		{
			public Ldloca_(OpCode opcode) : base(opcode) { }
			public Ldloca_ this[object operand = null, string name = null] { get { opcode = OpCodes.Ldloca; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Stloc_ Stloc => new Stloc_(OpCodes.Stloc);
		public class Stloc_ : CodeMatch
		{
			public Stloc_(OpCode opcode) : base(opcode) { }
			public Stloc_ this[object operand = null, string name = null] { get { opcode = OpCodes.Stloc; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Localloc_ Localloc => new Localloc_(OpCodes.Localloc);
		public class Localloc_ : CodeMatch
		{
			public Localloc_(OpCode opcode) : base(opcode) { }
			public Localloc_ this[object operand = null, string name = null] { get { opcode = OpCodes.Localloc; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Endfilter_ Endfilter => new Endfilter_(OpCodes.Endfilter);
		public class Endfilter_ : CodeMatch
		{
			public Endfilter_(OpCode opcode) : base(opcode) { }
			public Endfilter_ this[object operand = null, string name = null] { get { opcode = OpCodes.Endfilter; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Unaligned_ Unaligned => new Unaligned_(OpCodes.Unaligned);
		public class Unaligned_ : CodeMatch
		{
			public Unaligned_(OpCode opcode) : base(opcode) { }
			public Unaligned_ this[object operand = null, string name = null] { get { opcode = OpCodes.Unaligned; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Volatile_ Volatile => new Volatile_(OpCodes.Volatile);
		public class Volatile_ : CodeMatch
		{
			public Volatile_(OpCode opcode) : base(opcode) { }
			public Volatile_ this[object operand = null, string name = null] { get { opcode = OpCodes.Volatile; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Tailcall_ Tailcall => new Tailcall_(OpCodes.Tailcall);
		public class Tailcall_ : CodeMatch
		{
			public Tailcall_(OpCode opcode) : base(opcode) { }
			public Tailcall_ this[object operand = null, string name = null] { get { opcode = OpCodes.Tailcall; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Initobj_ Initobj => new Initobj_(OpCodes.Initobj);
		public class Initobj_ : CodeMatch
		{
			public Initobj_(OpCode opcode) : base(opcode) { }
			public Initobj_ this[object operand = null, string name = null] { get { opcode = OpCodes.Initobj; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Constrained_ Constrained => new Constrained_(OpCodes.Constrained);
		public class Constrained_ : CodeMatch
		{
			public Constrained_(OpCode opcode) : base(opcode) { }
			public Constrained_ this[object operand = null, string name = null] { get { opcode = OpCodes.Constrained; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Cpblk_ Cpblk => new Cpblk_(OpCodes.Cpblk);
		public class Cpblk_ : CodeMatch
		{
			public Cpblk_(OpCode opcode) : base(opcode) { }
			public Cpblk_ this[object operand = null, string name = null] { get { opcode = OpCodes.Cpblk; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Initblk_ Initblk => new Initblk_(OpCodes.Initblk);
		public class Initblk_ : CodeMatch
		{
			public Initblk_(OpCode opcode) : base(opcode) { }
			public Initblk_ this[object operand = null, string name = null] { get { opcode = OpCodes.Initblk; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Rethrow_ Rethrow => new Rethrow_(OpCodes.Rethrow);
		public class Rethrow_ : CodeMatch
		{
			public Rethrow_(OpCode opcode) : base(opcode) { }
			public Rethrow_ this[object operand = null, string name = null] { get { opcode = OpCodes.Rethrow; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Sizeof_ Sizeof => new Sizeof_(OpCodes.Sizeof);
		public class Sizeof_ : CodeMatch
		{
			public Sizeof_(OpCode opcode) : base(opcode) { }
			public Sizeof_ this[object operand = null, string name = null] { get { opcode = OpCodes.Sizeof; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Refanytype_ Refanytype => new Refanytype_(OpCodes.Refanytype);
		public class Refanytype_ : CodeMatch
		{
			public Refanytype_(OpCode opcode) : base(opcode) { }
			public Refanytype_ this[object operand = null, string name = null] { get { opcode = OpCodes.Refanytype; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
		public static Readonly_ Readonly => new Readonly_(OpCodes.Readonly);
		public class Readonly_ : CodeMatch
		{
			public Readonly_(OpCode opcode) : base(opcode) { }
			public Readonly_ this[object operand = null, string name = null] { get { opcode = OpCodes.Readonly; opcodeSet.Clear(); opcodeSet.Add(opcode); operands.Clear(); if (operand != null) operands.Add(operand); this.operand = operand; this.name = name; return this; } }
		}
	}
}
#endif
