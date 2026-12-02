using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;

namespace QuanLyNhanSu.API.Services
{
    public class NghiPhepService : INghiPhepService
    {
        private readonly QuanLyNhanSuDbContext _context;

        public NghiPhepService(QuanLyNhanSuDbContext context)
        {
            _context = context;
        }
        
        public async Task<string> ApproveLeaveRequestAsync(
            int maNP,
            int nguoiDuyet)
        {
            var nghiPhep = await _context.NghiPheps
                .FirstOrDefaultAsync(x => x.MaNP == maNP);

            if (nghiPhep == null)
            {
                return "NOT_FOUND";
            }

            if (nghiPhep.TrangThai != "Chờ duyệt")
            {
                return "ALREADY_PROCESSED";
            }

            nghiPhep.TrangThai = "Đã duyệt";
            nghiPhep.NguoiDuyet = nguoiDuyet;

            var thongBao = new ThongBao
            {
                MaNV = nghiPhep.MaNV,
                TieuDe = "Đơn nghỉ phép đã được duyệt",
                NoiDung = "Đơn nghỉ phép của bạn đã được duyệt.",
                DaDoc = false,
                NgayTao = DateTime.Now,
                DuongDan = $"/leave/{nghiPhep.MaNP}"
            };

            _context.ThongBaos.Add(thongBao);

            await _context.SaveChangesAsync();

            return "SUCCESS";
        }
        public async Task<string> RejectLeaveRequestAsync(
            int maNP,
            int nguoiDuyet)
        {
            var nghiPhep = await _context.NghiPheps
                .FirstOrDefaultAsync(x => x.MaNP == maNP);

            if (nghiPhep == null)
            {
                return "NOT_FOUND";
            }

            if (nghiPhep.TrangThai != "Chờ duyệt")
            {
                return "ALREADY_PROCESSED";
            }

            nghiPhep.TrangThai = "Từ chối";
            nghiPhep.NguoiDuyet = nguoiDuyet;

            var thongBao = new ThongBao
            {
                MaNV = nghiPhep.MaNV,
                TieuDe = "Đơn nghỉ phép đã bị từ chối",
                NoiDung = "Đơn nghỉ phép của bạn đã bị từ chối.",
                DaDoc = false,
                NgayTao = DateTime.Now,
                DuongDan = $"/leave/{nghiPhep.MaNP}"
            };

            _context.ThongBaos.Add(thongBao);

            await _context.SaveChangesAsync();

            return "SUCCESS";
        }
        public async Task<List<NghiPhep>> GetLeavesByEmployeeAsync (int maNV, int? thang, int? nam)
        {
            var query = _context.NghiPheps
                .Where(x => x.MaNV == maNV)
                .AsQueryable();
            if(thang.HasValue)
            {
                query = query.Where(x => x.TuNgay.Month == thang.Value);
            }
            if(nam.HasValue)
            {
                query = query.Where(x => x.TuNgay.Year == nam.Value);
            }
            return await query.ToListAsync();
        }
    }
}