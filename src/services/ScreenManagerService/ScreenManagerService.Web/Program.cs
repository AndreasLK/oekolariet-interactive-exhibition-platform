using ALKsPersonalUI;
using ALKsPersonalUI.Core;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ScreenManagerService.Sdk;
using ScreenManagerService.Web;

// Top-level Blazor WebAssembly host setup (uses // comments because C# disallows /// XML docs on top-level statements).
const string APP_ROOT_SELECTOR = "#app";
const string HEAD_OUTLET_SELECTOR = "head::after";
const string THEME_PRESET_NAME = "OekolarietScreenManager";
const string THEME_ACCENT_COLOR = "#2563eb";
const string THEME_BACKGROUND_COLOR = "#0f172a";
const string THEME_ACTION_COLOR = "#3b82f6";

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args: args);
builder.RootComponents.Add<App>(selector: APP_ROOT_SELECTOR);
builder.RootComponents.Add<HeadOutlet>(selector: HEAD_OUTLET_SELECTOR);

// Register ALKsPersonalUI services (including ToastService and CSS theme token generation) with a dark seed palette.
// MainLayout's <Scaffold EnableToasts="true"> consumes these options to inject --ui-* CSS variables into the DOM.
builder.Services.AddPersonalUILibrary(configure: static options =>
{
        options.DefaultPressEffect = ButtonPressEffect.Auto;
        options.DefaultTouchInputMode = TouchInputMode.Auto;
        options.AddSeedTheme(
                name: THEME_PRESET_NAME,
                accentColor: THEME_ACCENT_COLOR,
                applicationBackgroundColor: THEME_BACKGROUND_COLOR,
                actionColor: THEME_ACTION_COLOR,
                isDarkTheme: true,
                defaultPressEffect: ButtonPressEffect.Auto);
        options.InitialPresetName = THEME_PRESET_NAME;
});

// Bind ScreenManagerClient:BaseAddress and RequestTimeoutSeconds from wwwroot/appsettings.json.
// Security note: Blazor WASM downloads wwwroot/appsettings.json over HTTP into browser memory, so NEVER place
// InternalApiKey or JWT signing keys there. Because this standalone SPA runs on a separate origin (e.g., localhost:5291/5292)
// from ScreenManagerService.Api (localhost:52474), the API must permit this origin via Cors:AllowAnyOrigin or Cors:AllowedOrigins.
builder.Services.AddScreenManagerClient(configuration: builder.Configuration);

await builder.Build().RunAsync();
