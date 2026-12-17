namespace MyNihongo.Mockurai.Sample;

public interface IGenericLogger
{
	void Log<TState>(int level, TState state, Exception? exception, Func<TState, Exception?, string> formatter);

	void Write<T1, T2>(T1 first, T2 second, string message);

	void WriteList<T>(List<T> items);
}
