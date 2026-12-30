namespace EduSubmit.Contracts;

// ===== THÔNG TIN CÁ NHÂN – SINH VIÊN BẮT BUỘC SỬA TRƯỚC KHI CHẠY =====
// Đổi "dtcmau000457" thành MSSV của em (chữ thường), khớp với tệp .env và requests.http.
public static class StudentInfo
{
    public const string Mssv = "dtc245200302";

    public static int IdBase => int.Parse(Mssv[^4..]) * 100;

    public static string Tag => $"[{Mssv}]";
}
