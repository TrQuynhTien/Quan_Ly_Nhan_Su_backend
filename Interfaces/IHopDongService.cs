using QuanLyNhanSu.API.Models;
namespace QuanLyNhanSu.API.Services.Interfaces
{
    public interface IHopDongService
    {
        Task<List<HopDong>> GetContractsByEmployeeIdAsync (int maNV);
        //Task<List<HopDong>> SearchContractsByConditional ()
    }
}