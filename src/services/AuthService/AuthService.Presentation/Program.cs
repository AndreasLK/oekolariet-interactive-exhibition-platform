using ALKsPersonalUI;
using ALKsPersonalUI.Core;
using AuthService.Client;
using AuthService.Client.Accounts;
using AuthService.Presentation;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

Uri origin = new(
        uriString: builder.HostEnvironment.BaseAddress);

// Share one authentication session across the browser application.
builder.Services.AddScoped(
        implementationFactory: _ => new AuthSessionClient(
                origin: origin));

// Inject the shared session into the account administration client.
builder.Services.AddScoped(
        implementationFactory: services => new AccountApiClient(
                session: services.GetRequiredService<AuthSessionClient>(),
                origin: origin));

// Shared platform design system.
builder.Services.AddPersonalUILibrary(configure: static options =>
{
        options.DefaultPressEffect = ButtonPressEffect.Auto;
        options.DefaultTouchInputMode = TouchInputMode.Auto;
});

await builder.Build().RunAsync();
