namespace MyNihongo.Mockurai.Abstractions.Tests.Invocation.InvocationDictionaryTests;

public sealed class VerifyAnyTypeShould
{
	private static string CreateName(Type key) => $"Invoke<{key.Name}>({{0}})";

	private static string CreateName((Type, Type) key) => $"Invoke<{key.Item1.Name}, {key.Item2.Name}>({{0}})";

	[Fact]
	public void VerifyAcrossAllTypes()
	{
		var index = new InvocationIndex.Counter();
		var fixture = new InvocationDictionary();
		Register(fixture, index, 1);
		Register(fixture, index, "1");
		Register(fixture, index, 2);

		fixture.VerifyAnyType(typeof(Mock.AnyType), CreateName, [new ItSetup<Mock.AnyType>().ToAnyTypeMatcher()], Times.Exactly(3));
		fixture.VerifyNoOtherCalls();
	}

	[Fact]
	public void VerifyNestedType()
	{
		var index = new InvocationIndex.Counter();
		var fixture = new InvocationDictionary();
		Register(fixture, index, new List<int>());
		Register(fixture, index, new List<string>());
		Register(fixture, index, new HashSet<int>());
		Register(fixture, index, new int[1]);

		fixture.VerifyAnyType(typeof(List<Mock.AnyType>), CreateName, [new ItSetup<List<Mock.AnyType>>().ToAnyTypeMatcher()], Times.Exactly(2));
		fixture.VerifyAnyType(typeof(Mock.AnyType[]), CreateName, [new ItSetup<Mock.AnyType[]>().ToAnyTypeMatcher()], Times.Once());
		Assert.Throws<MockUnverifiedException>(() => fixture.VerifyNoOtherCalls());
	}

	[Fact]
	public void VerifyPartialAnyType()
	{
		var index = new InvocationIndex.Counter();
		var fixture = new InvocationDictionary<(Type, Type)>();
		Register(fixture, index, (typeof(int), typeof(string)));
		Register(fixture, index, (typeof(long), typeof(string)));
		Register(fixture, index, (typeof(long), typeof(int)));

		fixture.VerifyAnyType((typeof(Mock.AnyType), typeof(string)), CreateName, [], Times.Exactly(2));
		fixture.VerifyAnyType((typeof(long), typeof(Mock.AnyType)), CreateName, [], Times.Exactly(2));
		fixture.VerifyAnyType((typeof(int), typeof(Mock.AnyType)), CreateName, [], Times.Once());
	}

	[Fact]
	public void MatchNonGenericParameters()
	{
		var index = new InvocationIndex.Counter();
		var fixture = new InvocationDictionary();
		Register(fixture, index, typeof(int), 1);
		Register(fixture, index, typeof(string), 2);
		Register(fixture, index, typeof(long), 1);

		var setup = new ItSetup<int>(static x => x == 1, SetupType.Where, static () => "1");
		fixture.VerifyAnyType(typeof(Mock.AnyType), CreateName, [setup.ToAnyTypeMatcher()], Times.Exactly(2));
	}

	[Fact]
	public void ThrowIfCountDoesNotMatch()
	{
		var index = new InvocationIndex.Counter();
		var fixture = new InvocationDictionary();
		Register(fixture, index, 1);

		var actual = () => fixture.VerifyAnyType(typeof(Mock.AnyType), CreateName, [null], Times.Never());

		const string errorMessage =
			"""
			Expected Invoke<AnyType>(any) to be called 0 times, but instead it was called 1 time.
			Performed invocations:
			- 1: Int32
			""";
		var exception = Assert.Throws<MockVerifyCountException>(actual);
		Assert.Equal(errorMessage, exception.Message);
	}

	[Fact]
	public void ThrowIfAnyTypeArgumentIsNotAny()
	{
		var setup = new ItSetup<Mock.AnyType>(static _ => true, SetupType.Where, static () => "where");

		var actual = () => setup.ToAnyTypeMatcher();

		Assert.Throws<NotSupportedException>(actual);
	}

	[Fact]
	public void ReturnNextIndexInSequence()
	{
		var index = new InvocationIndex.Counter();
		var fixture = new InvocationDictionary();
		Register(fixture, index, 1);
		Register(fixture, index, "1");
		Register(fixture, index, 2);

		var actual = fixture.VerifyAnyType(typeof(Mock.AnyType), CreateName, [null], index: 2);
		Assert.Equal(3, actual);

		actual = fixture.VerifyAnyType(typeof(Mock.AnyType), CreateName, [null], actual);
		Assert.Equal(4, actual);
	}

	[Fact]
	public void ThrowIfNoInvocationInSequence()
	{
		var index = new InvocationIndex.Counter();
		var fixture = new InvocationDictionary();
		Register(fixture, index, 1);

		var actual = () => { fixture.VerifyAnyType(typeof(Mock.AnyType), CreateName, [null], index: 2); };

		Assert.Throws<MockVerifySequenceOutOfRangeException>(actual);
	}

	private static void Register<T>(InvocationDictionary fixture, InvocationIndex.Counter index, T value)
	{
		var invocation = (Invocation<T>)fixture.GetOrAdd(typeof(T), static _ => new Invocation<T>(typeof(T).Name));
		invocation.Register(index, value);
	}

	private static void Register(InvocationDictionary fixture, InvocationIndex.Counter index, Type type, int value)
	{
		var invocation = (Invocation<int>)fixture.GetOrAdd(type, static _ => new Invocation<int>("{0}"));
		invocation.Register(index, value);
	}

	private static void Register(InvocationDictionary<(Type, Type)> fixture, InvocationIndex.Counter index, (Type, Type) key)
	{
		var invocation = (Mockurai.Invocation)fixture.GetOrAdd(key, static x => new Mockurai.Invocation($"{x.Item1.Name}-{x.Item2.Name}"));
		invocation.Register(index);
	}
}
