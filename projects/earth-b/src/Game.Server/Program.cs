using EarthB.Server;

try
{
    if (args is ["--local"])
    {
        await LocalHost.RunAsync();
        return 0;
    }

    await using var app = EarthServer.Build(args);
    await app.RunAsync();
    return 0;
}
catch (Exception error) when (error is InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
{
    // Do not print user-provided URLs, invitation keys, or the path of the save file.
    Console.Error.WriteLine("Unable to start Earth B. Check EARTHB_ROOM_KEY, --urls, and exclusive access to a valid --world file.");
    return 1;
}
