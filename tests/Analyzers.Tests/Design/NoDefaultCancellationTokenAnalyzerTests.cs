using Analyzers.Design;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Analyzers.Tests.Design;

public class NoDefaultCancellationTokenAnalyzerTests
{
    // {|APP0001:…|} marks where the diagnostic is expected; any other diagnostic fails the test.
    [Theory]
    [InlineData("void M(CancellationToken cancellationToken {|APP0001:= default|}) { }")]
    [InlineData("void M(CancellationToken cancellationToken {|APP0001:= new()|}) { }")]
    [InlineData("void M(CancellationToken? cancellationToken {|APP0001:= null|}) { }")]
    [InlineData("void M() { void Local(CancellationToken cancellationToken {|APP0001:= default|}) { } }")]
    [InlineData("void M() { var f = (CancellationToken cancellationToken {|APP0001:= default|}) => { }; }")]
    public Task ReportsDefaultValue(string member) =>
        VerifyAsync($"class C {{ {member} }}");

    [Fact]
    public Task ReportsPrimaryConstructorDefault() =>
        VerifyAsync("class C(CancellationToken cancellationToken {|APP0001:= default|}) { }");

    [Theory]
    [InlineData("void M(CancellationToken cancellationToken) { }")]
    [InlineData("void M(int count = 0) { }")]
    [InlineData("void M(object? token = null) { }")]
    public Task IgnoresOtherParameters(string member) =>
        VerifyAsync($"class C {{ {member} }}");

    private static async Task VerifyAsync(string source)
    {
        var test = new CSharpAnalyzerTest<NoDefaultCancellationTokenAnalyzer, DefaultVerifier>
        {
            TestCode = "using System.Threading;\n" + source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
        };
        await test.RunAsync(TestContext.Current.CancellationToken);
    }
}
