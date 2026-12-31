namespace EarthB.Online;

public static class LocalRoom
{
    public static string Folder => Path.Combine(OperatingSystem.IsMacOS()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support")
        : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthB", "Server");
    public static string InvitationFile => Path.Combine(Folder, "room.invite");
    public static string StopFile => Path.Combine(Folder, "room.stop");
}
