using ALKsPersonalUI;
using ALKsPersonalUI.Core;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ScreenServer.Kiosk;
using ScreenServer.Kiosk.Services;

// Bootstrap the pure C#/Razor Blazor WebAssembly kiosk shell hosted by ScreenServer.Api.
WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args: args);
builder.RootComponents.Add<App>(selector: "#app");
builder.RootComponents.Add<HeadOutlet>(selector: "head::after");

// Configure touch-friendly ALKsPersonalUI defaults for physical exhibition screens.
builder.Services.AddPersonalUILibrary(configure: options =>
{
        options.DefaultPressEffect = ButtonPressEffect.Auto;
        options.DefaultTouchInputMode = TouchInputMode.Auto;
});

// Point HttpClient strictly at the hosting ScreenServer.Api origin so upstream secrets never reach the browser.
builder.Services.AddScoped(implementationFactory: sp =>
        new HttpClient { BaseAddress = new Uri(uriString: builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<KioskBackendClient>();

await builder.Build().RunAsync();

