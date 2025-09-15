using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DeliveryApi;

namespace kraftvaerk.umbraco.headless.preview.Backend.Composers;

public class Delivery : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        var descriptor = builder.Services.FirstOrDefault(s => s.ServiceType == typeof(IRequestMemberAccessService));
        if (descriptor != null)
        {
            builder.Services.Remove(descriptor);
        }
        builder.Services.AddSingleton<IRequestMemberAccessService, PreviewAccessChecker>();
    }
}
