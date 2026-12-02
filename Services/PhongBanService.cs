using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.DTOs;
using QuanLyNhanSu.API.Services.Interfaces;
namespace QuanLyNhanSu.API.Services
{
    public class PhongBanService : IPhongBanService
    {
        private readonly QuanLyNhanSuDbContext _context;
        public PhongBanService(QuanLyNhanSuDbContext context)
        {
            _context = context;
        }
        public async Task<PhongBan?> GetDepartmentByIdAsync(int maPB)
        {
            return await _context.PhongBans
                .FirstOrDefaultAsync(x => x.MaPB == maPB);
        }
        public async Task<List<PhongBan>> FindDepartmentsByNameAsync(string tenPB)
        {
            return await _context.PhongBans
                .AsNoTracking()
                .Where(x => x.TenPB.Contains(tenPB))
                .ToListAsync();
        }
        public async Task<List<PhongBan>> GetAllDepartmentsAsync()
        {
            return await _context.PhongBans
                .AsNoTracking()
                .ToListAsync();
        }
    }
}
