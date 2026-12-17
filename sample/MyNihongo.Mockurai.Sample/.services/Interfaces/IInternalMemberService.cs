namespace MyNihongo.Mockurai.Sample;

public interface IInternalMemberService
{
	int GetPublic(string key);

	internal int GetInternal(string key);

	internal string? InternalValue { get; set; }
}
