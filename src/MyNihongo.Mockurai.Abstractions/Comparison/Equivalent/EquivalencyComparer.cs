using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace MyNihongo.Mockurai;

/// <summary>
/// Compares two object graphs by structural equivalence, recursively walking public properties, public fields,
/// and enumerable elements, and reporting any differences as a <see cref="ComparisonResult"/>.
/// </summary>
public class EquivalencyComparer
{
	private readonly PropertyInfo[]? _properties;
	private readonly FieldInfo[]? _fields;
	private readonly ConcurrentDictionary<(Type, bool), EquivalencyComparer> _nestedComparers = new();
	private readonly Type _type;
	private readonly Type? _elementType;
	private readonly MethodInfo? _toArrayMethod;
	private readonly bool _isEnumerable, _isComparedByEquivalency;

	/// <summary>
	/// Initializes a new instance of the <see cref="EquivalencyComparer"/> class for the specified type,
	/// caching its public properties and fields used for equivalency comparison.
	/// </summary>
	/// <param name="type">The runtime type whose values will be compared by this instance.</param>
	protected EquivalencyComparer(in Type type)
		: this(type, isStructural: false)
	{
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="EquivalencyComparer"/> class for the specified type.
	/// </summary>
	/// <param name="type">The runtime type whose values will be compared by this instance.</param>
	/// <param name="isStructural">
	/// Set to <see langword="true"/> to compare members even if <paramref name="type"/> implements <see cref="IEquatable{T}"/>
	/// (required when some of its members are ignored).
	/// </param>
	private protected EquivalencyComparer(in Type type, in bool isStructural)
	{
		_type = type;

		// Memory<T> and ReadOnlyMemory<T> are compared by their content
		if (TryGetMemoryToArrayMethod(type, out _toArrayMethod))
		{
			_isComparedByEquivalency = _isEnumerable = true;
			_elementType = type.GetGenericArguments()[0];
			return;
		}

		_isComparedByEquivalency = isStructural
			? !ImplementsComparable(type)
			: IsComparedByEquivalency(type);

		if (!_isComparedByEquivalency)
			return;

		_isEnumerable = type.IsAssignableTo(typeof(IEnumerable));
		if (_isEnumerable)
		{
			_elementType = type.TryGetElementType();
			return;
		}

		const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;

		_properties = type.GetProperties(flags);
		_fields = type.GetFields(flags);
	}

	/// <summary>
	/// Compares two values for structural equivalence, accumulating any differences into <paramref name="result"/>.
	/// </summary>
	/// <param name="x">The expected value.</param>
	/// <param name="y">The actual value.</param>
	/// <param name="result">The result instance that collects detected differences.</param>
	/// <param name="path">The dotted member path of the current node in the object graph, or <see langword="null"/> for the root.</param>
	/// <returns>The same <paramref name="result"/> instance, populated with any differences found.</returns>
	protected ComparisonResult Equivalent(in object? x, in object? y, in ComparisonResult result, in string? path)
	{
		return Equivalent(x, y, result, path, ignoredPaths: null);
	}

	private protected ComparisonResult Equivalent(in object? x, in object? y, in ComparisonResult result, in string? path, EquivalencyIgnoredPaths? ignoredPaths)
	{
		if (_properties is not null)
		{
			foreach (var property in _properties)
			{
				var propertyPath = !string.IsNullOrEmpty(path)
					? $"{path}.{property.Name}"
					: property.Name;

				if (ignoredPaths is not null && ignoredPaths.IsIgnored(propertyPath))
					continue;

				var xValue = property.GetValue(x);
				var yValue = property.GetValue(y);

				CompareRecursively(xValue, yValue, propertyPath, property.PropertyType, result, ignoredPaths);
			}
		}

		if (_fields is not null)
		{
			foreach (var field in _fields)
			{
				var fieldPath = !string.IsNullOrEmpty(path)
					? $"{path}.{field.Name}"
					: field.Name;

				if (ignoredPaths is not null && ignoredPaths.IsIgnored(fieldPath))
					continue;

				var xValue = field.GetValue(x);
				var yValue = field.GetValue(y);

				CompareRecursively(xValue, yValue, fieldPath, field.FieldType, result, ignoredPaths);
			}
		}

		if (_isEnumerable)
		{
			var propertyPath = GetPropertyPathOrRoot(path);

			if (x is null)
			{
				if (y is not null)
					result.Add(propertyPath, "null", y.SerializeToJson());
			}
			else if (y is null)
			{
				result.Add(propertyPath, x.SerializeToJson(), "null");
			}
			else
			{
				int xCount = 0, yCount = 0;
				IEnumerable xEnumerable, yEnumerable;

				if (_toArrayMethod is not null)
				{
					xEnumerable = (IEnumerable)_toArrayMethod.Invoke(x, null)!;
					yEnumerable = (IEnumerable)_toArrayMethod.Invoke(y, null)!;
				}
				else
				{
					xEnumerable = (IEnumerable)x;
					yEnumerable = (IEnumerable)y;
				}

				var elementType = _elementType;

				IEnumerator xEnumerator = xEnumerable.GetEnumerator(), yEnumerator = yEnumerable.GetEnumerator();

				try
				{
					while (xEnumerator.MoveNext())
					{
						xCount++;

						var xValue = xEnumerator.Current;
						elementType ??= xValue?.GetType();

						if (!yEnumerator.MoveNext())
						{
							result.Add(propertyPath, $"collection with at least {xCount} elements", $"collection with {yCount} elements");
							goto Exit;
						}

						yCount++;

						var yValue = yEnumerator.Current;
						elementType ??= yValue?.GetType();

						if (elementType is null)
						{
							if (xValue is not null || yValue is not null)
								throw new InvalidOperationException($"Unable to determine a type of the collection, type=`{_type}`");

							continue;
						}

						var elementPath = $"{propertyPath}[{xCount - 1}]";
						if (ignoredPaths is not null && ignoredPaths.IsIgnored(elementPath))
							continue;

						var equalityComparer = GetNestedComparer(elementType, elementPath, ignoredPaths);
						equalityComparer.Equivalent(xValue, yValue, result, elementPath, ignoredPaths);
					}

					if (yEnumerator.MoveNext())
					{
						yCount++;
						result.Add(propertyPath, $"collection with {xCount} elements", $"collection with at least {yCount} elements");
					}

					Exit: ;
				}
				finally
				{
					if (xEnumerator is IDisposable xDisposable)
						xDisposable.Dispose();
					if (yEnumerator is IDisposable yDisposable)
						yDisposable.Dispose();
				}
			}
		}

		if (!_isComparedByEquivalency)
		{
			var thisPath = GetPropertyPathOrRoot(path);
			CompareRecursively(x, y, thisPath, _type, result, recursive: false);
		}

		return result;
	}

	private static bool ImplementsComparable(Type type)
	{
		return type.IsAssignableTo(typeof(IComparable));
	}

	/// <summary>
	/// Collections (e.g. ArraySegment&lt;T&gt;, ImmutableArray&lt;T&gt;) and memory types are compared by their content,
	/// even if they implement <see cref="IEquatable{T}"/>, because their equality compares references
	/// </summary>
	private static bool IsComparedByEquivalency(Type type)
	{
		if (ImplementsComparable(type))
			return false;

		return !ImplementsEquatable(type)
			|| type.IsAssignableTo(typeof(IEnumerable))
			|| TryGetMemoryToArrayMethod(type, out _);
	}

	private static bool TryGetMemoryToArrayMethod(Type type, out MethodInfo? toArrayMethod)
	{
		if (type.IsGenericType)
		{
			var genericType = type.GetGenericTypeDefinition();
			if (genericType == typeof(Memory<>) || genericType == typeof(ReadOnlyMemory<>))
			{
				toArrayMethod = type.GetMethod(nameof(Memory<>.ToArray), Type.EmptyTypes);
				return toArrayMethod is not null;
			}
		}

		toArrayMethod = null;
		return false;
	}

	private static bool ImplementsEquatable(Type type)
	{
		return type.GetInterface(typeof(IEquatable<>).Name) is not null;
	}

	private static string GetPropertyPathOrRoot(string? path)
	{
		return string.IsNullOrEmpty(path)
			? ComparisonResult.RootPath
			: path;
	}

	private EquivalencyComparer GetNestedComparer(Type type, string path, EquivalencyIgnoredPaths? ignoredPaths)
	{
		var isStructural = ignoredPaths is not null && ignoredPaths.HasIgnoredDescendant(path);
		return _nestedComparers.GetOrAdd((type, isStructural), static x => new EquivalencyComparer(x.Item1, x.Item2));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void CompareRecursively(object? xValue, object? yValue, string path, Type type, in ComparisonResult result, EquivalencyIgnoredPaths? ignoredPaths = null, bool recursive = true)
	{
		if (xValue is null)
		{
			if (yValue is not null)
				result.Add(path, "null", yValue.SerializeToJson());
		}
		else if (yValue is null)
		{
			result.Add(path, xValue.SerializeToJson(), "null");
		}
		else if (ImplementsComparable(type) && TryCompare(xValue, yValue, out var comparableResult))
		{
			if (comparableResult != 0)
				result.Add(path, xValue.SerializeToJson(), yValue.SerializeToJson());
		}
		else if (recursive && (IsComparedByEquivalency(type) || (ignoredPaths is not null && ignoredPaths.HasIgnoredDescendant(path))))
		{
			var equalityComparer = GetNestedComparer(type, path, ignoredPaths);
			equalityComparer.Equivalent(xValue, yValue, result, path, ignoredPaths);
		}
		else if (ImplementsEquatable(type))
		{
			if (!xValue.Equals(yValue))
				result.Add(path, xValue.SerializeToJson(), yValue.SerializeToJson());
		}
		else if (recursive)
		{
			var equalityComparer = GetNestedComparer(type, path, ignoredPaths);
			equalityComparer.Equivalent(xValue, yValue, result, path, ignoredPaths);
		}
	}

	private static bool TryCompare(object xValue, object yValue, out int result)
	{
		if (xValue is not IComparable xComparable)
			goto False;

		try
		{
			result = xComparable.CompareTo(yValue);
			return true;
		}
		catch
		{
			// Swallow
		}

		False:
		result = 0;
		return false;
	}
}

/// <summary>
/// Strongly-typed <see cref="EquivalencyComparer"/> that compares two instances of <typeparamref name="T"/> for structural equivalence.
/// </summary>
/// <typeparam name="T">The type of the values being compared.</typeparam>
public sealed class EquivalencyComparer<T> : EquivalencyComparer, IEquivalencyComparer<T>
{
	/// <summary>
	/// Gets the shared default instance of the comparer for type <typeparamref name="T"/>.
	/// </summary>
	public static readonly EquivalencyComparer<T> Default = new(isStructural: false);

	/// <summary>
	/// Compares members even if <typeparamref name="T"/> implements <see cref="IEquatable{T}"/> (required for ignored members)
	/// </summary>
	private static readonly EquivalencyComparer<T> Structural = new(isStructural: true);

	private EquivalencyComparer(bool isStructural)
		: base(typeof(T), isStructural)
	{
	}

	/// <summary>
	/// Compares two values of type <typeparamref name="T"/> for structural equivalence using the supplied <paramref name="options"/>.
	/// </summary>
	/// <param name="x">The expected value.</param>
	/// <param name="y">The actual value.</param>
	/// <param name="options">The options, e.g. members to ignore.</param>
	/// <returns>A <see cref="ComparisonResult"/> describing any detected differences.</returns>
	public static ComparisonResult Equivalent(T? x, T? y, EquivalencyOptions<T> options)
	{
		var ignoredPaths = options.IgnoredPaths;
		if (ignoredPaths is null)
			return Default.Equivalent(x, y);

		var result = new ComparisonResult();
		return Structural.Equivalent(x, y, result, path: null, ignoredPaths);
	}

	/// <summary>
	/// Compares two values of type <typeparamref name="T"/> for structural equivalence.
	/// </summary>
	/// <param name="x">The expected value.</param>
	/// <param name="y">The actual value.</param>
	/// <returns>A <see cref="ComparisonResult"/> describing any detected differences.</returns>
	public ComparisonResult Equivalent(T? x, T? y)
	{
		var result = new ComparisonResult();
		return Equivalent(x, y, result, path: null);
	}
}

file static class TypeEx
{
	public static Type? TryGetElementType(this Type @this)
	{
		if (@this.IsArray)
			return @this.GetElementType();

		if (@this.IsGenericType && @this.GetGenericTypeDefinition() == typeof(IEnumerable<>))
			return @this.GetGenericArguments()[0];

		foreach (var @interface in @this.GetInterfaces())
		{
			if (@interface.IsGenericType && @interface.GetGenericTypeDefinition() == typeof(IEnumerable<>))
				return @interface.GetGenericArguments()[0];
		}

		return null;
	}
}
