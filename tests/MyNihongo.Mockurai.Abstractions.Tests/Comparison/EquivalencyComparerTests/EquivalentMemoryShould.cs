using System.Collections.Immutable;

namespace MyNihongo.Mockurai.Abstractions.Tests.Comparison.EquivalencyComparerTests;

public sealed class EquivalentMemoryShould
{
	[Fact]
	public void BeEmptyForEqualMemory()
	{
		Memory<byte> input1 = new byte[] { 1, 2, 3 }, input2 = new byte[] { 1, 2, 3 };

		var actual = EquivalencyComparer<Memory<byte>>.Default.Equivalent(input1, input2);

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void BeEmptyForEqualSlicedMemory()
	{
		var input1 = new byte[] { 1, 2, 3 }.AsMemory();
		var input2 = new byte[] { 9, 1, 2, 3, 9 }.AsMemory(1, 3);

		var actual = EquivalencyComparer<Memory<byte>>.Default.Equivalent(input1, input2);

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void BeEmptyForEqualReadOnlyMemory()
	{
		ReadOnlyMemory<byte> input1 = new byte[] { 1, 2, 3 }, input2 = new byte[] { 1, 2, 3 };

		var actual = EquivalencyComparer<ReadOnlyMemory<byte>>.Default.Equivalent(input1, input2);

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void ReturnResultIfMemoryNotSame()
	{
		Memory<byte> input1 = new byte[] { 1, 2, 3 }, input2 = new byte[] { 1, 2, 4 };

		var actual = EquivalencyComparer<Memory<byte>>.Default.Equivalent(input1, input2);

		var expected = new ComparisonResult.Entry[]
		{
			new("this[2]", "3", "4"),
		};
		Assert.Equivalent(expected, actual.Entries);
	}

	[Fact]
	public void ReturnResultIfMemoryLengthNotSame()
	{
		Memory<byte> input1 = new byte[] { 1, 2, 3 }, input2 = new byte[] { 1, 2 };

		var actual = EquivalencyComparer<Memory<byte>>.Default.Equivalent(input1, input2);

		Assert.Single(actual.Entries);
	}

	[Fact]
	public void BeEmptyForEqualNestedMemory()
	{
		var input1 = new MemoryClass { Value = new byte[] { 1, 2, 3 }, ReadOnlyValue = new byte[] { 4 } };
		var input2 = new MemoryClass { Value = new byte[] { 1, 2, 3 }, ReadOnlyValue = new byte[] { 4 } };

		var actual = EquivalencyComparer<MemoryClass>.Default.Equivalent(input1, input2);

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void ReturnResultIfNestedMemoryNotSame()
	{
		var input1 = new MemoryClass { Value = new byte[] { 1, 2, 3 } };
		var input2 = new MemoryClass { Value = new byte[] { 1, 2, 4 } };

		var actual = EquivalencyComparer<MemoryClass>.Default.Equivalent(input1, input2);

		var expected = new ComparisonResult.Entry[]
		{
			new("Value[2]", "3", "4"),
		};
		Assert.Equivalent(expected, actual.Entries);
	}

	[Fact]
	public void BeEmptyForEqualArraySegment()
	{
		var input1 = new ArraySegment<int>([1, 2, 3]);
		var input2 = new ArraySegment<int>([9, 1, 2, 3], 1, 3);

		var actual = EquivalencyComparer<ArraySegment<int>>.Default.Equivalent(input1, input2);

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void BeEmptyForEqualImmutableArray()
	{
		ImmutableArray<int> input1 = [1, 2, 3], input2 = [1, 2, 3];

		var actual = EquivalencyComparer<ImmutableArray<int>>.Default.Equivalent(input1, input2);

		Assert.Empty(actual.Entries);
	}

	[Fact]
	public void VerifyEquivalentMemoryInvocation()
	{
		var index = new InvocationIndex.Counter();
		var fixture = new Invocation<Memory<byte>>("Invoke({0})");
		Memory<byte> input = new byte[] { 1, 2, 3 };
		fixture.Register(index, input);

		fixture.Verify(It<Memory<byte>>.Equivalent(input).ValueSetup, Times.Once());
		fixture.Verify(It<Memory<byte>>.Equivalent(new byte[] { 1, 2, 3 }).ValueSetup, Times.Once());
		fixture.Verify(It<Memory<byte>>.Equivalent(new byte[] { 1, 2, 4 }).ValueSetup, Times.Never());
	}

	[Fact]
	public void VerifyEquivalentMemoryInvocationIfBufferReused()
	{
		var index = new InvocationIndex.Counter();
		var fixture = new Invocation<Memory<byte>>("Invoke({0})");
		var buffer = new byte[] { 1, 2, 3 };
		fixture.Register(index, buffer);
		buffer[2] = 4;
		fixture.Register(index, buffer);

		fixture.Verify(It<Memory<byte>>.Equivalent(new byte[] { 1, 2, 3 }).ValueSetup, Times.Once());
		fixture.Verify(It<Memory<byte>>.Equivalent(new byte[] { 1, 2, 4 }).ValueSetup, Times.Once());
	}

	public sealed class MemoryClass
	{
		public Memory<byte> Value { get; init; }

		public ReadOnlyMemory<byte> ReadOnlyValue { get; init; }
	}
}
