using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MyNihongo.Mockurai.Tests.Issues;

/// <summary>
/// Setup and invocation classes are shared between mocks and generated per method signature.
/// They must be internal if any type of the signature is internal, otherwise the compilation fails with inconsistent accessibility.
/// </summary>
public sealed class InternalParameterTypes
{
	[Fact]
	public void GenerateInternalClassesForInternalParameterType()
	{
		const string code =
			"""
			namespace Issues
			{
				internal sealed class OperationResult
				{
				}

				internal interface IImportService
				{
					void MoveToOutput(string uri, OperationResult result);
				}

				[MockuraiGenerate]
				public sealed partial class Tests
				{
					internal partial IMock<IImportService> ImportServiceMock { get; }
				}
			}
			""";

		var generated = Run(code);

		Assert.Contains("internal sealed class SetupStringOperationResult :", GetSource(generated, "SetupStringOperationResult"));
		Assert.Contains("internal sealed class InvocationStringOperationResult :", GetSource(generated, "InvocationStringOperationResult"));
	}

	[Fact]
	public void KeepPublicGenericClassesForInternalReturnType()
	{
		const string code =
			"""
			namespace Issues
			{
				internal sealed class OperationResult
				{
				}

				internal interface IImportService
				{
					OperationResult Import(string uri, int count);
				}

				[MockuraiGenerate]
				public sealed partial class Tests
				{
					internal partial IMock<IImportService> ImportServiceMock { get; }
				}
			}
			""";

		var generated = Run(code);

		// The return type is a generic type parameter of the shared class
		Assert.Contains("public sealed class SetupStringInt32<TReturns> :", GetSource(generated, "SetupStringInt32_TReturns_"));
		Assert.Contains("public sealed class InvocationStringInt32 :", GetSource(generated, "InvocationStringInt32"));
	}

	[Fact]
	public void GenerateInternalClassesForInternalTypeArguments()
	{
		const string code =
			"""
			namespace Issues
			{
				internal sealed class OperationResult
				{
				}

				internal interface IImportService
				{
					void MoveAll(System.Collections.Generic.List<OperationResult> results, int count);

					void MoveArray(OperationResult[] results, int count);
				}

				[MockuraiGenerate]
				public sealed partial class Tests
				{
					internal partial IMock<IImportService> ImportServiceMock { get; }
				}
			}
			""";

		var generated = Run(code);

		Assert.Contains("internal sealed class SetupListOperationResultInt32 :", GetSource(generated, "SetupListOperationResultInt32"));
		Assert.Contains("internal sealed class InvocationListOperationResultInt32 :", GetSource(generated, "InvocationListOperationResultInt32"));
		Assert.Contains("internal sealed class SetupArray1OperationResultInt32 :", GetSource(generated, "SetupArray1OperationResultInt32"));
		Assert.Contains("internal sealed class InvocationArray1OperationResultInt32 :", GetSource(generated, "InvocationArray1OperationResultInt32"));
	}

	[Fact]
	public void GenerateInternalClassesForNestedInternalType()
	{
		const string code =
			"""
			namespace Issues
			{
				public static class Outer
				{
					internal sealed class OperationResult
					{
					}
				}

				internal interface IImportService
				{
					void MoveToOutput(string uri, Outer.OperationResult result);
				}

				[MockuraiGenerate]
				public sealed partial class Tests
				{
					internal partial IMock<IImportService> ImportServiceMock { get; }
				}
			}
			""";

		var generated = Run(code);

		Assert.Contains("internal sealed class SetupStringOperationResult :", GetSource(generated, "SetupStringOperationResult"));
		Assert.Contains("internal sealed class InvocationStringOperationResult :", GetSource(generated, "InvocationStringOperationResult"));
	}

	[Fact]
	public void GenerateInternalClassesForInternalMemberOfPublicInterface()
	{
		const string code =
			"""
			namespace Issues
			{
				internal sealed class OperationResult
				{
				}

				public interface IImportService
				{
					void Import(string uri, int count);

					internal void MoveToOutput(string uri, OperationResult result);
				}

				[MockuraiGenerate]
				public sealed partial class Tests
				{
					internal partial IMock<IImportService> ImportServiceMock { get; }
				}
			}
			""";

		var generated = Run(code);

		Assert.Contains("internal sealed class SetupStringOperationResult :", GetSource(generated, "SetupStringOperationResult"));
		Assert.Contains("public sealed class SetupStringInt32 :", GetSource(generated, "SetupStringInt32"));
	}

	[Fact]
	public void KeepPublicClassesForPublicTypes()
	{
		const string code =
			"""
			namespace Issues
			{
				public sealed class OperationResult
				{
				}

				internal interface IImportService
				{
					void MoveToOutput(string uri, OperationResult result);
				}

				[MockuraiGenerate]
				public sealed partial class Tests
				{
					internal partial IMock<IImportService> ImportServiceMock { get; }
				}
			}
			""";

		var generated = Run(code);

		Assert.Contains("public sealed class SetupStringOperationResult :", GetSource(generated, "SetupStringOperationResult"));
		Assert.Contains("public sealed class InvocationStringOperationResult :", GetSource(generated, "InvocationStringOperationResult"));
	}

	private static string GetSource(Dictionary<string, string> generated, string className)
	{
		Assert.True(generated.TryGetValue(className + ".g.cs", out var source), $"{className} was not generated: {string.Join(", ", generated.Keys.Order())}");
		return source;
	}

	private static Dictionary<string, string> Run(string code)
	{
		var parseOptions = new CSharpParseOptions(LanguageVersion.Preview)
			.WithFeatures([new KeyValuePair<string, string>("InterceptorsNamespaces", "MyNihongo.Mockurai")]);

		var compilation = CSharpCompilation.Create(
			"Issues",
			[CSharpSyntaxTree.ParseText("global using MyNihongo.Mockurai;" + Environment.NewLine + code, parseOptions, path: "/Issues/Code.cs")],
			GetReferences(),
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

	private static IEnumerable<MetadataReference> GetReferences()
	{
		return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
			.Split(Path.PathSeparator)
			.Append(typeof(Mock).Assembly.Location)
			.Distinct()
			.Select(static x => MetadataReference.CreateFromFile(x));
	}
}
