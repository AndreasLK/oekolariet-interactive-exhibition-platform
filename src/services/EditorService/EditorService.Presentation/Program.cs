using ALKsPersonalUI;
using ALKsPersonalUI.Core;
using EditorService.Presentation;
using EditorService.Presentation.Authentication;
using EditorService.Presentation.Services;
using EditorService.Sdk.Clients;
using ContentService.Sdk;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The address of EditorService.Api.
// On the server the UI is served by the Api itself, so the page's own address IS the Api's address.
// Only when the UI runs on its own (Visual Studio) is "EditorApi:BaseUrl" set, in wwwroot/appsettings.Development.json.
Uri platformOrigin = new(
        baseUri: new Uri(builder.HostEnvironment.BaseAddress),
        relativeUri: "/");

string editorApiBaseUrl = builder.Configuration["EditorApi:BaseUrl"]
        ?? builder.HostEnvironment.BaseAddress;

Uri editorApiAddress = new(uriString: editorApiBaseUrl);

bool isSameOrigin =
        editorApiAddress.GetLeftPart(UriPartial.Authority)
        == platformOrigin.GetLeftPart(UriPartial.Authority);

bool isLocalDevelopment =
        builder.HostEnvironment.Environment == "Development"
        && platformOrigin.IsLoopback
        && editorApiAddress.IsLoopback;

// Security: External API overrides are not allowed outside local development.
if (!isSameOrigin && !isLocalDevelopment)
{
        throw new InvalidOperationException(
                message: "Untrusted Editor API address.");
}

// Authentication uses the hosted UI origin and secure browser cookies.
builder.Services.AddScoped<AuthSessionClient>(
        implementationFactory: _ => new AuthSessionClient(platformOrigin));

// Adapt the existing Editor SDK without changing its API methods.
builder.Services.AddScoped<HttpClient>(
        implementationFactory: services => new HttpClient(
                handler: new BearerTokenHandler(
                        session: services.GetRequiredService<AuthSessionClient>(),
                        origin: editorApiAddress)
                {
                        InnerHandler = new HttpClientHandler()
                })
        {
                BaseAddress = editorApiAddress
        });

// One EditorApiClient for the whole app. It gets the HttpClient above in its constructor.
builder.Services.AddScoped<EditorApiClient>();

// The image client from ContentService. It reads "ContentService:BaseAddress" from wwwroot/appsettings.json.
// The image picker and upload box from ContentService.Components use it to show and save images.
builder.Services.AddContentServiceSdk(configuration: builder.Configuration);

// The system clock. EditLockKeeper uses it, so tests can replace it with a fake clock.
builder.Services.AddSingleton(implementationInstance: TimeProvider.System);

// Transient: every editor page gets its OWN lock keeper, so two games never share a lock.
builder.Services.AddTransient<EditLockKeeper>();

builder.Services.AddPersonalUILibrary(configure: static options =>
{
        options.DefaultPressEffect = ButtonPressEffect.Auto;
        options.DefaultTouchInputMode = TouchInputMode.Auto;
});

await builder.Build().RunAsync();
