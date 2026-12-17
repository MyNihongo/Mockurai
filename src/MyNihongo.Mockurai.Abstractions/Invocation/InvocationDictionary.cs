using System.Collections.Concurrent;
using System.ComponentModel;

namespace MyNihongo.Mockurai;

/// <summary>
/// A thread-safe dictionary of <see cref="IInvocationVerify"/> entries keyed by <see cref="Type"/>.
/// </summary>
public class InvocationDictionary : InvocationDictionary<Type>;

/// <summary>
/// A thread-safe dictionary of <see cref="IInvocationVerify"/> entries that aggregates verification
/// across all registered values.
/// </summary>
/// <typeparam name="TKey">The key type used to look up invocation verifiers.</typeparam>
public class InvocationDictionary<TKey> : ConcurrentDictionary<TKey, IInvocationVerify>, IInvocationVerify
	where TKey : notnull
{
	/// <inheritdoc/>
	public IEnumerable<IInvocation> GetInvocations()
	{
		return Values.SelectMany(static x => x.GetInvocations());
	}

	/// <inheritdoc/>
	public void VerifyNoOtherCalls(Func<IEnumerable<IInvocationProvider?>>? invocationProviders = null)
	{
		foreach (var value in Values)
			value.VerifyNoOtherCalls(invocationProviders);
	}

	/// <summary>
	/// Verifies that the number of invocations across all keys matching <paramref name="key"/> (see <see cref="Mock.AnyType"/>)
	/// and the supplied <paramref name="parameters"/> satisfies <paramref name="times"/>, and marks each matching invocation as verified.
	/// </summary>
	/// <param name="key">The requested type arguments which contain <see cref="Mock.AnyType"/>.</param>
	/// <param name="nameFactory">Creates the display name of the mocked member for failure messages, with a format placeholder for each argument.</param>
	/// <param name="parameters">The boxed argument matchers (see <see cref="ItSetup{T}.ToAnyTypeMatcher"/>).</param>
	/// <param name="times">The invocation count constraint to enforce.</param>
	/// <param name="invocationProviders">An optional accessor that supplies additional invocation providers used to enrich the failure message.</param>
	/// <exception cref="MockVerifyCountException">Thrown when the matched count does not satisfy <paramref name="times"/>.</exception>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public void VerifyAnyType(in TKey key, Func<TKey, string> nameFactory, object?[] parameters, in Times times, Func<IEnumerable<IInvocationProvider?>>? invocationProviders = null)
	{
		var count = 0;
		foreach (var invocation in GetMatchableInvocations(key))
		{
			if (!invocation.Matches(parameters))
				continue;

			invocation.IsVerified = true;
			count++;
		}

		if (times.Predicate(count))
			return;

		var verifyName = CreateVerifyName(key, nameFactory, parameters);
		throw new MockVerifyCountException(verifyName, times, count, GetStrings(key, invocationProviders));
	}

	/// <summary>
	/// Verifies that an invocation across all keys matching <paramref name="key"/> (see <see cref="Mock.AnyType"/>) and the supplied <paramref name="parameters"/>
	/// occurred at or after the specified sequence index, marks it as verified, and returns the next index to use for sequential verification.
	/// </summary>
	/// <param name="key">The requested type arguments which contain <see cref="Mock.AnyType"/>.</param>
	/// <param name="nameFactory">Creates the display name of the mocked member for failure messages, with a format placeholder for each argument.</param>
	/// <param name="parameters">The boxed argument matchers (see <see cref="ItSetup{T}.ToAnyTypeMatcher"/>).</param>
	/// <param name="index">The minimum sequence index expected for the next matching invocation.</param>
	/// <param name="invocationProviders">An optional accessor that supplies additional invocation providers used to enrich the failure message.</param>
	/// <returns>The index immediately after the matched invocation, suitable for chaining further sequence verifications.</returns>
	/// <exception cref="MockVerifySequenceOutOfRangeException">Thrown when no matching invocation exists at or after <paramref name="index"/>.</exception>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public long VerifyAnyType(in TKey key, Func<TKey, string> nameFactory, object?[] parameters, long index, Func<IEnumerable<IInvocationProvider?>>? invocationProviders = null)
	{
		IMatchableInvocation? match = null;
		foreach (var invocation in GetMatchableInvocations(key))
		{
			if (invocation.Index < index || (match is not null && invocation.Index >= match.Index) || !invocation.Matches(parameters))
				continue;

			match = invocation;
		}

		if (match is null)
		{
			var verifyName = CreateVerifyName(key, nameFactory, parameters);
			throw new MockVerifySequenceOutOfRangeException(verifyName, index, GetStrings(key, invocationProviders));
		}

		match.IsVerified = true;
		return match.Index + 1;
	}

	private IEnumerable<IMatchableInvocation> GetMatchableInvocations(TKey key)
	{
		foreach (var pair in this)
		{
			if (!Mock.AnyType.Matches(key, pair.Key))
				continue;

			foreach (var invocation in pair.Value.GetInvocations())
			{
				if (invocation is IMatchableInvocation matchableInvocation)
					yield return matchableInvocation;
			}
		}
	}

	private IEnumerable<string>? GetStrings(TKey key, Func<IEnumerable<IInvocationProvider?>>? invocationProviders)
	{
		return invocationProviders is not null
			? invocationProviders.GetStrings()
			: GetMatchableInvocations(key).OrderBy(static x => x.Index).NullIfEmpty();
	}

	private static string CreateVerifyName(TKey key, Func<TKey, string> nameFactory, object?[] parameters)
	{
		var arguments = new object[parameters.Length];
		for (var i = 0; i < parameters.Length; i++)
			arguments[i] = parameters[i]?.ToString() ?? "any";

		return string.Format(nameFactory(key), arguments);
	}
}
