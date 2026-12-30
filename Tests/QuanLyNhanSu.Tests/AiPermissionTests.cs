using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services;
using Xunit;

namespace QuanLyNhanSu.Tests;

public class AiPermissionTests
{
    private readonly PhanQuyenService _phanQuyenService = new();

    [Theory]
    [InlineData("Quản trị viên", true)]
    [InlineData("Nhân viên nhân sự", true)]
    [InlineData("Kế toán", false)]
    [InlineData("Trưởng phòng", false)]
    [InlineData("Ban giám đốc", false)]
    [InlineData("Nhân viên", false)]
    public void CanViewRewardReason_ReturnsExpectedPermission(
        string tenQuyen,
        bool expected)
    {
        // Act
        bool actual = _phanQuyenService.CoQuyenXem(
            tenQuyen,
            "AI_XEM_LY_DO_KHEN_THUONG");

        // Assert
        Assert.Equal(expected, actual);
    }
    [Theory]
    [InlineData("Quản trị viên", true)]
    [InlineData("Nhân viên nhân sự", true)]
    [InlineData("Kế toán", false)]
    [InlineData("Trưởng phòng", false)]
    [InlineData("Ban giám đốc", false)]
    [InlineData("Nhân viên", false)]
    public void FilterRewardReason_ByRole_ReturnsExpectedData(
        string tenQuyen,
        bool expectedVisible)
    {
        // Arrange
        var item = new KhenThuongKyLuat
        {
            MaNV = 2,
            Loai = "Khen thưởng",
            LyDo = "Hoàn thành xuất sắc nhiệm vụ"
        };

        // Act
        bool hasPermission = _phanQuyenService.CoQuyenXem(
            tenQuyen,
            "AI_XEM_LY_DO_KHEN_THUONG");

        var result = AiSensitiveDataFilter.FilterRewardReason(
            item, hasPermission);

        // Assert
        if (expectedVisible)
            Assert.Equal(item.LyDo, result);
        else
            Assert.Null(result);
    }
    [Theory]
    [InlineData("Quản trị viên")]
    [InlineData("Nhân viên nhân sự")]
    [InlineData("Kế toán")]
    [InlineData("Trưởng phòng")]
    [InlineData("Ban giám đốc")]
    [InlineData("Nhân viên")]
    public void FilterDisciplineReason_AllRoles_ReturnsNull(
        string tenQuyen)
    {
        // Arrange
        var item = new KhenThuongKyLuat
        {
            MaNV = 2,
            Loai = "Kỷ luật",
            LyDo = "Thông tin kỷ luật cần bảo mật"
        };

        // Act
        bool hasPermission = _phanQuyenService.CoQuyenXem(
            tenQuyen,
            "AI_XEM_LY_DO_KHEN_THUONG");

        var result = AiSensitiveDataFilter.FilterRewardReason(
            item, hasPermission);

        // Assert
        Assert.Null(result);
    }
}