using System;
using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;
using QuanLyNhanSu.API.Helpers;
namespace QuanLyNhanSu.API.Services
{
    public class NhanVienService: INhanVienService
    {
        private  readonly QuanLyNhanSuDbContext _context;
        public NhanVienService (QuanLyNhanSuDbContext context)
        {
            _context = context;
        }
        public async Task<NhanVien?> GetEmployeeByIdAsync(int maNV)
        {
            return await _context.NhanViens
                .FirstOrDefaultAsync(x => x.MaNV == maNV);
        }
        public async Task<List<NhanVien>> GetEmployeeByNameAsync(string hoTen)
        {
            string keyword = TextNormalizer.NormalizeText(hoTen);
            if(String.IsNullOrWhiteSpace(keyword))
                return new List<NhanVien>();
            List<NhanVien> nhanVienTheoTen = await _context.NhanViens
                .AsNoTracking()
                .ToListAsync();
            List<NhanVien> exactMatches = nhanVienTheoTen
                .Where(x => TextNormalizer.NormalizeText(x.HoTen) == keyword)
                .ToList();
            if(exactMatches.Count >= 1)
                return exactMatches;
            List<NhanVien> partialMatches = nhanVienTheoTen
                .Where(x => TextNormalizer.NormalizeText(x.HoTen).Contains(keyword))
                .ToList();
            return partialMatches;
        }
        public async Task<NhanVien?> GetEmployeeByNameAndDepartmentAsync(string hoTen, string tenPB)
        {
            PhongBan? phongBan = await _context.PhongBans
                .FirstOrDefaultAsync(x => x.TenPB.Contains(tenPB));
            if(phongBan == null)
                return null;
            int maPB = phongBan.MaPB;
            return await _context.NhanViens
                .FirstOrDefaultAsync(x=>x.HoTen == hoTen && x.MaPB == maPB);
        }
        public async Task<List<NhanVien>> GetEmployeesByDepartmentAsync (int maPB)
        {
            return await _context.NhanViens
                .AsNoTracking()
                .Where(x => x.MaPB == maPB)
                .ToListAsync();
        }
        public async Task<List<NhanVien>> GetEmployeesByPositionAsync (string tenCV)
        {
            ChucVu? chucVu = await _context.ChucVus
                .FirstOrDefaultAsync(x => x.TenCV.Contains(tenCV));
            if(chucVu == null)
            {
                return new List<NhanVien>();
            }
            int maCV = chucVu.MaCV;
            return await _context.NhanViens
                .Where(x => x.MaCV == maCV)
                .ToListAsync();
        }
        public async Task<List<NhanVien>> GetEmployeesByStatusAsync (string trangThai)
        {
            return await _context.NhanViens
                .Where(x => x.TrangThai.Contains(trangThai))
                .ToListAsync();
        }
        public async Task<List<NhanVien>> SearchEmployeesAsync(
            int? maNV, string? hoTen, int? maPB, string? tenCV, 
            string? trangThai, List<int> danhSachMaNVDuocPhepXem)
        {
            var query = _context.NhanViens
                .AsNoTracking()
                .AsQueryable();
            
            if(danhSachMaNVDuocPhepXem.Count == 0)
                return new List<NhanVien>();
            query = query.Where(x => danhSachMaNVDuocPhepXem.Contains(x.MaNV));
            if(maNV.HasValue)
                query = query.Where(x => x.MaNV == maNV.Value);
            if(!string.IsNullOrWhiteSpace(hoTen))
            {
                hoTen = hoTen.Trim().ToLower();
                query = query.Where(x => x.HoTen.ToLower().Contains(hoTen));
            }
            if(maPB.HasValue)
                query =  query.Where(x => x.MaPB == maPB);
            if(!string.IsNullOrWhiteSpace(tenCV))
            {
                tenCV = tenCV.Trim().ToLower();
                var chucVus = await _context.ChucVus
                    .AsNoTracking()
                    .Where(x => x.TenCV.ToLower().Contains(tenCV))
                    .ToListAsync();
                if(chucVus.Count == 0)
                    return new List<NhanVien>();
                var chucVuChinhXac = chucVus
                    .FirstOrDefault(x => string.Equals(
                        x.TenCV,
                        tenCV,
                        StringComparison.OrdinalIgnoreCase
                    ));
                if(chucVuChinhXac == null)
                {
                    if(chucVus.Count == 1)
                        chucVuChinhXac = chucVus[0];
                    else
                        return new List<NhanVien>();
                }
                query = query.Where(x => x.MaCV == chucVuChinhXac.MaCV);
            }
            if(!string.IsNullOrWhiteSpace(trangThai))
            {
                trangThai = trangThai.Trim().ToLower();
                query = query.Where(x => x.TrangThai.ToLower() == trangThai);
            }
            return await query.ToListAsync();
        }
        public async Task<List<NhanVien>> GetEmployeesByNameAndDepartmentAsync(string hoTen, string tenPB)
        {
            return await (
                from nv in _context.NhanViens
                join pb in _context.PhongBans
                    on nv.MaPB equals (int?)pb.MaPB
                where nv.HoTen == hoTen && pb.TenPB == tenPB
                select nv).ToListAsync();
        }
        public async Task<List<NhanVien>> GetAllEmployeesAsync()
        {
            return await _context.NhanViens
                .AsNoTracking()
                .ToListAsync();
        }
    }
}