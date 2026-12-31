using Fortuitous.Examples.BlazorPackOpening.Components;
using Fortuitous.Examples.BlazorPackOpening.Game;
using Fortuitous.Randomness;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Content cannot change once built, so one copy serves every player. Building it also checks it, so
// a broken catalogue throws here, at startup.
builder.Services.AddSingleton<GameContent>();

// Every player shares the seed source, and never a generator. A SeedSource is safe as a singleton,
// and each opening builds its own Xoshiro256StarStar from the seed it gets. With a shared
// generator, each pack would depend on everyone else's and none could be replayed.
builder.Services.AddSingleton<SeedSource>();

// One player per Blazor circuit, which is one browser tab. PlayerSession holds everything the
// player has.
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
