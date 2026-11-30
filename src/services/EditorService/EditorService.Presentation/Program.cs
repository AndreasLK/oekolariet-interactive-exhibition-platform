using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using EditorService.Presentation;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The address of EditorService.Api comes from wwwroot/appsettings.json.
string editorApiBaseUrl = builder.Configuration["EditorApi:BaseUrl"]
        ?? throw new InvalidOperationException(message: "EditorApi:BaseUrl is missing in wwwroot/appsettings.json.");

builder.Services.AddScoped(implementationFactory: _ => new HttpClient { BaseAddress = new Uri(uriString: editorApiBaseUrl) });

await builder.Build().RunAsync();
