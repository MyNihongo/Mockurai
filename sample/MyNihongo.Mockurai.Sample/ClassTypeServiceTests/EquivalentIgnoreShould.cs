namespace MyNihongo.Mockurai.Sample.ClassTypeServiceTests;

public sealed class EquivalentIgnoreShould : ClassTypeServiceTestsBase
{
	[Fact]
	public void SetupWithIgnoredProperty()
	{
		ClassDependencyServiceMock
			.SetupReturnWithOneParameter(ItIn<ClassParameter1>.Equivalent(new ClassParameter1 { Text = "text", Number = 0 }, static x => x.Ignore(y => y.Number)))
			.Returns(new ClassReturn { Age = 1, Name = "name", DateOfBirth = new DateOnly(2000, 1, 1) });

		var fixture = CreateFixture();
		var actual = fixture.ReturnWithOneParameter(new ClassParameter1 { Text = "text", Number = 123 });

		Assert.Equal("name:name,age:1", actual);
	}

	[Fact]
	public void VerifyWithIgnoredProperty()
	{
		var fixture = CreateFixture();
		fixture.InvokeWithOneParameter(new ClassParameter1 { Text = "text", Number = 123 });

		ClassDependencyServiceMock.VerifyInvokeWithOneParameter(ItIn<ClassParameter1>.Equivalent(new ClassParameter1 { Text = "text", Number = 0 }, static x => x.Ignore(y => y.Number)), Times.Once);
		ClassDependencyServiceMock.VerifyInvokeWithOneParameter(ItIn<ClassParameter1>.Equivalent(new ClassParameter1 { Text = "other", Number = 123 }, static x => x.Ignore(y => y.Number)), Times.Never);
		ClassDependencyServiceMock.VerifyNoOtherCalls();
	}

	[Fact]
	public void ThrowIfNotIgnoredPropertyDiffers()
	{
		var fixture = CreateFixture();
		fixture.InvokeWithOneParameter(new ClassParameter1 { Text = "text", Number = 123 });

		var actual = () => ClassDependencyServiceMock.VerifyInvokeWithOneParameter(ItIn<ClassParameter1>.Equivalent(new ClassParameter1 { Text = "other", Number = 0 }, static x => x.Ignore(y => y.Number)), Times.Once);

		const string expectedMessage =
			"""
			Expected IClassDependencyService.InvokeWithOneParameter(in {"Text":"other","Number":0}) to be called 1 time, but instead it was called 0 times.
			Performed invocations:
			- 1: IClassDependencyService.InvokeWithOneParameter(in {"Text":"text","Number":123})
			  - Text:
			    expected: "other"
			    actual: "text"
			""";
		var exception = Assert.Throws<MockVerifyCountException>(actual);
		Assert.Equal(expectedMessage, exception.Message);
	}
}
