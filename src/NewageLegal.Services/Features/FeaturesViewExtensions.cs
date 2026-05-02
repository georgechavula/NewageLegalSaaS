using Microsoft.AspNetCore.Mvc.Rendering;
using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Enums;

namespace NewageLegal.Services.Features;

/// <summary>
/// Razor helper for feature checks in views.
/// Usage:
///   @if (Html.FeatureEnabled(FeatureKey.Invoicing)) { ... }
/// </summary>
public static class FeaturesViewExtensions
{
    public static bool FeatureEnabled(this IHtmlHelper html, FeatureKey feature)
    {
        var resolver = html.ViewContext.HttpContext.RequestServices
            .GetService(typeof(IFeatureResolver)) as IFeatureResolver;
        return resolver?.IsEnabled(feature) ?? false;
    }
}
