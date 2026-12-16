using KB.Master.Core.Devices;
using KB.Master.Core.Events;
using KB.Master.Core.Configuration;
using KB.Master.Server;
using KB.Master.Server.Controllers;
using KB.Master.Server.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KB.Master.Tests.Runtime;

public sealed class KbMasterRuntimeRegistrationTests
{
    [Fact]
    public void AddKbMasterRuntime_Should_Register_Core_Services()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "KB-MASTER-TEST-" + Guid.NewGuid().ToString("N"));

        try
        {
            var services = new ServiceCollection();
            services.AddKbMasterRuntime(directory);

            using ServiceProvider provider = services.BuildServiceProvider();

            Assert.NotNull(provider.GetRequiredService<IDeviceRegistry>());
            Assert.NotNull(provider.GetRequiredService<IDeviceEventPublisher>());
            Assert.NotNull(provider.GetRequiredService<IDeviceConfigurationStore>());
            Assert.NotNull(provider.GetRequiredService<IControllerConnectionManager>());
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void AddKbMasterRuntime_Should_Keep_Virtual_Machine_Disabled_By_Default()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "KB-MASTER-TEST-" + Guid.NewGuid().ToString("N"));

        try
        {
            var services = new ServiceCollection();
            services.AddKbMasterRuntime(directory);

            Type[] hostedServiceTypes = services
                .Where(descriptor => descriptor.ServiceType == typeof(IHostedService))
                .Select(descriptor => descriptor.ImplementationType)
                .Where(type => type is not null)
                .Cast<Type>()
                .ToArray();

            Assert.Contains(typeof(Worker), hostedServiceTypes);
            Assert.DoesNotContain(typeof(VirtualCncWorker), hostedServiceTypes);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
