using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services;
using Xunit;

namespace QuanLyNhanSu.Tests;

public class AiSensitiveDataFilterTests
{
    [Fact]
    public void FilterRewardReason_HasPermission_ReturnsReason()
    {
        // Arrange
        var item = new KhenThuongKyLuat
        {
            MaNV = 2,
            Loai = "Khen thưởng",
            LyDo = "Hoàn thành tốt công việc"
        };

        // Act
        var result = AiSensitiveDataFilter.FilterRewardReason(
            item, true);

        // Assert
        Assert.Equal("Hoàn thành tốt công việc", result);
    }
    [Theory]
    [InlineData("Khen thưởng", false)]
    [InlineData("Kỷ luật", true)]
    [InlineData("Kỷ luật", false)]
    [InlineData("Không xác định", true)]
    [InlineData("", true)]
    public void FilterRewardReason_RestrictedData_ReturnsNull(
        string loai,
        bool canViewRewardReason)
    {
        // Arrange
        var item = new KhenThuongKyLuat
        {
            MaNV = 2,
            Loai = loai,
            LyDo = "Thông tin cần bảo vệ"
        };

        // Act
        var result = AiSensitiveDataFilter.FilterRewardReason(
            item, canViewRewardReason);

        // Assert
        Assert.Null(result);
    }
    [Fact]
    public void FilterAmount_HasPermission_ReturnsAmount()
    {
        // Arrange
        decimal? amount = 1500000m;

        // Act
        var result = AiSensitiveDataFilter.FilterAmount(
            amount, true);

        // Assert
        Assert.Equal(amount, result);
    }
    [Fact]
    public void FilterAmount_NoPermission_ReturnsNull()
    {
        // Arrange
        decimal? amount = 1500000m;

        // Act
        var result = AiSensitiveDataFilter.FilterAmount(
            amount, false);

        // Assert
        Assert.Null(result);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FilterAmount_NullAmount_ReturnsNull(
        bool canViewSalary)
    {
        // Arrange
        decimal? amount = null;

        // Act
        var result = AiSensitiveDataFilter.FilterAmount(
            amount, canViewSalary);

        // Assert
        Assert.Null(result);
    }
}