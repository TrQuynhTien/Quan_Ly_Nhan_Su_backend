namespace QuanLyNhanSu.API.DTOs;

public sealed record HrAnalyticsOverview(
    string DataSource,
    string Scope,
    HrAnalyticsSummary Summary,
    IReadOnlyList<HrAnalyticsCount> Departments,
    IReadOnlyList<HrAnalyticsCount> Statuses,
    IReadOnlyList<HrAnalyticsMonth> Months);

public sealed record HrAnalyticsSummary(
    int EmployeeRecords,
    int ActiveEmployees,
    int DepartmentsWithEmployees,
    int PendingLeaveRequests);

public sealed record HrAnalyticsCount(string Label, int Count);

public sealed record HrAnalyticsMonth(
    int Year,
    int Month,
    int Hires,
    int AttendanceEntries,
    int LateEntries,
    int ApprovedLeaveRequests);