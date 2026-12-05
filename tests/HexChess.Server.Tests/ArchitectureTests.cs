using HexChess.Contracts;
using HexChess.Domain;
using HexChess.Engine;
using NetArchTest.Rules;

namespace HexChess.Server.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void Domain_has_zero_dependencies_on_engine_contracts_app_server_or_web_frameworks()
    {
        TestResult result = Types.InAssembly(typeof(Hex).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "HexChess.Engine",
                "HexChess.Contracts",
                "HexChess.App",
                "HexChess.Server",
                "Microsoft.AspNetCore",
                "System.Text.Json")
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailures(result));
    }

    [Fact]
    public void Engine_depends_only_on_domain_and_not_app_server_or_contracts()
    {
        TestResult result = Types.InAssembly(typeof(HexSearchEngine).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "HexChess.Contracts",
                "HexChess.App",
                "HexChess.Server",
                "Microsoft.AspNetCore")
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailures(result));
    }

    [Fact]
    public void Contracts_has_zero_dependencies_on_domain_engine_app_or_server()
    {
        TestResult result = Types.InAssembly(typeof(RoomSnapshot).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "HexChess.Domain",
                "HexChess.Engine",
                "HexChess.App",
                "HexChess.Server")
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailures(result));
    }

    [Fact]
    public void Server_does_not_depend_on_wasm_search_engine()
    {
        TestResult result = Types.InAssembly(typeof(Program).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("HexChess.Engine")
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailures(result));
    }

    [Fact]
    public void App_confines_js_interop_strictly_to_infrastructure_namespace()
    {
        TestResult result = Types.InAssembly(typeof(App.App).Assembly)
            .That()
            .DoNotResideInNamespace("HexChess.App.Infrastructure")
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.JSInterop")
            .GetResult();

        Assert.True(result.IsSuccessful, FormatFailures(result));
    }

    private static string FormatFailures(TestResult result) =>
        string.Join(", ", result.FailingTypes?.Select(t => t.FullName) ?? []);
}
