using ALKsPersonalUI;
using ALKsPersonalUI.Core;
using AuthService.Sdk;
using AuthService.Presentation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The SDK encapsulates authentication and REST client registration.
builder.Services.AddAuthServiceSdk(
        origin: new Uri(
                uriString: builder.HostEnvironment.BaseAddress));

// Shared platform design system.
builder.Services.AddPersonalUILibrary(configure: static options =>
{
        options.DefaultPressEffect = ButtonPressEffect.Auto;
        options.DefaultTouchInputMode = TouchInputMode.Auto;
});

await builder.Build().RunAsync();
