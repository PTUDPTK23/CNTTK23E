// ===== THÔNG TIN CÁ NHÂN – SINH VIÊN BẮT BUỘC SỬA TRƯỚC KHI CHẠY =====
// Sinh viên: Vương Quốc Khoa - MSSV: dtc245200131
// Mã job bắt đầu từ <4 số cuối MSSV> x 100 + 1 (0131 -> 13101, 13102, ...)
public static class StudentInfo
{
    public const string Mssv = "dtc245200131";
    public static int IdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}
