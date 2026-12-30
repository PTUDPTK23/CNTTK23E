// ===== THÔNG TIN CÁ NHÂN - SINH VIÊN: Thung Tuan Bang - DTC245200302 =====
namespace EventContracts;

public static class StudentInfo
{
    public const string Mssv = "DTC245200302";

    // 4 chữ số cuối MSSV, dùng làm tiền tố mã sự kiện: EVT-0302-a1b2c3
    public static string Last4 => Mssv[^4..];

    // Thẻ log đầu mỗi dòng: [dtc245200302]
    public static string Tag => $"[{Mssv}]";
}
