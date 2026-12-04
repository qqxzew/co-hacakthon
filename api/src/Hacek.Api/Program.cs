using Hacek.Api.Infrastructure.Config;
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
    .AddHacekReadiness()
    .AddSingleton<IClock, SystemClock>();

var app = builder.Build();

app.UseHacekHttp();
app.MapFeatures();
// Build step 3 (Rooms): app.MapGameHub<GameHub>();

app.Run();
