// Replace with your own student number before submitting.
public static class StudentInfo
{
    public const string Mssv = "dtc245200711";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}
