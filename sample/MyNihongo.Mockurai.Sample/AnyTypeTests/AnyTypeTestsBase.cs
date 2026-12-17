namespace MyNihongo.Mockurai.Sample.AnyTypeTests;

[MockuraiGenerate]
public abstract partial class AnyTypeTestsBase
{
	protected partial IMock<IGenericLogger> GenericLoggerMock { get; }

	protected partial IMock<IPrimitiveDependencyService> DependencyServiceMock { get; }

	protected GenericLoggerUser CreateFixture()
	{
		return new GenericLoggerUser(GenericLoggerMock.Object);
	}
}
