namespace MyNihongo.Mockurai.Sample;

/// <summary>
/// Invokes <see cref="IGenericLogger"/> with types which are not accessible from tests (like FormattedLogValues of ILogger)
/// </summary>
public sealed class GenericLoggerUser(IGenericLogger logger)
{
	public void LogPrivateState(int level, string message)
	{
		logger.Log(level, new PrivateState(message), null, static (x, _) => x.Message);
	}

	public void LogPrimitive(int level, int value)
	{
		logger.Log(level, value, null, static (x, _) => x.ToString());
	}

	public void WritePrivateState(string message, int value)
	{
		logger.Write(new PrivateState(message), value, message);
	}

	public void WritePrivateStateList(string message)
	{
		logger.WriteList([new PrivateState(message)]);
	}

	private sealed record PrivateState(string Message)
	{
		public override string ToString() => Message;
	}
}
