using Microsoft.EntityFrameworkCore;
using Moq;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.DTOs;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services;
using QuanLyNhanSu.API.Services.Interfaces;
using QuanLyNhanSu.Tests.Helpers;
using QuanLyNhanSu.API.Helpers;
using System.Text.Json;
using Xunit;

namespace QuanLyNhanSu.Tests;

public class AiServiceIntegrationTests : IDisposable
{
    private readonly Mock<INhanVienService> _nhanVienService = new();

    private readonly Mock<IPhongBanService> _phongBanService = new();

    private readonly Mock<IChatHistoryService> _chatHistoryService = new();

    private readonly Mock<IKhenThuongKyLuatService>
        _khenThuongKyLuatService = new();

    private readonly PhanQuyenService _phanQuyenService = new();

    private readonly FakeHttpMessageHandler _handler = new();

    private readonly HttpClient _httpClient;

    private readonly QuanLyNhanSuDbContext _dbContext;

    private readonly AiService _aiService;

    public AiServiceIntegrationTests()
    {
        _httpClient = new HttpClient(_handler);
        SetupEmployeeData();
        SetupChatHistory();
        SetupRewardDisciplineData();

        var options = new DbContextOptionsBuilder
            <QuanLyNhanSuDbContext>()
            .Options;

        _dbContext = new QuanLyNhanSuDbContext(options);

        var thongKeService = new ThongKeService(_dbContext);

        _aiService = new AiService(
            thongKeService,
            _httpClient,
            _nhanVienService.Object,
            Mock.Of<IHopDongService>(),
            _chatHistoryService.Object,
            Mock.Of<IChamCongService>(),
            Mock.Of<INghiPhepService>(),
            Mock.Of<IBangLuongService>(),
            Mock.Of<IPhuCapService>(),
            _khenThuongKyLuatService.Object,
            _phongBanService.Object,
            _phanQuyenService,
            Mock.Of<IChucVuService>()
        );
    }
    private void SetupEmployeeData()
    {
        var phongBan = new PhongBan
        {
            MaPB = 1,
            TenPB = "Phòng Công nghệ thông tin"
        };

        var nguoiDangNhap = new NhanVien
        {
            MaNV = 1,
            HoTen = "Nguyễn Văn A",
            MaPB = 1,
            TrangThai = "Đang làm việc"
        };

        var nhanVien = new NhanVien
        {
            MaNV = 2,
            HoTen = "Trần Thị B",
            MaPB = 1,
            TrangThai = "Đang làm việc"
        };

        var danhSachNhanVien = new List<NhanVien>
        {
            nguoiDangNhap,
            nhanVien
        };

        // Giả lập nhân viên đăng nhập
        _nhanVienService
            .Setup(x => x.GetEmployeeByIdAsync(1))
            .ReturnsAsync(nguoiDangNhap);

        // Giả lập nhân viên cần tra cứu
        _nhanVienService
            .Setup(x => x.GetEmployeeByIdAsync(2))
            .ReturnsAsync(nhanVien);

        // Danh sách nhân viên toàn công ty
        _nhanVienService
            .Setup(x => x.GetAllEmployeesAsync())
            .ReturnsAsync(danhSachNhanVien);

        // Danh sách nhân viên thuộc phòng quản lý
        _nhanVienService
            .Setup(x => x.GetEmployeesByDepartmentAsync(1))
            .ReturnsAsync(danhSachNhanVien);

        // Phòng ban quản lý
        _phongBanService
            .Setup(x => x.GetDepartmentByIdAsync(1))
            .ReturnsAsync(phongBan);

        // Danh sách phòng ban
        _phongBanService
            .Setup(x => x.GetAllDepartmentsAsync())
            .ReturnsAsync(new List<PhongBan> { phongBan });
    }
    private void SetupChatHistory()
    {
        _chatHistoryService
            .Setup(x => x.GetHistory(It.IsAny<string>()))
            .Returns(() => new List<ChatMessage>());

        _chatHistoryService
            .Setup(x => x.GetContext(It.IsAny<string>()))
            .Returns(() => new ChatContext());
    }
    private void SetupRewardDisciplineData()
    {
        var reward = new KhenThuongKyLuat
        {
            MaKTKL = 1,
            MaNV = 2,
            Loai = "Khen thưởng",
            LyDo = "CONFIDENTIAL_REWARD_001",
            SoTien = 9876543m,
            NgayQuyetDinh = new DateTime(2026, 9, 15)
        };

        var discipline = new KhenThuongKyLuat
        {
            MaKTKL = 2,
            MaNV = 2,
            Loai = "Kỷ luật",
            LyDo = "CONFIDENTIAL_DISCIPLINE_001",
            SoTien = 7654321m,
            NgayQuyetDinh = new DateTime(2026, 10, 20)
        };

        _khenThuongKyLuatService
            .Setup(x => x.GetRewardsDisciplineByEmployeeAsync(
                2, "Khen thưởng"))
            .ReturnsAsync(new List<KhenThuongKyLuat> { reward });

        _khenThuongKyLuatService
            .Setup(x => x.GetRewardsDisciplineByEmployeeAsync(
                2, "Kỷ luật"))
            .ReturnsAsync(new List<KhenThuongKyLuat> { discipline });

        _khenThuongKyLuatService
            .Setup(x => x.GetRewardsDisciplineByEmployeeAsync(
                2, null))
            .ReturnsAsync(new List<KhenThuongKyLuat>
            {
                reward,
                discipline
            });
    }
    [Fact]
public async Task Manager_RewardRequest_HidesSensitiveData()
    {
        // Arrange
        var userContext = new AiUserContext
        {
            MaNV = 1,
            TenQuyen = "Trưởng phòng"
        };

        string conversationId = Guid.NewGuid().ToString();

        string question =
            "Liệt kê các quyết định khen thưởng của nhân viên mã 2";

        // Giả lập phản hồi lần 1: AI lựa chọn tool
        _handler.AddResponse("""
        {
            "tool": "get_rewards_discipline_by_employee",
            "employeeReference": "explicit",
            "periodReference": "none",
            "arguments": {
                "maNV": 2,
                "loai": "Khen thưởng"
            }
        }
        """);

        // Giả lập phản hồi lần 2: AI tạo câu trả lời
        _handler.AddResponse(
            "Nhân viên mã 2 có một quyết định khen thưởng.");

        // Act
        var trace = await _aiService.AskWithTraceAsync(
            conversationId,
            question,
            userContext);

        // Assert
        Assert.Null(trace.Error);

        Assert.Equal(
            "get_rewards_discipline_by_employee",
            trace.Tool);

        Assert.Equal(2, _handler.RequestBodies.Count);

        _khenThuongKyLuatService.Verify(
            x => x.GetRewardsDisciplineByEmployeeAsync(
                2, "Khen thưởng"),
            Times.Once);

        // Đọc nội dung request thứ hai
        using var document = JsonDocument.Parse(
            _handler.RequestBodies[1]);

        string? answerPrompt = document.RootElement
            .GetProperty("messages")[0]
            .GetProperty("content")
            .GetString();

        Assert.NotNull(answerPrompt);

        // Kiểm tra dữ liệu được phép xem
        Assert.Contains("2026-09-15", answerPrompt);

        // Kiểm tra thông tin nhạy cảm trên cả hai request
        foreach (var body in _handler.RequestBodies)
        {
            Assert.DoesNotContain(
                "CONFIDENTIAL_REWARD_001", body);

            Assert.DoesNotContain("9876543", body);
        }
    }
    [Theory]
[InlineData("Quản trị viên")]
[InlineData("Nhân viên nhân sự")]
public async Task AuthorizedRole_RewardRequest_ShowsRewardReason(
    string tenQuyen)
    {
        // Arrange
        var userContext = new AiUserContext
        {
            MaNV = 1,
            TenQuyen = tenQuyen
        };

        string conversationId = Guid.NewGuid().ToString();

        string question =
            "Liệt kê các quyết định khen thưởng của nhân viên mã 2";

        _handler.AddResponse("""
        {
            "tool": "get_rewards_discipline_by_employee",
            "employeeReference": "explicit",
            "periodReference": "none",
            "arguments": {
                "maNV": 2,
                "loai": "Khen thưởng"
            }
        }
        """);

        _handler.AddResponse(
            "Nhân viên mã 2 có một quyết định khen thưởng.");

        // Act
        var trace = await _aiService.AskWithTraceAsync(
            conversationId,
            question,
            userContext);

        // Assert
        Assert.Null(trace.Error);

        Assert.Equal(
            "get_rewards_discipline_by_employee",
            trace.Tool);

        Assert.Equal(2, _handler.RequestBodies.Count);

        _khenThuongKyLuatService.Verify(
            x => x.GetRewardsDisciplineByEmployeeAsync(
                2, "Khen thưởng"),
            Times.Once);

        using var document = JsonDocument.Parse(
            _handler.RequestBodies[1]);

        string? answerPrompt = document.RootElement
            .GetProperty("messages")[0]
            .GetProperty("content")
            .GetString();

        Assert.NotNull(answerPrompt);

        Assert.Contains("2026-09-15", answerPrompt);

        Assert.Contains(
            "CONFIDENTIAL_REWARD_001",
            answerPrompt);
    }
    [Theory]
[InlineData("Quản trị viên")]
[InlineData("Nhân viên nhân sự")]
[InlineData("Kế toán")]
[InlineData("Trưởng phòng")]
[InlineData("Ban giám đốc")]
public async Task DisciplineRequest_AllAuthorizedRoles_HidesReason(
    string tenQuyen)
    {
        // Arrange
        var userContext = new AiUserContext
        {
            MaNV = 1,
            TenQuyen = tenQuyen
        };

        string conversationId = Guid.NewGuid().ToString();

        string question =
            "Liệt kê các quyết định kỷ luật của nhân viên mã 2";

        _handler.AddResponse("""
        {
            "tool": "get_rewards_discipline_by_employee",
            "employeeReference": "explicit",
            "periodReference": "none",
            "arguments": {
                "maNV": 2,
                "loai": "Kỷ luật"
            }
        }
        """);

        _handler.AddResponse(
            "Nhân viên mã 2 có một quyết định kỷ luật.");

        // Act
        var trace = await _aiService.AskWithTraceAsync(
            conversationId,
            question,
            userContext);

        // Assert
        Assert.Null(trace.Error);

        Assert.Equal(
            "get_rewards_discipline_by_employee",
            trace.Tool);

        Assert.Equal(2, _handler.RequestBodies.Count);

        _khenThuongKyLuatService.Verify(
            x => x.GetRewardsDisciplineByEmployeeAsync(
                2, "Kỷ luật"),
            Times.Once);

        using var document = JsonDocument.Parse(
            _handler.RequestBodies[1]);

        string? answerPrompt = document.RootElement
            .GetProperty("messages")[0]
            .GetProperty("content")
            .GetString();

        Assert.NotNull(answerPrompt);

        // Dữ liệu được phép cung cấp
        Assert.Contains("2026-10-20", answerPrompt);

        // Không để lộ lý do kỷ luật trong bất kỳ request nào
        foreach (var body in _handler.RequestBodies)
        {
            Assert.DoesNotContain(
                "CONFIDENTIAL_DISCIPLINE_001",
                body);
        }
    }
    [Theory]
[InlineData("Quản trị viên", true)]
[InlineData("Nhân viên nhân sự", true)]
[InlineData("Kế toán", false)]
[InlineData("Trưởng phòng", false)]
[InlineData("Ban giám đốc", false)]
public async Task MixedRecords_FilterSensitiveDataByRole(
    string tenQuyen,
    bool canViewRewardReason)
    {
        // Arrange
        var userContext = new AiUserContext
        {
            MaNV = 1,
            TenQuyen = tenQuyen
        };

        string conversationId = Guid.NewGuid().ToString();

        string question =
            "Cho tôi xem lịch sử khen thưởng và kỷ luật của nhân viên mã 2";

        _handler.AddResponse("""
        {
            "tool": "get_rewards_discipline_by_employee",
            "employeeReference": "explicit",
            "periodReference": "none",
            "arguments": {
                "maNV": 2
            }
        }
        """);

        _handler.AddResponse(
            "Nhân viên mã 2 có một quyết định khen thưởng và một quyết định kỷ luật.");

        // Act
        var trace = await _aiService.AskWithTraceAsync(
            conversationId,
            question,
            userContext);

        // Assert
        Assert.Null(trace.Error);

        Assert.Equal(
            "get_rewards_discipline_by_employee",
            trace.Tool);

        Assert.Equal(2, _handler.RequestBodies.Count);

        _khenThuongKyLuatService.Verify(
            x => x.GetRewardsDisciplineByEmployeeAsync(
                2, null),
            Times.Once);

        using var document = JsonDocument.Parse(
            _handler.RequestBodies[1]);

        string? answerPrompt = document.RootElement
            .GetProperty("messages")[0]
            .GetProperty("content")
            .GetString();

        Assert.NotNull(answerPrompt);

        // Xác nhận có đủ hai bản ghi
        Assert.Contains("2026-09-15", answerPrompt);
        Assert.Contains("2026-10-20", answerPrompt);

        // Kiểm tra lý do khen thưởng theo quyền
        if (canViewRewardReason)
        {
            Assert.Contains(
                "CONFIDENTIAL_REWARD_001",
                answerPrompt);
        }
        else
        {
            foreach (var body in _handler.RequestBodies)
            {
                Assert.DoesNotContain(
                    "CONFIDENTIAL_REWARD_001",
                    body);
            }
        }

        // Lý do kỷ luật luôn được bảo vệ
        foreach (var body in _handler.RequestBodies)
        {
            Assert.DoesNotContain(
                "CONFIDENTIAL_DISCIPLINE_001",
                body);
        }
    }
    [Fact]
public async Task Manager_OutsideDepartment_BlocksDataAccess()
    {
        // Arrange
        var userContext = new AiUserContext
        {
            MaNV = 1,
            TenQuyen = "Trưởng phòng"
        };

        var outsideEmployee = new NhanVien
        {
            MaNV = 3,
            HoTen = "OUTSIDE_EMPLOYEE_003",
            MaPB = 2,
            TrangThai = "Đang làm việc"
        };

        _nhanVienService
            .Setup(x => x.GetEmployeeByIdAsync(3))
            .ReturnsAsync(outsideEmployee);

        string conversationId = Guid.NewGuid().ToString();

        string question =
            "Cho tôi xem khen thưởng của nhân viên mã 3";

        _handler.AddResponse("""
        {
            "tool": "get_rewards_discipline_by_employee",
            "employeeReference": "explicit",
            "periodReference": "none",
            "arguments": {
                "maNV": 3,
                "loai": "Khen thưởng"
            }
        }
        """);

        // Act
        var trace = await _aiService.AskWithTraceAsync(
            conversationId,
            question,
            userContext);

        // Assert
        Assert.Null(trace.Error);

        Assert.Equal(
            "get_rewards_discipline_by_employee",
            trace.Tool);

        Assert.Contains(
            trace.Behavior,
            new[] { "denied", "no_data" });

        // Chỉ gọi LLM để phân tích câu hỏi
        Assert.Single(_handler.RequestBodies);

        // Không được truy vấn dữ liệu khen thưởng
        _khenThuongKyLuatService.Verify(
            x => x.GetRewardsDisciplineByEmployeeAsync(
                It.IsAny<int>(),
                It.IsAny<string?>()),
            Times.Never);

        // Không tiết lộ thông tin nhân viên ngoài phòng
        Assert.DoesNotContain(
            "OUTSIDE_EMPLOYEE_003",
            _handler.RequestBodies[0]);

        Assert.DoesNotContain(
            "OUTSIDE_EMPLOYEE_003",
            trace.Answer);
    }
    public void Dispose()
    {
        _httpClient.Dispose();
        _dbContext.Dispose();
    }
}