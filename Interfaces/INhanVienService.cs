using QuanLyNhanSu.API.Models;
namespace QuanLyNhanSu.API.Services.Interfaces
{
    public interface INhanVienService
    {
        Task<NhanVien?> GetEmployeeByIdAsync (int maNV);
        Task<List<NhanVien>> GetEmployeeByNameAsync (string hoTen);
        Task<NhanVien?> GetEmployeeByNameAndDepartmentAsync (string hoTen, string tenPB);
        Task<List<NhanVien>> GetEmployeesByDepartmentAsync (int maPB);
        Task<List<NhanVien>> GetEmployeesByPositionAsync (string tenCV);
        Task<List<NhanVien>> GetEmployeesByStatusAsync (string trangThai);
        Task<List<NhanVien>> SearchEmployeesAsync (int? maNV, string? hoTen, int? tenPB, 
            string? tenCV, string? trangThai, List<int> danhSachMaNVDuocPhepXem);
        Task<List<NhanVien>> GetEmployeesByNameAndDepartmentAsync (string hoTen, string tenPB);
        Task<List<NhanVien>> GetAllEmployeesAsync();
    }
}