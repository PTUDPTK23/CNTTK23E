// Thong tin dinh danh sinh vien dung chung cho WebApi va BackendWorker (OpsDemo)
// Ma job bat dau tu <4 so cuoi MSSV> x 100 + 1 (MSSV ...0120 -> 12001, 12002, ...)
namespace OpsDemo.Shared;

public static class StudentInfo
{
    public const string Mssv = "dtc245200120";
    public static int JobIdBase => int.Parse(Mssv[^4..]) * 100;
    public static string Tag => $"[{Mssv}]";
}
