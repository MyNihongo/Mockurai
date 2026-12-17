using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MyNihongo.Mockurai.Tests.Issues;

/// <summary>
/// Library (declares types with internal members) -> consumer (mocks them) scenario.
/// Internal members are mocked only if the library makes its internals visible to the consumer.
/// </summary>
public sealed class InternalMembersAcrossAssemblies
{
	private const string InternalsVisibleToAttribute = """[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Consumer")]""";

	private const string LibraryCode =
		"""
		namespace Library
		{
			public interface IInterface
			{
				void Public();

				internal void Method();

				internal int Property { get; set; }

				internal int this[int key] { get; }

				internal event System.EventHandler Changed;

				protected internal string ProtectedInternal(string value);

				internal T Generic<T>(T value) where T : class;
			}

			public interface IDefaultInterface
			{
				void Public();

				internal void InternalDefault() {}
			}

			public abstract class Base
			{
				public abstract void Public();

				internal virtual int Internal(int value) => value;

				protected internal virtual void ProtectedInternal() {}

				private protected virtual void PrivateProtected() {}
			}
		}
		""";

	private const string ConsumerCode =
		"""
		namespace Consumer
		{
			[MockuraiGenerate]
			public sealed partial class Tests
			{
				internal partial IMock<Library.IInterface> InterfaceMock { get; }

				internal partial IMock<Library.IDefaultInterface> DefaultInterfaceMock { get; }

				internal partial IMock<Library.Base> BaseMock { get; }
			}
		}
		""";

	[Fact]
	public void ImplementInternalInterfaceMembersExplicitlyIfInternalsVisible()
	{
		var generated = RunConsumer(InternalsVisibleToAttribute + LibraryCode);
		var interfaceMock = generated["InterfaceMock.g.cs"];

		Assert.Contains("internal sealed class InterfaceMock : IMock<Library.IInterface>", interfaceMock);
		Assert.Contains("public void Public()", interfaceMock);
		Assert.Contains("void Library.IInterface.Method()", interfaceMock);
		Assert.Contains("int Library.IInterface.Property", interfaceMock);
		Assert.Contains("int Library.IInterface.this[int key]", interfaceMock);
		Assert.Contains("event System.EventHandler Library.IInterface.Changed", interfaceMock);
		Assert.Contains("string Library.IInterface.ProtectedInternal(string value)", interfaceMock);
		Assert.Contains("T Library.IInterface.Generic<T>(T value)", interfaceMock);
		Assert.Contains("internal ISetup<System.Action> SetupPublic() =>", interfaceMock);
		Assert.Contains("internal ISetup<System.Action> SetupMethod() =>", interfaceMock);
	}

	[Fact]
	public void MockInternalDefaultInterfaceMembersIfInternalsVisible()
	{
		var generated = RunConsumer(InternalsVisibleToAttribute + LibraryCode);
		var interfaceMock = generated["DefaultInterfaceMock.g.cs"];

		Assert.Contains("void Library.IDefaultInterface.InternalDefault()", interfaceMock);
		Assert.Contains("internal ISetup<System.Action> SetupInternalDefault() =>", interfaceMock);
	}

	[Fact]
	public void OverrideInternalClassMembersIfInternalsVisible()
	{
		var generated = RunConsumer(InternalsVisibleToAttribute + LibraryCode);
		var baseMock = generated["BaseMock.g.cs"];

		Assert.Contains("internal sealed class BaseMock : IMock<Library.Base>", baseMock);
		Assert.Contains("public override void Public()", baseMock);
		Assert.Contains("internal override int Internal(int value)", baseMock);
		Assert.Contains("protected internal override void ProtectedInternal()", baseMock);
		Assert.Contains("private protected override void PrivateProtected()", baseMock);
		Assert.Contains("internal ISetup<System.Action<int>, int, System.Func<int, int>> SetupInternal(in It<int> value = default) =>", baseMock);
	}

	[Fact]
	public void SkipInternalMembersIfInternalsNotVisible()
	{
		var generated = RunConsumer(LibraryCode.Replace(
			"""
					internal void Method();

					internal int Property { get; set; }

					internal int this[int key] { get; }

					internal event System.EventHandler Changed;

					protected internal string ProtectedInternal(string value);

					internal T Generic<T>(T value) where T : class;
			""",
			string.Empty
		));

		var interfaceMock = generated["InterfaceMock.g.cs"];
		Assert.Contains("public sealed class InterfaceMock : IMock<Library.IInterface>", interfaceMock);

		var defaultInterfaceMock = generated["DefaultInterfaceMock.g.cs"];
		Assert.Contains("public sealed class DefaultInterfaceMock : IMock<Library.IDefaultInterface>", defaultInterfaceMock);
		Assert.DoesNotContain("InternalDefault", defaultInterfaceMock);

		var baseMock = generated["BaseMock.g.cs"];
		Assert.Contains("public sealed class BaseMock : IMock<Library.Base>", baseMock);
		Assert.Contains("public override void Public()", baseMock);
		Assert.DoesNotContain("Internal(", baseMock);
		Assert.DoesNotContain("ProtectedInternal", baseMock);
		Assert.DoesNotContain("PrivateProtected", baseMock);
	}

	private static Dictionary<string, string> RunConsumer(string libraryCode)
	{
		var libraryReference = EmitLibrary(libraryCode);

		var parseOptions = new CSharpParseOptions(LanguageVersion.Preview)
			.WithFeatures([new KeyValuePair<string, string>("InterceptorsNamespaces", "MyNihongo.Mockurai")]);

		var compilation = CSharpCompilation.Create(
			"Consumer",
			[CSharpSyntaxTree.ParseText(ConsumerCode, parseOptions, path: "/Consumer/Code.cs")],
			GetReferences().Append(libraryReference),
			new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
		);

		var driver = CSharpGeneratorDriver
			.Create([new SourceGenerator().AsSourceGenerator()], parseOptions: parseOptions)
			.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generatorDiagnostics);

		Assert.Empty(generatorDiagnostics);

		var errors = outputCompilation
			.GetDiagnostics()
			.Where(static x => x.Severity == DiagnosticSeverity.Error)
			.Select(static x => x.ToString())
			.ToArray();

		Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors));

		return driver
			.GetRunResult()
			.GeneratedTrees
			.ToDictionary(static x => Path.GetFileName(x.FilePath), static x => x.GetText().ToString());
	}

	private static MetadataReference EmitLibrary(string code)
	{
		var compilation = CSharpCompilation.Create(
			"Library",
			[CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Preview))],
			GetReferences(),
			new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
		);

		using var stream = new MemoryStream();
		var result = compilation.Emit(stream);

		Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
		return MetadataReference.CreateFromImage(stream.ToArray());
	}

	private static IEnumerable<MetadataReference> GetReferences()
	{
		return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
			.Split(Path.PathSeparator)
			.Append(typeof(Mock).Assembly.Location)
			.Distinct()
			.Select(static x => MetadataReference.CreateFromFile(x));
	}
}
