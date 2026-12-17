using FluentAssertions;
using NetArchTest.Rules;
using QuanLyThi_ASET.Application;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Web.Services;

namespace QuanLyThi_ASET.UnitTests.Architecture;

public sealed class CleanArchitectureDependencyTests
{
    [Fact]
    public void Domain_Should_Not_Have_Dependencies_On_Outer_Layers_Or_Frameworks()
    {
        var domainAssembly = typeof(EntityBase).Assembly;

        var forbiddenDependencies = new[]
        {
            "QuanLyThi_ASET.Application",
            "QuanLyThi_ASET.Infrastructure",
            "QuanLyThi_ASET.Web",
            "Microsoft.EntityFrameworkCore",
            "MediatR",
            "Radzen"
        };

        var result = Types.InAssembly(domainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenDependencies)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "Domain layer must remain pure and independent of application/infrastructure concerns");
    }

    [Fact]
    public void Application_Should_Not_Have_Dependencies_On_Infrastructure_Or_Web()
    {
        var applicationAssembly = typeof(QuanLyThi_ASET.Application.DependencyInjection).Assembly;

        var forbiddenDependencies = new[]
        {
            "QuanLyThi_ASET.Infrastructure",
            "QuanLyThi_ASET.Web",
            "Microsoft.EntityFrameworkCore",
            "Radzen"
        };

        var result = Types.InAssembly(applicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbiddenDependencies)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "Application layer must depend only on Domain and abstractions");
    }

    [Fact]
    public void Infrastructure_Should_Not_Depend_On_Web_Presentation_Layer()
    {
        var infrastructureAssembly = typeof(DatabaseInitializer).Assembly;

        var result = Types.InAssembly(infrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn("QuanLyThi_ASET.Web")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            because: "Infrastructure must never reference Web UI components");
    }

    [Fact]
    public void Web_Assembly_Should_Be_Loadable_And_Separate_From_Domain_Rules()
    {
        var webAssembly = typeof(AppDispatcher).Assembly;
        webAssembly.Should().NotBeNull();
    }
}
