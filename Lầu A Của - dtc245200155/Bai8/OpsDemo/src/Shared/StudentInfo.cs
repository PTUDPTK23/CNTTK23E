namespace OpsDemo;

public static class StudentInfo
{
    public const string Mssv = "dtc245200155";
    public static string Tag => $"[{Mssv}]";
    public static int JobIdBase => int.Parse(Mssv[^4..]) * 100;
}
