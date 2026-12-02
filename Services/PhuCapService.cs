using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.DTOs;
using QuanLyNhanSu.API.Services.Interfaces;
namespace QuanLyNhanSu.API.Services
{
    public class PhuCapService : IPhuCapService
    {
        private readonly QuanLyNhanSuDbContext _context;
        public PhuCapService (QuanLyNhanSuDbContext context)
        {
            _context = context;
        }
        public async Task<List<NhanVienPhuCapDto>> GetAllowancesByEmployeeAsync (int maNV)
        {
            var query =
                from nvpc in _context.NhanVienPhuCaps
                join pc in _context.PhuCaps
                    on nvpc.MaPC equals pc.MaPC
                where nvpc.MaNV == maNV
                select new NhanVienPhuCapDto
                {
                    MaPC = pc.MaPC,
                    TenPC = pc.TenPC,
                    SoTien = pc.SoTien,
                    NgayApDung = nvpc.NgayApDung,
                    TrangThai = nvpc.TrangThai,
                    MoTa = pc.MoTa
                };
            return await query.ToListAsync();
        }
    }
}