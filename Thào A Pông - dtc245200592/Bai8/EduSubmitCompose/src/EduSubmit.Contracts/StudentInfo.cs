namespace EduSubmit.Contracts;

public static class StudentInfo
{
    public const string Mssv = "dtc245200592";
    public const string Tag = $"[{Mssv}]";

    public static int Last4Digits => int.Parse(Mssv[^4..]);

    public static int MakeSubmissionId(int seq) => Last4Digits * 100 + seq;
}
