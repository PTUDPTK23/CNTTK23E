namespace Shared;
public static class StudentInfo
{
    public const string Mssv = "dtc245200107";
    public const string Tag = "[dtc245200107]";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100;
}

