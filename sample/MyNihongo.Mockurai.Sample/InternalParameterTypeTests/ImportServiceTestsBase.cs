namespace MyNihongo.Mockurai.Sample.InternalParameterTypeTests;

[MockuraiGenerate]
public abstract partial class ImportServiceTestsBase
{
	internal partial IMock<IImportService> ImportServiceMock { get; }

	internal ImportProcessor CreateFixture()
	{
		return new ImportProcessor(ImportServiceMock.Object);
	}
}
