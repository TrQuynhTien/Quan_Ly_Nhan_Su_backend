using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;

namespace QuanLyNhanSu.API.Services
{
    public class ChamCongService : IChamCongService
    {
        private readonly QuanLyNhanSuDbContext _context;

        public ChamCongService (QuanLyNhanSuDbContext context)
        {
            _context = context;
        }
        public async Task<List<ChamCong>> GetAttendanceByEmployeeAsync (int maNV, int? thang, int? nam)
        {
            var query = _context.ChamCongs
                .Where(x => x.MaNV == maNV)
                .AsQueryable();
            if(thang.HasValue)
            {
                query = query.Where(x => x.NgayChamCong.Month == thang.Value);
            }
            if(nam.HasValue)
            {
                query = query.Where(x => x.NgayChamCong.Year == nam.Value);
            }
            return await query.ToListAsync();
        }
    }
}