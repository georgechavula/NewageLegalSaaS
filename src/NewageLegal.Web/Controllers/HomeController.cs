using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NewageLegal.Core.Abstractions;

namespace NewageLegal.Web.Controllers
{
    [AllowAnonymous]
    public class HomeController : Controller
    {
        private readonly ITenantContext _tenant;
        private readonly IConfiguration _config;

        public HomeController(ITenantContext tenant, IConfiguration config)
        {
            _tenant = tenant;
            _config = config;
        }

        public IActionResult Index()
        {
            // If a tenant has been resolved from the subdomain, send to login
            if (_tenant.IsResolved)
            {
                // Already authenticated → go to dashboard
                if (User.Identity?.IsAuthenticated == true)
                    return RedirectToAction("Index", "Dashboard");

                return RedirectToAction("Login", "Account");
            }

            // No subdomain (root domain: newagelegal.local) → marketing page
            return View("Marketing");
        }

        // Marketing landing page also reachable directly
        [HttpGet("/home/marketing")]
        public IActionResult Marketing()
        {
            if (_tenant.IsResolved)
                return RedirectToAction("Index");

            return View("Marketing");
        }
    }
}
