using Fortuitous.Examples.BlazorPackOpening.Components;
using Fortuitous.Examples.BlazorPackOpening.Game;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Content is immutable once built, so one copy serves every player. Catalogue construction is
// load-time validation: a broken catalogue throws here, at startup, not on the first opening.
builder.Services.AddSingleton<GameContent>();

// The player is scoped to the Blazor circuit — one browser tab. Fortuitous owns no storage and
// keeps no state between openings; everything a player has lives in PlayerSession.
builder.Services.AddScoped<PlayerSession>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
