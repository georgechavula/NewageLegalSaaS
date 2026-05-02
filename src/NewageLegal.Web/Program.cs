using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NewageLegal.Core.Models.Identity;
using NewageLegal.Data.TenantDb;
using NewageLegal.Services;
using NewageLegal.Web.Middleware;
using NewageLegal.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ── MVC ──────────────────────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();

// ── PDF ──────────────────────────────────────────────────────────────────────
builder.Services.AddScoped<IInvoicePdfService, InvoicePdfService>();

// ── Multi-tenancy ────────────────────────────────────────────────────────────
builder.Services.AddNewageMultiTenancy(builder.Configuration);

// ── Identity (uses TenantDbContext — contexts built per-request) ─────────────
// Note: Identity needs a DbContext registered. For Batch 2 we register
// TenantDbContext with a placeholder connection string. At runtime, Identity
// resolves it fresh per-request and the tenant factory supplies the real one.
builder.Services.AddDbContext<TenantDbContext>((sp, opts) =>
{
    var tenantContext = sp.GetService<NewageLegal.Core.Abstractions.ITenantContext>();
    if (tenantContext != null && tenantContext.IsResolved)
    {
        opts.UseSqlServer(tenantContext.ConnectionString);
    }
    else
    {
        // Placeholder for platform routes. Never actually used for queries
        // because controllers that need it are gated by ITenantContext.IsResolved.
        opts.UseSqlServer(builder.Configuration.GetConnectionString("MasterConnection")!);
    }
});

builder.Services
    .AddIdentity<ApplicationUser, ApplicationRole>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredLength = 8;

        options.User.RequireUniqueEmail = true;

        options.SignIn.RequireConfirmedEmail = false;
    })
    .AddEntityFrameworkStores<TenantDbContext>()
    .AddDefaultTokenProviders();

// ── Cookie config ────────────────────────────────────────────────────────────
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);

    options.Cookie.Name = ".NewageLegal.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});


var app = builder.Build();

// ── Pipeline ─────────────────────────────────────────────────────────────────
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseTenantResolution();
app.UseAuthentication();
app.UseAuthorization();
app.UseForcePasswordChange();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();