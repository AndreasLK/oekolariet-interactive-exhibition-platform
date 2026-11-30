using ALKsPersonalUI;
using ALKsPersonalUI.Core;
using EditorService.Presentation;
using EditorService.Sdk.Clients;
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

builder.Services.AddPersonalUILibrary(configure: static options =>
{
        options.DefaultPressEffect = ButtonPressEffect.Auto;
        options.DefaultTouchInputMode = TouchInputMode.Auto;
});

await builder.Build().RunAsync();
