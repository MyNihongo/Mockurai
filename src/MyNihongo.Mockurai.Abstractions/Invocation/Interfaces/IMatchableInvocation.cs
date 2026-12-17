namespace MyNihongo.Mockurai;

/// <summary>
/// A recorded invocation that can be matched against argument matchers without knowing their generic types.
/// Used to verify invocations of generic methods across all type arguments (see <see cref="Mock.AnyType"/>).
/// </summary>
public interface IMatchableInvocation : IInvocation
{
	/// <summary>
	/// Gets or sets a value indicating whether this invocation has been matched by a verification call.
	/// </summary>
	new bool IsVerified { get; set; }

	/// <summary>
	/// Returns whether the arguments of this invocation satisfy the supplied matchers.
	/// </summary>
	/// <param name="parameters">The boxed <see cref="ItSetup{T}"/> matchers in the parameter order; <see langword="null"/> matches any argument.</param>
	bool Matches(object?[] parameters);
}
