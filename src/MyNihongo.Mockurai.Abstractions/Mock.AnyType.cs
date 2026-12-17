using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MyNihongo.Mockurai;

public sealed partial class Mock
{
	/// <summary>
	/// A wildcard for generic type arguments of mocked methods that matches invocations with any type argument.
	/// It is used when the actual type argument cannot be referenced, e.g. an internal type of another assembly
	/// (<c>ILogger.Log&lt;TState&gt;</c> is invoked with an internal <c>FormattedLogValues</c>).
	/// </summary>
	/// <remarks>
	/// <para>Only verification is supported: <c>VerifyLog&lt;Mock.AnyType&gt;(...)</c> verifies invocations across all type arguments.</para>
	/// <para>It can be nested in other types, e.g. <c>List&lt;Mock.AnyType&gt;</c> matches <c>List&lt;T&gt;</c> of any <c>T</c>.</para>
	/// <para>Arguments whose type contains <see cref="AnyType"/> can only be matched with <c>It&lt;T&gt;.Any()</c>.</para>
	/// </remarks>
	public sealed class AnyType
	{
		private AnyType()
		{
		}

		/// <summary>
		/// Returns whether any of the generic type arguments in <paramref name="key"/> contains <see cref="AnyType"/>.
		/// </summary>
		/// <param name="key">A <see cref="Type"/> or a tuple of <see cref="Type"/> values.</param>
		[EditorBrowsable(EditorBrowsableState.Never)]
		public static bool IsIn<TKey>(in TKey key)
		{
			foreach (var type in GetTypes(key))
			{
				if (Contains(type))
					return true;
			}

			return false;
		}

		/// <summary>
		/// Returns whether <paramref name="type"/> is <see cref="AnyType"/> or contains it as a generic type argument or an array element type.
		/// </summary>
		internal static bool Contains(Type type)
		{
			if (type == typeof(AnyType))
				return true;

			if (type.HasElementType)
				return Contains(type.GetElementType()!);

			if (type.IsGenericType)
			{
				foreach (var argument in type.GetGenericArguments())
				{
					if (Contains(argument))
						return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Returns whether all generic type arguments of <paramref name="actual"/> match the ones of <paramref name="requested"/>, where <see cref="AnyType"/> matches any type.
		/// </summary>
		internal static bool Matches<TKey>(in TKey requested, in TKey actual)
		{
			using var requestedTypes = GetTypes(requested).GetEnumerator();
			using var actualTypes = GetTypes(actual).GetEnumerator();

			while (requestedTypes.MoveNext())
			{
				if (!actualTypes.MoveNext() || !Matches(requestedTypes.Current, actualTypes.Current))
					return false;
			}

			return !actualTypes.MoveNext();
		}

		private static bool Matches(Type requested, Type actual)
		{
			if (requested == typeof(AnyType) || requested == actual)
				return true;

			if (requested.IsArray)
			{
				return actual.IsArray
					&& requested.GetArrayRank() == actual.GetArrayRank()
					&& Matches(requested.GetElementType()!, actual.GetElementType()!);
			}

			if (!requested.IsGenericType || !actual.IsGenericType || requested.GetGenericTypeDefinition() != actual.GetGenericTypeDefinition())
				return false;

			var requestedArguments = requested.GetGenericArguments();
			var actualArguments = actual.GetGenericArguments();

			for (var i = 0; i < requestedArguments.Length; i++)
			{
				if (!Matches(requestedArguments[i], actualArguments[i]))
					return false;
			}

			return true;
		}

		private static IEnumerable<Type> GetTypes<TKey>(TKey key)
		{
			switch (key)
			{
				case Type type:
					yield return type;
					break;
				case ITuple tuple:
					for (var i = 0; i < tuple.Length; i++)
					{
						if (tuple[i] is Type item)
							yield return item;
					}

					break;
			}
		}
	}
}
