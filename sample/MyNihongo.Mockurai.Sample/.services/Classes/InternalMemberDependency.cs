namespace MyNihongo.Mockurai.Sample;

public class InternalMemberDependency
{
	internal virtual int GetInternal(int value) => value;

	protected internal virtual int GetProtectedInternal(int value) => value;

	public int InvokeProtectedInternal(int value) => GetProtectedInternal(value);
}
