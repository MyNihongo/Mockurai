namespace MyNihongo.Mockurai.Sample.AnyTypeTests;

public sealed class VerifyAnyTypeShould : AnyTypeTestsBase
{
	[Fact]
	public void VerifyInaccessibleType()
	{
		var fixture = CreateFixture();
		fixture.LogPrivateState(1, "message");

		GenericLoggerMock.VerifyLog<Mock.AnyType>(1, It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any(), Times.Once);
		GenericLoggerMock.VerifyNoOtherCalls();
	}

	[Fact]
	public void VerifyAcrossAllTypes()
	{
		var fixture = CreateFixture();
		fixture.LogPrivateState(1, "message");
		fixture.LogPrimitive(2, 123);
		fixture.LogPrimitive(1, 456);

		GenericLoggerMock.VerifyLog<Mock.AnyType>(It<int>.Any(), It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any(), Times.Exactly(3));
		GenericLoggerMock.VerifyLog<Mock.AnyType>(1, It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any(), Times.Exactly(2));
		GenericLoggerMock.VerifyLog<Mock.AnyType>(3, It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any(), Times.Never);
		GenericLoggerMock.VerifyNoOtherCalls();
	}

	[Fact]
	public void VerifySpecificTypeAlongsideAnyType()
	{
		var fixture = CreateFixture();
		fixture.LogPrivateState(1, "message");
		fixture.LogPrimitive(2, 123);

		GenericLoggerMock.VerifyLog<int>(2, 123, null, It<Func<int, Exception?, string>>.Any(), Times.Once);
		GenericLoggerMock.VerifyLog<Mock.AnyType>(It<int>.Any(), It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any(), Times.Exactly(2));
		GenericLoggerMock.VerifyNoOtherCalls();
	}

	[Fact]
	public void VerifyPartialAnyType()
	{
		var fixture = CreateFixture();
		fixture.WritePrivateState("message", 1);

		GenericLoggerMock.VerifyWrite<Mock.AnyType, int>(It<Mock.AnyType>.Any(), 1, "message", Times.Once);
		GenericLoggerMock.VerifyWrite<Mock.AnyType, int>(It<Mock.AnyType>.Any(), 2, "message", Times.Never);
		GenericLoggerMock.VerifyWrite<Mock.AnyType, long>(It<Mock.AnyType>.Any(), It<long>.Any(), It<string>.Any(), Times.Never);
		GenericLoggerMock.VerifyNoOtherCalls();
	}

	[Fact]
	public void VerifyNestedAnyType()
	{
		var fixture = CreateFixture();
		fixture.WritePrivateStateList("message");

		GenericLoggerMock.VerifyWriteList<Mock.AnyType>(It<List<Mock.AnyType>>.Any(), Times.Once);
		GenericLoggerMock.VerifyNoOtherCalls();
	}

	[Fact]
	public void ThrowIfUnverified()
	{
		var fixture = CreateFixture();
		fixture.LogPrivateState(1, "message");
		fixture.LogPrimitive(2, 123);

		GenericLoggerMock.VerifyLog<Mock.AnyType>(1, It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any(), Times.Once);
		var actual = () => GenericLoggerMock.VerifyNoOtherCalls();

		Assert.Throws<MockUnverifiedException>(actual);
	}

	[Fact]
	public void ThrowIfCountDoesNotMatch()
	{
		var fixture = CreateFixture();
		fixture.LogPrivateState(1, "message");

		var actual = () => GenericLoggerMock.VerifyLog<Mock.AnyType>(2, It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any(), Times.Once);

		const string errorMessage =
			"""
			Expected IGenericLogger.Log<AnyType>(2, any, null, any) to be called 1 time, but instead it was called 0 times.
			Performed invocations:
			- 1: IGenericLogger.Log<PrivateState>(1, {"Message":"message"}, null, System.Func`3[MyNihongo.Mockurai.Sample.GenericLoggerUser+PrivateState,System.Exception,System.String])
			""";
		var exception = Assert.Throws<MockVerifyCountException>(actual);
		Assert.Equal(errorMessage, exception.Message);
	}

	[Fact]
	public void ThrowIfArgumentOfAnyTypeIsNotAny()
	{
		var fixture = CreateFixture();
		fixture.LogPrivateState(1, "message");

		var actual = () => GenericLoggerMock.VerifyLog<Mock.AnyType>(1, It<Mock.AnyType>.Where(_ => true), null, It<Func<Mock.AnyType, Exception?, string>>.Any(), Times.Once);

		Assert.Throws<NotSupportedException>(actual);
	}

	[Fact]
	public void VerifyAnyTypeInSequence()
	{
		var fixture = CreateFixture();
		fixture.LogPrivateState(1, "first");
		DependencyServiceMock.Object.Invoke();
		fixture.LogPrimitive(2, 123);

		VerifyInSequence(x =>
		{
			x.GenericLoggerMock.Log<Mock.AnyType>(1, It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any());
			x.DependencyServiceMock.Invoke();
			x.GenericLoggerMock.Log<Mock.AnyType>(2, It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any());
		});

		GenericLoggerMock.VerifyNoOtherCalls();
	}

	[Fact]
	public void ThrowIfNotInSequence()
	{
		var fixture = CreateFixture();
		fixture.LogPrivateState(1, "first");
		DependencyServiceMock.Object.Invoke();

		var actual = () => VerifyInSequence(x =>
		{
			x.DependencyServiceMock.Invoke();
			x.GenericLoggerMock.Log<Mock.AnyType>(1, It<Mock.AnyType>.Any(), null, It<Func<Mock.AnyType, Exception?, string>>.Any());
		});

		Assert.Throws<MockVerifySequenceOutOfRangeException>(actual);
	}
}
