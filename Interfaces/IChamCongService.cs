using QuanLyNhanSu.API.Models;
namespace QuanLyNhanSu.API.Services.Interfaces
{
    public interface IChamCongService
    {
        Task<List<ChamCong>> GetAttendanceByEmployeeAsync (int maNV, int? thang, int? nam);
    }
}