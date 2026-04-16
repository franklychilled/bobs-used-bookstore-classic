using System.IO;
using System.Threading.Tasks;
using Amazon.Rekognition;
using Amazon.S3;
using Amazon.SimpleSystemsManagement;
using Amazon.SimpleSystemsManagement.Model;

using Bookstore.Data;
using Bookstore.Data.FileServices;
using Bookstore.Data.ImageResizeService;
using Bookstore.Data.ImageValidationServices;
using Bookstore.Data.Repositories;
using Bookstore.Domain;
using Bookstore.Domain.Addresses;
using Bookstore.Domain.Books;
using Bookstore.Domain.Carts;
using Bookstore.Domain.Customers;
using Bookstore.Domain.Offers;
using Bookstore.Domain.Orders;
using Bookstore.Domain.ReferenceData;
using Bookstore.Web.Helpers;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using NLog;
using NLog.AWS.Logger;
using NLog.Config;
using NLog.Targets;
using LogLevel = NLog.LogLevel;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Configuration – pull parameters from AWS SSM Parameter Store when running
// in AWS mode (mirrors the legacy ConfigurationSetup.ConfigureConfiguration).
// ---------------------------------------------------------------------------
var rootPath = "/" + Bookstore.Web.Constants.AppName;

if (builder.Configuration["Services:Database"] == "aws")
{
    using var ssmDbClient = new AmazonSimpleSystemsManagementClient();
    var dbRequest = new GetParameterRequest
    {
        Name = $"{rootPath}/Database/ConnectionStrings/BookstoreDatabaseConnection"
    };
    var dbResponse = ssmDbClient.GetParameterAsync(dbRequest).Result;
    builder.Configuration["ConnectionStrings:BookstoreDatabaseConnection"] =
        dbResponse.Parameter.Value;
}

if (builder.Configuration["Services:Authentication"] == "aws")
{
    using var ssmAuthClient = new AmazonSimpleSystemsManagementClient();
    var authRequest = new GetParametersByPathRequest
    {
        Path = $"{rootPath}/Authentication/",
        Recursive = true
    };
    var authResponse = ssmAuthClient.GetParametersByPathAsync(authRequest).Result;
    foreach (var parameter in authResponse.Parameters)
    {
        // e.g. /BobsBookstore/Authentication/Cognito/LocalClientId
        //   -> Authentication:Cognito:LocalClientId
        var key = parameter.Name
            .Replace($"{rootPath}/", string.Empty)
            .Replace('/', ':');
        builder.Configuration[key] = parameter.Value;
    }
}

if (builder.Configuration["Services:FileService"] == "aws")
{
    using var ssmFileClient = new AmazonSimpleSystemsManagementClient();
    var fileRequest = new GetParametersByPathRequest
    {
        Path = $"{rootPath}/Files/",
        Recursive = true
    };
    var fileResponse = ssmFileClient.GetParametersByPathAsync(fileRequest).Result;
    foreach (var parameter in fileResponse.Parameters)
    {
        var key = parameter.Name
            .Replace($"{rootPath}/", string.Empty)
            .Replace('/', ':');
        builder.Configuration[key] = parameter.Value;
    }
}

// ---------------------------------------------------------------------------
// Logging – mirrors the legacy LoggingSetup.ConfigureLogging using NLog.
// ---------------------------------------------------------------------------
var loggingConfig = new LoggingConfiguration();
NLog.Targets.Target loggingTarget;

if (builder.Configuration["Services:LoggingService"] == "aws")
{
    loggingTarget = new AWSTarget { LogGroup = Bookstore.Web.Constants.AppName };
}
else
{
    loggingTarget = new DebuggerTarget();
}

loggingConfig.AddTarget("aws", loggingTarget);
loggingConfig.LoggingRules.Add(new LoggingRule("*", LogLevel.Info, loggingTarget));
LogManager.Configuration = loggingConfig;

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// ---------------------------------------------------------------------------
// MVC / Controllers
// Mirrors FilterConfig.RegisterGlobalFilters – HandleErrorAttribute becomes
// the built-in exception handler; AuthorizeAttribute is added globally here.
// ---------------------------------------------------------------------------
builder.Services.AddControllersWithViews(options =>
{
    // Global authorisation filter – equivalent to filters.Add(new AuthorizeAttribute())
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter());
});

// ---------------------------------------------------------------------------
// Dependency injection
// Mirrors DependencyInjectionSetup.ConfigureDependencyInjection (Autofac/MVC5
// registrations translated to the built-in DI container).
// ---------------------------------------------------------------------------
// Domain services
builder.Services.AddScoped<IBookService, BookService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IReferenceDataService, ReferenceDataService>();
builder.Services.AddScoped<IOfferService, OfferService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<IShoppingCartService, ShoppingCartService>();
builder.Services.AddScoped<IImageResizeService, ImageResizeService>();

// Repositories
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<IAddressRepository, AddressRepository>();
builder.Services.AddScoped<IBookRepository, BookRepository>();
builder.Services.AddScoped<IOfferRepository, OfferRepository>();
builder.Services.AddScoped<IShoppingCartRepository, ShoppingCartRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IReferenceDataRepository, ReferenceDataRepository>();

builder.Services.AddScoped(typeof(IPaginatedList<>), typeof(PaginatedList<>));

// File service
if (builder.Configuration["Services:FileService"] == "aws")
{
    builder.Services.AddSingleton<IAmazonS3, AmazonS3Client>();
    builder.Services.AddScoped<IFileService, S3FileService>();
}
else
{
    // wwwroot/Content is the local file storage root under .NET 8
    var webRootPath = Path.Combine(
        builder.Environment.WebRootPath ?? builder.Environment.ContentRootPath,
        "Content");
    builder.Services.AddSingleton<IFileService>(new LocalFileService(webRootPath));
}

// Image-validation service
if (builder.Configuration["Services:ImageValidationService"] == "aws")
{
    builder.Services.AddSingleton<IAmazonRekognition, AmazonRekognitionClient>();
    builder.Services.AddScoped<IImageValidationService, RekognitionImageValidationService>();
}
else
{
    builder.Services.AddScoped<IImageValidationService, LocalImageValidationService>();
}

// Local auth middleware (only registered when not using Cognito)
if (builder.Configuration["Services:Authentication"] != "aws")
{
    builder.Services.AddScoped<LocalAuthenticationMiddleware>();
}

// ---------------------------------------------------------------------------
// Authentication
// Mirrors AuthenticationConfig.ConfigureAuthentication.
// ---------------------------------------------------------------------------
if (builder.Configuration["Services:Authentication"] == "aws")
{
    builder.Services
        .AddAuthentication(options =>
        {
            options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
        })
        .AddCookie()
        .AddOpenIdConnect(options =>
        {
            options.ClientId = builder.Configuration["Authentication:Cognito:LocalClientId"];
            options.MetadataAddress = builder.Configuration["Authentication:Cognito:MetadataAddress"];
            options.ResponseType = "code";
            options.UsePkce = true;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.SaveTokens = true;
            options.UseTokenLifetime = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                NameClaimType = "cognito:username",
                RoleClaimType = "cognito:groups"
            };
        });
}
else
{
    // Local mode: cookie-only authentication; the LocalAuthenticationMiddleware
    // handles sign-in and populates the ClaimsPrincipal.
    builder.Services
        .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
        .AddCookie(options =>
        {
            options.LoginPath = "/Authentication/Login";
        });
}

// ---------------------------------------------------------------------------
// Build the application
// ---------------------------------------------------------------------------
var app = builder.Build();

// Store configuration in the static accessor retained for backward compatibility
// so any code that references Bookstore.Web.ConfigurationManager.Configuration
// continues to work.
Bookstore.Web.ConfigurationManager.Configuration = app.Configuration;

// ---------------------------------------------------------------------------
// Exception handling
// Mirrors Application_Error NLog logging + app.UseExceptionHandler from old Startup.
// ---------------------------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler(errorApp =>
    {
        errorApp.Run(async context =>
        {
            var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
            if (exceptionFeature?.Error != null)
            {
                // Mirrors Application_Error: logger.Error(ex)
                var nlogger = LogManager.GetCurrentClassLogger();
                nlogger.Error(exceptionFeature.Error);
            }
            context.Response.Redirect("/Home/Error");
            await Task.CompletedTask;
        });
    });
    app.UseHsts();
}

// ---------------------------------------------------------------------------
// Middleware pipeline
// Order mirrors the ASP.NET Core Startup.Configure ordering:
//   HTTPS → Static Files → Routing → Authentication → Authorisation → Endpoints
// ---------------------------------------------------------------------------
app.UseHttpsRedirection();

// Serves static files from wwwroot (replaces BundleConfig / System.Web.Optimization;
// static assets are served directly from wwwroot/Content and wwwroot/Scripts).
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();

// Use the LocalAuthenticationMiddleware when running in local (non-Cognito) mode.
// It is registered in the DI container as a scoped IMiddleware, so UseMiddleware<T>
// will resolve it per-request from the container.
if (app.Configuration["Services:Authentication"] != "aws")
{
    app.UseMiddleware<LocalAuthenticationMiddleware>();
}

app.UseAuthorization();

// ---------------------------------------------------------------------------
// Endpoint routing
// Mirrors RouteConfig.RegisterRoutes + AreaRegistration.RegisterAllAreas.
// Admin area route must be registered before the default catch-all route.
// ---------------------------------------------------------------------------
app.MapControllerRoute(
    name: "Admin_default",
    pattern: "Admin/{controller=Home}/{action=Index}/{id?}",
    defaults: new { area = "Admin" },
    constraints: null,
    dataTokens: new { area = "Admin" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// ---------------------------------------------------------------------------
// Backward-compatibility shim – mirrors the ConfigurationManager inner class
// that the old Startup.cs exposed so existing code keeps compiling.
// ---------------------------------------------------------------------------
namespace Bookstore.Web
{
    public class ConfigurationManager
    {
        public static IConfiguration Configuration { get; set; } = null!;
    }

    public static class Constants
    {
        public const string AppName = "BobsBookstore";
    }
}
