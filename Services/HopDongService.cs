using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;

namespace QuanLyNhanSu.API.Services
{
    public class HopDongService: IHopDongService
    {
        private readonly QuanLyNhanSuDbContext _context;
        public HopDongService (QuanLyNhanSuDbContext context)
        {
            _context = context;
        }
        public async Task<List<HopDong>> GetContractsByEmployeeIdAsync (int maNV)
        {
            return await _context.HopDongs
                .Where(x => x.MaNV == maNV)
                .ToListAsync();
        }
    }
}