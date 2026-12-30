// ===== THONG TIN CA NHAN - SINH VIEN: Diep Quang Truong (dtc245200019) =====
// Ma job bat dau tu <4 so cuoi MSSV> x 100 + 1 (MSSV ...0019 -> 1901, 1902, ...)
public static class StudentInfo
{
    public const string Mssv = "dtc245200019";

    public static int IdBase => int.Parse(Mssv[^4..]) * 100;

    public static string Tag => $"[{Mssv}]";
}
