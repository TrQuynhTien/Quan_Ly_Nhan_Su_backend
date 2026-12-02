using QuanLyNhanSu.API.Models;
namespace QuanLyNhanSu.API.Services.Interfaces;

public interface IBangLuongService
{
    Task<List<BangLuong>> GetPayrollByEmployeeAsync (int maNV, int? thang, int? nam);
}