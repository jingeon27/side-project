using System.Security.Cryptography;
using System.Text;

namespace EarthB.Server;

public static class EarthServer
{
    public static WebApplication Build(string[] args, string? roomKey = null)
    {
        var key = roomKey ?? Environment.GetEnvironmentVariable("EARTHB_ROOM_KEY");
        if (string.IsNullOrWhiteSpace(key) || key.Length is < 16 or > 256 || key.Any(c => c is < '!' or > '~'))
            throw new InvalidOperationException("Set EARTHB_ROOM_KEY to an invitation code without spaces.");
        var credentials = Encoding.ASCII.GetBytes("Bearer " + key);
        var builder = WebApplication.CreateBuilder(args);
        builder.Logging.ClearProviders();
        builder.WebHost.PreferHostingUrls(true);
        builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://127.0.0.1:8787");
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxConcurrentConnections = 64;
            options.Limits.MaxRequestBodySize = 0;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
        });
        var path = builder.Configuration["world"] ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EarthB", "Server", "planet.eb");
        var seed = builder.Configuration.GetValue("seed", 7);
        builder.Services.AddSingleton(_ => new EarthRoom(Path.GetFullPath(path), seed));
        builder.Services.AddHostedService(provider => provider.GetRequiredService<EarthRoom>());

        var app = builder.Build();
        app.UseWebSockets(new WebSocketOptions
        {
            KeepAliveInterval = TimeSpan.FromSeconds(6),
            KeepAliveTimeout = TimeSpan.FromSeconds(12)
        });
        app.MapGet("/health", (EarthRoom room) => room.Ready ? Results.Ok() : Results.StatusCode(503));
        app.MapGet(EarthB.Online.Wire.Path, async (HttpContext context, EarthRoom room) =>
        {
            var supplied = context.Request.Headers.Authorization;
            if (supplied.Count != 1 || !CryptographicOperations.FixedTimeEquals(credentials,
                    Encoding.ASCII.GetBytes(supplied[0] ?? "")))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            if (!room.Ready)
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return;
            }
            if (!room.TryReserve())
            {
                context.Response.StatusCode = StatusCodes.Status409Conflict;
                return;
            }
            try
            {
                using var socket = await context.WebSockets.AcceptWebSocketAsync();
                using var session = CancellationTokenSource.CreateLinkedTokenSource(
                    context.RequestAborted, app.Lifetime.ApplicationStopping);
                await room.PlayAsync(socket, session);
            }
            finally { room.Release(); }
        });
        return app;
    }
}
