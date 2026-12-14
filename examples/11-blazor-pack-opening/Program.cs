using Fortuitous.Examples.BlazorPackOpening.Components;
using Fortuitous.Examples.BlazorPackOpening.Game;
using Fortuitous.Randomness;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Content is immutable once built, so one copy serves every player. Catalogue construction is
// load-time validation: a broken catalogue throws here, at startup, not on the first opening.
builder.Services.AddSingleton<GameContent>();

// Seeds are shared across every player; generators never are. A SeedSource is safe to register as
// a singleton, and each opening builds its own Xoshiro256StarStar from the seed it is handed — a
// shared generator would make every pack depend on everyone else's and none could be replayed.
builder.Services.AddSingleton<SeedSource>();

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
