namespace OpsDemo.Shared;

public static class StudentInfo
{
    public const string Mssv = "dtc245200592";
    public const string Tag = $"[{Mssv}]";

    public static int Last4Digits => int.Parse(Mssv[^4..]);

    public static int MakeJobId(int seq) => Last4Digits * 100 + seq;
}
