using QuanLyNhanSu.API.Models;
namespace QuanLyNhanSu.API.Services.Interfaces
{
    public interface IKhenThuongKyLuatService
    {
        Task<List<KhenThuongKyLuat>>  GetRewardsDisciplineByEmployeeAsync (int maNV, string? loai);
    }
}