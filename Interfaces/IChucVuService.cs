using QuanLyNhanSu.API.Models;

namespace QuanLyNhanSu.API.Services.Interfaces
{
    public interface IChucVuService
    {
        Task<List<ChucVu>> GetAllPositionsAsync();
    }
}