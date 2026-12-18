using System.Text;
using DiTakel.Web.Clients;
using DiTakel.Web.Security;
using Microsoft.AspNetCore.Antiforgery;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 128 * 1024);
var simulationEnabled = builder.Configuration.GetValue<bool>("Simulation:Enabled");
if (simulationEnabled && !builder.Environment.IsDevelopment()) throw new InvalidOperationException("OTP simulation may only be enabled in Development.");
var bffKey = builder.Configuration["Security:BffKey"];
if (string.IsNullOrWhiteSpace(bffKey) || Encoding.UTF8.GetByteCount(bffKey) < 32)
    throw new InvalidOperationException("Configure Security:BffKey using local user-secrets (minimum 32 bytes).");

builder.Services.AddSingleton<SessionTicketVault>();
builder.Services.AddHttpClient<DiTakelApiClient>(client =>
{
    client.BaseAddress = new Uri("https://localhost:7244/api/v1/");
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.Add("X-DiTakel-Bff-Key", bffKey);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddControllersWithViews(options => options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "__Host-DiTakel.Antiforgery"; options.Cookie.SecurePolicy = Microsoft.AspNetCore.Http.CookieSecurePolicy.Always;
    options.Cookie.HttpOnly = true; options.Cookie.SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Strict;
    options.HeaderName = "RequestVerificationToken";
});
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ => RateLimitPartition.GetConcurrencyLimiter("local-web", _ => new ConcurrencyLimiterOptions
        { PermitLimit = 100, QueueLimit = 0, QueueProcessingOrder = QueueProcessingOrder.OldestFirst }));
    options.AddPolicy("OtpRequestOuter", context => RateLimitPartition.GetFixedWindowLimiter(LocalRateKey(context), _ => new FixedWindowRateLimiterOptions
        { PermitLimit = 30, Window = TimeSpan.FromMinutes(15), QueueLimit = 0, AutoReplenishment = true }));
    options.AddPolicy("OtpVerifyOuter", context => RateLimitPartition.GetFixedWindowLimiter(LocalRateKey(context), _ => new FixedWindowRateLimiterOptions
        { PermitLimit = 60, Window = TimeSpan.FromMinutes(15), QueueLimit = 0, AutoReplenishment = true }));
    options.OnRejected = async (context, ct) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/problem+json";
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan resetAfter)
            ? Math.Max(1, (int)Math.Ceiling(resetAfter.TotalSeconds)) : 60;
        context.HttpContext.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await context.HttpContext.Response.WriteAsJsonAsync(new { title = "Permintaan terlalu sering", status = 429, code = "RATE_LIMIT", traceId = context.HttpContext.TraceIdentifier }, ct);
    };
});

var app = builder.Build();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<LocalHttpsGuardMiddleware>();
app.UseHttpsRedirection();
app.UseStaticFiles(new Microsoft.AspNetCore.Builder.StaticFileOptions { OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" });
app.UseRouting();
app.UseRateLimiter();
app.UseMiddleware<WebSessionMiddleware>();
app.MapControllerRoute(name: "areas", pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapGet("/", () => Microsoft.AspNetCore.Http.Results.Redirect("/dashboard"));
app.Run();

static string LocalRateKey(HttpContext context) => context.Connection.RemoteIpAddress is { } address && System.Net.IPAddress.IsLoopback(address)
    ? "loopback" : context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

public partial class Program { }
