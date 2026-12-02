using ALKsPersonalUI;
using ALKsPersonalUI.Core;
using EditorService.Presentation;
using EditorService.Presentation.Services;
using EditorService.Sdk.Clients;
using ContentService.Sdk;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The address of EditorService.Api comes from wwwroot/appsettings.json.
string editorApiBaseUrl = builder.Configuration["EditorApi:BaseUrl"]
        ?? throw new InvalidOperationException(message: "EditorApi:BaseUrl is missing in wwwroot/appsettings.json.");

builder.Services.AddScoped(implementationFactory: _ => new HttpClient { BaseAddress = new Uri(uriString: editorApiBaseUrl) });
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
