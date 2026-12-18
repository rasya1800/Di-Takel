using System.Text;
using DiTakel.Application.Modules.Identity;
using DiTakel.Infrastructure.Modules.Fulfillment;
using DiTakel.Infrastructure.Modules.Dashboard;
using DiTakel.Infrastructure.Modules.Identity;
using DiTakel.Infrastructure.Persistence;
using DiTakel.Api.Security;
using DiTakel.Contracts.V1.Common;
using Microsoft.AspNetCore.Authentication;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 128 * 1024);
var simulationEnabled = builder.Configuration.GetValue<bool>("Simulation:Enabled");
if (simulationEnabled && !builder.Environment.IsDevelopment()) throw new InvalidOperationException("OTP simulation may only be enabled in Development.");
var bffKey = builder.Configuration["Security:BffKey"];
if (string.IsNullOrWhiteSpace(bffKey) || Encoding.UTF8.GetByteCount(bffKey) < 32)
    throw new InvalidOperationException("Configure Security:BffKey in an ignored local settings file (minimum 32 bytes).");
var connectionString = builder.Configuration.GetConnectionString("DiTakel");
if (string.IsNullOrWhiteSpace(connectionString)) throw new InvalidOperationException("Configure ConnectionStrings:DiTakel in the ignored local settings file.");
var sqlConnection = new SqlConnectionStringBuilder(connectionString);
if (!string.Equals(sqlConnection.InitialCatalog, "DiTakel_Training", StringComparison.OrdinalIgnoreCase)
    || !sqlConnection.Encrypt
    || (sqlConnection.TrustServerCertificate && !builder.Environment.IsDevelopment()))
    throw new InvalidOperationException("SQL must target DiTakel_Training and use encryption; certificate validation may only be bypassed in Development.");
var authOptions = new SimulationAuthOptions { Enabled = simulationEnabled,
    OtpHmacKey = builder.Configuration["Simulation:OtpHmacKey"] ?? "", RateLimitHmacKey = builder.Configuration["Simulation:RateLimitHmacKey"] ?? "" };
if (simulationEnabled && (!IsValidKey(authOptions.OtpHmacKey) || !IsValidKey(authOptions.RateLimitHmacKey)))
    throw new InvalidOperationException("Simulation HMAC keys must be base64-encoded secrets of at least 32 bytes.");

builder.Services.AddSingleton(authOptions);
builder.Services.AddDbContext<DiTakelDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<ISimulationAuth, SimulationAuthService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActor, CurrentActor>();
builder.Services.AddFulfillmentModule(); // T08 warehouse + tracking projection (Farrel). Shared file: needs maintainer review.
builder.Services.AddDashboardModule();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "DiTakel API",
        Version = "v1",
        Description = "API latihan DiTakel. Swagger hanya aktif pada Development lokal."
    });
    options.AddSecurityDefinition("BffKey", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "X-DiTakel-Bff-Key",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Description = "Kunci layanan BFF lokal. Jangan masukkan nilainya pada screenshot, log, atau chat."
    });
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        Description = "Opaque access token dari OTP simulasi."
    });
});
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)
    .ConfigureApiBehaviorOptions(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState.Where(x => x.Value?.Errors.Count > 0)
            .ToDictionary(x => x.Key, _ => Program.InvalidValueMessages, StringComparer.Ordinal);
        var isVerify = string.Equals(context.HttpContext.Request.Path.Value, "/api/v1/auth/otp/verify", StringComparison.OrdinalIgnoreCase);
        return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new Problem("about:blank",
            isVerify ? "Kode tidak valid atau kedaluwarsa" : "Permintaan tidak valid", 400,
            isVerify ? "INVALID_OTP" : "INVALID_REQUEST", context.HttpContext.TraceIdentifier, errors));
    };
});
builder.Services.AddAuthentication("OpaqueBearer").AddScheme<AuthenticationSchemeOptions, OpaqueBearerHandler>("OpaqueBearer", _ => { });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder("OpaqueBearer").RequireAuthenticatedUser().Build();
    options.AddPolicy("Dealer", p => p.RequireRole("DEALER"));
    options.AddPolicy("SalesAdmin", p => p.RequireRole("SALES_ADMIN"));
    options.AddPolicy("Warehouse", p => p.RequireRole("WAREHOUSE"));
    options.AddPolicy("DashboardView", p => p.RequireClaim("permission", "dashboard.view"));
    options.AddPolicy("Admin", p => p.RequireRole("ADMIN"));
    options.AddPolicy("AdminUsersView", p => p.RequireRole("ADMIN").RequireClaim("permission", "admin.users.view"));
    options.AddPolicy("AdminUsersManage", p => p.RequireRole("ADMIN").RequireClaim("permission", "admin.users.manage"));
    options.AddPolicy("AdminRbacView", p => p.RequireRole("ADMIN").RequireClaim("permission", "admin.rbac.view"));
    options.AddPolicy("AdminRbacManage", p => p.RequireRole("ADMIN").RequireClaim("permission", "admin.rbac.manage"));
    options.AddPolicy("DealerCatalog", p => p.RequireRole("DEALER").RequireClaim("permission", "dealer.catalog.view"));
    options.AddPolicy("DealerCreateOrder", p => p.RequireRole("DEALER").RequireClaim("permission", "dealer.orders.create"));
    options.AddPolicy("DealerOrders", p => p.RequireRole("DEALER").RequireClaim("permission", "dealer.orders.view"));
    options.AddPolicy("SalesOrdersView", p => p.RequireRole("SALES_ADMIN").RequireClaim("permission", "sales.orders.view"));
    options.AddPolicy("SalesOrdersProcess", p => p.RequireRole("SALES_ADMIN").RequireClaim("permission", "sales.orders.process"));
    options.AddPolicy("SalesOrdersHandoff", p => p.RequireRole("SALES_ADMIN").RequireClaim("permission", "sales.orders.handoff"));
    options.AddPolicy("SalesOrdersReject", p => p.RequireRole("SALES_ADMIN").RequireClaim("permission", "sales.orders.reject"));
});
builder.Services.AddProblemDetails();
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ => RateLimitPartition.GetConcurrencyLimiter("local-api", _ => new ConcurrencyLimiterOptions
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
        await context.HttpContext.Response.WriteAsJsonAsync(new Problem("about:blank", "Permintaan terlalu sering", 429, "RATE_LIMIT", context.HttpContext.TraceIdentifier), ct);
    };
});

var app = builder.Build();
app.UseMiddleware<SafeErrorMiddleware>();
app.UseMiddleware<LocalHostGuardMiddleware>();
app.UseMiddleware<BffKeyMiddleware>();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "DiTakel API v1"));
}
app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health/live", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapGet("/health/ready", async (DiTakelDbContext db, CancellationToken ct) =>
{
    try { return await db.Database.CanConnectAsync(ct) ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503); }
    catch { return Results.StatusCode(503); }
}).AllowAnonymous();
app.MapControllers();
app.MapFallback((HttpContext context) => Results.Json(new Problem("about:blank", "Tidak ditemukan", 404, "NOT_FOUND", context.TraceIdentifier),
    statusCode: StatusCodes.Status404NotFound, contentType: "application/problem+json")).AllowAnonymous();
app.Run();

static bool IsValidKey(string value)
{
    try { return Convert.FromBase64String(value).Length >= 32; }
    catch (FormatException) { return false; }
}

static string LocalRateKey(HttpContext context) => context.Connection.RemoteIpAddress is { } address && System.Net.IPAddress.IsLoopback(address)
    ? "loopback" : context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

public partial class Program
{
    internal static readonly string[] InvalidValueMessages = ["Nilai permintaan tidak valid."];
}
