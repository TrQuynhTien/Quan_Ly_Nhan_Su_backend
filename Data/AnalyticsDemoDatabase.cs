using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Models;

namespace QuanLyNhanSu.API.Data;

public static class AnalyticsDemoDatabase
{
    private const string DatabaseName = "HRM_Analytics_Demo";
    private const string AdminLogin = "analytics-demo-admin";
    private const string ManagerLogin = "analytics-demo-manager";

    public static bool IsDemo(string? connectionString) =>
        !string.IsNullOrWhiteSpace(connectionString) &&
        new SqlConnectionStringBuilder(connectionString).InitialCatalog
            .Equals(DatabaseName, StringComparison.OrdinalIgnoreCase);

    public static async Task SeedAsync(
        QuanLyNhanSuDbContext db,
        IConfiguration configuration)
    {
        if (!IsDemo(db.Database.GetConnectionString()))
        {
            throw new InvalidOperationException(
                $"Chọn cơ sở dữ liệu riêng có tên {DatabaseName} để tạo dữ liệu demo.");
        }

        var password = configuration["HrAnalytics:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 ||
            System.Text.Encoding.UTF8.GetByteCount(password) > 72)
        {
            throw new InvalidOperationException(
                "Đặt HrAnalytics__DemoPassword từ 12 ký tự và tối đa 72 byte UTF-8.");
        }

        await db.Database.EnsureCreatedAsync();

        await using var transaction =
            await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        if (await db.TaiKhoans.AnyAsync(account => account.TenDangNhap == AdminLogin))
        {
            Console.WriteLine("Dữ liệu demo đã tồn tại.");
            return;
        }

        if (await db.NhanViens.AnyAsync() || await db.PhongBans.AnyAsync() ||
            await db.LoaiCas.AnyAsync() || await db.LoaiNghiPheps.AnyAsync() ||
            await db.Quyens.AnyAsync() || await db.TaiKhoans.AnyAsync())
        {
            throw new InvalidOperationException(
                "Cơ sở dữ liệu demo phải trống trước khi tạo bộ dữ liệu mẫu.");
        }

        var departments = new[]
        {
            new PhongBan { TenPB = "Kỹ thuật (Demo)" },
            new PhongBan { TenPB = "Kinh doanh (Demo)" },
            new PhongBan { TenPB = "Vận hành (Demo)" }
        };

        var shift = new LoaiCa
        {
            TenCa = "Hành chính (Demo)",
            GioBatDau = TimeSpan.FromHours(8),
            GioKetThuc = TimeSpan.FromHours(17),
            SoGioQuyDinh = 8
        };

        var leaveType = new LoaiNghiPhep { TenLoaiNP = "Nghỉ phép năm (Demo)" };
        var admin = new Quyen { TenQuyen = "Quản trị viên" };
        var manager = new Quyen { TenQuyen = "Trưởng phòng" };

        db.AddRange(departments);
        db.AddRange(shift, leaveType, admin, manager);
        await db.SaveChangesAsync();

        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
        var firstMonth = new DateTime(today.Year, today.Month, 1).AddMonths(-6);

        var employees = Enumerable.Range(0, 36).Select(index => new NhanVien
        {
            HoTen = $"Nhân viên Demo {index + 1:00}",
            GioiTinh = index % 2 == 0 ? "Nam" : "Nữ",
            NgaySinh = new DateTime(1990 + index % 12, 1, 1),
            DiaChi = "Địa chỉ mô phỏng",
            NgayVaoLam = firstMonth.AddMonths(index / 6).AddDays(index % 6),
            MaPB = index == 35 ? null : departments[index % departments.Length].MaPB,
            TrangThai = index >= 32 && index <= 34 ? "Đã nghỉ việc" : "Đang làm việc"
        }).ToArray();

        db.NhanViens.AddRange(employees);
        await db.SaveChangesAsync();

        var hash = BCrypt.Net.BCrypt.HashPassword(password);
        db.TaiKhoans.AddRange(
            new TaiKhoan
            {
                TenDangNhap = AdminLogin,
                MatKhau = hash,
                MaNV = employees[0].MaNV,
                MaQuyen = admin.MaQuyen,
                TrangThai = "Hoạt động"
            },
            new TaiKhoan
            {
                TenDangNhap = ManagerLogin,
                MatKhau = hash,
                MaNV = employees[1].MaNV,
                MaQuyen = manager.MaQuyen,
                TrangThai = "Hoạt động"
            });

        for (var monthOffset = 0; monthOffset < 6; monthOffset++)
        {
            var month = firstMonth.AddMonths(monthOffset);

            for (var index = 0; index < employees.Length; index++)
            {
                var employee = employees[index];
                var attendanceDay = month.AddDays(8 + index % 10);

                if (attendanceDay < employee.NgayVaoLam)
                {
                    continue;
                }

                for (var day = 0; day <= index % 3; day++)
                {
                    var late = (index + day + monthOffset) % (3 + monthOffset) == 0;

                    db.ChamCongs.Add(new ChamCong
                    {
                        MaNV = employee.MaNV,
                        MaCa = shift.MaCa,
                        NgayChamCong = attendanceDay.AddDays(day),
                        GioVao = shift.GioBatDau.Add(TimeSpan.FromMinutes(late ? 15 : 0)),
                        GioRa = shift.GioKetThuc,
                        SoGioLam = late ? 7.75m : 8m,
                        TrangThai = late ? "Đi trễ" : "Đủ công"
                    });
                }

                if ((index + monthOffset) % 5 == 0)
                {
                    var leaveDay = month.AddDays(21);

                    db.NghiPheps.Add(new NghiPhep
                    {
                        MaNV = employee.MaNV,
                        MaLoaiNP = leaveType.MaLoaiNP,
                        TuNgay = leaveDay,
                        DenNgay = leaveDay,
                        TrangThai = (index + monthOffset) % 10 == 0
                            ? "Đã duyệt"
                            : "Chờ duyệt",
                        LyDo = "Dữ liệu mô phỏng"
                    });
                }
            }
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        Console.WriteLine(
            $"Tạo {employees.Length} hồ sơ mô phỏng. Đăng nhập bằng {AdminLogin} hoặc {ManagerLogin}.");
    }
}