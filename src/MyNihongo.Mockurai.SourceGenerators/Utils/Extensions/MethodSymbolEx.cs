namespace MyNihongo.Mockurai.Utils;

internal static class MethodSymbolEx
{
	private const bool DefaultAppendVerifyPrefix = true;

	extension(IMethodSymbol @this)
	{
		private bool TryGetGenericTypeCount(MockedTypeSymbol mockedTypeSymbol, out int count)
		{
			if (mockedTypeSymbol.GenericTypeParameterNames is null)
			{
				count = @this.TypeArguments.Length;
			}
			else
			{
				count = 0;
				foreach (var genericType in @this.TypeArguments)
				{
					if (!mockedTypeSymbol.GenericTypeParameterNames.Contains(genericType.Name))
						count++;
				}
			}

			return count > 0;
		}

		public bool TryGetGenericTypes(MockedTypeSymbol mockedTypeSymbol, out ImmutableArray<ITypeSymbol> result)
		{
			if (mockedTypeSymbol.GenericTypeParameterNames is null)
			{
				result = @this.TypeArguments;
			}
			else
			{
				var builder = ImmutableArray.CreateBuilder<ITypeSymbol>();
				foreach (var genericType in @this.TypeArguments)
				{
					if (!mockedTypeSymbol.GenericTypeParameterNames.Contains(genericType.Name))
						builder.Add(genericType);
				}

				result = builder.ToImmutable();
			}

			return result.Length > 0;
		}

		/// <summary>
		/// Setup and invocation classes are shared per parameter types, so they must be internal if any parameter type is internal.
		/// The return type is not checked, because it is a generic type parameter of the shared class
		/// </summary>
		public string GetSharedClassAccessibility()
		{
			return @this.Parameters.Any(static x => x.Type.IsEffectivelyInternalType)
				? "internal"
				: "public";
		}

		public ITypeSymbol? TryGetReturnType()
		{
			return @this.GetReturnTypeMetadata().ReturnType;
		}

		public ReturnTypeMetadata GetReturnTypeMetadata()
		{
			if (@this.ReturnsVoid)
				return default;

			var returnType = @this.ReturnType;
			if (returnType.Name is "Task" or "ValueTask" && returnType.ContainingNamespace.ToString() == "System.Threading.Tasks" && returnType is INamedTypeSymbol returnTypeNamedSymbol)
			{
				var name = $"{returnType.ContainingNamespace}.{returnType.Name}";

				returnType = !returnTypeNamedSymbol.TypeArguments.IsDefaultOrEmpty
					? returnTypeNamedSymbol.TypeArguments[0]
					: null;

				return new ReturnTypeMetadata(returnType, name);
			}

			return new ReturnTypeMetadata(returnType, staticInitializer: null);
		}
	}

	extension(StringBuilder @this)
	{
		private StringBuilder AppendInterface(string interfaceName, ITypeSymbol? returnTypeSymbol)
		{
			@this
				.Append(interfaceName)
				.Append("<System.Action");

			if (returnTypeSymbol is not null)
			{
				@this
					.Append(", ")
					.AppendType(returnTypeSymbol)
					.Append(", System.Func<")
					.AppendType(returnTypeSymbol)
					.Append(">");
			}

			return @this.Append('>');
		}

		private StringBuilder AppendInterface(string interfaceName, IParameterSymbol parameterSymbol, ITypeSymbol? returnTypeSymbol)
		{
			@this
				.Append(interfaceName)
				.Append("<System.Action")
				.AppendRefKindPrefix(parameterSymbol.RefKind)
				.Append('<')
				.AppendType(parameterSymbol.Type)
				.Append('>');

			if (returnTypeSymbol is not null)
			{
				@this
					.Append(", ")
					.AppendType(returnTypeSymbol)
					.Append(", System.Func")
					.AppendRefKindPrefix(parameterSymbol.RefKind)
					.Append('<')
					.AppendType(parameterSymbol.Type)
					.Append(", ")
					.AppendType(returnTypeSymbol)
					.Append(">");
			}

			return @this.Append(">");
		}

		public StringBuilder AppendInterface(string interfaceName, IMethodSymbol methodSymbol, ITypeSymbol? returnTypeSymbol, bool useOverriddenGenericNames)
		{
			@this
				.Append(interfaceName)
				.Append('<')
				.AppendSetupClassName(methodSymbol, useOverriddenGenericNames)
				.Append(".CallbackDelegate");

			if (returnTypeSymbol is not null)
			{
				@this.Append(", ");

				if (useOverriddenGenericNames)
					@this.Append(MockGeneratorConst.Suffixes.GenericReturnParameter);
				else
					@this.AppendType(returnTypeSymbol);

				@this
					.Append(", ")
					.AppendSetupClassName(methodSymbol, useOverriddenGenericNames)
					.Append(".ReturnsCallbackDelegate");
			}

			return @this.Append('>');
		}

		public void AppendSetupInvocationFields(IMethodSymbol method, MockedTypeSymbol mockedTypeSymbol, MockedMemberSymbol memberSymbol, int indent)
		{
			@this
				.Indent(indent)
				.Append("private ")
				.AppendSetupType(method, mockedTypeSymbol)
				.Append("? ")
				.AppendFieldName(memberSymbol.MemberName, method.MethodKind)
				.AppendLine(";");

			@this.AppendInvocationField(method, mockedTypeSymbol, memberSymbol, indent);
		}

		public void AppendInvocationField(IMethodSymbol method, MockedTypeSymbol mockedTypeSymbol, MockedMemberSymbol memberSymbol, int indent)
		{
			@this
				.Indent(indent)
				.Append("private ")
				.AppendInvocationType(method, mockedTypeSymbol)
				.Append("? ")
				.AppendInvocationFieldName(memberSymbol.MemberName, method.MethodKind)
				.AppendLine(";");
		}

		public StringBuilder AppendSetupMethod(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol, MockedMemberSymbol memberSymbol, int indent)
		{
			@this
				.Indent(indent).AppendSetupMethodDeclaration(methodSymbol, useDefaults: false, returnType: SetupMethodReturnType.Class).AppendLine()
				.Indent(indent++).AppendLine("{");

			@this
				.Indent(indent)
				.AppendFieldName(memberSymbol.MemberName, methodSymbol.MethodKind)
				.Append(" ??= new ")
				.AppendSetupType(methodSymbol, mockedTypeSymbol)
				.AppendLine("();");

			if (methodSymbol.TryGetGenericTypes(mockedTypeSymbol, out var genericTypeNames))
			{
				@this
					.Indent(indent)
					.Append("var ")
					.AppendParameterName(memberSymbol.MemberName, methodSymbol.MethodKind)
					.Append(" = (")
					.AppendSetupType(methodSymbol)
					.Append(')')
					.AppendFieldName(memberSymbol.MemberName, methodSymbol.MethodKind)
					.Append(".GetOrAdd(")
					.AppendTypesDeclaration(genericTypeNames)
					.Append(", static _ => new ")
					.AppendSetupType(methodSymbol)
					.AppendLine("());");
			}

			if (methodSymbol.Parameters.TryGetInputParameters(out var parameters))
			{
				@this
					.Indent(indent)
					.AppendVariableName(memberSymbol.MemberName, methodSymbol.MethodKind, isField: genericTypeNames.IsDefaultOrEmpty)
					.Append('.')
					.AppendSetupParametersMethodName(parameters)
					.Append('(')
					.AppendParameterNames(parameters, suffix: MockGeneratorConst.Suffixes.ValueSetup)
					.AppendLine(");");
			}
			else
			{
				@this
					.Indent(indent)
					.AppendVariableName(memberSymbol.MemberName, methodSymbol.MethodKind, isField: genericTypeNames.IsDefaultOrEmpty)
					.AppendLine(".Reset();");
			}

			return @this
				.Indent(indent)
				.Append("return ")
				.AppendVariableName(memberSymbol.MemberName, methodSymbol.MethodKind, isField: genericTypeNames.IsDefaultOrEmpty)
				.AppendLine(";")
				.Indent(--indent).Append('}');
		}

		public StringBuilder AppendSetupParametersMethodName(ImmutableArray<ParameterSplit.Item> parameters)
		{
			@this.Append("SetupParameter");

			if (parameters.Length > 1)
				@this.Append('s');

			return @this;
		}

		public void AppendVerifyMethods(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol, MockedMemberSymbol memberSymbol, int indent)
		{
			var areGenericTypesEmpty = !methodSymbol.TryGetGenericTypeCount(mockedTypeSymbol, out _);

			// Verify times
			@this
				.Indent(indent).AppendVerifyTimesMethodDeclaration(methodSymbol).AppendLine()
				.Indent(indent++).AppendLine("{");

			@this
				.AppendAnyTypeVerification(methodSymbol, mockedTypeSymbol, memberSymbol, verifyArgument: "times", isReturn: false, indent)
				.Indent(indent)
				.AppendInvocationDeclaration(methodSymbol, mockedTypeSymbol, memberSymbol, indent)
				.AppendLine();

			@this
				.Indent(indent)
				.AppendAppendInvocationVariableName(memberSymbol.MemberName, methodSymbol.MethodKind, isField: areGenericTypesEmpty)
				.Append(".Verify(")
				.AppendParameterNames(methodSymbol.Parameters, suffix: MockGeneratorConst.Suffixes.ValueSetup, appendComma: true)
				.Append("times, _invocationProviders);").AppendLine();

			@this
				.Indent(--indent)
				.AppendLine("}")
				.AppendLine();

			// Verify index
			@this
				.Indent(indent)
				.Append("public long ")
				.AppendVerifyMethodName(methodSymbol)
				.Append('(')
				.AppendItParameters(methodSymbol.Parameters, appendComma: true)
				.Append("long index)")
				.AppendGenericTypeConstraints(methodSymbol.TypeArguments)
				.AppendLine()
				.Indent(indent++).AppendLine("{");

			@this
				.AppendAnyTypeVerification(methodSymbol, mockedTypeSymbol, memberSymbol, verifyArgument: "index", isReturn: true, indent)
				.Indent(indent)
				.AppendInvocationDeclaration(methodSymbol, mockedTypeSymbol, memberSymbol, indent)
				.AppendLine();

			@this
				.Indent(indent)
				.Append("return ")
				.AppendAppendInvocationVariableName(memberSymbol.MemberName, methodSymbol.MethodKind, isField: areGenericTypesEmpty)
				.Append(".Verify(")
				.AppendParameterNames(methodSymbol.Parameters, suffix: MockGeneratorConst.Suffixes.ValueSetup, appendComma: true)
				.Append("index, _invocationProviders);").AppendLine();

			@this
				.Indent(--indent)
				.Append('}');
		}

		public void AppendSetupVerifyExtensionMethods(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol, string castName, Accessibility accessibility, int indent, bool prependNewLines = false)
		{
			if (prependNewLines)
			{
				@this
					.AppendLine()
					.AppendLine();
			}

			methodSymbol.TryGetGenericTypes(mockedTypeSymbol, out var genericTypes);
			@this.AppendSetupExtensionMethods(methodSymbol, genericTypes, castName, accessibility, useDefaults: true, indent);
			@this.AppendLine().AppendLine();
			@this.AppendVerifyExtensionMethods(methodSymbol, genericTypes, castName, accessibility, indent);
		}

		private void AppendSetupExtensionMethods(IMethodSymbol methodSymbol, ImmutableArray<ITypeSymbol> genericTypes, string castName, Accessibility accessibility, bool useDefaults, int indent)
		{
			@this
				.Indent(indent)
				.AppendSetupMethodDeclaration(methodSymbol, useDefaults, returnType: SetupMethodReturnType.Interface, genericTypes, accessibility)
				.AppendLine(" =>");

			@this
				.Indent(indent + 1)
				.AppendCastCall(castName)
				.AppendSetupMethodName(methodSymbol)
				.Append('(')
				.AppendParameterNames(methodSymbol.Parameters)
				.Append(");");
		}

		public void AppendVerifyExtensionMethods(IMethodSymbol methodSymbol, ImmutableArray<ITypeSymbol> genericTypes, string castName, Accessibility accessibility, int indent, bool prependNewLines = false)
		{
			if (prependNewLines)
			{
				@this
					.AppendLine()
					.AppendLine();
			}

			// Verify times (object)
			@this
				.Indent(indent)
				.AppendVerifyTimesMethodDeclaration(methodSymbol, genericTypes, accessibility: accessibility)
				.AppendLine(" =>");

			@this
				.Indent(indent + 1)
				.AppendCastCall(castName)
				.AppendVerifyMethodName(methodSymbol)
				.Append('(')
				.AppendParameterNames(methodSymbol.Parameters, appendComma: true)
				.AppendLine("times);")
				.AppendLine();

			// Verify times (func)
			@this
				.Indent(indent)
				.AppendVerifyTimesMethodDeclaration(methodSymbol, genericTypes, timesType: "System.Func<Times>", accessibility)
				.AppendLine(" =>");

			@this
				.Indent(indent + 1)
				.AppendCastCall(castName)
				.AppendVerifyMethodName(methodSymbol)
				.Append('(')
				.AppendParameterNames(methodSymbol.Parameters, appendComma: true)
				.Append("times());");
		}

		public void AppendVerifySequenceExtensionMethods(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol, string castName, Accessibility accessibility, int indent, bool prependNewLines = false)
		{
			if (prependNewLines)
			{
				@this
					.AppendLine()
					.AppendLine();
			}

			methodSymbol.TryGetGenericTypes(mockedTypeSymbol, out var genericTypes);

			@this
				.Indent(indent)
				.AppendDeclaredAccessibility(accessibility)
				.Append(" void ")
				.AppendVerifyMethodName(methodSymbol, appendVerifyPrefix: false, typeArguments: genericTypes)
				.Append('(')
				.AppendItParameters(methodSymbol.Parameters)
				.Append(')')
				.AppendGenericTypeConstraints(genericTypes)
				.AppendLine();

			@this
				.Indent(indent++)
				.AppendLine("{");

			@this
				.Indent(indent)
				.Append("var nextIndex = ")
				.AppendCastCall(castName, thisParameterName: "@this.Mock")
				.AppendVerifyMethodName(methodSymbol)
				.Append('(')
				.AppendParameterNames(methodSymbol.Parameters, appendComma: true)
				.AppendLine("@this.VerifyIndex);");

			@this
				.Indent(indent).AppendLine("@this.VerifyIndex.Set(nextIndex);")
				.Indent(--indent).Append('}');
		}

		private StringBuilder AppendSetupMethodDeclaration(IMethodSymbol methodSymbol, bool useDefaults, SetupMethodReturnType returnType, ImmutableArray<ITypeSymbol>? typeArguments = null, Accessibility accessibility = Accessibility.Public)
		{
			return @this
				.AppendDeclaredAccessibility(accessibility)
				.Append(' ')
				.AppendSetupMethodReturnType(methodSymbol, returnType)
				.Append(' ')
				.AppendSetupMethodName(methodSymbol, typeArguments)
				.Append('(')
				.AppendItParameters(methodSymbol.Parameters, useDefaults: useDefaults)
				.Append(')')
				.AppendGenericTypeConstraints(typeArguments ?? methodSymbol.TypeArguments);
		}

		private StringBuilder AppendSetupMethodReturnType(IMethodSymbol methodSymbol, SetupMethodReturnType returnType)
		{
			return returnType switch
			{
				SetupMethodReturnType.Class => @this.AppendSetupType(methodSymbol),
				SetupMethodReturnType.Interface => @this.AppendSetupInterface(methodSymbol),
				_ => @this,
			};
		}

		private StringBuilder AppendSetupInterface(IMethodSymbol methodSymbol)
		{
			const string interfaceName = "ISetup";
			var returnType = methodSymbol.TryGetReturnType();

			return methodSymbol.Parameters.Length switch
			{
				0 => @this.AppendInterface(interfaceName, returnType),
				1 => @this.AppendInterface(interfaceName, methodSymbol.Parameters[0], returnType),
				_ => @this.AppendInterface(interfaceName, methodSymbol, returnType, useOverriddenGenericNames: false),
			};
		}

		private StringBuilder AppendSetupMethodName(IMethodSymbol methodSymbol, ImmutableArray<ITypeSymbol>? typeArguments = null)
		{
			return @this
				.Append("Setup")
				.AppendMethodName(methodSymbol)
				.AppendGenericTypes(typeArguments ?? methodSymbol.TypeArguments);
		}

		private StringBuilder AppendVerifyTimesMethodDeclaration(IMethodSymbol methodSymbol, ImmutableArray<ITypeSymbol>? typeArguments = null, string timesType = "in Times", Accessibility accessibility = Accessibility.Public)
		{
			return @this
				.AppendDeclaredAccessibility(accessibility)
				.Append(" void ")
				.AppendVerifyMethodName(methodSymbol, typeArguments: typeArguments)
				.Append('(')
				.AppendItParameters(methodSymbol.Parameters, appendComma: true)
				.Append(timesType)
				.Append(" times)")
				.AppendGenericTypeConstraints(typeArguments ?? methodSymbol.TypeArguments);
		}

		private StringBuilder AppendVerifyMethodName(IMethodSymbol methodSymbol, bool appendVerifyPrefix = DefaultAppendVerifyPrefix, ImmutableArray<ITypeSymbol>? typeArguments = null)
		{
			if (appendVerifyPrefix)
				@this.Append("Verify");

			return @this
				.AppendMethodName(methodSymbol)
				.AppendGenericTypes(typeArguments ?? methodSymbol.TypeArguments);
		}

		private StringBuilder AppendVariableName(string? name, MethodKind? methodKind, bool isField)
		{
			return isField
				? @this.AppendFieldName(name, methodKind)
				: @this.AppendParameterName(name, methodKind);
		}

		private StringBuilder AppendAppendInvocationVariableName(string? name, MethodKind? methodKind, bool isField)
		{
			return isField
				? @this.AppendInvocationFieldName(name, methodKind)
				: @this.AppendParameterName(name, methodKind, suffix: MockGeneratorConst.Suffixes.Invocation);
		}

		private StringBuilder AppendSetupType(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol)
		{
			return methodSymbol.TryGetGenericTypeCount(mockedTypeSymbol, out var genericTypeCount)
				? @this.AppendGenericSetupType(methodSymbol, genericTypeCount)
				: @this.AppendSetupType(methodSymbol);
		}

		public StringBuilder AppendSetupType(IMethodSymbol methodSymbol)
		{
			var returnType = methodSymbol.TryGetReturnType();
			if (returnType is null)
			{
				return methodSymbol.Parameters.Length switch
				{
					0 => @this.Append("Setup"),
					1 => @this.AppendSetupWithParameter(methodSymbol.Parameters[0]).Append('>'),
					_ => @this.AppendSetupClassName(methodSymbol.Parameters, returnTypeSymbol: null),
				};
			}

			return methodSymbol.Parameters.Length switch
			{
				0 => @this
					.Append("Setup<")
					.AppendType(returnType)
					.Append('>'),

				1 => @this
					.AppendSetupWithParameter(methodSymbol.Parameters[0])
					.Append(", ")
					.AppendType(returnType)
					.Append('>'),

				_ => @this.AppendSetupClassName(methodSymbol.Parameters, returnType),
			};
		}

		private StringBuilder AppendGenericSetupType(IMethodSymbol methodSymbol, int genericTypeCount)
		{
			@this
				.Append("System.Collections.Concurrent.ConcurrentDictionary<")
				.AppendTypesType(genericTypeCount)
				.Append(", ");

			var returnType = methodSymbol.TryGetReturnType();
			var setupType = returnType is null && methodSymbol.Parameters.IsDefaultOrEmpty ? "Setup" : "object";
			return @this.Append(setupType).Append('>');
		}

		private StringBuilder AppendSetupWithParameter(IParameterSymbol parameterSymbol)
		{
			return @this
				.Append("SetupWith")
				.AppendRefKindPrefix(parameterSymbol.RefKind)
				.Append("Parameter<")
				.AppendType(parameterSymbol.Type);
		}

		private StringBuilder AppendInvocationType(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol)
		{
			return methodSymbol.TryGetGenericTypeCount(mockedTypeSymbol, out var genericTypeCount)
				? @this.AppendGenericInvocationType(genericTypeCount)
				: @this.AppendInvocationType(methodSymbol);
		}

		private StringBuilder AppendInvocationType(IMethodSymbol methodSymbol)
		{
			return methodSymbol.Parameters.Length switch
			{
				0 => @this.Append("Invocation"),
				1 => @this.Append("Invocation<").AppendType(methodSymbol.Parameters[0].Type).Append('>'),
				_ => @this.AppendInvocationClassName(methodSymbol.Parameters),
			};
		}

		private StringBuilder AppendGenericInvocationType(int genericTypeCount)
		{
			@this.Append("InvocationDictionary");

			if (genericTypeCount <= 1)
				return @this;

			return @this
				.Append('<')
				.AppendTypesType(genericTypeCount)
				.Append('>');
		}

		private StringBuilder AppendTypesType(int typesCount)
		{
			const string typeString = "System.Type";

			if (typesCount == 1)
				return @this.Append(typeString);

			@this.Append('(');
			for (var i = 0; i < typesCount; i++)
			{
				if (i > 0)
					@this.Append(", ");

				@this.Append(typeString);
			}

			return @this.Append(')');
		}

		public StringBuilder AppendTypesDeclaration(ImmutableArray<ITypeSymbol> types)
		{
			if (types.Length == 1)
				return @this.Append("typeof(").Append(types[0]).Append(')');

			@this.Append('(');
			for (var i = 0; i < types.Length; i++)
			{
				if (i > 0)
					@this.Append(", ");

				@this
					.Append("typeof(")
					.Append(types[i].Name)
					.Append(')');
			}

			return @this.Append(')');
		}

		private StringBuilder AppendMethodName(IMethodSymbol method)
		{
			var methodName = method.AssociatedSymbol?.GetSymbolName() ?? method.Name;

			return @this
				.AppendMethodKind(method.MethodKind)
				.AppendPropertyName(methodName);
		}

		private StringBuilder AppendItParameters(ImmutableArray<IParameterSymbol> parameters, bool appendComma = false, ImmutableDictionary<IParameterSymbol, string>? parameterTypeOverride = null, bool useDefaults = false)
		{
			for (var i = 0; i < parameters.Length; i++)
			{
				var typeOverride = parameterTypeOverride?.GetValueOrDefault(parameters[i]);

				if (!appendComma && i > 0)
					@this.Append(", ");

				@this
					.Append("in It")
					.AppendRefKindPrefix(parameters[i].RefKind)
					.Append('<')
					.AppendType(parameters[i].Type, typeOverride)
					.Append("> ")
					.AppendParameterName(parameters[i].Name);

				if (useDefaults)
					@this.Append(" = default");

				if (appendComma)
					@this.Append(", ");
			}

			return @this;
		}

		public StringBuilder AppendItSetupParameters(ImmutableArray<IParameterSymbol> parameters, bool appendComma = false, bool isNullable = false, ImmutableDictionary<IParameterSymbol, StringTemplate>? parameterTypeOverride = null, Func<StringBuilder, IParameterSymbol, int, StringBuilder>? appendParameterName = null)
		{
			return @this.AppendItSetupParameters(parameters, static x => x, appendComma, isNullable, parameterTypeOverride, appendParameterName);
		}

		public StringBuilder AppendItSetupParameters(ImmutableArray<ParameterSplit.Item> parameters, bool appendComma = false, bool isNullable = false, ImmutableDictionary<IParameterSymbol, StringTemplate>? parameterTypeOverride = null, Func<StringBuilder, ParameterSplit.Item, int, StringBuilder>? appendParameterName = null)
		{
			return @this.AppendItSetupParameters(parameters, static x => x.Parameter, appendComma, isNullable, parameterTypeOverride, appendParameterName);
		}

		private StringBuilder AppendItSetupParameters<T>(ImmutableArray<T> parameters, Func<T, IParameterSymbol> convert, bool appendComma, bool isNullable, ImmutableDictionary<IParameterSymbol, StringTemplate>? parameterTypeOverride, Func<StringBuilder, T, int, StringBuilder>? appendParameterName)
		{
			for (var i = 0; i < parameters.Length; i++)
			{
				if (!appendComma && i > 0)
					@this.Append(", ");

				var parameter = convert(parameters[i]);

				var typeOverride = parameterTypeOverride
					?.GetValueOrDefault(parameter)
					.Build();

				@this
					.Append("in ")
					.AppendItSetupType(parameter.Type, isNullable, typeOverride)
					.Append(' ');

				if (appendParameterName is not null)
					appendParameterName(@this, parameters[i], i);
				else
					@this.AppendParameterName(parameter.Name);

				if (appendComma)
					@this.Append(", ");
			}

			return @this;
		}

		public StringBuilder AppendInvocationDeclaration(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol, MockedMemberSymbol memberSymbol, int indent)
		{
			return @this.AppendInvocationDeclaration(methodSymbol, mockedTypeSymbol, memberSymbol, fieldPrefix: null, indent, out _);
		}

		public StringBuilder AppendInvocationDeclaration(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol, MockedMemberSymbol memberSymbol, string? fieldPrefix, int indent, out ImmutableArray<ITypeSymbol> genericTypes)
		{
			@this
				.AppendIfNotNullOrEmpty(fieldPrefix)
				.AppendInvocationFieldName(memberSymbol.MemberName, methodSymbol.MethodKind)
				.Append(" ??= new ")
				.AppendInvocationType(methodSymbol, mockedTypeSymbol);

			if (methodSymbol.TryGetGenericTypes(mockedTypeSymbol, out genericTypes))
			{
				@this.AppendLine("();");

				@this
					.Indent(indent)
					.Append("var ")
					.AppendParameterName(memberSymbol.MemberName, methodSymbol.MethodKind, suffix: MockGeneratorConst.Suffixes.Invocation)
					.Append(" = (")
					.AppendInvocationType(methodSymbol)
					.Append(')')
					.AppendIfNotNullOrEmpty(fieldPrefix)
					.AppendInvocationFieldName(memberSymbol.MemberName, methodSymbol.MethodKind)
					.Append(".GetOrAdd(")
					.AppendTypesDeclaration(genericTypes)
					.Append(", static key => new ")
					.AppendInvocationType(methodSymbol);
			}

			@this
				.Append('(')
				.AppendInvocationName(methodSymbol, mockedTypeSymbol, memberSymbol, genericTypes)
				.TryAppendParameterPrefixes(methodSymbol);

			// For GetOrAdd
			if (!genericTypes.IsDefaultOrEmpty)
				@this.Append(')');

			return @this.Append(");");
		}

		/// <summary>
		/// Verifies invocations across all generic type arguments if any of them contains <c>Mock.AnyType</c>
		/// </summary>
		private StringBuilder AppendAnyTypeVerification(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol, MockedMemberSymbol memberSymbol, string verifyArgument, bool isReturn, int indent)
		{
			if (!methodSymbol.TryGetGenericTypes(mockedTypeSymbol, out var genericTypes))
				return @this;

			@this
				.Indent(indent).Append("if (Mock.AnyType.IsIn(").AppendTypesDeclaration(genericTypes).AppendLine("))")
				.Indent(indent++).AppendLine("{");

			@this
				.Indent(indent)
				.AppendInvocationFieldName(memberSymbol.MemberName, methodSymbol.MethodKind)
				.Append(" ??= new ")
				.AppendInvocationType(methodSymbol, mockedTypeSymbol)
				.AppendLine("();");

			@this
				.Indent(indent)
				.AppendIf(isReturn, "return ")
				.AppendInvocationFieldName(memberSymbol.MemberName, methodSymbol.MethodKind)
				.Append(".VerifyAnyType(")
				.AppendTypesDeclaration(genericTypes)
				.Append(", static key => ")
				.AppendInvocationName(methodSymbol, mockedTypeSymbol, memberSymbol, genericTypes)
				.Append(", [")
				.AppendParameterNames(methodSymbol.Parameters, suffix: MockGeneratorConst.Suffixes.ValueSetup + ".ToAnyTypeMatcher()")
				.Append("], ")
				.Append(verifyArgument)
				.AppendLine(", _invocationProviders);");

			if (!isReturn)
				@this.Indent(indent).AppendLine("return;");

			return @this
				.Indent(--indent).AppendLine("}")
				.AppendLine();
		}

		private StringBuilder AppendInvocationName(IMethodSymbol methodSymbol, MockedTypeSymbol mockedTypeSymbol, MockedMemberSymbol memberSymbol, ImmutableArray<ITypeSymbol> genericTypes)
		{
			var isStringInterpolated = !genericTypes.IsDefaultOrEmpty || (mockedTypeSymbol.TypeSymbol as INamedTypeSymbol)?.TypeArguments.Length > 0;
			if (isStringInterpolated)
				@this.Append('$');

			@this
				.Append('"')
				.Append(mockedTypeSymbol.TypeSymbol.Name)
				.AppendGenericTypes(mockedTypeSymbol.TypeSymbol, appendTypeOfName: true)
				.Append('.')
				.AppendInvocationDeclarationMethodName(memberSymbol.Symbol, out var parameterPlaceholderIndex)
				.AppendInvocationMethodGenericParameters(methodSymbol, genericTypes);

			switch (methodSymbol.MethodKind)
			{
				case MethodKind.PropertyGet:
					@this.Append(".get");
					break;
				case MethodKind.PropertySet:
					@this.Append(".set = ").AppendStringFormat(index: parameterPlaceholderIndex, isStringInterpolated);
					break;
				case MethodKind.EventAdd:
					@this.Append(".add += ").AppendStringFormat(index: 0, isStringInterpolated);
					break;
				case MethodKind.EventRemove:
					@this.Append(".remove -= ").AppendStringFormat(index: 0, isStringInterpolated);
					break;
				default:
					@this.AppendParameterPlaceholders(methodSymbol, isStringInterpolated);
					break;
			}

			return @this.Append('"');
		}

		private StringBuilder AppendInvocationDeclarationMethodName(ISymbol symbol, out int parameterPlaceholderIndex)
		{
			if (symbol.TryGetIndexerProperty(out var indexerPropertySymbol))
			{
				@this.Append("This[");

				for (parameterPlaceholderIndex = 0; parameterPlaceholderIndex < indexerPropertySymbol.Parameters.Length; parameterPlaceholderIndex++)
				{
					if (parameterPlaceholderIndex > 0)
						@this.Append(", ");

					@this
						.Append('{')
						.Append(parameterPlaceholderIndex)
						.Append('}');
				}

				return @this.Append(']');
			}

			parameterPlaceholderIndex = 0;
			return @this.AppendPropertyName(symbol.Name);
		}

		private void AppendInvocationMethodGenericParameters(IMethodSymbol methodSymbol, ImmutableArray<ITypeSymbol> methodOnlyGenericTypes)
		{
			if (methodSymbol.TypeArguments.IsDefaultOrEmpty)
				return;

			if (methodOnlyGenericTypes.Length == 1)
			{
				@this.Append("<{key.Name}>");
				return;
			}

			@this.Append('<');

			for (int i = 0, itemCounter = 1; i < methodSymbol.TypeArguments.Length; i++)
			{
				if (i > 0)
					@this.Append(", ");

				var typeArgument = methodSymbol.TypeArguments[i];
				if (methodOnlyGenericTypes.Contains(typeArgument))
					@this.Append("{key.Item").Append(itemCounter++).Append(".Name}");
				else
					@this.AppendTypeofName(typeArgument, appendStringInterpolation: true);
			}

			@this.Append('>');
		}

		public StringBuilder AppendInvocationInterface(IMethodSymbol methodSymbol)
		{
			const string interfaceName = "IInvocation";

			return methodSymbol.Parameters.Length switch
			{
				0 => @this.Append(interfaceName),
				1 => @this.Append(interfaceName).AppendGenericTypes([methodSymbol.Parameters[0].Type]),
				_ => @this.Append(interfaceName).Append('<').AppendParameterTuple(methodSymbol.Parameters).Append('>'),
			};
		}

		public StringBuilder AppendInvocationGetMethodName(IMethodSymbol methodSymbol)
		{
			var name = !methodSymbol.Parameters.IsDefaultOrEmpty
				? "GetInvocationsWithArguments"
				: "GetInvocations";

			return @this.Append(name);
		}

		private void AppendParameterPlaceholders(IMethodSymbol methodSymbol, bool isStringInterpolated)
		{
			@this.Append('(');

			for (var i = 0; i < methodSymbol.Parameters.Length; i++)
			{
				if (i > 0)
					@this.Append(", ");

				@this.AppendStringFormat(i, isStringInterpolated);
			}

			@this.Append(')');
		}

		private void AppendStringFormat(int index, bool isStringInterpolated)
		{
			if (isStringInterpolated)
				@this.Append("{{");
			else
				@this.Append('{');

			@this.Append(index);

			if (isStringInterpolated)
				@this.Append("}}");
			else
				@this.Append('}');
		}

		private void TryAppendParameterPrefixes(IMethodSymbol methodSymbol)
		{
			if (methodSymbol.Parameters.Length == 0)
				return;

			var customPrefixName = methodSymbol.Parameters.Length >= 2;
			for (var i = 0; i < methodSymbol.Parameters.Length; i++)
			{
				var refKindString = methodSymbol.Parameters[i].RefKind.GetString(pascalCase: false);
				if (string.IsNullOrEmpty(refKindString))
					continue;

				@this.Append(", ");

				if (customPrefixName)
					@this.AppendParameterPrefixVariableName(i);
				else
					@this.Append(MockGeneratorConst.Suffixes.Prefix);

				@this
					.Append(": \"")
					.Append(refKindString)
					.Append('"');
			}
		}

		public StringBuilder AppendParameterPrefixFieldName(int index)
		{
			return @this
				.AppendParameterFieldName(index)
				.AppendPropertyName(MockGeneratorConst.Suffixes.Prefix);
		}

		public StringBuilder AppendParameterFieldName(int index)
		{
			return @this
				.AppendFieldName(MockGeneratorConst.Variables.Parameter)
				.Append(index + 1);
		}

		public StringBuilder AppendParameterPrefixVariableName(int index)
		{
			return @this
				.AppendParameterVariableName(index)
				.AppendPropertyName(MockGeneratorConst.Suffixes.Prefix);
		}

		public StringBuilder AppendParameterVariableName(ParameterSplit.Item parameter, int index)
		{
			return @this
				.AppendParameterName(MockGeneratorConst.Variables.Parameter)
				.Append(parameter.Index + 1);
		}

		public StringBuilder AppendParameterVariableName(IParameterSymbol parameterSymbol, int index)
		{
			return @this.AppendParameterVariableName(index);
		}

		public StringBuilder AppendParameterVariableName(int index)
		{
			return @this
				.AppendParameterName(MockGeneratorConst.Variables.Parameter)
				.Append(index + 1);
		}

		public StringBuilder AppendParameterPropertyName(int index)
		{
			return @this
				.AppendPropertyName(MockGeneratorConst.Variables.Parameter)
				.Append(index + 1);
		}
	}

	private enum SetupMethodReturnType
	{
		Class,
		Interface,
	}
}
