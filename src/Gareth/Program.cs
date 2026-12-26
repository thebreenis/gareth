using Gareth.Components;
using Gareth.Services;
using Gareth.Shared;
using Gareth.SignIn;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddOptions<ApiOptions>().BindConfiguration(ApiOptions.Section).ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<ApiOptions>, ApiOptionsValidator>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDashboardSignIn();

builder.Services.AddHttpClient<IGarethApiClient, GarethApiClient>((provider, client) =>
{
    var api = provider.GetRequiredService<IOptions<ApiOptions>>().Value;
    client.BaseAddress = new Uri(api.BaseUrl);
    client.DefaultRequestHeaders.Add(AdminHeaders.ApiKey, api.AdminKey);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

var requiresSignIn = app.RequiresSignIn();
if (requiresSignIn)
{
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseRateLimiter();
}

app.UseAntiforgery();

app.MapStaticAssets();
var accountDownloads = app.MapAccountTransferDownloads();
var pages = app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
if (requiresSignIn)
{
    accountDownloads.RequireAuthorization();
    pages.RequireAuthorization();
    app.MapDashboardSignIn();
}

app.Services.GetService<IStartupValidator>()?.Validate();
app.Run();
