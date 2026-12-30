using QuanLyNhanSu.API.Models;

namespace QuanLyNhanSu.API.Services;

public static class AiSensitiveDataFilter
{
    public static string? FilterRewardReason(
        KhenThuongKyLuat item,
        bool canViewRewardReason)
    {
        if (!canViewRewardReason)
            return null;

        if (item.Loai != "Khen thưởng")
            return null;

        return item.LyDo;
    }

    public static decimal? FilterAmount(
        decimal? amount,
        bool canViewSalary)
    {
        if (!canViewSalary)
            return null;

        return amount;
    }
}