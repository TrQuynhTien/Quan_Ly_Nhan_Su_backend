using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyNhanSu.API.DTOs;
using QuanLyNhanSu.API.Services;

namespace QuanLyNhanSu.API.Controllers;

[ApiController]
[Route("api/hrm-analytics")]
[Authorize(Roles = "Quản trị viên,Nhân viên nhân sự,Kế toán,Trưởng phòng,Ban giám đốc")]
public sealed class HrmAnalyticsController(HrmAnalyticsService analytics) : ControllerBase
{
    [HttpGet("overview")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<HrAnalyticsOverview>> GetOverview(
        [FromQuery, Range(1, 12)] int months = 6,
        CancellationToken cancellationToken = default)
    {
        int? managerEmployeeId = null;

        if (User.IsInRole("Trưởng phòng"))
        {
            if (!int.TryParse(User.FindFirst("MaNV")?.Value, out var employeeId))
            {
                return Forbid();
            }

            managerEmployeeId = employeeId;
        }

        var nowInVietnam = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));

        var result = await analytics.GetOverviewAsync(
            managerEmployeeId,
            months,
            DateOnly.FromDateTime(nowInVietnam.DateTime),
            cancellationToken);

        if (result is null)
        {
            return Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Tài khoản Trưởng phòng chưa được gán phòng ban.");
        }

        return Ok(result);
    }
}