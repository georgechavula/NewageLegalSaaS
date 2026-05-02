using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NewageLegal.Core.Abstractions;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Web.ViewModels.Account;

namespace NewageLegal.Web.Controllers
{
    [AllowAnonymous]
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITenantContext _tenant;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            ITenantContext tenant,
            ILogger<AccountController> logger)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _tenant = tenant;
            _logger = logger;
        }

        // ─── LOGIN ──────────────────────────────────────────────────────────────

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToLocal(returnUrl);

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var result = await _signInManager.PasswordSignInAsync(
                model.Email,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                _logger.LogInformation("User {Email} signed in to tenant {Subdomain}",
                    model.Email, _tenant.Subdomain);

                var user = await _userManager.FindByEmailAsync(model.Email);
                if (user != null && user.MustChangePassword)
                    return RedirectToAction(nameof(ForceChangePassword));

                return RedirectToLocal(model.ReturnUrl);
            }

            if (result.IsLockedOut)
            {
                _logger.LogWarning("User {Email} is locked out", model.Email);
                ModelState.AddModelError(string.Empty,
                    "Your account has been locked after too many failed attempts. Please try again later.");
                return View(model);
            }

            if (result.IsNotAllowed)
            {
                ModelState.AddModelError(string.Empty,
                    "Your account is not active. Please contact your administrator.");
                return View(model);
            }

            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        // ─── LOGOUT ─────────────────────────────────────────────────────────────

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            _logger.LogInformation("User signed out of tenant {Subdomain}", _tenant.Subdomain);
            return RedirectToAction(nameof(Login));
        }

        // ─── FORCE CHANGE PASSWORD ───────────────────────────────────────────────

        [HttpGet]
        public IActionResult ForceChangePassword()
        {
            return View(new ForceChangePasswordViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForceChangePassword(ForceChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                await _signInManager.SignOutAsync();
                return RedirectToAction(nameof(Login));
            }

            // Remove the existing password and set the new one
            var removeResult = await _userManager.RemovePasswordAsync(user);
            if (!removeResult.Succeeded)
            {
                foreach (var error in removeResult.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }

            var addResult = await _userManager.AddPasswordAsync(user, model.NewPassword);
            if (!addResult.Succeeded)
            {
                foreach (var error in addResult.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }

            // Clear the flag
            user.MustChangePassword = false;
            await _userManager.UpdateAsync(user);

            // Re-sign in so the security stamp is refreshed
            await _signInManager.RefreshSignInAsync(user);

            _logger.LogInformation("User {Email} completed forced password change", user.Email);
            TempData["Success"] = "Your password has been updated successfully.";
            return RedirectToAction("Index", "Dashboard");
        }

        // ─── ACCESS DENIED ───────────────────────────────────────────────────────
        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // ─── HELPERS ─────────────────────────────────────────────────────────────

        private IActionResult RedirectToLocal(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction("Index", "Dashboard");
        }
    }
}
