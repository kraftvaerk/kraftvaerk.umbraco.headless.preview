using kraftvaerk.umbraco.headless.preview.Backend.Configuration;
using kraftvaerk.umbraco.headless.preview.Backend.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DeliveryApi;
using Umbraco.Cms.Core.DependencyInjection;

namespace kraftvaerk.umbraco.headless.preview.Backend.Composers;

/// <summary>
/// Registers the headless preview services and swaps Umbraco's Delivery API member access service
/// for <see cref="PreviewAccessChecker"/>.
/// </summary>
public class Delivery : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.AddOptions<HeadlessPreviewOptions>()
            .Bind(builder.Config.GetSection(HeadlessPreviewOptions.SectionName));

        builder.Services.TryAddSingleton<IPreviewTokenStore, MemoryCachePreviewTokenStore>();

        builder.Services.RemoveAll<IRequestMemberAccessService>();
        builder.Services.AddSingleton<IRequestMemberAccessService, PreviewAccessChecker>();
    }
}
