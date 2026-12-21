using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;

namespace QuanLyNhanSu.API.Services
{
    public class ChucVuService : IChucVuService
    {
        private readonly QuanLyNhanSuDbContext _context;
        public ChucVuService (QuanLyNhanSuDbContext context)
        {
            _context = context;
        }
        public async Task<List<ChucVu>> GetAllPositionsAsync()
        {
            return await _context.ChucVus
                .AsNoTracking()
                .ToListAsync();
        }
    }
}