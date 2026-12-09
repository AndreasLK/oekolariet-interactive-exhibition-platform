using ALKsPersonalUI;
using ALKsPersonalUI.Core;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ScreenServer.Kiosk;
using ScreenServer.Kiosk.Services;

// NON-STANDARD DECISION: Pure C#/Razor Blazor WebAssembly kiosk hosted on the same origin as ScreenServer.Api,
// using ALKsPersonalUI's JsonUiRenderer with zero custom JavaScript interop (per AGENTS.md NoJS rule).
// Gain: Offline-capable browser UI with zero CORS configuration and zero exposed upstream secrets.
// Loss: All backend actions proxy locally through KioskBackendClient -> ScreenServer.Api.

// Bootstrap the pure C#/Razor Blazor WebAssembly kiosk shell hosted by ScreenServer.Api.
WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args: args);
builder.RootComponents.Add<App>(selector: "#app");
builder.RootComponents.Add<HeadOutlet>(selector: "head::after");

// Configure touch-friendly ALKsPersonalUI defaults for physical exhibition kiosks.
builder.Services.AddPersonalUILibrary(configure: options =>
{
        options.DefaultPressEffect = ButtonPressEffect.Auto;
        options.DefaultTouchInputMode = TouchInputMode.Auto;
});

// Same-origin BFF boundary: Kiosk WASM runs inside the browser on the exhibition screen and calls ONLY ScreenServer.Api
// (HostEnvironment.BaseAddress). ScreenServer.Api attaches server-side scr_ tokens and upstream keys so secrets never leak to the browser.
builder.Services.AddScoped(implementationFactory: sp =>
        new HttpClient { BaseAddress = new Uri(uriString: builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<KioskBackendClient>();

await builder.Build().RunAsync();
