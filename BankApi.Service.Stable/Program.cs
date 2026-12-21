using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Gridify;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

GlobalConfiguration.ApiDocument = builder.Configuration.GetRequiredSection("ApiDocument").Get<OpenApiDocument>()!;
GlobalConfiguration.ApiSettings = builder.Configuration.GetRequiredSection("ApiSettings").Get<GlobalConfiguration.SettingsModel>()!;
GlobalConfiguration.ApiExamples = JsonSerializer.Deserialize<JsonObject>(File.ReadAllText("./appexamples.json"))!;

GridifyGlobalConfiguration.EnableEntityFrameworkCompatibilityLayer();
GridifyGlobalConfiguration.DefaultPageSize = GlobalConfiguration.ApiSettings.PageSize.Default;

builder.AddComplianceServices();
builder.Services.AddStorageClients();
builder.Services.AddDataServices(builder.Environment, builder.Configuration);
builder.Services.AddLoggingServices();
builder.Services.ConfigureJson();
builder.Services.AddHealthChecks();
builder.Services.AddAuthServices(builder.Environment);
builder.Services.AddDapr();
builder.Services.AddDownstreamApiServices();
builder.Services.AddOpenApiServices();
builder.Services.AddRateLimitServices();
builder.Services.AddCorsServices();
builder.Services.AddErrorHandling();
builder.Services.AddValidation(); // https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis?view=aspnetcore-11.0#enable-built-in-validation-support-for-minimal-apis

var app = builder.Build();

app.MapJwk(out var pqKey); // register JWKS endpoint (post-quantum signing key, RFC 9964)
app.UseMiddleware<JwsResponseSigningMiddleware>(pqKey);
app.UseMiddleware<ApiVersionHeaderMiddleware>();
app.UseExceptionHandler();
app.UsePathBase(new($"/v{GlobalConfiguration.ApiMajorVersion}")); // Useful when versioning routing happens in an API Management system
app.UseCors("generic"); // before rate limiting/authorization, so 429/401 and preflight OPTIONS all carry CORS headers
app.UseRateLimiter();
app.UseAuthorization(); // explicitly register because we use path base
//app.UseMiddleware<EntraIdTokenReuseMiddleware>(); // Needs to be at least after authorization (only enable on the beta API)

app.MapOpenApi("/openapi/{documentName}.json");
app.AddOpenApiScalarReference();

if (Assembly.GetEntryAssembly()?.GetName().Name != "GetDocument.Insider" && // see https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-11.0&tabs=visual-studio%2Cvisual-studio-code#customize-runtime-behavior-during-build-time-document-generation
    (app.Environment.IsDevelopment() || app.Environment.IsStaging()))
{
    //await app.Services.ProvisionStorage();
}

app.Services.EnsureDataServicesCreated();

app.MapBankEndpoints();
app.MapTellerEndpoints();
app.MapHealthChecks("/health").RequireAuthorization("bank_subscription");

app.Run();
