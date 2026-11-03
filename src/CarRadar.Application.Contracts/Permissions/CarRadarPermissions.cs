namespace CarRadar.Permissions;

public static class CarRadarPermissions
{
    public const string GroupName = "CarRadar";

    public static class Listings
    {
        public const string Default = GroupName + ".Listings";
        public const string CreateManual = Default + ".CreateManual";
    }

    public static class Sources
    {
        public const string Manage = GroupName + ".Sources.Manage";
    }

    public const string Dashboard = GroupName + ".Dashboard";
}
