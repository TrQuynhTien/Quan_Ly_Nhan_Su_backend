using QuanLyNhanSu.API.Models;
namespace QuanLyNhanSu.API.Services.Interfaces
{
    public interface IPhongBanService
    {
        Task<PhongBan?> GetDepartmentByIdAsync (int maPB);
        Task<List<PhongBan>> FindDepartmentsByNameAsync(string tenPB);
        Task<List<PhongBan>> GetAllDepartmentsAsync();
    }
}