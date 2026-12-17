namespace MyNihongo.Mockurai.Utils;

internal static class TypeSymbolEx
{
	extension(ITypeSymbol @this)
	{
		public IEnumerable<ISymbol> GetOverridableMembers(IAssemblySymbol assembly)
		{
			HashSet<ISymbol>? overrides = null;
			var getOverrides = () => overrides ??= new HashSet<ISymbol>(SymbolEqualityComparer.Default);

			foreach (var member in GetMembers(@this, assembly, getOverrides))
				yield return member;

			var baseType = @this;
			while (baseType.TryGetBaseType(out baseType))
			{
				foreach (var member in GetMembers(baseType, assembly, getOverrides))
					yield return member;
			}

			yield break;

			static IEnumerable<ISymbol> GetMembers(ITypeSymbol symbol, IAssemblySymbol assembly, Func<HashSet<ISymbol>> overrides)
			{
				foreach (var member in symbol.GetMembers())
				{
					if (member.CanOverride && member.IsMockableFrom(assembly))
					{
						if (!overrides().Contains(member))
							yield return member;
					}

					if (member.IsOverride)
					{
						overrides().Add(member);

						ISymbol? overriddenSymbol = member switch
						{
							IMethodSymbol x => x.OverriddenMethod,
							IPropertySymbol x => x.OverriddenProperty,
							IEventSymbol x => x.OverriddenEvent,
							_ => null,
						};

						if (overriddenSymbol is not null)
							overrides().Add(overriddenSymbol);
					}
				}
			}
		}

		/// <summary>
		/// Whether the type cannot be exposed outside its assembly: the type itself, any of its containing types,
		/// any generic type argument or an array element type is internal
		/// </summary>
		public bool IsEffectivelyInternalType
		{
			get
			{
				return @this switch
				{
					IArrayTypeSymbol x => x.ElementType.IsEffectivelyInternalType,
					INamedTypeSymbol x => x.IsEffectivelyInternal || x.TypeArguments.Any(static y => y.IsEffectivelyInternalType),
					_ => false,
				};
			}
		}

		public bool TryGetBaseType(out ITypeSymbol baseType)
		{
			if (@this.BaseType is not null && @this.BaseType.SpecialType != SpecialType.System_Object)
			{
				baseType = @this.BaseType;
				return true;
			}

			baseType = null!;
			return false;
		}

		public IEnumerable<ISymbol> GetInterfaceMembers(IAssemblySymbol assembly)
		{
			foreach (var member in GetMembers(@this, assembly))
				yield return member;

			foreach (var interfaceSymbol in @this.AllInterfaces)
			{
				foreach (var member in GetMembers(interfaceSymbol, assembly))
					yield return member;
			}

			yield break;

			static IEnumerable<ISymbol> GetMembers(ITypeSymbol typeSymbol, IAssemblySymbol assembly)
			{
				foreach (var member in typeSymbol.GetMembers())
				{
					if (!member.IsStatic && member.IsMockableFrom(assembly))
						yield return member;
				}
			}
		}

		/// <summary>
		/// Returns members that prevent compilation, but are not relevant to mocking (e.g. abstract members of parent classes).
		/// </summary>
		/// <returns>Enumeration of irrelevant members that must be overriden.</returns>
		public IEnumerable<ISymbol> GetIrrelevantOverridableMembers(IAssemblySymbol assembly)
		{
			if (@this.TypeKind != TypeKind.Class)
				return [];

			return @this.GetMembers()
				.Where(x => x.IsAbstract && !x.IsMockableFrom(assembly));
		}
	}

	// TODO: when there is more time try to optimize appending instead of appending strings of ITypeSymbol, IPropertySymbol, etc
	extension(StringBuilder @this)
	{
		public StringBuilder AppendMockClassName(ITypeSymbol typeSymbol, bool appendGenericTypes = true)
		{
			var name = typeSymbol.Name;
			if (name.Length > 0 && name[0] == 'I')
				@this.Append(name.Substring(1));
			else
				@this.Append(name);

			@this.Append("Mock");

			return appendGenericTypes
				? @this.AppendGenericTypes(typeSymbol, useSeparator: true)
				: @this;
		}

		public StringBuilder AppendMockClassReference(ITypeSymbol typeSymbol, string rootNamespace, MockExports exports)
		{
			if (exports.TryGetReferenced(typeSymbol) is { } exportedMockType)
				return @this.Append(exportedMockType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));

			return @this
				.Append("global::").Append(rootNamespace).Append('.')
				.AppendMockClassName(typeSymbol);
		}

		public StringBuilder AppendGenericTypes(ITypeSymbol typeSymbol, bool useSeparator = true, bool appendTypeOfName = false)
		{
			return typeSymbol is INamedTypeSymbol { TypeArguments.Length: > 0 } namedTypeSymbol
				? @this.AppendGenericTypeArguments(namedTypeSymbol.TypeArguments, useSeparator, appendTypeOfName)
				: @this;
		}

		public StringBuilder AppendGenericTypes(ImmutableArray<ITypeSymbol> typeArguments, bool useSeparator = true)
		{
			return typeArguments.Length > 0
				? @this.AppendGenericTypeArguments(typeArguments, useSeparator, appendTypeOfName: false)
				: @this;
		}

		private StringBuilder AppendGenericTypeArguments(ImmutableArray<ITypeSymbol> typeArguments, bool useSeparator, bool appendTypeOfName)
		{
			@this.Append('<');

			if (useSeparator)
			{
				for (var i = 0; i < typeArguments.Length; i++)
				{
					if (i > 0)
						@this.Append(", ");

					if (appendTypeOfName)
						@this.AppendTypeofName(typeArguments[i], typeOverride: null, appendStringInterpolation: true);
					else
						@this.AppendType(typeArguments[i]);
				}
			}
			else
			{
				foreach (var typeArgument in typeArguments)
					@this.AppendType(typeArgument);
			}

			return @this.Append('>');
		}

		public StringBuilder AppendGenericTypeConstraints(ImmutableArray<ITypeSymbol> typeArguments)
		{
			foreach (var typeArgument in typeArguments)
			{
				if (typeArgument is not ITypeParameterSymbol typeParameterSymbol)
					continue;

				var startIndex = @this.Length;
				var hasConstraints = false;

				@this.Append(" where ").Append(typeParameterSymbol.Name).Append(" : ");

				if (typeParameterSymbol.HasReferenceTypeConstraint)
				{
					@this.Append(typeParameterSymbol.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");
					hasConstraints = true;
				}
				else if (typeParameterSymbol.HasUnmanagedTypeConstraint)
				{
					@this.Append("unmanaged");
					hasConstraints = true;
				}
				else if (typeParameterSymbol.HasValueTypeConstraint)
				{
					@this.Append("struct");
					hasConstraints = true;
				}
				else if (typeParameterSymbol.HasNotNullConstraint)
				{
					@this.Append("notnull");
					hasConstraints = true;
				}

				foreach (var constraintType in typeParameterSymbol.ConstraintTypes)
				{
					if (hasConstraints)
						@this.Append(", ");

					@this.AppendType(constraintType);
					hasConstraints = true;
				}

				if (typeParameterSymbol.HasConstructorConstraint)
				{
					if (hasConstraints)
						@this.Append(", ");

					@this.Append("new()");
					hasConstraints = true;
				}

				if (typeParameterSymbol.AllowsRefLikeType)
				{
					if (hasConstraints)
						@this.Append(", ");

					@this.Append("allows ref struct");
					hasConstraints = true;
				}

				if (!hasConstraints)
					@this.Length = startIndex;
			}

			return @this;
		}

		public StringBuilder AppendTypeofName(ITypeSymbol typeParameterSymbol, string? typeOverride = null, bool appendStringInterpolation = false)
		{
			if (appendStringInterpolation)
				@this.Append('{');

			@this
				.Append("typeof(")
				.AppendType(typeParameterSymbol, typeOverride)
				.Append(").Name");

			if (appendStringInterpolation)
				@this.Append('}');

			return @this;
		}

		public StringBuilder TryAppendOverride(ISymbol symbol)
		{
			return symbol.ContainingType.TypeKind == TypeKind.Class && symbol.CanOverride
				? @this.Append("override ")
				: @this;
		}

		/// <summary>
		/// Appends the accessibility and <c>override</c> modifiers of a proxy member.
		/// Explicit interface implementations have no modifiers.
		/// Internal members are mocked only if their internals are visible, therefore their accessibility never changes (e.g. <c>protected internal</c> stays as is).
		/// </summary>
		public StringBuilder AppendProxyMemberModifiers(ISymbol symbol)
		{
			if (symbol.IsExplicitInterfaceImplementation)
				return @this;

			return @this
				.AppendDeclaredAccessibility(symbol)
				.Append(' ')
				.TryAppendOverride(symbol);
		}

		/// <summary>
		/// Appends the name of a proxy member, which is prefixed with the interface name for explicit interface implementations
		/// </summary>
		public StringBuilder AppendProxyMemberName(ISymbol symbol, string? name = null)
		{
			if (symbol.IsExplicitInterfaceImplementation)
				@this.AppendType(symbol.ContainingType).Append('.');

			return @this.Append(name ?? symbol.Name);
		}

		public StringBuilder AppendItSetupType(ITypeSymbol typeSymbol, bool isNullable = false, string? typeOverride = null)
		{
			@this
				.Append("ItSetup<")
				.AppendType(typeSymbol, typeOverride)
				.Append('>');

			return isNullable
				? @this.Append('?')
				: @this;
		}

		public StringBuilder AppendType(ITypeSymbol typeSymbol, string? typeOverride = null)
		{
			if (!string.IsNullOrEmpty(typeOverride))
				return @this.Append(typeOverride);

			// TODO: should not be needed after refactoring
			return typeSymbol is IArrayTypeSymbol
				? @this.Append(typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat))
				: @this.Append(typeSymbol);
		}

		public StringBuilder AppendTypeNamespaceAndName(ITypeSymbol typeSymbol)
		{
			var startIndex = @this.Length;
			var namespaceSymbol = typeSymbol.ContainingNamespace;

			while (namespaceSymbol is not null && !namespaceSymbol.IsGlobalNamespace)
			{
				@this.Insert(startIndex, '.');
				@this.Insert(startIndex, namespaceSymbol.Name);
				namespaceSymbol = namespaceSymbol.ContainingNamespace;
			}

			var containingType = typeSymbol.ContainingType;
			while (containingType is not null)
			{
				@this.Append(containingType.Name).Append('.');
				containingType = containingType.ContainingType;
			}

			return @this.Append(typeSymbol.Name);
		}
	}
}
