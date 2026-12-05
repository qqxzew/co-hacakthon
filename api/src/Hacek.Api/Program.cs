using Hacek.Api.Features.Check;
using Hacek.Api.Features.Game;
using Hacek.Api.Infrastructure.Admin;
using Hacek.Api.Infrastructure.Config;
using Hacek.Api.Infrastructure.Content;
using Hacek.Api.Infrastructure.Endpoints;
using Hacek.Api.Infrastructure.Health;
using Hacek.Api.Infrastructure.Http;
using Hacek.Api.Infrastructure.Logging;
using Hacek.Api.Infrastructure.Realtime;
using Hacek.Api.Infrastructure.Time;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddHacekLogging()
    .AddHacekOptions()
    .AddHacekHttp()
    .AddHacekRealtime()
    .AddHacekRedis()
    .AddHacekDatabase()
    .AddHacekContent()
    .AddHacekReadiness()
    .AddSingleton<IClock, SystemClock>();
builder.Services.AddHacekGame();
builder.Services.AddHacekCheck(builder.Configuration);
builder.Services.AddAdmin(builder.Configuration);

var app = builder.Build();

app.UseHacekHttp();
app.MapFeatures();
app.MapHacekGame();

app.Run();
