using Libravoxen.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.UnitTests.Application;

public class DependencyInjectionTests
{
    [Fact]
    public void AddApplication_RegistersWithoutThrowing()
    {
        var services = new ServiceCollection();

        var result = services.AddApplication();

        Assert.Same(services, result);
    }
}