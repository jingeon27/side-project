using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using EarthB.Online;

namespace EarthB.Server;

internal static class LocalHost
{
    private const UnixFileMode PrivateFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    public static async Task RunAsync()
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(LocalRoom.Folder);
        else Directory.CreateDirectory(LocalRoom.Folder, PrivateFile | UnixFileMode.UserExecute);

        // Only the owner may touch either control file. A stale lease file is fine after a crash.
        using var lease = new FileStream(Path.Combine(LocalRoom.Folder, "local.lock"),
            FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        File.Delete(LocalRoom.InvitationFile);
        File.Delete(LocalRoom.StopFile);

        var lan = PrivateAddress();
        var urls = "http://127.0.0.1:8787" + (lan == null ? "" : $";http://{lan}:8787");
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var invitation = $"ws://{lan ?? IPAddress.Loopback}:8787{Wire.Path}#{key}";
        await using var app = EarthServer.Build(
            ["--urls", urls, "--world", Path.Combine(LocalRoom.Folder, "planet.eb")], key);
        await app.StartAsync();
        try
        {
            PublishInvitation(invitation);
            while (!app.Lifetime.ApplicationStopping.IsCancellationRequested && !RequestedStop(invitation))
                await Task.Delay(200);
        }
        finally
        {
            try { await app.StopAsync(); }
            finally
            {
                File.Delete(LocalRoom.InvitationFile);
                File.Delete(LocalRoom.StopFile);
            }
        }
    }

    private static bool RequestedStop(string invitation)
    {
        try
        {
            var file = new FileInfo(LocalRoom.StopFile);
            return file.Exists && file.Length <= 256 && File.ReadAllText(file.FullName).Trim() == invitation;
        }
        catch (IOException) { return false; } // The game may still be writing.
    }

    private static void PublishInvitation(string invitation)
    {
        var path = LocalRoom.InvitationFile + ".tmp";
        File.Delete(path);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = PrivateFile;
        try
        {
            using (var file = new FileStream(path, options))
                file.Write(Encoding.ASCII.GetBytes(invitation));
            File.Move(path, LocalRoom.InvitationFile, overwrite: true);
        }
        finally { File.Delete(path); }
    }

    private static IPAddress? PrivateAddress()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                    n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                .Select(a => a.Address)
                .FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork &&
                    ip.GetAddressBytes() is [10, ..] or [172, >= 16 and <= 31, ..] or [192, 168, ..]);
        }
        catch (NetworkInformationException) { return null; }
    }
}
