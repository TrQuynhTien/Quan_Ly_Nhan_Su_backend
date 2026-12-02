using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.DTOs;
namespace QuanLyNhanSu.API.Services.Interfaces
{
    public interface IPhuCapService
    {
        Task<List<NhanVienPhuCapDto>> GetAllowancesByEmployeeAsync (int maNV);
    }
}