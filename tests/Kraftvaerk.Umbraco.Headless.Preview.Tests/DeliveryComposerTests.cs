using kraftvaerk.umbraco.headless.preview.Backend.Composers;
using kraftvaerk.umbraco.headless.preview.Backend.Configuration;
using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Umbraco.Cms.Core.DeliveryApi;
using Umbraco.Cms.Core.DependencyInjection;

namespace Kraftvaerk.Umbraco.Headless.Preview.Tests;

public class DeliveryComposerTests
{
    [Fact]
    public void Replaces_the_delivery_api_member_access_service()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IRequestMemberAccessService, NoopRequestMemberAccessService>();

        Compose(services, new Dictionary<string, string?>());

        ServiceDescriptor registration = Assert.Single(services, d => d.ServiceType == typeof(IRequestMemberAccessService));
        Assert.Equal(typeof(PreviewAccessChecker), registration.ImplementationType);
        Assert.Contains(services, d => d.ServiceType == typeof(IPreviewTokenStore) && d.Lifetime == ServiceLifetime.Singleton);
    }

    [Fact]
    public void Keeps_a_custom_token_store_registered_before_the_composer()
    {
        var services = new ServiceCollection();
        var custom = Substitute.For<IPreviewTokenStore>();
        services.AddSingleton(custom);

        Compose(services, new Dictionary<string, string?>());

        Assert.Same(custom, Assert.Single(services, d => d.ServiceType == typeof(IPreviewTokenStore)).ImplementationInstance);
    }

    [Fact]
    public void Binds_the_HeadlessPreview_section()
    {
        var services = new ServiceCollection();

        Compose(services, new Dictionary<string, string?> { ["HeadlessPreview:Url"] = "https://frontend/preview" });

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.Equal("https://frontend/preview", provider.GetRequiredService<IOptions<HeadlessPreviewOptions>>().Value.Url);
    }

    private static void Compose(IServiceCollection services, Dictionary<string, string?> settings)
    {
        var builder = Substitute.For<IUmbracoBuilder>();
        builder.Services.Returns(services);
        builder.Config.Returns(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

        new Delivery().Compose(builder);
    }
}
