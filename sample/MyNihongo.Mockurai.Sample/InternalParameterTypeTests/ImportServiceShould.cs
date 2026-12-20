namespace MyNihongo.Mockurai.Sample.InternalParameterTypeTests;

public sealed class ImportServiceShould : ImportServiceTestsBase
{
	[Fact]
	public void SetupInternalReturnType()
	{
		ImportServiceMock
			.SetupImport("uri", 2)
			.Returns(new OperationResult { IsSuccess = true });

		var fixture = CreateFixture();
		var actual = fixture.Process("uri", 2);

		Assert.True(actual);
	}

	[Fact]
	public void VerifyInternalParameterType()
	{
		var result = new OperationResult { IsSuccess = true, Message = "message" };
		ImportServiceMock
			.SetupImport("uri", 2)
			.Returns(result);

		var fixture = CreateFixture();
		fixture.Process("uri", 2);

		ImportServiceMock.VerifyImport("uri", 2, Times.Once);
		ImportServiceMock.VerifyMoveToOutput("uri", result, Times.Once);
		ImportServiceMock.VerifyMoveToOutput("uri", It<OperationResult>.Equivalent(new OperationResult { IsSuccess = true, Message = "message" }), Times.Once);
		ImportServiceMock.VerifyMoveToOutput(It<string>.Any(), It<OperationResult>.Where(x => !x.IsSuccess), Times.Never);
		ImportServiceMock.VerifyNoOtherCalls();
	}

	[Fact]
	public void InvokeCallbackWithInternalParameterType()
	{
		OperationResult? actual = null;
		var result = new OperationResult { IsSuccess = false };

		ImportServiceMock
			.SetupImport(It<string>.Any(), It<int>.Any())
			.Returns(result);

		ImportServiceMock
			.SetupMoveToOutput("uri", It<OperationResult>.Any())
			.Callback((_, x) => actual = x);

		var fixture = CreateFixture();
		fixture.Process("uri", 1);

		Assert.Same(result, actual);
	}

	[Fact]
	public void ThrowWithInternalParameterType()
	{
		ImportServiceMock
			.SetupImport(It<string>.Any(), It<int>.Any())
			.Returns(new OperationResult { IsSuccess = false });

		ImportServiceMock
			.SetupMoveToOutput("uri", It<OperationResult>.Where(x => !x.IsSuccess))
			.Throws(new InvalidOperationException("failed"));

		var fixture = CreateFixture();
		var actual = () => { fixture.Process("uri", 1); };

		var exception = Assert.Throws<InvalidOperationException>(actual);
		Assert.Equal("failed", exception.Message);
	}

	[Fact]
	public void VerifyInternalTypeArguments()
	{
		ImportServiceMock
			.SetupImport(It<string>.Any(), It<int>.Any())
			.Returns(new OperationResult { IsSuccess = true });

		var fixture = CreateFixture();
		fixture.ProcessAll(["uri1", "uri2"]);

		ImportServiceMock.VerifyImport(It<string>.Any(), 1, Times.Exactly(2));
		ImportServiceMock.VerifyMoveAll(It<List<OperationResult>>.Where(x => x.Count == 2 && x.All(y => y.IsSuccess)), 2, Times.Once);
		ImportServiceMock.VerifyMoveArray(It<OperationResult[]>.Where(x => x.Length == 2), 2, Times.Once);
		ImportServiceMock.VerifyNoOtherCalls();
	}

	[Fact]
	public void VerifyInternalParameterTypeInSequence()
	{
		var result = new OperationResult { IsSuccess = true };
		ImportServiceMock
			.SetupImport(It<string>.Any(), It<int>.Any())
			.Returns(result);

		var fixture = CreateFixture();
		fixture.Process("uri", 1);

		VerifyInSequence(x =>
		{
			x.ImportServiceMock.Import("uri", 1);
			x.ImportServiceMock.MoveToOutput("uri", result);
		});
	}

	[Fact]
	public void ThrowIfInternalParameterTypeNotMatched()
	{
		ImportServiceMock
			.SetupImport(It<string>.Any(), It<int>.Any())
			.Returns(new OperationResult { IsSuccess = true, Message = "message" });

		var fixture = CreateFixture();
		fixture.Process("uri", 1);

		var actual = () => ImportServiceMock.VerifyMoveToOutput("uri", It<OperationResult>.Equivalent(new OperationResult { IsSuccess = false, Message = "message" }), Times.Once);

		const string expectedMessage =
			"""
			Expected IImportService.MoveToOutput("uri", {"IsSuccess":false,"Message":"message"}) to be called 1 time, but instead it was called 0 times.
			Performed invocations:
			- 1: IImportService.Import("uri", 1)
			- 2: IImportService.MoveToOutput("uri", {"IsSuccess":true,"Message":"message"})
			  - parameter2:
			    - IsSuccess:
			      expected: false
			      actual: true
			""";
		var exception = Assert.Throws<MockVerifyCountException>(actual);
		Assert.Equal(expectedMessage, exception.Message);
	}
}
