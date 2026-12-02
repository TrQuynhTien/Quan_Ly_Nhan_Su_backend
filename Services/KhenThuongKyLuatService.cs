using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;

namespace QuanLyNhanSu.API.Services
{
    public class KhenThuongKyLuatService : IKhenThuongKyLuatService
    {
        private readonly QuanLyNhanSuDbContext _context;
        public KhenThuongKyLuatService (QuanLyNhanSuDbContext context)
        {
            _context = context;
        }
        public async Task<List<KhenThuongKyLuat>>  GetRewardsDisciplineByEmployeeAsync (int maNV, string? loai)
        {
            var query = _context.KhenThuongKyLuats
                .Where(x => x.MaNV == maNV)
                .AsQueryable();
            if(!string.IsNullOrWhiteSpace(loai))
            {
                query = query.Where(x => x.Loai == loai);
            }
            return await query.ToListAsync();
        }
    }
}