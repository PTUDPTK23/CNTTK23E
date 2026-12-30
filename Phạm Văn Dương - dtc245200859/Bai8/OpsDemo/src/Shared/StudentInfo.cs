using System.Globalization;

public static class StudentInfo
{
    public const string Mssv = "dtc245200859";
    public static int IdBase => int.Parse(Mssv[^4..], CultureInfo.InvariantCulture) * 100;
    public static string Tag => $"[{Mssv}]";
}
