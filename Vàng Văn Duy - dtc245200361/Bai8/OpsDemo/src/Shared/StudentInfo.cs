namespace OpsDemo.Shared;

public static class StudentInfo
{
    public const string Mssv = "DTC245200361";
    public static string Tag => $"[{Mssv}]";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100;
}
