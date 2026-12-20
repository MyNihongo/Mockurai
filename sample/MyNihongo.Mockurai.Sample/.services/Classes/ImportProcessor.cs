namespace MyNihongo.Mockurai.Sample;

internal sealed class ImportProcessor(IImportService importService)
{
	public bool Process(string uri, int count)
	{
		var result = importService.Import(uri, count);
		importService.MoveToOutput(uri, result);

		return result.IsSuccess;
	}

	public void ProcessAll(string[] uris)
	{
		var results = uris
			.Select(x => importService.Import(x, 1))
			.ToList();

		importService.MoveAll(results, results.Count);
		importService.MoveArray([.. results], results.Count);
	}
}
