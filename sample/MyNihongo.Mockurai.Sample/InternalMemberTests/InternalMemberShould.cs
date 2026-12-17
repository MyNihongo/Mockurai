namespace MyNihongo.Mockurai.Sample.InternalMemberTests;

public sealed class InternalMemberShould
{
	[Fact]
	public void SetupAndVerifyInternalInterfaceMethod()
	{
		var mock = Mock.Create<IInternalMemberService>();
		mock.SetupGetInternal("key").Returns(123);

		var actual = mock.Object.GetInternal("key");

		Assert.Equal(123, actual);
		mock.VerifyGetInternal("key", Times.Once);
		mock.VerifyGetPublic(It<string>.Any(), Times.Never);
		mock.VerifyNoOtherCalls();
	}

	[Fact]
	public void SetupAndVerifyInternalInterfaceProperty()
	{
		var mock = Mock.Create<IInternalMemberService>();
		mock.SetupGetInternalValue().Returns("value");

		mock.Object.InternalValue = "new value";
		var actual = mock.Object.InternalValue;

		Assert.Equal("value", actual);
		mock.VerifyGetInternalValue(Times.Once);
		mock.VerifySetInternalValue("new value", Times.Once);
		mock.VerifyNoOtherCalls();
	}

	[Fact]
	public void ThrowIfInternalInterfaceMethodNotCalled()
	{
		var mock = Mock.Create<IInternalMemberService>();

		var actual = () => mock.VerifyGetInternal("key", Times.Once);

		const string errorMessage = "Expected IInternalMemberService.GetInternal(\"key\") to be called 1 time, but instead it was called 0 times.";
		var exception = Assert.Throws<MockVerifyCountException>(actual);
		Assert.Equal(errorMessage, exception.Message);
	}

	[Fact]
	public void SetupAndVerifyInternalVirtualMethod()
	{
		var mock = Mock.Create<InternalMemberDependency>();
		mock.SetupGetInternal(1).Returns(10);

		var actual = mock.Object.GetInternal(1);

		Assert.Equal(10, actual);
		mock.VerifyGetInternal(1, Times.Once);
		mock.VerifyNoOtherCalls();
	}

	[Fact]
	public void SetupAndVerifyProtectedInternalVirtualMethod()
	{
		var mock = Mock.Create<InternalMemberDependency>();
		mock.SetupGetProtectedInternal(2).Returns(20);

		var actual = mock.Object.InvokeProtectedInternal(2);

		Assert.Equal(20, actual);
		mock.VerifyGetProtectedInternal(2, Times.Once);
		mock.VerifyNoOtherCalls();
	}
}
