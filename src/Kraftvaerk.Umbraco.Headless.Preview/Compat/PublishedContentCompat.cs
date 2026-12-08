using Umbraco.Cms.Core.Models.PublishedContent;
#if !NET11_0_OR_GREATER
using System.Linq.Expressions;
using System.Reflection;
#endif

namespace kraftvaerk.umbraco.headless.preview.Backend.Compat;

/// <summary>
/// Version-agnostic access to <see cref="IPublishedContent"/> members that moved between Umbraco versions.
/// </summary>
internal static class PublishedContentCompat
{
#if NET11_0_OR_GREATER
    /// <summary>Gets the integer id of the content.</summary>
    public static int GetId(IPublishedContent content) => content.Id;
#else
    // Umbraco-compat: Umbraco 18 moved Id (and Name, SortOrder, ...) from IPublishedContent to
    // IPublishedElement. The net10.0 asset is compiled against Umbraco 17, so a plain `content.Id`
    // binds to IPublishedContent.get_Id and throws MissingMethodException on Umbraco 18. Resolve the
    // property on whichever interface declares it at runtime (once) and call it through a compiled delegate.
    private static readonly Func<IPublishedContent, int> s_getId = CreateIdGetter();

    /// <summary>Gets the integer id of the content.</summary>
    public static int GetId(IPublishedContent content) => s_getId(content);

    private static Func<IPublishedContent, int> CreateIdGetter()
    {
        PropertyInfo idProperty = new[] { typeof(IPublishedContent) }
            .Concat(typeof(IPublishedContent).GetInterfaces())
            .Select(type => type.GetProperty("Id", BindingFlags.Public | BindingFlags.Instance, null, typeof(int), Type.EmptyTypes, null))
            .FirstOrDefault(property => property is not null)
            ?? throw new MissingMemberException(typeof(IPublishedContent).FullName, "Id");

        ParameterExpression content = Expression.Parameter(typeof(IPublishedContent), "content");
        Expression body = Expression.Property(Expression.Convert(content, idProperty.DeclaringType!), idProperty);
        return Expression.Lambda<Func<IPublishedContent, int>>(body, content).Compile();
    }
#endif
}
