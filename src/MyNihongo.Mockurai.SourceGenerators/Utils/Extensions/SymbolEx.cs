namespace MyNihongo.Mockurai.Utils;

internal static class SymbolEx
{
	extension(ISymbol @this)
	{
		public bool IsPublic => @this.DeclaredAccessibility == Accessibility.Public;

		/// <summary>
		/// Whether the symbol is visible only within its assembly, considering all containing types (e.g. a public type nested in an internal type)
		/// </summary>
		public bool IsEffectivelyInternal
		{
			get
			{
				for (var symbol = @this; symbol is not null; symbol = symbol.ContainingType)
				{
					if (symbol.DeclaredAccessibility.IsInternal)
						return true;
				}

				return false;
			}
		}

		/// <summary>
		/// Whether the symbol and all its containing types are public
		/// </summary>
		public bool IsEffectivelyPublic
		{
			get
			{
				for (var symbol = @this; symbol is not null; symbol = symbol.ContainingType)
				{
					if (symbol.DeclaredAccessibility != Accessibility.Public)
						return false;
				}

				return true;
			}
		}

		/// <summary>
		/// Whether the member can be mocked from <paramref name="assembly"/>: public members always, internal members only when the internals are visible to it
		/// </summary>
		public bool IsMockableFrom(IAssemblySymbol assembly)
		{
			if (@this.DeclaredAccessibility == Accessibility.Public)
				return true;

			if (!@this.DeclaredAccessibility.IsInternal)
				return false;

			var containingAssembly = @this.ContainingAssembly;
			return containingAssembly is not null
				&& (containingAssembly.IsSameAssembly(assembly) || containingAssembly.GivesAccessTo(assembly));
		}

		/// <summary>
		/// Non-public interface members cannot be implemented implicitly
		/// </summary>
		public bool IsExplicitInterfaceImplementation =>
			@this.ContainingType is { TypeKind: TypeKind.Interface } && @this.DeclaredAccessibility != Accessibility.Public;

		public bool CanOverride => @this is { IsStatic: false, IsSealed: false } && (@this.IsOverride || @this.IsVirtual || @this.IsAbstract);

		public bool TryGetIndexerProperty(out IPropertySymbol indexerProperty)
		{
			if (@this is IPropertySymbol { IsIndexer: true } x)
			{
				indexerProperty = x;
				return true;
			}

			indexerProperty = null!;
			return false;
		}
	}

	extension<T>(T @this)
		where T : ISymbol
	{
		public string GetSymbolName()
		{
			return @this.TryGetIndexerProperty(out _)
				? MockGeneratorConst.Suffixes.Indexer
				: @this.Name;
		}
	}

	extension(ISymbol? @this)
	{
		public T? GetAttributeValue<T>(Func<string?, bool> attributePredicate, string propertyName, T defaultValue)
		{
			if (@this is null)
				return defaultValue;

			foreach (var attribute in @this.GetAttributes())
			{
				if (!attributePredicate(attribute.AttributeClass?.Name))
					continue;

				foreach (var namedArgument in attribute.NamedArguments)
				{
					if (namedArgument.Key != propertyName)
						continue;

					return (T?)namedArgument.Value.Value;
				}
			}

			return defaultValue;
		}

		public T? GetAttributeValue<T>(Func<string?, bool> attributePredicate, int index, T defaultValue)
		{
			if (@this is null)
				return defaultValue;

			foreach (var attribute in @this.GetAttributes())
			{
				if (!attributePredicate(attribute.AttributeClass?.Name))
					continue;

				return attribute.ConstructorArguments.Length > index
					? (T?)attribute.ConstructorArguments[index].Value
					: defaultValue;
			}

			return defaultValue;
		}

		public NullableAnnotation GetNullableAnnotation()
		{
			return @this switch
			{
				IPropertySymbol x => x.Type.NullableAnnotation,
				IFieldSymbol x => x.Type.NullableAnnotation,
				_ => NullableAnnotation.NotAnnotated,
			};
		}
	}

	extension(IEnumerable<ISymbol> @this)
	{
		public IEnumerable<ISymbol> FilterMockableSymbols()
		{
			return @this.Where(static x => x.Kind switch
			{
				SymbolKind.Event => true,
				SymbolKind.Property => x is IPropertySymbol { Type.IsRefLikeType: false },
				SymbolKind.Method => x is IMethodSymbol { MethodKind: MethodKind.Ordinary } method && !method.HasRefLikeTypes(),
				_ => false,
			});
		}
	}

	extension(IAssemblySymbol? @this)
	{
		/// <summary>
		/// Symbols might originate from different compilations, therefore the identities are compared
		/// </summary>
		public bool IsSameAssembly(IAssemblySymbol other) =>
			@this is not null && @this.Identity.Equals(other.Identity);
	}

	extension(IMethodSymbol @this)
	{
		public bool HasRefLikeTypes()
		{
			if (@this.ReturnType.IsRefLikeType)
				return true;

			foreach (var parameter in @this.Parameters)
			{
				if (parameter.Type.IsRefLikeType)
					return true;
			}

			return false;
		}
	}
}
