using QuanLyNhanSu.API.Models;
namespace QuanLyNhanSu.API.Services.Interfaces
{
    public interface INghiPhepService
    {
        Task<List<NghiPhep>> GetLeavesByEmployeeAsync (int maNV, int? thang, int? nam);
    }
}
