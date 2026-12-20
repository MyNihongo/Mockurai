namespace MyNihongo.Mockurai.Sample;

internal interface IImportService
{
	void MoveToOutput(string uri, OperationResult result);

	OperationResult Import(string uri, int count);

	void MoveAll(List<OperationResult> results, int count);

	void MoveArray(OperationResult[] results, int count);
}
