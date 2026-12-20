using System;

namespace HarmonyAot.Fixture
{
	public sealed class Counter
	{
		private int _offset;
		public int ReadOffset() { return _offset; }

		public Counter(int offset)
		{
			_offset = offset;
			ConstructedValue = offset;
		}

		public int ConstructedValue { get; private set; }

		public bool DummyTouchPanel => false;
		public static int LifecycleFirst() => 1;
		public static int LifecycleSecond() => 2;
		public static int CategoryTarget() => 3;


		public int Add(int value)
		{
			return value + _offset;
		}

		public int Skip(int value)
		{
			throw new InvalidOperationException("Original Skip should not run for positive values: " + value);
		}

		public int SumArgs(int left, int right)
		{
			return left + right;
		}

		public static int OriginalCall(int value)
		{
			return value + 1;
		}

		public static int InvokeOriginalCall(int value)
		{
			return OriginalCall(value);
		}

		public static int StoredValue;

		public static void StoreValue(int value)
		{
			StoredValue = value;
		}

		public static int PostfixCount;

		public static void Throwing()
		{
			throw new InvalidOperationException("fixture");
		}

		public static int Ordered(int value)
		{
			return value;
		}

		public static int Transpiled(int value)
		{
			return value + 1;
		}

		public static int MatcherTarget()
		{
			return 1;
		}

		public static int StateValue(int value)
		{
			return value;
		}

		public static int ThrowForFinalizer()
		{
			throw new InvalidOperationException("finalizer fixture");
		}

		public static int ReverseSource(int value)
		{
			return value + 3;
		}

		public static int DynamicTarget(int value)
		{
			return value;
		}

		public static int Conditional(int value)
		{
			if (value > 0)
			{
				return value + 1;
			}
			return value - 1;
		}

		public static int ArgsAndRef(int value)
		{
			return value;
		}

		public static int ObjectResult()
		{
			return 7;
		}

		public static string ReferenceResult()
		{
			return "value";
		}

		public static int ThrowWithRefFinalizer()
		{
			throw new InvalidOperationException("ref finalizer fixture");
		}

		public static int AliasArgs(int first, int second)
		{
			return first + second;
		}

		public static int NamedArgs(int first, int second)
		{
			return first + second;
		}

		public static int GeneratedLabelTarget()
		{
			return 1;
		}

		public static int ExceptionBlockTarget(int value)
		{
			try
			{
				if (value < 0)
				{
					throw new InvalidOperationException("negative");
				}
				return value + 1;
			}
			catch (InvalidOperationException)
			{
				return 99;
			}
		}

		public static int FinallyCount;

		public static int NestedExceptionTarget(int value)
		{
			try
			{
				try
				{
					if (value == -1) throw new ArgumentException("argument");
					if (value == -2) throw new InvalidOperationException("invalid");
					return value;
				}
				catch (ArgumentException)
				{
					return 11;
				}
				catch (InvalidOperationException)
				{
					return 22;
				}
			}
			finally
			{
				FinallyCount++;
			}
		}

		private static int PrivateReverseSource(int value)
		{
			return PrivateReverseHelper(value) + StoredValue;
		}

		private static int PrivateReverseHelper(int value)
		{
			return value + 40;
		}

		public static int InvokePrivateReverseSource(int value)
		{
			return PrivateReverseSource(value);
		}

		public static int Overloaded(int value)
		{
			return value;
		}

		public static int BeforeAfterOrdered(int value)
		{
			return value;
		}

		public static int Overloaded(string value)
		{
			return value.Length;
		}
	}

	public class CrossAssemblyFieldBase
	{
		private int Value;
		public int Read() { return Value; }
	}

	public sealed class AllTarget
	{
		public int Hits;

		public int Value()
		{
			return 1;
		}
	}

	public sealed class ConstructorTarget
	{
		private readonly int _value = CreateValue();

		public ConstructorTarget()
		{
			Value = _value;
		}

		public int Value { get; }

		private static int CreateValue()
		{
			return 21;
		}
	}

	public struct ValueCounter
	{
		public int Value;

		public int Get()
		{
			return Value;
		}
	}
}
