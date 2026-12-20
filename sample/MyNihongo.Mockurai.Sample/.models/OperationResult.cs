namespace MyNihongo.Mockurai.Sample;

internal sealed class OperationResult
{
	public required bool IsSuccess { get; init; }

	public string? Message { get; init; }
}
