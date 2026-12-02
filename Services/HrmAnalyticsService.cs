using Microsoft.EntityFrameworkCore;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.DTOs;

namespace QuanLyNhanSu.API.Services;

public sealed class HrmAnalyticsService(QuanLyNhanSuDbContext db)
{
    public async Task<HrAnalyticsOverview?> GetOverviewAsync(
        int? managerEmployeeId,
        int months,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var employees = db.NhanViens.AsNoTracking();

        if (managerEmployeeId.HasValue)
        {
            var departmentId = await employees
                .Where(employee => employee.MaNV == managerEmployeeId.Value)
                .Select(employee => employee.MaPB)
                .SingleOrDefaultAsync(cancellationToken);

            if (!departmentId.HasValue)
            {
                return null;
            }

            employees = employees.Where(employee => employee.MaPB == departmentId);
        }

        var employeeGroups = await (
            from employee in employees
            join department in db.PhongBans
                on employee.MaPB equals (int?)department.MaPB into departments
            from department in departments.DefaultIfEmpty()
            group employee by new
            {
                employee.MaPB,
                Name = (string?)department!.TenPB,
                employee.TrangThai
            } into groupRow
            select new
            {
                groupRow.Key.MaPB,
                groupRow.Key.Name,
                Status = groupRow.Key.TrangThai,
                Count = groupRow.Count()
            }
        ).ToListAsync(cancellationToken);

        var departmentCounts = employeeGroups
            .GroupBy(row => new { row.MaPB, row.Name })
            .Select(group => new HrAnalyticsCount(
                group.Key.Name ?? "Chưa phân phòng ban",
                group.Sum(row => row.Count)))
            .OrderByDescending(row => row.Count)
            .ThenBy(row => row.Label)
            .ToArray();

        var statusCounts = employeeGroups
            .GroupBy(row => string.IsNullOrWhiteSpace(row.Status)
                ? "Chưa có trạng thái"
                : row.Status)
            .Select(group => new HrAnalyticsCount(
                group.Key,
                group.Sum(row => row.Count)))
            .OrderByDescending(row => row.Count)
            .ThenBy(row => row.Label)
            .ToArray();

        var start = new DateTime(today.Year, today.Month, 1).AddMonths(1 - months);
        var end = today.ToDateTime(TimeOnly.MinValue).AddDays(1);

        var employeeIds = employees.Select(employee => employee.MaNV);
        var leaveRequests = db.NghiPheps
            .Where(leave => employeeIds.Contains(leave.MaNV));

        var pending = await leaveRequests.CountAsync(
            leave => leave.TrangThai == "Chờ duyệt",
            cancellationToken);

        var hires = await employees
            .Where(employee => employee.NgayVaoLam >= start && employee.NgayVaoLam < end)
            .GroupBy(employee => new { employee.NgayVaoLam.Year, employee.NgayVaoLam.Month })
            .Select(group => new { group.Key.Year, group.Key.Month, Count = group.Count() })
            .ToDictionaryAsync(row => (row.Year, row.Month), row => row.Count, cancellationToken);

        var attendance = await db.ChamCongs
            .Where(entry => employeeIds.Contains(entry.MaNV)
                && entry.NgayChamCong >= start
                && entry.NgayChamCong < end)
            .GroupBy(entry => new { entry.NgayChamCong.Year, entry.NgayChamCong.Month })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Count = group.Count(),
                Late = group.Sum(entry => entry.TrangThai == "Đi trễ" ? 1 : 0)
            })
            .ToDictionaryAsync(row => (row.Year, row.Month), cancellationToken);

        var approvedLeaves = await leaveRequests
            .Where(leave => leave.TrangThai == "Đã duyệt"
                && leave.TuNgay >= start
                && leave.TuNgay < end)
            .GroupBy(leave => new { leave.TuNgay.Year, leave.TuNgay.Month })
            .Select(group => new { group.Key.Year, group.Key.Month, Count = group.Count() })
            .ToDictionaryAsync(row => (row.Year, row.Month), row => row.Count, cancellationToken);

        var history = Enumerable.Range(0, months).Select(offset =>
        {
            var month = start.AddMonths(offset);
            var key = (month.Year, month.Month);
            var attendanceMonth = attendance.GetValueOrDefault(key);

            return new HrAnalyticsMonth(
                month.Year,
                month.Month,
                hires.GetValueOrDefault(key),
                attendanceMonth?.Count ?? 0,
                attendanceMonth?.Late ?? 0,
                approvedLeaves.GetValueOrDefault(key));
        }).ToArray();

        return new HrAnalyticsOverview(
            AnalyticsDemoDatabase.IsDemo(db.Database.GetConnectionString()) ? "hrm-demo" : "hrm",
            managerEmployeeId.HasValue ? "department" : "company",
            new HrAnalyticsSummary(
                employeeGroups.Sum(row => row.Count),
                statusCounts.Where(row => row.Label == "Đang làm việc").Sum(row => row.Count),
                employeeGroups.Where(row => row.Name != null).Select(row => row.MaPB).Distinct().Count(),
                pending),
            departmentCounts,
            statusCounts,
            history);
    }
}