using System.Text.RegularExpressions;

namespace MyNihongo.Mockurai;

/// <summary>
/// Configures how values of type <typeparamref name="T"/> are compared for structural equivalence.
/// </summary>
/// <typeparam name="T">The type of the values being compared.</typeparam>
public sealed class EquivalencyOptions<T>
{
	private readonly EquivalencyIgnoredPaths _ignoredPaths = new();

	internal EquivalencyOptions()
	{
	}

	internal EquivalencyIgnoredPaths? IgnoredPaths => _ignoredPaths.Count > 0 ? _ignoredPaths : null;

	/// <summary>
	/// Excludes the member (and all of its nested members) from the comparison.
	/// </summary>
	/// <param name="member">
	/// A member access, e.g. <c>x => x.Prop</c> or <c>x => x.Prop.Nested</c>.
	/// Members of collection elements are selected with <c>Select</c>, e.g. <c>x => x.Items.Select(y => y.Name)</c>.
	/// </param>
	/// <typeparam name="TMember">The type of the member.</typeparam>
	/// <returns>The same instance for chaining.</returns>
	/// <exception cref="ArgumentException">Thrown when <paramref name="member"/> is not a member access.</exception>
	public EquivalencyOptions<T> Ignore<TMember>(Expression<Func<T, TMember>> member)
	{
		var path = GetPath(member.Body, member.Parameters[0], member);
		if (path.Length == 0)
			throw new ArgumentException($"The expression must access a member of {typeof(T).Name}, but was: {member}", nameof(member));

		_ignoredPaths.Add(path);
		return this;
	}

	internal static EquivalencyOptions<T> Create(Func<EquivalencyOptions<T>, EquivalencyOptions<T>> configure)
	{
		return configure(new EquivalencyOptions<T>());
	}

	private static string GetPath(Expression expression, ParameterExpression parameter, LambdaExpression sourceExpression)
	{
		switch (expression)
		{
			case ParameterExpression parameterExpression when parameterExpression == parameter:
				return string.Empty;
			case UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs } unaryExpression:
				return GetPath(unaryExpression.Operand, parameter, sourceExpression);
			case MemberExpression { Expression: not null } memberExpression:
			{
				var parentPath = GetPath(memberExpression.Expression, parameter, sourceExpression);
				return parentPath.Length > 0
					? $"{parentPath}.{memberExpression.Member.Name}"
					: memberExpression.Member.Name;
			}
			case MethodCallExpression { Method.Name: nameof(Enumerable.Select), Arguments: [var source, LambdaExpression selector] } when selector.Parameters.Count == 1:
			{
				var sourcePath = GetPath(source, parameter, sourceExpression);
				var selectorPath = GetPath(selector.Body, selector.Parameters[0], sourceExpression);

				return selectorPath.Length > 0
					? $"{sourcePath}{EquivalencyIgnoredPaths.Element}.{selectorPath}"
					: $"{sourcePath}{EquivalencyIgnoredPaths.Element}";
			}
			default:
				throw new ArgumentException($"Only member access and Select are supported, but was: {sourceExpression}", nameof(sourceExpression));
		}
	}

	internal string GetKey()
	{
		return _ignoredPaths.ToString();
	}
}

/// <summary>
/// Member paths excluded from the comparison. Collection indices are normalized, e.g. <c>Items[3].Name</c> becomes <c>Items[].Name</c>
/// </summary>
internal sealed partial class EquivalencyIgnoredPaths
{
	public const string Element = "[]";

	private readonly SortedSet<string> _paths = new(StringComparer.Ordinal);

	public int Count => _paths.Count;

	public void Add(string path)
	{
		_paths.Add(path);
	}

	public bool IsIgnored(string path)
	{
		return _paths.Contains(Normalize(path));
	}

	/// <summary>
	/// Whether any ignored path is nested in <paramref name="path"/> (which then must be compared member by member)
	/// </summary>
	public bool HasIgnoredDescendant(string? path)
	{
		var normalizedPath = Normalize(path);
		if (normalizedPath.Length == 0)
			return true;

		foreach (var ignoredPath in _paths)
		{
			if (ignoredPath.Length > normalizedPath.Length
				&& ignoredPath.StartsWith(normalizedPath, StringComparison.Ordinal)
				&& ignoredPath[normalizedPath.Length] is '.' or '[')
				return true;
		}

		return false;
	}

	public override string ToString()
	{
		return string.Join(", ", _paths);
	}

	private static string Normalize(string? path)
	{
		if (string.IsNullOrEmpty(path) || path == ComparisonResult.RootPath)
			return string.Empty;

		// Elements of the root collection, e.g. this[0].Name
		if (path.StartsWith(ComparisonResult.RootPath + "[", StringComparison.Ordinal))
			path = path[ComparisonResult.RootPath.Length..];

		return path.Contains('[')
			? IndexRegex().Replace(path, Element)
			: path;
	}

	[GeneratedRegex(@"\[\d+\]")]
	private static partial Regex IndexRegex();
}
