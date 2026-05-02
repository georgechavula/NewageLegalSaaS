using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Enums;

namespace NewageLegal.Services.Features;

/// <summary>
/// Attribute that blocks controller access when a feature is not enabled for the current tenant.
/// Usage:
///   [RequireFeature(FeatureKey.Invoicing)]
///   public class InvoicesController : Controller { ... }
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public class RequireFeatureAttribute : Attribute, IAuthorizationFilter
{
    private readonly FeatureKey _feature;

    public RequireFeatureAttribute(FeatureKey feature)
    {
        _feature = feature;
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var resolver = context.HttpContext.RequestServices.GetService(typeof(IFeatureResolver)) as IFeatureResolver;
        if (resolver == null || !resolver.IsEnabled(_feature))
        {
            context.Result = new NotFoundResult();
        }
    }
}
