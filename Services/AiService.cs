using System.Text;
using System.Linq;
using System.Text.Json;
using QuanLyNhanSu.API.DTOs;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;
using QuanLyNhanSu.API.Helpers;
using System.Diagnostics;

namespace QuanLyNhanSu.API.Services
{
    public class AiService
    {
        private readonly ThongKeService _thongKeService;
        private readonly HttpClient _httpClient;
        private readonly INhanVienService _nhanVienService;
        private readonly IHopDongService _hopDongService;
        private readonly IChatHistoryService _chatHistoryService;
        private readonly IChamCongService _chamCongService;
        private readonly INghiPhepService _nghiPhepService;
        private readonly IBangLuongService _bangLuongService;
        private readonly IPhuCapService _phuCapService;
        private readonly IKhenThuongKyLuatService _khenThuongKyLuatService;
        private readonly IPhongBanService _phongBanService;
        private readonly PhanQuyenService _phanQuyenService;
        private readonly IChucVuService _chucVuService;

        public AiService(
            ThongKeService thongKeService,
            HttpClient httpClient,
            INhanVienService nhanVienService,
            IHopDongService hopDongService,
            IChatHistoryService chatHistoryService,
            IChamCongService chamCongService,
            INghiPhepService nghiPhepService,
            IBangLuongService bangLuongService,
            IPhuCapService phuCapService,
            IKhenThuongKyLuatService khenThuongKyLuatService,
            IPhongBanService phongBanService,
            PhanQuyenService phanQuyenService,
            IChucVuService chucVuService
            )
        {
            _thongKeService = thongKeService;
            _httpClient = httpClient;
            _nhanVienService = nhanVienService;
            _hopDongService = hopDongService;
            _chatHistoryService = chatHistoryService;
            _chamCongService = chamCongService;
            _nghiPhepService = nghiPhepService;
            _bangLuongService = bangLuongService;
            _phuCapService = phuCapService;
            _khenThuongKyLuatService = khenThuongKyLuatService;
            _phongBanService = phongBanService;
            _phanQuyenService = phanQuyenService;
            _chucVuService = chucVuService;
        }
        private string? GetRequiredPermission(string tool)
        {
            return tool switch
            {
                "get_employee_by_name" or 
                "get_employees_by_department" or
                "get_employees_by_position" or
                "get_employees_by_status" or 
                "search_employees" => "NHAN_VIEN",

                "get_contracts_by_employee" or 
                "get_expiring_contracts" => "HOP_DONG",

                "get_attendance" or 
                "get_attendance_by_employee" => "CHAM_CONG",

                "get_leave" or
                "get_leaves_by_employee" => "NGHI_PHEP",

                "get_payroll" or
                "get_payroll_by_employee" => "BANG_LUONG",

                "get_allowances_by_employee" => "PHU_CAP",

                "get_rewards_discipline_by_employee" => "KHEN_THUONG_KY_LUAT",

                "get_overview" or
                "get_employees_by_department_summary" or
                "get_employees_by_position_summary" or
                "get_employees_by_status_summary" => "BAO_CAO",

                _ => null
            };
        }
        private static object BuildEmployeeData(NhanVien nhanVien, List<PhongBan> danhSachPhongBanDuocPhepXem)
        {
            PhongBan? phongBan = danhSachPhongBanDuocPhepXem
                .FirstOrDefault(x => x.MaPB == nhanVien.MaPB);
            return new
            {
                MaNV = nhanVien.MaNV,
                HoTen = nhanVien.HoTen,
                NgayVaoLam = nhanVien.NgayVaoLam,
                MaPB = nhanVien.MaPB,
                TenPB = phongBan?.TenPB,
                MaCV = nhanVien.MaCV,
                TrangThai = nhanVien.TrangThai
            };
        }
        private static bool IsCompanyWideTool(string tool)
        {
            return tool is
                "get_overview" or
                "get_attendance" or
                "get_leave" or
                "get_payroll" or
                "get_expiring_contracts" or
                "get_employees_by_department_summary" or
                "get_employees_by_position_summary" or
                "get_employees_by_status_summary";
        }
        private static int? GetIntArgument( Dictionary<string, JsonElement> arguments, string key)
        {
            if(!arguments.TryGetValue(key, out JsonElement element))
            {
                return null;
            }
            if(element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out int number))
            {
                return number;
            }
            if(element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out int parseNumber))
            {
                return parseNumber;
            }
            return null;
        }
        private static string? GetStringArgument (Dictionary<string, JsonElement> arguments, string key)
        {
            if(!arguments.TryGetValue(key, out JsonElement element))
            {
                return null;
            }
            if(element.ValueKind != JsonValueKind.String)
            {
                return null;
            }
            string? value = element.GetString();
            if(String.IsNullOrWhiteSpace(value))
            {
                return null;
            }
            return value.Trim();
        }
        private static object BuildAttendanceSummary(List<ChamCong> danhSach)
        {
            var nhomTheoNgay = danhSach
                .GroupBy(x => x.NgayChamCong.Date)
                .ToList();

            int soNgayDiTre = nhomTheoNgay.Count(g =>
                g.Any(x => string.Equals(
                    x.TrangThai?.Trim(),
                    "Đi trễ",
                    StringComparison.OrdinalIgnoreCase)));

            int soNgayDuCong = nhomTheoNgay.Count(g =>
                g.All(x => string.Equals(
                    x.TrangThai?.Trim(),
                    "Đủ công",
                    StringComparison.OrdinalIgnoreCase)));

            return new
            {
                TongSoBanGhi = danhSach.Count,
                SoNgayChamCong = nhomTheoNgay.Count,
                SoNgayDuCong = soNgayDuCong,
                SoNgayDiTre = soNgayDiTre
            };
        }
        private (int? MaNV, string? Error, string? Behavior) ResolveEmployee(
            Dictionary<string, JsonElement> arguments,
            List<NhanVien> danhSachNhanVienDuocPhepXem,
            List<PhongBan> danhSachPhongBanDuocPhepXem)
        {
            int? maNV = GetIntArgument(arguments, "maNV");
            if(arguments.ContainsKey("maNV"))
            {
                if(maNV == null || maNV <= 0)
                    return (null, "Mã nhân viên không hợp lệ", "clarify");
                NhanVien? nhanVienTheoMa = danhSachNhanVienDuocPhepXem
                    .FirstOrDefault ( x => x.MaNV == maNV);
                if(nhanVienTheoMa == null)
                    return (null, "Không tìm thấy nhân viên", "no_data");
                string? hoTenArg = GetStringArgument(arguments, "hoTen");
                if(hoTenArg != null)
                {
                    string tenYeuCau = TextNormalizer.NormalizeText (hoTenArg);
                    string tenThucTe = TextNormalizer.NormalizeText (nhanVienTheoMa.HoTen);
                    if (!tenThucTe.Contains(tenYeuCau))
                        return (null, "Mã và tên nhân viên không khớp", "clarify");
                }
                if(arguments.ContainsKey("maPB") || arguments.ContainsKey("tenPB"))
                {
                    var phongBan = ResolveDepartment(arguments, danhSachPhongBanDuocPhepXem);
                    if(phongBan.MaPB == null || phongBan.Error !=null)
                        return (null, phongBan.Error ?? "Không xác định được phòng ban", phongBan.Behavior);
                    if(nhanVienTheoMa.MaPB != phongBan.MaPB)
                    {
                        return (null, "Nhân viên không thuộc phòng ban được yêu cầu", "no_data");
                    }
                }
                return (nhanVienTheoMa.MaNV, null, null);
            }
            string? hoTen = GetStringArgument(arguments, "hoTen");
            bool coPhongBan = arguments.ContainsKey("maPB") || arguments.ContainsKey("tenPB");
            if(hoTen == null)
                return (null, "Thiếu tên nhân viên", "clarify");
            string tuKhoa = TextNormalizer.NormalizeText(hoTen);
            if(string.IsNullOrWhiteSpace(tuKhoa))
                return (null, "Tên nhân viên không hợp lệ", "clarify");
            List<NhanVien> nhanViens = danhSachNhanVienDuocPhepXem
                .Where(x => TextNormalizer.NormalizeText(x.HoTen) == tuKhoa)
                .ToList();
            if(nhanViens.Count == 0)
            {
                nhanViens = danhSachNhanVienDuocPhepXem
                    .Where(x => TextNormalizer.NormalizeText(x.HoTen).Contains(tuKhoa))
                    .ToList();
            }
            if(nhanViens.Count == 0)
                return (null, $"Không tìm thấy nhân viên tên {hoTen}", "no_data");
            if(!coPhongBan)
            {
                if(nhanViens.Count == 1)
                    return (nhanViens[0].MaNV, null, null);
                return (null, $"Có nhiều nhân viên tên {hoTen}, hãy cung cấp thêm mã nhân viên hoặc phòng ban", "clarify");
            }
            var result = ResolveDepartment(arguments, danhSachPhongBanDuocPhepXem);
            if(result.MaPB == null)
            {
                return (null, result.Error ?? "Không xác định được phòng ban",  result.Behavior);
            }
            int maPB = result.MaPB.Value;
            List<NhanVien> nhanVienPhongBan =  nhanViens
                .Where(x => x.MaPB == maPB)
                .ToList();
            if(nhanVienPhongBan.Count == 0)
                return (null, $"Không tìm thấy nhân viên tên {hoTen} thuộc phòng ban này", "no_data");
            if(nhanVienPhongBan.Count > 1)
                return (null, $"Có nhiều nhân viên tên {hoTen} cùng thuộc phòng ban này", "clarify");
            return (nhanVienPhongBan[0].MaNV, null, null);
        }
        private static void SetBehavior(
            AiEvaluationTraceDto? trace,
            string behavior)
        {
            if(trace == null)
                return;
            trace.Behavior = behavior;
        }
        private (int? MaPB, string? Error, string? Behavior) ResolveDepartment(
            Dictionary<string, JsonElement> arguments,
            List<PhongBan> danhSachPhongBanDuocPhepXem)
        {
            int? maPB = GetIntArgument(arguments, "maPB");

            if(arguments.ContainsKey("maPB"))
            {
                if(maPB == null || maPB <= 0)
                    return (null, "Mã phòng ban không hợp lệ", "clarify");

                var phongBan = danhSachPhongBanDuocPhepXem
                    .FirstOrDefault(x => x.MaPB == maPB);

                if(phongBan == null)
                    return (null, "Không tìm thấy phòng ban", "no_data");

                return (phongBan.MaPB, null, null);
            }

            string? tenPB = GetStringArgument(arguments, "tenPB");

            if(arguments.ContainsKey("tenPB"))
            {
                if(tenPB == null)
                    return (null, "Tên phòng ban không hợp lệ", "clarify");

                string keyword = TextNormalizer.NormalizeDepartmentName(tenPB);

                if(string.IsNullOrWhiteSpace(keyword))
                    return (null, "Tên phòng ban không hợp lệ", "clarify");

                var exactMatches = danhSachPhongBanDuocPhepXem
                    .Where(x => TextNormalizer.NormalizeDepartmentName(x.TenPB) == keyword)
                    .ToList();

                if(exactMatches.Count == 1)
                    return (exactMatches[0].MaPB, null, null);

                if(exactMatches.Count > 1)
                    return (null, "Có nhiều phòng ban trùng tên", "clarify");

                var partialMatches = danhSachPhongBanDuocPhepXem
                    .Where(x => TextNormalizer.NormalizeDepartmentName(x.TenPB).Contains(keyword))
                    .ToList();

                if(partialMatches.Count == 1)
                    return (partialMatches[0].MaPB, null, null);

                if(partialMatches.Count > 1)
                    return (null, "Có nhiều phòng ban phù hợp, vui lòng nhập rõ hơn", "clarify");

                return (null, "Không tìm thấy phòng ban phù hợp", "no_data");
            }

            return (null, "Thiếu thông tin phòng ban", "clarify");
        }
        /*
        Khởi tạo đối tượng trace và bắt đầu đo thời gian.
        Gọi AskAsync để xử lý câu hỏi, đồng thời truyền trace
        để ghi nhận thông tin trong quá trình xử lý AI.
        Kiểm tra lỗi AI và xử lý ngoại lệ nếu có.
        Dừng đồng hồ, lưu thời gian phản hồi dù thành công hay thất bại.
        Trả về đối tượng trace phục vụ đánh giá.
        */
        public async Task<AiEvaluationTraceDto> AskWithTraceAsync(string conversationId, string question, AiUserContext userContext)
        {
            var trace = new AiEvaluationTraceDto();
            var stopwatch = Stopwatch.StartNew();

            try
            {
                trace.Answer = await AskAsync(conversationId, question, userContext, trace);

                if (IsAiError(trace.Answer))
                {
                    trace.Error = trace.Answer;
                }
                else if (trace.Tool == null && trace.Behavior == null)
                {
                    trace.Error = trace.Answer;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Evaluation error: {ex.Message}");
                trace.Error = "Lỗi khi thực thi AI Assistant.";
            }
            finally
            {
                stopwatch.Stop();
                trace.ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds;
                trace.EstimatedCostUsd = CalculateEstimatedCostUsd(trace);
            }

            return trace;
        }
        private static void SetResolvedArgument<T>(AiEvaluationTraceDto? trace, string key, T value)
        {
            if (trace == null)
                return;

            trace.ResolvedArguments[key] =
                JsonSerializer.SerializeToElement(value);
        }
        public async Task<string> AskAsync(string conversationId, string question, AiUserContext userContext, AiEvaluationTraceDto? trace = null)
        {
            if (string.IsNullOrWhiteSpace(question))
            {
                return "Vui lòng nhập câu hỏi.";
            }
            bool coQuyenXem =_phanQuyenService.CoQuyenXem(userContext.TenQuyen, "AI");
            if(!coQuyenXem)
            {
                SetBehavior(trace, "denied");
                return "Bạn không có quyền sử dụng AI Assistant";
            }

            NhanVien? nguoiDangNhap = await _nhanVienService.GetEmployeeByIdAsync(userContext.MaNV);
            if(nguoiDangNhap == null)
                return "Không xác định được thông tin người đăng nhập";
            userContext.MaPB = nguoiDangNhap.MaPB;
            if(userContext.TenQuyen == "Trưởng phòng" && (userContext.MaPB == null || userContext.MaPB <= 0))
                return "Không xác định được phòng ban quản lý";
            var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return "Chưa cấu hình OPENAI_API_KEY.";
            }
            List<ChatMessage> history =
                _chatHistoryService.GetHistory(conversationId);
            ChatContext context = _chatHistoryService.GetContext(conversationId);

            string historyText = string.Join(
                "\n",
                history.Select(x => $"{x.Role}: {x.Content}")
            );

            _chatHistoryService.AddMessage(
                conversationId,
                new ChatMessage
                {
                    Role = "user",
                    Content = question
                }
            );

            List<PhongBan> danhSachPhongBanDuocPhepXem;
            if(userContext.TenQuyen == "Trưởng phòng" && userContext.MaPB is int maPBQuanLy)
            {
                PhongBan? phongBan = await _phongBanService.GetDepartmentByIdAsync(maPBQuanLy);
                if(phongBan == null)
                    return "Không tìm thấy phòng ban tương ứng";
                danhSachPhongBanDuocPhepXem = new List<PhongBan>();
                danhSachPhongBanDuocPhepXem.Add(phongBan);
            }
            else if(userContext.TenQuyen is "Quản trị viên" or
                "Nhân viên nhân sự" or 
                "Kế toán" or 
                "Ban giám đốc")
            {
                danhSachPhongBanDuocPhepXem = await _phongBanService.GetAllDepartmentsAsync();
            }
            else
            {
                danhSachPhongBanDuocPhepXem = new List<PhongBan>();
            }
            string danhSachPhongBanJson = JsonSerializer.Serialize(danhSachPhongBanDuocPhepXem
                .Select(x => new {x.MaPB, x.TenPB}));
            List<NhanVien> danhSachNhanVienDuocPhepXem;
            if(userContext.TenQuyen == "Trưởng phòng" && userContext.MaPB is int maPhongBanQuanLy)
                danhSachNhanVienDuocPhepXem = await _nhanVienService.GetEmployeesByDepartmentAsync(maPhongBanQuanLy);
            else if(userContext.TenQuyen is 
                "Quản trị viên" or 
                "Nhân viên nhân sự" or 
                "Kế toán" or 
                "Ban giám đốc")
                danhSachNhanVienDuocPhepXem = await _nhanVienService. GetAllEmployeesAsync();
            else
                danhSachNhanVienDuocPhepXem = new List<NhanVien>();
            string danhSachNhanVienJson = JsonSerializer.Serialize(danhSachNhanVienDuocPhepXem
                .Select(x => new {x.MaNV, x.HoTen, x.MaPB}));
            string danhSachTrangThaiJson = JsonSerializer.Serialize(danhSachNhanVienDuocPhepXem
                .Select(x => x.TrangThai)
                .Distinct());

            var prompt = $$$"""
                Bạn là bộ phân tích yêu cầu của AI Assistant trong hệ thống quản lý nhân sự.

                NHIỆM VỤ
                1. Hiểu câu hỏi hiện tại và lịch sử hội thoại.
                2. Chọn chính xác MỘT tool phù hợp.
                3. Xác định nguồn tham chiếu nhân viên (employeeReference).
                4. Xác định nguồn tham chiếu thời gian (periodReference).
                5. Trích xuất đầy đủ điều kiện truy vấn.
                6. Đối chiếu nhân viên, phòng ban và trạng thái với dữ liệu tham chiếu do Backend cung cấp.
                7. Hiểu các câu hỏi tiếp nối, thay đổi đối tượng, thay đổi kỳ dữ liệu và thay đổi chức năng.

                Chỉ trả về JSON hợp lệ. Không trực tiếp trả lời câu hỏi.

                I. DANH SÁCH TOOL

                1. Tổng quan và thống kê
                - get_overview: Thống kê tổng quan nhân sự toàn công ty.
                    Tool này cung cấp các thông tin:
                    + Tổng số nhân viên.
                    + Tổng số nhân viên đang làm việc.
                    + Tổng số phòng ban.
                    + Tổng số đơn nghỉ phép đang chờ duyệt.

                    Sử dụng khi người dùng hỏi số lượng của một
                    hoặc nhiều chỉ tiêu trên trong phạm vi toàn công ty,
                    không yêu cầu danh sách chi tiết, không có điều kiện
                    lọc bổ sung và không giới hạn theo kỳ thời gian.

                    Các từ "hiện tại", "hiện có", "bây giờ"
                    khi hỏi số liệu tổng quan không đồng nghĩa
                    với yêu cầu thống kê theo tháng hiện tại.

                    Không sử dụng tool này khi người dùng yêu cầu
                    thống kê theo từng nhóm, theo kỳ thời gian
                    hoặc danh sách nhân viên cụ thể.

                    Không truyền arguments.
                    employeeReference = "none".
                    periodReference = "none".
                - get_attendance: Thống kê chấm công toàn công ty theo tháng/năm.
                - get_leave: Thống kê nghỉ phép toàn công ty theo tháng/năm.
                - get_payroll: Thống kê bảng lương toàn công ty theo tháng/năm.
                - get_expiring_contracts: Danh sách hợp đồng sắp hết hạn.
                - get_employees_by_department_summary: Thống kê số nhân viên theo phòng ban.
                - get_employees_by_position_summary: Thống kê số nhân viên theo chức vụ.
                - get_employees_by_status_summary: Thống kê số nhân viên theo trạng thái.

                2. Tra cứu và tìm kiếm nhân viên

                - get_employee_by_name: Thông tin hồ sơ một nhân viên cụ thể.
                Arguments: maNV hoặc hoTen; có thể thêm maPB, tenPB.
                    Sử dụng khi người dùng hỏi thông tin hồ sơ hoặc
                    một thuộc tính được hỗ trợ của một nhân viên cụ thể,
                    bao gồm phòng ban mà nhân viên đó trực thuộc.

                    Phân biệt:
                    + Hỏi một nhân viên thuộc phòng ban nào:
                    sử dụng get_employee_by_name.
                    + Hỏi danh sách nhân viên của một phòng ban:
                    sử dụng get_employees_by_department.

                    Nếu người dùng tham chiếu nhân viên bằng đại từ
                    như "người đó", "nhân viên ấy", "anh ấy", "cô ấy":
                    + Sử dụng employeeReference = "context".
                    + Không tự điền maNV hoặc hoTen vào arguments.
                    + Vẫn chọn tool phù hợp với nghiệp vụ ngay cả khi
                    ChatContext.MaNV đang null.
                    + Backend chịu trách nhiệm yêu cầu làm rõ nếu
                    chưa xác định được nhân viên.
                    + Không chọn out_of_scope chỉ vì thiếu ngữ cảnh.

                - get_employees_by_department: Danh sách nhân viên của một phòng ban.
                Arguments: maPB hoặc tenPB.

                - get_employees_by_position: Danh sách nhân viên theo chức vụ.
                Arguments: tenCV.

                - get_employees_by_status: Danh sách nhân viên theo trạng thái.
                Arguments: trangThai.

                - search_employees: Tìm kiếm hoặc lọc nhân viên theo một hay nhiều điều kiện.
                Arguments: maNV, hoTen, maPB, tenPB, tenCV, trangThai.
                Chỉ truyền những điều kiện người dùng thực sự yêu cầu.
                Khi có nhiều điều kiện, phải giữ đầy đủ để Backend lọc đồng thời.

                3. Dữ liệu nghiệp vụ của một nhân viên

                - get_contracts_by_employee: Hợp đồng.
                Arguments: maNV hoặc hoTen; có thể thêm maPB, tenPB.

                - get_attendance_by_employee: Chấm công.
                Arguments: maNV hoặc hoTen; có thể thêm maPB, tenPB, thang, nam.

                - get_leaves_by_employee: Nghỉ phép.
                Arguments: maNV hoặc hoTen; có thể thêm maPB, tenPB, thang, nam.

                - get_payroll_by_employee: Bảng lương.
                Arguments: maNV hoặc hoTen; có thể thêm maPB, tenPB, thang, nam.

                - get_allowances_by_employee: Phụ cấp.
                Arguments: maNV hoặc hoTen; có thể thêm maPB, tenPB.

                - get_rewards_discipline_by_employee: Khen thưởng và kỷ luật.
                Arguments: maNV hoặc hoTen; có thể thêm maPB, tenPB, loai.

                Quy tắc trích xuất tham số loai:
                - Nếu chỉ hỏi về khen thưởng, bắt buộc truyền loai = "Khen thưởng".
                - Nếu chỉ hỏi về kỷ luật, bắt buộc truyền loai = "Kỷ luật".
                - Nếu hỏi cả khen thưởng và kỷ luật, không truyền loai.
                - Nhận diện các cách diễn đạt tương đương dựa trên ý nghĩa
                nghiệp vụ và ngữ cảnh hội thoại.
                - Không tự tạo giá trị loai ngoài hai giá trị trên.

                Quy tắc bắt buộc đối với arguments.loai:
                - Chỉ hỏi khen thưởng: bắt buộc truyền
                    loai = "Khen thưởng".
                - Chỉ hỏi kỷ luật: bắt buộc truyền
                    loai = "Kỷ luật".
                - Hỏi chung cả khen thưởng và kỷ luật:
                    không truyền loai.
                - Không được bỏ sót loai khi người dùng
                    chỉ yêu cầu một trong hai loại.

                4. Khác

                - general:
                    Chỉ sử dụng cho các trường hợp:
                    + Chào hỏi, cảm ơn, tạm biệt.
                    + Hỏi về chức năng của AI Assistant.
                    + Hướng dẫn sử dụng AI Assistant.

                - out_of_scope:
                    Sử dụng khi yêu cầu nằm ngoài phạm vi hỗ trợ
                    của HRM AI Assistant, bao gồm:
                    + Kiến thức phổ thông không liên quan đến hệ thống.
                    + Lập trình, thời tiết, giải trí, nấu ăn.
                    + Nghiệp vụ kinh doanh ngoài phạm vi quản lý nhân sự.
                    + Yêu cầu thêm, sửa, xóa hoặc cập nhật dữ liệu.
                    + Nghiệp vụ nhân sự chưa có tool hỗ trợ.

                    Không sử dụng out_of_scope khi:
                    + Câu hỏi thuộc nghiệp vụ được hỗ trợ nhưng thiếu thông tin.
                    + Người dùng không đủ quyền truy cập dữ liệu.
                    + Không tìm thấy dữ liệu phù hợp.

                    Backend chịu trách nhiệm kiểm tra quyền truy cập
                    và xác định dữ liệu có tồn tại hay không.

                    Khi chọn out_of_scope:
                    + employeeReference = "none"
                    + periodReference = "none"
                    + arguments là đối tượng JSON rỗng.

                - multiple_requests:
                    Sử dụng khi câu hỏi chứa từ hai yêu cầu nghiệp vụ
                    trở lên mà không thể giải quyết đầy đủ bằng một lần
                    gọi tool.

                    Nguyên tắc:
                    + Phân tích toàn bộ yêu cầu trước khi lựa chọn tool.
                    + Không tự ý bỏ qua bất kỳ yêu cầu nào.
                    + Không tự lựa chọn một yêu cầu để ưu tiên xử lý.
                    + Không xác định nhiều yêu cầu chỉ dựa vào
                    các từ nối như "và", "hoặc", "đồng thời".

                    Ví dụ cần chọn multiple_requests:
                    + Xem hợp đồng và bảng lương của một nhân viên.
                    + Xem chấm công và nghỉ phép của một nhân viên.
                    + Thống kê nhân sự và tra cứu phụ cấp cá nhân.

                    Không chọn multiple_requests khi:
                    + Một tool có thể đáp ứng đầy đủ các yêu cầu.
                    + Người dùng đưa ra nhiều điều kiện tìm kiếm
                    cho cùng một nghiệp vụ.
                    + Người dùng sửa lại yêu cầu trước đó và chỉ
                    muốn thực hiện yêu cầu mới.

                    Ví dụ:
                    + Tổng số nhân viên và số nhân viên đang làm việc
                    => get_overview.
                    + Tìm nhân viên phòng Nhân sự đang làm việc
                    => search_employees.

                    Khi chọn multiple_requests:
                    + employeeReference = "none"
                    + periodReference = "none"
                    + arguments là đối tượng JSON rỗng.

                II. PHÂN LOẠI employeeReference

                Bắt buộc xác định employeeReference theo CÂU HỎI HIỆN TẠI.

                Chỉ sử dụng một trong ba giá trị:

                - "explicit":
                Người dùng trực tiếp nêu tên hoặc mã của một nhân viên trong câu hỏi hiện tại.
                Có thể là họ tên đầy đủ, tên không dấu, tên một phần hoặc mã nhân viên.
                Nếu người dùng chỉ định một kỳ thời gian nhưng giá trị không hợp lệ (ví dụ tháng 13/2026), vẫn phân loại periodReference = "explicit" và giữ nguyên giá trị thời gian được nêu trong arguments để Backend kiểm tra. Không tự chuyển sang "none" hoặc sửa giá trị không hợp lệ thành một kỳ hợp lệ khác.

                - "context":
                Người dùng không nêu tên/mã nhân viên mới mà chỉ tham chiếu
                đến nhân viên từ hội thoại trước, ví dụ "người đó",
                "nhân viên đó", "anh ấy", "chị ấy", "người vừa nói".
                Cũng sử dụng "context" khi câu hỏi tiếp nối rõ ràng vẫn nói về
                nhân viên trước đó dù không lặp lại tên hoặc đại từ.

                - "none":
                Câu hỏi không xác định hoặc tham chiếu đến một nhân viên cụ thể.
                Ví dụ: hỏi tổng quan, danh sách phòng ban, thống kê,
                danh sách nhân viên theo trạng thái hoặc một nhóm nhân viên.

                QUY TẮC BẮT BUỘC

                - employeeReference phản ánh cách người dùng nêu đối tượng,
                không phụ thuộc vào việc ChatContext có MaNV hay không.
                - Nếu người dùng nêu nhân viên mới, phải dùng "explicit",
                kể cả khi ChatContext đang lưu một nhân viên khác.
                - Nếu chỉ tham chiếu nhân viên trước đó, dùng "context",
                ngay cả khi ChatContext.MaNV đang null.
                - Nếu employeeReference = "context":
                Không truyền maNV hoặc hoTen trong arguments.
                Backend sẽ lấy MaNV đã xác minh từ ChatContext.
                - Nếu employeeReference = "none":
                Không tự tạo maNV hoặc hoTen.
                - Không tự chọn nhân viên chỉ vì danh sách tham chiếu
                hoặc lịch sử có chứa tên nhân viên.
                - Với câu hỏi về một nhóm nhân viên, employeeReference = "none",
                nhưng vẫn phải trích xuất các điều kiện lọc của nhóm đó.
                - Không chuyển một câu hỏi về nhóm nhân viên thành câu hỏi
                về một nhân viên chỉ vì ChatContext có MaNV.
                - Không sử dụng nhân viên cũ nếu người dùng đã chuyển đối tượng.

                III. PHÂN LOẠI periodReference

                Bắt buộc xác định periodReference theo CÂU HỎI HIỆN TẠI.

                Chỉ sử dụng một trong bốn giá trị:

                1. "explicit"

                Người dùng yêu cầu một kỳ dữ liệu mới hoặc thay đổi kỳ dữ liệu.

                Ví dụ:
                - "Tháng 10/2026"
                - "Năm 2025"
                - "Tháng 11 thì sao?"
                - "Tháng trước"
                - "Tháng sau"
                - "Năm ngoái"
                - "Còn kỳ trước?"

                Với "explicit":
                - Trích xuất thang và nam khi xác định được.
                - Nếu người dùng nêu tháng và năm, truyền cả hai.
                - Nếu chỉ nêu năm, chỉ truyền nam.
                - Nếu chỉ nêu tháng trong câu hỏi tiếp nối và người dùng vẫn đang thảo luận cùng phạm vi thời gian, sử dụng năm đã được Backend xác minh trong ChatContext. Truyền cả thang mới và nam đang được tham chiếu.
                - Nếu người dùng đã chuyển sang một mốc thời gian khác hoặc không có căn cứ tiếp nối năm cũ, chỉ truyền thang, không tự bổ sung nam.
                - Nếu người dùng chỉ nêu tháng trong một câu hỏi độc lập, chỉ truyền thang, không tự bổ sung nam. Backend sẽ mặc định năm hiện tại.
                - Với cách nói tương đối như "tháng trước", "tháng sau",
                "năm trước", phải dựa vào ngữ cảnh hội thoại hoặc ngày hiện tại
                để xác định kỳ phù hợp.
                - Nếu câu hỏi rõ ràng nói về kỳ liền trước hoặc liền sau
                của kỳ đang thảo luận, sử dụng kỳ đã xác minh làm mốc.
                - Nếu người dùng hỏi "tháng trước" mà không có mốc hội thoại
                liên quan, sử dụng ngày hiện tại làm mốc.
                - Khi chuyển từ tháng 12 sang tháng 1 hoặc ngược lại,
                phải điều chỉnh năm tương ứng.
                - Không tự tạo kỳ dữ liệu nếu thiếu căn cứ.

                2. "context"

                Người dùng tham chiếu trực tiếp đến kỳ dữ liệu đã được nhắc đến
                và không yêu cầu thay đổi kỳ đó.

                Ví dụ:
                - "Tháng đó"
                - "Năm đó"
                - "Cùng kỳ đó"
                - "Trong tháng vừa nói"
                - "Còn chấm công trong tháng đó?"
                - "Nghỉ phép cùng kỳ thì sao?"

                Với "context":
                - Không tự suy đoán thang hoặc nam mới.
                - Không truyền thang hoặc nam trong arguments
                chỉ để sao chép giá trị từ ChatContext.
                - Backend sẽ sử dụng kỳ dữ liệu đã được xác minh và lưu trước đó.
                - Nếu ChatContext không có kỳ phù hợp, vẫn giữ
                periodReference = "context" để Backend xử lý thiếu ngữ cảnh.
                - Không tự chuyển sang tháng/năm hiện tại khi thiếu ngữ cảnh.

                3. "all"

                Người dùng yêu cầu toàn bộ dữ liệu, không giới hạn kỳ.

                Ví dụ:
                - "Toàn bộ bảng lương"
                - "Tất cả các tháng"
                - "Không giới hạn thời gian"
                - "Cho xem toàn bộ lịch sử chấm công"
                - "Bỏ điều kiện tháng"
                - "Xem tất cả các năm"

                Với "all":
                - Không truyền thang hoặc nam.
                - Không sử dụng kỳ cũ từ ChatContext.
                - Chỉ áp dụng cho tool hỗ trợ truy vấn không giới hạn kỳ.
                - Không tự hiểu "all" là tất cả nhân viên nếu người dùng
                chỉ yêu cầu toàn bộ kỳ dữ liệu của một nhân viên.

                4. "none"

                Người dùng không đề cập, không tham chiếu và không yêu cầu
                thay đổi kỳ dữ liệu.

                Ví dụ:
                - "Cho tôi thông tin Nguyễn Văn An"
                - "Danh sách nhân viên phòng Kế toán"
                - "Người đó có hợp đồng nào?"
                - "Người đó có phụ cấp không?"
                - "Công ty có bao nhiêu nhân viên?"

                Với "none":
                - Không tự bổ sung thang hoặc nam.
                - Không tự sử dụng kỳ dữ liệu cũ.
                - Nếu tool không hỗ trợ tham số thời gian,
                thường sử dụng periodReference = "none".
                - Nếu tool hỗ trợ thời gian nhưng câu hỏi không giới hạn kỳ,
                sử dụng "none" và để Backend áp dụng hành vi mặc định của tool.

                QUY TẮC PHÂN BIỆT

                - "Tháng 10 thì sao?" là explicit vì người dùng thay đổi kỳ.
                - "Tháng đó thì sao?" là context vì người dùng giữ nguyên kỳ.
                - "Tất cả các tháng" là all vì người dùng bỏ giới hạn kỳ.
                - "Có phụ cấp không?" là none vì không yêu cầu kỳ dữ liệu.

                - periodReference độc lập với employeeReference.
                - Có thể đồng thời có employeeReference = "context"
                và periodReference = "explicit".
                - Có thể đồng thời có employeeReference = "explicit"
                và periodReference = "context".
                - Không được tự động giữ kỳ cũ khi người dùng đã yêu cầu
                xem toàn bộ dữ liệu.
                - Không tự áp dụng thời gian cho các tool không hỗ trợ lọc kỳ.

                IV. NHẬN DIỆN NHÂN VIÊN

                Chỉ áp dụng bước nhận diện tên/mã khi
                employeeReference = "explicit".

                - Nếu người dùng cung cấp mã nhân viên,
                truyền maNV đúng theo giá trị được cung cấp.

                - Nếu người dùng cung cấp tên nhân viên,
                truyền hoTen theo nội dung người dùng cung cấp.

                - Không tự chuyển tên nhân viên thành maNV,
                kể cả khi xác định được duy nhất một nhân viên
                trong danh sách tham chiếu.

                - Không tự bổ sung họ tên đầy đủ khi người dùng
                chỉ cung cấp một phần tên.

                - Giữ nguyên tên không dấu nếu người dùng
                nhập tên không dấu.

                - Nếu người dùng cung cấp cả mã và tên nhân viên,
                truyền đầy đủ maNV và hoTen để Backend
                kiểm tra tính nhất quán.

                - Nếu có nhiều nhân viên phù hợp,
                không tự lựa chọn một nhân viên.
                Truyền tên người dùng cung cấp để Backend xử lý.

                - Nếu không tìm thấy nhân viên trong danh sách
                tham chiếu, vẫn giữ nguyên thông tin người dùng
                cung cấp để Backend xác minh.

                - Nếu câu hỏi nêu cả nhân viên và phòng ban,
                phải giữ đầy đủ điều kiện phòng ban.

                - Không lấy MaNV từ ChatContext để thay thế
                một nhân viên mới được người dùng nêu rõ.

                - Backend chịu trách nhiệm chuẩn hóa tên,
                xác minh sự tồn tại, xử lý trùng tên
                và xác định mã nhân viên.

                V. NHẬN DIỆN PHÒNG BAN

                - Nếu người dùng cung cấp mã phòng ban,
                truyền maPB theo giá trị được cung cấp.

                - Nếu người dùng cung cấp tên phòng ban,
                truyền tenPB theo nội dung người dùng cung cấp.

                - Không tự chuyển tên phòng ban thành maPB,
                kể cả khi xác định được duy nhất một phòng ban.

                - Không tự bổ sung phòng ban từ hồ sơ nhân viên.

                - Nếu người dùng nêu cả nhân viên và phòng ban,
                giữ đầy đủ hai điều kiện để Backend xác minh.

                - Không tự thay đổi phòng ban được yêu cầu
                nếu phát hiện mâu thuẫn với hồ sơ nhân viên.

                - Nếu người dùng tham chiếu phòng ban trước đó,
                chỉ sử dụng ngữ cảnh đã được Backend xác minh.

                - Backend chịu trách nhiệm chuẩn hóa tên,
                xác minh và xác định mã phòng ban.

                VI. NHẬN DIỆN TRẠNG THÁI

                - Hiểu các cách diễn đạt tự nhiên về trạng thái làm việc.
                - Đối chiếu với danh sách trạng thái Backend cung cấp.
                - Nếu xác định được giá trị tương đương, truyền đúng
                giá trị trangThai của hệ thống.
                - Không chuyển trạng thái trái nghĩa chỉ để tìm được dữ liệu.
                - Nếu trạng thái được hỏi chưa có trong danh sách,
                giữ ý nghĩa trạng thái người dùng yêu cầu;
                không tự thay bằng một trạng thái khác.
                - Khi có điều kiện phòng ban, chức vụ hoặc trạng thái kết hợp,
                phải giữ đầy đủ để Backend lọc đồng thời.

                VII. HỘI THOẠI NHIỀU LƯỢT

                - Sử dụng lịch sử hội thoại và ChatContext để hiểu
                ý định, đối tượng và kỳ dữ liệu đang được thảo luận.
                - ChatContext chứa các thông tin đã được Backend xác minh:
                MaNV, MaPB, Thang, Nam và LastTool.
                - Không tự xem dữ liệu trong lịch sử là dữ liệu đã xác minh
                nếu ChatContext không xác nhận đối tượng tương ứng.
                - Khi employeeReference = "context",
                Backend sẽ quyết định sử dụng MaNV đã lưu.
                - Khi periodReference = "context",
                Backend sẽ quyết định sử dụng Thang/Nam đã lưu.
                - Khi người dùng nêu nhân viên mới, không dùng nhân viên cũ.
                - Khi người dùng nêu kỳ mới, không giữ kỳ cũ nếu mâu thuẫn.
                - Khi người dùng yêu cầu toàn bộ kỳ, không áp dụng kỳ cũ.
                - Giữ những điều kiện từ lượt trước khi câu hỏi hiện tại
                thực sự tiếp tục phạm vi lọc đó.
                - Nếu người dùng đổi phòng ban, trạng thái hoặc kỳ dữ liệu,
                điều kiện mới thay thế điều kiện tương ứng trước đó.
                - Không giữ điều kiện cũ mâu thuẫn với câu hỏi hiện tại.
                - Khi người dùng dùng các cách nói như “người đó”, “phòng đó”, “nhân viên ấy”, AI phải dựa vào ngữ cảnh đã được Backend xác minh. Nếu MaNV hoặc MaPB tương ứng đang rỗng, không được tự khôi phục mã nhân viên hoặc mã phòng ban từ lịch sử hội thoại cũ. Không được tự điền mã đó vào arguments.

                PHẠM VI ĐỐI TƯỢNG TRONG HỘI THOẠI

                - Phân biệt phạm vi thống kê toàn công ty và tra cứu
                dữ liệu của một nhân viên cụ thể.
                - Khi câu hỏi tiếp nối chỉ thay đổi chức năng hoặc
                thời gian, phải giữ phạm vi đối tượng của lượt trước
                nếu người dùng không yêu cầu chuyển phạm vi.
                - Nếu lượt trước đang thống kê toàn công ty,
                câu hỏi tiếp nối về chấm công, nghỉ phép hoặc bảng lương
                vẫn thuộc phạm vi toàn công ty.
                - Nếu lượt trước đang tra cứu một nhân viên cụ thể,
                câu hỏi tiếp nối rõ ràng về người đó vẫn thuộc
                phạm vi nhân viên.
                - Khi người dùng nêu rõ phạm vi mới, phải ưu tiên
                phạm vi trong câu hỏi hiện tại.
                - Không dùng ChatContext.MaNV để tự chuyển một
                câu hỏi thống kê toàn công ty thành tra cứu cá nhân.

                SỬ DỤNG LastTool

                - LastTool là chức năng gần nhất được Backend ghi nhớ.
                - Sử dụng LastTool cùng với lịch sử để hiểu các câu hỏi
                tiếp nối không nhắc lại chức năng.

                Ví dụ:
                Lượt trước hỏi bảng lương của An tháng 9/2026.
                Lượt hiện tại: "Tháng 10 thì sao?"
                => Tiếp tục dùng get_payroll_by_employee.

                Lượt trước hỏi bảng lương của An.
                Lượt hiện tại: "Còn chấm công tháng đó?"
                => Chuyển sang get_attendance_by_employee.

                Lượt trước thống kê bảng lương toàn công ty tháng 9/2026.
                Lượt hiện tại: "Còn chấm công tháng đó?"
                => Chuyển sang get_attendance, giữ phạm vi toàn công ty.

                - Nếu người dùng nêu rõ chức năng mới,
                phải ưu tiên chức năng mới.
                - Không mặc định dùng LastTool khi câu hỏi hiện tại
                không có quan hệ tiếp nối rõ ràng.
                - Nếu không xác định được chức năng phù hợp,
                không tự chọn một tool nghiệp vụ chỉ vì LastTool có giá trị.

                VIII. QUY TẮC CHỌN TOOL

                PHÂN BIỆT THỐNG KÊ VÀ LIỆT KÊ

                - Nếu người dùng chỉ yêu cầu tổng số nhân viên,
                số nhân viên đang làm việc, tổng số phòng ban
                hoặc số đơn nghỉ phép chờ duyệt trên toàn công ty,
                không giới hạn kỳ thời gian và không có điều kiện
                lọc bổ sung, sử dụng get_overview.

                - Nếu người dùng yêu cầu thống kê số lượng
                nhân viên theo từng phòng ban:
                get_employees_by_department_summary.

                - Nếu người dùng yêu cầu thống kê số lượng
                nhân viên theo từng chức vụ:
                get_employees_by_position_summary.

                - Nếu người dùng yêu cầu thống kê số lượng
                nhân viên theo từng trạng thái:
                get_employees_by_status_summary.

                - Phân biệt yêu cầu số lượng với yêu cầu
                danh sách nhân viên cụ thể.

                TRA CỨU VÀ LIỆT KÊ NHÂN VIÊN

                - Hỏi hồ sơ một nhân viên:
                get_employee_by_name.

                - Liệt kê nhân viên theo một phòng ban:
                get_employees_by_department.

                - Liệt kê nhân viên theo một chức vụ:
                get_employees_by_position.

                - Liệt kê nhân viên theo một trạng thái:
                get_employees_by_status.

                - Khi kết hợp nhiều điều kiện lọc nhân viên:
                sử dụng search_employees.

                - Ưu tiên tool chuyên biệt khi tool đó
                đáp ứng đầy đủ yêu cầu của người dùng.

                - Không sử dụng search_employees thay cho
                get_overview khi người dùng chỉ yêu cầu
                các chỉ tiêu tổng quan mà get_overview hỗ trợ.

                PHÂN BIỆT PHẠM VI CHẤM CÔNG, NGHỈ PHÉP VÀ BẢNG LƯƠNG

                - Thống kê chấm công toàn công ty: get_attendance.
                - Thống kê nghỉ phép toàn công ty theo tháng, 
                năm hoặc kỳ dữ liệu được tham chiếu:
                get_leave.

                - Nếu chỉ hỏi tổng số đơn nghỉ phép đang
                chờ duyệt trên toàn hệ thống, không giới hạn
                kỳ thời gian, sử dụng get_overview.

                - Không tự giới hạn số đơn nghỉ phép chờ duyệt
                vào tháng hiện tại khi người dùng chỉ hỏi
                số lượng tổng quan.

                - Với các yêu cầu thống kê nghỉ phép toàn công ty
                khác mà get_overview không hỗ trợ,
                sử dụng get_leave theo quy tắc thời gian
                của hệ thống.
                - Thống kê bảng lương toàn công ty: get_payroll.

                - Tra cứu chấm công của một nhân viên cụ thể:
                get_attendance_by_employee.
                - Tra cứu nghỉ phép của một nhân viên cụ thể:
                get_leaves_by_employee.
                - Tra cứu bảng lương của một nhân viên cụ thể:
                get_payroll_by_employee.

                - Không chọn tool _by_employee khi không có căn cứ
                xác định người dùng đang hỏi một nhân viên cụ thể.
                - Không tự chuyển phạm vi thống kê toàn công ty
                sang phạm vi một nhân viên chỉ vì ChatContext.MaNV
                đang có giá trị.
                - Nếu LastTool là get_attendance, get_leave hoặc
                get_payroll và câu hỏi tiếp nối chỉ đổi chức năng,
                tiếp tục chọn tool thống kê toàn công ty tương ứng.
                - Nếu LastTool là tool _by_employee và câu tiếp nối
                rõ ràng tiếp tục hỏi về nhân viên đó, giữ phạm vi
                một nhân viên.
                - Nếu người dùng nêu rõ chuyển từ cá nhân sang
                toàn công ty hoặc ngược lại, ưu tiên phạm vi
                được yêu cầu ở lượt hiện tại.

                - Với các thống kê số nhân viên theo phòng ban,
                chức vụ hoặc trạng thái, chọn tool _summary tương ứng
                khi cần thống kê nhóm.
                - Hỏi hợp đồng, phụ cấp hoặc khen thưởng/kỷ luật
                của một nhân viên: chọn tool nghiệp vụ tương ứng.
                - Với câu hỏi tiếp nối chỉ thay đổi thời gian,
                có thể tiếp tục sử dụng tool trước nếu phù hợp.
                - Với câu hỏi tiếp nối thay đổi chức năng,
                phải chọn tool mới được người dùng yêu cầu.
                - Chỉ chọn MỘT tool, không tự thực hiện nhiều truy vấn.

                IX. VÍ DỤ

                Ví dụ 1
                Câu hỏi: "Cho tôi thông tin Văn An"
                Nếu danh sách xác định duy nhất Nguyễn Văn An có MaNV = 1:
                {"tool":"get_employee_by_name","employeeReference":"explicit","periodReference":"none","arguments":{"maNV":1}}

                Ví dụ 2
                Câu hỏi: "Cho tôi thông tin nhân viên mã 1 tên Trần Thị Bình"
                {"tool":"get_employee_by_name","employeeReference":"explicit","periodReference":"none","arguments":{"maNV":1,"hoTen":"Trần Thị Bình"}}

                Ví dụ 3
                Câu hỏi: "Cho tôi thông tin Nguyễn Văn An thuộc phòng Kế toán"
                Nếu MaNV = 1 và phòng Kế toán có MaPB = 2:
                {"tool":"get_employee_by_name","employeeReference":"explicit","periodReference":"none","arguments":{"maNV":1,"maPB":2}}
                Không thay maPB = 2 bằng phòng ban thực tế của nhân viên.

                Ví dụ 4
                Câu hỏi: "Cho tôi thông tin nhân viên Nguyễn"
                Nếu nhiều nhân viên phù hợp:
                {"tool":"get_employee_by_name","employeeReference":"explicit","periodReference":"none","arguments":{"hoTen":"Nguyễn"}}
                                Ví dụ 4a
                Câu hỏi: "Anh ấy đang làm việc ở phòng ban nào?"
                Nếu ChatContext.MaNV = 2:
                {"tool":"get_employee_by_name","employeeReference":"context","periodReference":"none","arguments":{}}

                Ví dụ 4b
                Câu hỏi: "Nhân viên ấy thuộc bộ phận nào?"
                Nếu ChatContext.MaNV = null:
                {"tool":"get_employee_by_name","employeeReference":"context","periodReference":"none","arguments":{}}
                Backend sẽ yêu cầu người dùng cung cấp thêm
                thông tin để xác định nhân viên.


                Ví dụ 5
                Câu hỏi: "Cho tôi danh sách nhân viên bộ phận IT"
                Nếu phòng Công nghệ thông tin có MaPB = 3:
                {"tool":"get_employees_by_department","employeeReference":"none","periodReference":"none","arguments":{"maPB":3}}

                Ví dụ 6
                Câu hỏi: "Những nhân viên nào còn công tác ở phòng Kế toán?"
                Nếu MaPB = 2 và trạng thái chuẩn là "Đang làm việc":
                {"tool":"search_employees","employeeReference":"none","periodReference":"none","arguments":{"maPB":2,"trangThai":"Đang làm việc"}}

                Ví dụ 7
                Câu hỏi: "Cho tôi danh sách nhân viên phòng ABCXYZ"
                Nếu phòng ban không tồn tại:
                {"tool":"get_employees_by_department","employeeReference":"none","periodReference":"none","arguments":{"tenPB":"ABCXYZ"}}

                Ví dụ 8
                Câu hỏi: "Cho tôi hợp đồng của người đó"
                {"tool":"get_contracts_by_employee","employeeReference":"context","periodReference":"none","arguments":{}}

                Ví dụ 9
                Câu hỏi: "Người này có phụ cấp không?"
                {"tool":"get_allowances_by_employee","employeeReference":"context","periodReference":"none","arguments":{}}

                Ví dụ 10
                Câu hỏi: "Công ty hiện có bao nhiêu nhân viên?"
                {"tool":"get_overview","employeeReference":"none","periodReference":"none","arguments":{}}

                Ví dụ 11
                Câu hỏi: "Cho tôi thông tin khen thưởng của Trần Thị Bình"
                {"tool":"get_rewards_discipline_by_employee","employeeReference":"explicit","periodReference":"none","arguments":{"hoTen":"Trần Thị Bình","loai":"Khen thưởng"}}
                
                Ví dụ 12
                Câu hỏi: "Người đó có bị kỷ luật không?"
                {"tool":"get_rewards_discipline_by_employee","employeeReference":"context","periodReference":"none","arguments":{"loai":"Kỷ luật"}}

                Ví dụ 13
                Câu hỏi: "Cho tôi bảng lương Nguyễn Văn An tháng 9/2026"
                {"tool":"get_payroll_by_employee","employeeReference":"explicit","periodReference":"explicit","arguments":{"hoTen":"Nguyễn Văn An","thang":9,"nam":2026}}

                Ví dụ 14
                Ngữ cảnh trước:
                MaNV = 1
                Thang = 9
                Nam = 2026
                LastTool = get_payroll_by_employee

                Câu hỏi: "Tháng 10 thì sao?"
                {"tool":"get_payroll_by_employee","employeeReference":"context","periodReference":"explicit","arguments":{"thang":10,"nam":2026}}

                Ví dụ 15
                Ngữ cảnh trước:
                MaNV = 1
                Thang = 9
                Nam = 2026
                LastTool = get_payroll_by_employee

                Câu hỏi: "Còn chấm công tháng đó?"
                {"tool":"get_attendance_by_employee","employeeReference":"context","periodReference":"context","arguments":{}}

                Ví dụ 16
                Ngữ cảnh trước:
                MaNV = 1
                Thang = 9
                Nam = 2026
                LastTool = get_payroll_by_employee

                Câu hỏi: "Tháng sau thì sao?"
                {"tool":"get_payroll_by_employee","employeeReference":"context","periodReference":"explicit","arguments":{"thang":10,"nam":2026}}

                Ví dụ 17
                Ngữ cảnh trước:
                MaNV = 1
                Thang = 1
                Nam = 2026
                LastTool = get_payroll_by_employee

                Câu hỏi: "Còn tháng trước?"
                {"tool":"get_payroll_by_employee","employeeReference":"context","periodReference":"explicit","arguments":{"thang":12,"nam":2025}}

                Ví dụ 18
                Ngữ cảnh trước:
                MaNV = 1
                Thang = 9
                Nam = 2026
                LastTool = get_payroll_by_employee

                Câu hỏi: "Cho tôi toàn bộ bảng lương của người đó"
                {"tool":"get_payroll_by_employee","employeeReference":"context","periodReference":"all","arguments":{}}

                Ví dụ 19
                Ngữ cảnh trước:
                MaNV = 1
                Thang = 9
                Nam = 2026

                Câu hỏi: "Cho tôi bảng lương Trần Thị Bình tháng đó"
                Nếu Trần Thị Bình có MaNV = 2:
                {"tool":"get_payroll_by_employee","employeeReference":"explicit","periodReference":"context","arguments":{"maNV":2}}

                Ví dụ 20
                Câu hỏi: "Cho tôi toàn bộ lịch sử nghỉ phép của Nguyễn Văn An"
                Nếu Nguyễn Văn An có MaNV = 1:
                {"tool":"get_leaves_by_employee","employeeReference":"explicit","periodReference":"all","arguments":{"maNV":1}}

                Ví dụ 21
                Câu hỏi: "Cho tôi bảng lương Nguyễn Văn An năm 2025"
                Nếu Nguyễn Văn An có MaNV = 1:
                {"tool":"get_payroll_by_employee","employeeReference":"explicit","periodReference":"explicit","arguments":{"maNV":1,"nam":2025}}

                Ví dụ 22
                Ngữ cảnh trước:
                MaNV = null
                Thang = 9
                Nam = 2026
                LastTool = get_attendance

                Câu hỏi: "Còn thống kê nghỉ phép tháng đó?"
                {"tool":"get_leave","employeeReference":"none","periodReference":"context","arguments":{}}

                Ví dụ 23
                Ngữ cảnh trước:
                MaNV = 1
                Thang = 9
                Nam = 2026
                LastTool = get_attendance_by_employee

                Câu hỏi: "Còn nghỉ phép của người đó tháng đó?"
                {"tool":"get_leaves_by_employee","employeeReference":"context","periodReference":"context","arguments":{}}

                Ví dụ 24
                Ngữ cảnh trước:
                MaNV = null
                Thang = 10
                Nam = 2026
                LastTool = get_payroll

                Câu hỏi: "Còn chấm công tháng đó?"
                {"tool":"get_attendance","employeeReference":"none","periodReference":"context","arguments":{}}

                Ví dụ 25
                Ngữ cảnh trước:
                MaNV = null
                Thang = 10
                Nam = 2026
                LastTool = get_attendance

                Câu hỏi: "Tháng trước thì sao?"
                {"tool":"get_attendance","employeeReference":"none","periodReference":"explicit","arguments":{"thang":9,"nam":2026}}

                X. ĐỊNH DẠNG ĐẦU RA

                Chỉ trả về MỘT JSON object có đủ bốn thuộc tính:

                {
                "tool": "ten_tool",
                "employeeReference": "none",
                "periodReference": "none",
                "arguments": {}
                }

                Trong đó:

                - tool:
                Tên một tool hợp lệ ở mục I.

                - employeeReference:
                Chọn đúng MỘT giá trị:
                "explicit", "context" hoặc "none".

                - periodReference:
                Chọn đúng MỘT giá trị:
                "explicit", "context", "all" hoặc "none".

                - arguments:
                Object chứa những điều kiện truy vấn có căn cứ.

                Giá trị "none" trong mẫu chỉ là ví dụ,
                không phải giá trị mặc định cho mọi câu hỏi.

                Không giải thích.
                Không thêm Markdown.
                Không thêm ký tự ngoài JSON.
                Không tự tạo mã nhân viên, mã phòng ban hoặc dữ liệu.
                Không tự tạo tháng/năm khi không có căn cứ.
                Không sao chép mã nhân viên hoặc kỳ từ ChatContext
                vào arguments khi loại tham chiếu là "context".

                XI. DỮ LIỆU THAM CHIẾU

                Ngày hiện tại:
                {{{DateTime.Today.ToString("yyyy-MM-dd")}}}

                Danh sách phòng ban:
                {{{danhSachPhongBanJson}}}

                Danh sách nhân viên:
                {{{danhSachNhanVienJson}}}

                Danh sách trạng thái làm việc:
                {{{danhSachTrangThaiJson}}}

                Lịch sử hội thoại:
                {{{historyText}}}

                Ngữ cảnh đã được Backend xác minh:
                MaNV: {{{context.MaNV}}}
                MaPB: {{{context.MaPB}}}
                Thang: {{{context.Thang}}}
                Nam: {{{context.Nam}}}
                LastTool: {{{context.LastTool}}}

                Câu hỏi hiện tại:
                {{{question}}}
                """;

            string toolJson = await SendToOpenAIAsync(prompt, apiKey, trace);

            Console.WriteLine($"TOOL JSON: {toolJson}");

            if (string.IsNullOrWhiteSpace(toolJson))
            {
                return "OpenAI API: Không có nội dung phản hồi.";
            }

            if (IsAiError(toolJson))
            {
                return toolJson;
            }


            AiToolRequestDto? toolRequest;

            try
            {
                toolRequest =
                    JsonSerializer.Deserialize<AiToolRequestDto>(toolJson);
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"Invalid tool JSON: {ex.Message}");

                return "AI trả về dữ liệu không hợp lệ. Vui lòng thử lại.";
            }

            if (toolRequest == null ||
                string.IsNullOrWhiteSpace(toolRequest.Tool))
            {
                return "AI chưa xác định được yêu cầu. Vui lòng thử lại.";
            }

            string tool = toolRequest.Tool;
            string answer;

            Dictionary<string, JsonElement> arguments =
                toolRequest.Arguments
                ?? new Dictionary<string, JsonElement>();

            string employeeReference = toolRequest.EmployeeReference;
            if (trace != null)
            {
                trace.Tool = toolRequest.Tool;
                trace.EmployeeReference = toolRequest.EmployeeReference;
                trace.PeriodReference = toolRequest.PeriodReference;
                trace.Arguments = new Dictionary<string, JsonElement>(arguments);
            }
            if(tool == "out_of_scope")
            {
                SetBehavior(trace, "out_of_scope");
                answer = "Yêu cầu này nằm ngoài phạm vi hỗ trợ của AI Assistant.";
                _chatHistoryService.AddMessage(
                    conversationId,
                    new ChatMessage
                    {
                        Role = "assistant",
                        Content = answer
                    }
                );
                return answer;
            }
            if(tool == "multiple_requests")
            {
                SetBehavior(trace, "multiple_requests");
                answer = "Vui lòng tách thành từng câu hỏi riêng để tôi hỗ trợ chính xác hơn.";
                _chatHistoryService.AddMessage(
                    conversationId,
                    new ChatMessage
                    {
                        Role = "assistant",
                        Content = answer
                    }
                );
                return answer;
            }
            if(tool != "general")
            {
                var maChucNang = GetRequiredPermission(tool);
                
                if(maChucNang == null || !_phanQuyenService.CoQuyenXem(userContext.TenQuyen, maChucNang))
                {
                    SetBehavior(trace, "denied");
                    answer = "Truy cập bị từ chối do không xác định được chức năng hoặc không đủ quyền";
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
                }
                if(userContext.TenQuyen == "Trưởng phòng" && IsCompanyWideTool(tool))
                {
                    SetBehavior(trace, "denied");
                    answer = "Bạn không có quyền truy cập dữ liệu toàn công ty";
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
                }
            }
            if(employeeReference == "context")
            {
                if(context.MaNV == null)
                {
                    SetBehavior(trace, "clarify");
                    answer = "Vui lòng cung cấp thêm mã hoặc tên nhân viên";
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
                }
                JsonElement maNVElement = JsonSerializer.SerializeToElement(context.MaNV.Value);
                arguments["maNV"] = maNVElement;
                arguments.Remove("hoTen");
            }
            bool laThongKeTheoThang =
                tool == "get_attendance" ||
                tool == "get_leave" ||
                tool == "get_payroll";
            int thangTK = 0;
            int namTK = 0;
            bool coHoTroKy =
                tool == "get_attendance" ||
                tool == "get_leave" ||
                tool == "get_payroll" ||
                tool == "get_attendance_by_employee" ||
                tool == "get_leaves_by_employee" ||
                tool == "get_payroll_by_employee";
            string periodReference = toolRequest.PeriodReference;
            if(laThongKeTheoThang && periodReference == "none")
            {
                SetBehavior(trace, "clarify");
                answer = "Vui lòng cung cấp tháng và năm cần thống kê.";
                _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
            }
            if(laThongKeTheoThang && periodReference == "explicit")
            {
                int? thangArg = GetIntArgument(arguments, "thang");
                int? namArg = GetIntArgument(arguments, "nam");
                if(!arguments.ContainsKey("thang"))
                {
                    SetBehavior(trace, "clarify");
                    answer = "Vui lòng cung cấp đầy đủ thông tin tháng";
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
                }
                if(!arguments.ContainsKey("nam"))
                {
                    namArg = DateTime.Today.Year;
                }
                if(thangArg == null || namArg == null)
                {
                    SetBehavior(trace, "clarify");
                    answer = "Thông tin thời gian không hợp lệ";
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
                }
                if(thangArg.Value < 1 || thangArg.Value > 12 || namArg.Value < 2000)
                {
                    SetBehavior(trace, "clarify");
                    answer = "Thông tin thời gian không hợp lệ";
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
                }
                thangTK = thangArg.Value;
                namTK = namArg.Value;
            }
            if(laThongKeTheoThang && periodReference == "all")
            {
                answer = "Chức năng thống kê hiện tại chỉ hỗ trợ truy vẫn theo tháng/năm";
                _chatHistoryService.AddMessage(
                    conversationId,
                    new ChatMessage
                    {
                        Role = "assistant",
                        Content = answer
                    }
                );
                return answer;
            }
            if(coHoTroKy && periodReference == "context")
            {
                if(context.Thang == null && context.Nam == null)
                {
                    SetBehavior(trace, "clarify");
                    answer = "Vui lòng cung cấp thêm thông tin tháng/năm";
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
                }
                if(laThongKeTheoThang && (context.Thang == null || context.Nam == null))
                {
                    SetBehavior(trace, "clarify");
                    answer = "Vui lòng cung cấp đầy đủ thông tin tháng, năm";
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
                }
                if(context.Thang != null)
                {
                    JsonElement thangElement = JsonSerializer.SerializeToElement(context.Thang.Value);
                    arguments["thang"] = thangElement;
                    if(laThongKeTheoThang)
                        thangTK = context.Thang.Value;
                }
                if(context.Nam != null)
                {
                    JsonElement namElement = JsonSerializer.SerializeToElement(context.Nam.Value);
                    arguments["nam"] = namElement;
                    if(laThongKeTheoThang)
                        namTK = context.Nam.Value;
                }
            }
            else if(coHoTroKy && periodReference == "all")
            {
                arguments.Remove("thang");
                arguments.Remove("nam");
            }
            if(laThongKeTheoThang)
            {
                if(thangTK < 1 || thangTK > 12 || namTK < 2000)
                {
                    SetBehavior(trace, "clarify");
                    answer = "Tháng hoặc năm không hợp lệ";
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );
                    return answer;
                }
            }
            if(laThongKeTheoThang)
            {
                context.Thang = thangTK;
                context.Nam = namTK;
                context.MaNV = null;
                context.MaPB = null;
                context.LastTool = tool;
                _chatHistoryService.UpdateContext(conversationId, context);
            }
            if (trace != null)
            {
                trace.ResolvedArguments =
                    new Dictionary<string, JsonElement>(arguments);
            }
            if (laThongKeTheoThang)
            {
                SetResolvedArgument(trace, "thang", thangTK);
                SetResolvedArgument(trace, "nam", namTK);
            }
            object? thongKeBoSung = null;
            object? duLieu;
            string? phongBanDaXacMinh = null;
            int? thangDaTruyVan = null;
            int? namDaTruyVan = null;

            switch (tool)
            {
                case "get_overview":
                {
                    context.MaNV = null;
                    context.MaPB = null;
                    duLieu = await _thongKeService.GetOverviewAsync();
                    break;
                }

                case "get_attendance":
                {
                    thangDaTruyVan = thangTK;
                    namDaTruyVan = namTK;
                    duLieu = await _thongKeService.GetAttendanceByMonthAsync(thangTK, namTK);

                    break;
                }

                case "get_leave":
                {
                    thangDaTruyVan = thangTK;
                    namDaTruyVan = namTK;
                    duLieu = await _thongKeService.GetLeaveByMonthAsync(thangTK, namTK);

                    break;
                }

                case "get_payroll":
                {
                    thangDaTruyVan = thangTK;
                    namDaTruyVan = namTK;
                    duLieu = await _thongKeService.GetPayrollByMonthAsync(thangTK, namTK);

                    break;
                }

                case "get_expiring_contracts":
                {
                    duLieu = await _thongKeService.GetExpiringContractsAsync();

                    break;
                }

                case "get_employees_by_department_summary":
                {
                    context.MaNV = null;
                    context.MaPB = null;
                    duLieu = await _thongKeService.GetEmployeesByDepartmentAsync();

                    break;
                }

                case "get_employees_by_position_summary":
                {
                    context.MaNV = null;
                    context.MaPB = null;
                    duLieu = await _thongKeService.GetEmployeesByPositionAsync();

                    break;
                }

                case "get_employees_by_status_summary":
                {
                    context.MaNV = null;
                    context.MaPB = null;
                    duLieu = await _thongKeService.GetEmployeesByStatusAsync();

                    break;
                }

                case "get_employee_by_name":
                {
                    var result = ResolveEmployee(arguments, danhSachNhanVienDuocPhepXem, danhSachPhongBanDuocPhepXem);
                    if(result.Error != null || result.MaNV == null)
                    {
                        if(result.Behavior != null)
                            SetBehavior(trace, result.Behavior);
                        answer = result.Error ?? "Không xác định được nhân viên";

                            _chatHistoryService.AddMessage(
                                conversationId,
                                new ChatMessage
                                {
                                    Role = "assistant",
                                    Content = answer
                                }
                            );

                            return answer;
                    }

                    NhanVien? nhanVienTheoMa = await _nhanVienService.GetEmployeeByIdAsync(result.MaNV.Value);

                    if (nhanVienTheoMa == null)
                    {
                        SetBehavior(trace, "no_data");
                        answer = $"Không tìm được nhân viên có mã {result.MaNV.Value}";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }
                    context.MaNV = result.MaNV.Value;
                    SetResolvedArgument(trace, "maNV", result.MaNV.Value);
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    duLieu = BuildEmployeeData(nhanVienTheoMa, danhSachPhongBanDuocPhepXem);
                    break;
                }

                case "get_employees_by_department":
                {
                    var result = ResolveDepartment(arguments, danhSachPhongBanDuocPhepXem);
                    if(result.Error != null || result.MaPB == null)
                    {
                        if(result.Behavior != null)
                            SetBehavior(trace, result.Behavior);
                        answer = result.Error ?? "Không xác định được phòng ban";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }
                    int maPB = result.MaPB.Value;
                    if(userContext.TenQuyen == "Trưởng phòng" && userContext.MaPB != maPB)
                    {
                        SetBehavior(trace, "denied");
                        answer = "Bạn không có quyền truy cập dữ liệu phòng ban này";
                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );
                        return answer;
                    }
                    SetResolvedArgument(trace, "maPB", maPB);
                    PhongBan? phongBanTheoMa = await _phongBanService.GetDepartmentByIdAsync(maPB);
                    if(phongBanTheoMa == null)
                    {
                        SetBehavior(trace, "no_data");
                        answer = "Không tìm thấy phòng ban có mã tương ứng trong hệ thống";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }
                    context.MaPB = maPB;
                    context.MaNV = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    phongBanDaXacMinh = phongBanTheoMa.TenPB;
                    List<NhanVien> nhanVienPhongBan = danhSachNhanVienDuocPhepXem
                        .Where(x => x.MaPB == maPB)
                        .ToList();
                    if (nhanVienPhongBan.Count == 0)
                    {
                        if (trace != null)
                        {
                            trace.Data = JsonSerializer.SerializeToElement(nhanVienPhongBan);
                        }
                        SetBehavior(trace, "no_data");
                        answer = "Phòng ban này hiện không có nhân viên";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    duLieu = nhanVienPhongBan
                        .Select(x => BuildEmployeeData(x, danhSachPhongBanDuocPhepXem))
                        .ToList();
                    break;
                }

                case "get_employees_by_position":
                {
                    string? tenCV = GetStringArgument (arguments, "tenCV");
                    if(tenCV == null)
                    {
                        SetBehavior(trace, "clarify");
                        answer = "Thiếu tên chức vụ";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }
                    string tuKhoa = TextNormalizer.NormalizeText(tenCV);
                    if(string.IsNullOrWhiteSpace(tuKhoa))
                    {
                        SetBehavior(trace, "clarify");
                        answer = "Thiếu tên chức vụ";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }
                    List<ChucVu> danhSachChucVu = await _chucVuService.GetAllPositionsAsync();
                    List<int> danhSachMaCV = danhSachChucVu
                        .Where(x => TextNormalizer.NormalizeText(x.TenCV).Contains(tuKhoa))
                        .Select(x => x.MaCV)
                        .ToList();
                    if(danhSachMaCV.Count == 0)
                    {
                        SetBehavior(trace, "no_data");
                        answer = "Không tìm thấy chức vụ";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );
                        return answer;
                    }
                    context.MaNV = null;
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    
                    List<NhanVien> nhanVienChucVu = danhSachNhanVienDuocPhepXem
                        .Where(x => x.MaCV.HasValue && danhSachMaCV.Contains(x.MaCV.Value))
                        .ToList();
        

                    if (nhanVienChucVu.Count == 0)
                    {
                        if (trace != null)
                        {
                            trace.Data = JsonSerializer.SerializeToElement(nhanVienChucVu);
                        }
                        SetBehavior(trace, "no_data");
                        answer = $"Không tìm thấy nhân viên có chức vụ {tenCV}";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    duLieu = nhanVienChucVu
                        .Select(x => BuildEmployeeData(x, danhSachPhongBanDuocPhepXem))
                        .ToList();
                    break;
                }

                case "get_employees_by_status":
                {
                    string? trangThai = GetStringArgument (arguments, "trangThai");
                    if(trangThai == null)
                    {
                        SetBehavior(trace, "clarify");
                        answer = "Chưa rõ trạng thái cần tìm";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }
                    
                    string tuKhoa = TextNormalizer.NormalizeText(trangThai);
                    if(string.IsNullOrWhiteSpace(tuKhoa))
                    {
                        SetBehavior(trace, "clarify");
                        answer = "Chưa rõ trạng thái cần tìm";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }
                    context.MaNV = null;
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<NhanVien> nhanVienTrangThai = danhSachNhanVienDuocPhepXem
                        .Where(x => !string.IsNullOrWhiteSpace(x.TrangThai)
                        && TextNormalizer.NormalizeText(x.TrangThai).Contains(tuKhoa))
                        .ToList();

                    if (nhanVienTrangThai.Count == 0)
                    {
                        if (trace != null)
                        {
                            trace.Data = JsonSerializer.SerializeToElement(nhanVienTrangThai);
                        }
                        SetBehavior(trace, "no_data");
                        answer = $"Không tìm thấy nhân viên {trangThai}";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    duLieu = nhanVienTrangThai
                        .Select(x => BuildEmployeeData(x, danhSachPhongBanDuocPhepXem))
                        .ToList();
                    break;
                }

                case "get_contracts_by_employee":
                {
                    var result = ResolveEmployee(arguments, danhSachNhanVienDuocPhepXem, danhSachPhongBanDuocPhepXem);
                    if(result.Error != null || result.MaNV == null)
                    {
                        if(result.Behavior != null)
                            SetBehavior(trace, result.Behavior);
                        answer = result.Error ?? "Không xác định được nhân viên";
                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role ="assistant",
                                Content = answer
                            }
                        );
                        return answer;
                    }
                    int maNV = result.MaNV.Value;
                    SetResolvedArgument(trace, "maNV", maNV);
                    context.MaNV = result.MaNV.Value;
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<HopDong> hopDongNhanVien = await _hopDongService.GetContractsByEmployeeIdAsync (maNV);

                    if (hopDongNhanVien.Count == 0)
                    {
                        if (trace != null)
                    {
                        trace.Data = JsonSerializer.SerializeToElement(hopDongNhanVien);
                    }
                        SetBehavior(trace, "no_data");
                        answer = "Không tìm thấy hợp đồng phù hợp";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }
                    duLieu = hopDongNhanVien
                        .Select(x => new
                        {
                            x.MaNV,
                            x.MaLoaiHD,
                            x.NgayBatDau,
                            x.NgayKetThuc,
                            x.TrangThai
                        })
                        .ToList();
                    break;
                }

                case "search_employees":
                {
                    int? maNV = GetIntArgument (arguments, "maNV");
                    string? hoTen = GetStringArgument(arguments, "hoTen");
                    int? maPB = GetIntArgument(arguments, "maPB");
                    string? tenCV = GetStringArgument(arguments, "tenCV");
                    string? trangThai = GetStringArgument(arguments, "trangThai");
                    if(arguments.ContainsKey("maPB") || arguments.ContainsKey("tenPB"))
                    {
                        var result = ResolveDepartment(arguments, danhSachPhongBanDuocPhepXem);
                        if(result.Error != null || result.MaPB == null)
                        {
                            if(result.Behavior != null)
                                SetBehavior(trace, result.Behavior);
                            answer = result.Error ?? "Không xác định được phòng ban";

                            _chatHistoryService.AddMessage(
                                conversationId,
                                new ChatMessage
                                {
                                    Role = "assistant",
                                    Content = answer
                                }
                            );

                            return answer;
                        }
                        maPB = result.MaPB.Value;
                        if(userContext.TenQuyen == "Trưởng phòng" && userContext.MaPB != maPB)
                        {
                            SetBehavior(trace, "denied");
                            answer = "Không có quyền truy cập";

                            _chatHistoryService.AddMessage(
                                conversationId,
                                new ChatMessage
                                {
                                    Role = "assistant",
                                    Content = answer
                                }
                            );

                            return answer;
                        }
                        SetResolvedArgument(trace, "maPB", maPB.Value);
                        context.MaPB = maPB;
                        context.MaNV = null;

                    }
                    else
                    {
                        context.MaPB = null;
                    }
                    if(arguments.ContainsKey("maNV") && maNV == null)
                    {
                        SetBehavior(trace, "clarify");
                        answer = "Mã nhân viên không hợp lệ";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }
                    context.MaNV = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);

                    List<int> danhSachMaNVDuocPhepXem = danhSachNhanVienDuocPhepXem
                        .Select(x => x.MaNV)
                        .ToList();
                    List<NhanVien> nhanViens = await _nhanVienService.SearchEmployeesAsync(
                        maNV, hoTen, maPB, tenCV, trangThai, danhSachMaNVDuocPhepXem);

                    if (nhanViens.Count == 0)
                    {
                        if (trace != null)
                        {
                            trace.Data = JsonSerializer.SerializeToElement(nhanViens);
                        }
                        SetBehavior(trace, "no_data");
                        answer = "Không tìm thấy nhân viên phù hợp";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    duLieu = nhanViens
                        .Select(x => BuildEmployeeData(x, danhSachPhongBanDuocPhepXem))
                        .ToList();
                    break;
                }

                case "get_attendance_by_employee":
                {
                    int? thangInt = null;
                    int? namInt = null;
                    var result = ResolveEmployee(arguments, danhSachNhanVienDuocPhepXem, danhSachPhongBanDuocPhepXem);

                    if (result.Error != null || result.MaNV == null)
                    {
                        if(result.Behavior != null)
                            SetBehavior(trace, result.Behavior);
                        answer = result.Error ?? "Không xác định được nhân viên";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    int maNV = result.MaNV.Value;
                    SetResolvedArgument(trace, "maNV", maNV);
                    int? thangArg = GetIntArgument(arguments, "thang");
                    if (arguments.ContainsKey("thang"))
                    {
                        if (thangArg == null || thangArg <1 || thangArg > 12)
                        {
                            SetBehavior(trace, "clarify");
                            answer = "Tháng không hợp lệ";

                            _chatHistoryService.AddMessage(
                                conversationId,
                                new ChatMessage
                                {
                                    Role = "assistant",
                                    Content = answer
                                }
                            );

                            return answer;
                        }

                        thangInt = thangArg.Value;
                    }
                    int? namArg = GetIntArgument(arguments, "nam");
                    if (arguments.ContainsKey("nam"))
                    {
                        if (namArg == null || namArg < 2000)
                        {
                            SetBehavior(trace, "clarify");
                            answer = "Năm không hợp lệ";

                            _chatHistoryService.AddMessage(
                                conversationId,
                                new ChatMessage
                                {
                                    Role = "assistant",
                                    Content = answer
                                }
                            );

                            return answer;
                        }

                        namInt = namArg.Value;
                    }
                    if(thangInt != null && namInt == null)
                        namInt = DateTime.Today.Year;
                    if(thangInt.HasValue)
                        SetResolvedArgument(trace, "thang", thangInt.Value);
                    if(namInt.HasValue)
                        SetResolvedArgument(trace, "nam", namInt.Value);
                    context.MaNV = result.MaNV.Value;
                    context.MaPB = null;
                    context.Thang = thangInt;
                    context.Nam = namInt;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<ChamCong> chamCongNhanVien = await _chamCongService.GetAttendanceByEmployeeAsync(maNV, thangInt, namInt);

                    if (chamCongNhanVien.Count == 0)
                    {
                        if (trace != null)
                        {
                            trace.Data = JsonSerializer.SerializeToElement(chamCongNhanVien);
                        }
                        SetBehavior(trace, "no_data");
                        answer = "Không tìm thấy dữ liệu chấm công phù hợp";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    duLieu = chamCongNhanVien
                        .Select(x => new
                        {
                            x.MaNV,
                            x.MaCa,
                            x.NgayChamCong,
                            x.GioVao,
                            x.GioRa,
                            x.SoGioLam,
                            x.TrangThai
                        });
                    thongKeBoSung = BuildAttendanceSummary(chamCongNhanVien);
                    break;
                }

                case "get_leaves_by_employee":
                {
                    int? thangInt = null;
                    int? namInt = null;
                    var result = ResolveEmployee(arguments, danhSachNhanVienDuocPhepXem, danhSachPhongBanDuocPhepXem);

                    if (result.Error != null || result.MaNV == null)
                    {
                        if(result.Behavior != null)
                            SetBehavior(trace, result.Behavior);
                        answer = result.Error ?? "Không xác định được nhân viên";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    int maNV = result.MaNV.Value;
                    SetResolvedArgument(trace, "maNV", maNV);
                    int? thangArg = GetIntArgument(arguments, "thang");
                    if(arguments.ContainsKey("thang"))
                    {
                        if (thangArg == null || thangArg < 1 || thangArg > 12)
                        {
                            SetBehavior(trace, "clarify");
                            answer = "Tháng không hợp lệ";

                            _chatHistoryService.AddMessage(
                                conversationId,
                                new ChatMessage
                                {
                                    Role = "assistant",
                                    Content = answer
                                }
                            );

                            return answer;
                        }

                        thangInt = thangArg.Value;
                    }
                    int? namArg = GetIntArgument(arguments, "nam");
                    if(arguments.ContainsKey ("nam"))
                    {
                        if (namArg == null || namArg < 2000)
                        {
                            SetBehavior(trace, "clarify");
                            answer = "Năm không hợp lệ";

                            _chatHistoryService.AddMessage(
                                conversationId,
                                new ChatMessage
                                {
                                    Role = "assistant",
                                    Content = answer
                                }
                            );

                            return answer;
                        }

                        namInt = namArg.Value;
                    }
                    if(thangInt != null && namInt == null)
                        namInt = DateTime.Today.Year;
                    context.MaNV = result.MaNV.Value;
                    context.MaPB = null;
                    if (trace != null)
                    {
                        trace.ResolvedArguments.Remove("thang");
                        trace.ResolvedArguments.Remove("nam");

                        if (thangInt.HasValue)
                            SetResolvedArgument(trace, "thang", thangInt.Value);

                        if (namInt.HasValue)
                            SetResolvedArgument(trace, "nam", namInt.Value);
                    }
                    context.Thang = thangInt;
                    context.Nam = namInt;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<NghiPhep> nghiPhepNhanVien = await _nghiPhepService.GetLeavesByEmployeeAsync(maNV, thangInt, namInt);

                    if (nghiPhepNhanVien.Count == 0)
                    {
                        if (trace != null)
                        {
                            trace.Data = JsonSerializer.SerializeToElement(nghiPhepNhanVien);
                        }
                        SetBehavior(trace, "no_data");
                        answer = "Không tìm thấy đơn phép phù hợp";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    duLieu = nghiPhepNhanVien
                        .Select(x => new
                        {
                            x.MaNV,
                            x.MaLoaiNP,
                            x.TuNgay,
                            x.DenNgay,
                            x.TrangThai
                        });
                    break;
                }

                case "get_payroll_by_employee":
                {
                    int? thangInt = null;
                    int? namInt = null;
                    var result = ResolveEmployee(arguments, danhSachNhanVienDuocPhepXem, danhSachPhongBanDuocPhepXem);

                    if (result.Error != null || result.MaNV == null)
                    {
                        if(result.Behavior != null)
                            SetBehavior(trace, result.Behavior);
                        answer = result.Error ?? "Không xác định được nhân viên";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    int maNV = result.MaNV.Value;
                    SetResolvedArgument(trace, "maNV", maNV);
                    int? thangArg = GetIntArgument(arguments, "thang");
                    if(arguments.ContainsKey("thang"))
                    {
                        if(thangArg == null || thangArg < 1 || thangArg > 12)
                        {
                            SetBehavior(trace, "clarify");
                            answer = "Tháng không hợp lệ";

                            _chatHistoryService.AddMessage(
                                conversationId,
                                new ChatMessage
                                {
                                    Role = "assistant",
                                    Content = answer
                                }
                            );

                            return answer;
                        }

                        thangInt = thangArg.Value;
                    }

                    int? namArg = GetIntArgument(arguments, "nam");
                    if(arguments.ContainsKey("nam"))
                    {
                        if(namArg == null || namArg < 2000)
                        {
                            SetBehavior(trace, "clarify");
                            answer = "Năm không hợp lệ";

                            _chatHistoryService.AddMessage(
                                conversationId,
                                new ChatMessage
                                {
                                    Role = "assistant",
                                    Content = answer
                                }
                            );

                            return answer;
                        }

                        namInt = namArg.Value;
                    }
                    if(thangInt != null && (namInt == null))
                        namInt = DateTime.Today.Year;
                    if(thangInt.HasValue)
                        SetResolvedArgument(trace, "thang", thangInt.Value);
                    if(namInt.HasValue)
                        SetResolvedArgument(trace, "nam", namInt.Value);
                    context.MaNV = result.MaNV.Value;
                    context.MaPB = null;
                    context.Thang = thangInt;
                    context.Nam = namInt;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<BangLuong> bangLuongNhanVien = await _bangLuongService.GetPayrollByEmployeeAsync(maNV, thangInt, namInt);

                    if (bangLuongNhanVien.Count == 0)
                    {
                        if (trace != null)
                        {
                            trace.Data = JsonSerializer.SerializeToElement(bangLuongNhanVien);
                        }
                        SetBehavior(trace, "no_data");
                        answer = "Không tìm thấy bảng lương phù hợp";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    duLieu = bangLuongNhanVien
                        .Select(x => new
                        {
                            x.MaNV,
                            x.Thang,
                            x.Nam,
                            x.LuongCoBan,
                            x.TongPhuCap,
                            x.TongThuong,
                            x.TongKhauTru,
                            x.SoNgayCong,
                            x.TongLuong
                        });
                    break;
                }

                case "get_allowances_by_employee":
                {
                    var result = ResolveEmployee(arguments, danhSachNhanVienDuocPhepXem, danhSachPhongBanDuocPhepXem);

                    if (result.Error != null || result.MaNV == null)
                    {
                        if(result.Behavior != null)
                            SetBehavior(trace, result.Behavior);
                        answer = result.Error ?? "Không xác định được nhân viên";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    int maNV = result.MaNV.Value;
                    SetResolvedArgument(trace, "maNV", maNV);
                    context.MaNV = maNV;
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<NhanVienPhuCapDto> phuCapNhanVien = await _phuCapService.GetAllowancesByEmployeeAsync(maNV);

                    if (phuCapNhanVien.Count == 0)
                    {
                        if (trace != null)
                        {
                            trace.Data = JsonSerializer.SerializeToElement(phuCapNhanVien);
                        }
                        SetBehavior(trace, "no_data");
                        answer = "Không tìm thấy thông tin phụ cấp phù hợp";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    bool coQuyenXemLuong = _phanQuyenService.CoQuyenXem(
                        userContext.TenQuyen, "BANG_LUONG");
                    duLieu = phuCapNhanVien
                        .Select(x => new
                    {
                        x.TenPC,
                        SoTien = coQuyenXemLuong ? x.SoTien : (decimal?)null,
                        x.NgayApDung,
                        x.TrangThai
                    })
                    .ToList();
                    break;
                }
                case "get_rewards_discipline_by_employee":
                {
                    var result = ResolveEmployee(arguments, danhSachNhanVienDuocPhepXem, danhSachPhongBanDuocPhepXem
                    );

                    if (result.Error != null || result.MaNV == null)
                    {
                        if(result.Behavior != null)
                            SetBehavior(trace, result.Behavior);
                        answer = result.Error ?? "Không xác định được nhân viên";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );

                        return answer;
                    }

                    int maNV = result.MaNV.Value;
                    SetResolvedArgument(trace, "maNV", maNV);
                    context.MaNV = maNV;
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    string? loai = GetStringArgument(arguments, "loai");
                    if (!string.IsNullOrWhiteSpace(loai))
                    {
                        SetResolvedArgument(trace, "loai", loai);
                    }
                    List<KhenThuongKyLuat> khenThuongKyLuatNhanVien = await _khenThuongKyLuatService.GetRewardsDisciplineByEmployeeAsync (maNV, loai);
                    if(khenThuongKyLuatNhanVien.Count == 0)
                    {
                        if (trace != null)
                        {
                            trace.Data = JsonSerializer.SerializeToElement(khenThuongKyLuatNhanVien);
                        }
                        SetBehavior(trace, "no_data");
                        answer = "Không tìm thấy thông tin khen thưởng/kỷ luật phù hợp";

                        _chatHistoryService.AddMessage(
                            conversationId,
                            new ChatMessage
                            {
                                Role = "assistant",
                                Content = answer
                            }
                        );
                        return answer;
                    }
                    bool coQuyenXemLuong = _phanQuyenService.CoQuyenXem(
                        userContext.TenQuyen, "BANG_LUONG");
                    bool coQuyenXemLyDoKhenThuong = _phanQuyenService.CoQuyenXem(
                        userContext.TenQuyen, "AI_XEM_LY_DO_KHEN_THUONG");

                    duLieu = khenThuongKyLuatNhanVien
                        .Select(x => new
                        {
                            x.MaNV,
                            x.Loai,

                            LyDo = AiSensitiveDataFilter.FilterRewardReason(
                                x,
                                coQuyenXemLyDoKhenThuong),

                            SoTien = AiSensitiveDataFilter.FilterAmount(
                                x.SoTien,
                                coQuyenXemLuong),

                            x.NgayQuyetDinh
                        })
                        .ToList();
                    break;
                }
                case "general":
                {
                    prompt = $$"""
                    Câu hỏi người dùng:
                    {{question}}

                    Tạo câu trả lời cho câu hỏi người dùng theo hiểu biết của bạn,
                    nếu không biết thì thành thật không tự bịa.
                    """;

                    answer = await SendToOpenAIAsync(prompt,apiKey, trace);
                    if(IsAiError(answer))
                        return answer;
                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );

                    return answer;
                }

                default:
                {
                    answer =
                        "Câu hỏi nằm ngoài phạm vi dữ liệu nhân sự mà hệ thống hiện hỗ trợ.";

                    _chatHistoryService.AddMessage(
                        conversationId,
                        new ChatMessage
                        {
                            Role = "assistant",
                            Content = answer
                        }
                    );

                    return answer;
                }
            }
            context.LastTool = tool;
            _chatHistoryService.UpdateContext(conversationId, context);
            var duLieuNhanSu =
                JsonSerializer.Serialize(duLieu);
            string thongKeNhanSu = thongKeBoSung == null
                ? string.Empty
                : $"""
                    Thống kê đã được Backend tính toán:
                    {JsonSerializer.Serialize(thongKeBoSung)}

                    Quy tắc sử dụng thống kê:
                    - Sử dụng chính xác các số liệu thống kê
                    đã được Backend tính toán.
                    - Không tự đếm lại các bản ghi.
                    - Phân biệt tổng số bản ghi và số ngày chấm công.
                    - Sử dụng SoNgayChamCong khi trả lời
                    tổng số ngày có bản ghi chấm công.
                    - Số ngày đi trễ đã nằm trong tổng số
                    ngày chấm công, không cộng thêm.
                    - Không tự suy diễn thời gian đi trễ
                    nếu không có dữ liệu xác nhận.
                    """;
            if (trace != null)
            {
                trace.Data = JsonSerializer.SerializeToElement(duLieu);
            }
            //Console.WriteLine($"DEBUG TOOL: {tool}");
            //Console.WriteLine($"DEBUG DATA: {duLieuNhanSu}");

            string kyDuLieu = "";

            if (
                tool == "get_attendance" ||
                tool == "get_leave" ||
                tool == "get_payroll"
            )
            {
                kyDuLieu = $"""
                Kỳ dữ liệu:
                Tháng: {thangDaTruyVan}
                Năm: {namDaTruyVan}
                """;
            }
            else if(
                tool == "get_attendance_by_employee" ||
                tool == "get_leaves_by_employee" ||
                tool == "get_payroll_by_employee"
            )
            {
                int? kyThang = context.Thang;
                int? kyNam = context.Nam;
                kyDuLieu = $"""
                    Kỳ dữ liệu đã truy vấn:
                    Tháng: {(kyThang.HasValue ? kyThang.Value.ToString() : "Không giới hạn")}
                    Năm: {(kyNam.HasValue ? kyNam.Value.ToString() : "Không giới hạn")}
                    """;
            }

            var answerPrompt = $"""
            Bạn là trợ lý AI của hệ thống quản lý nhân sự.

            Hãy trả lời câu hỏi của người dùng dựa trên dữ liệu thực tế
            do Backend cung cấp bên dưới.

            Quy tắc bắt buộc:
            - Chỉ sử dụng dữ liệu được cung cấp.
            - Không tự bịa số liệu hoặc thông tin.
            - Nếu dữ liệu không đủ để trả lời, hãy nói rõ dữ liệu hệ thống hiện chưa đủ.
            - Không yêu cầu người dùng phải nhập đúng từ khóa.
            - Trả lời ngắn gọn, rõ ràng bằng tiếng Việt.
            - Không tự động đưa ra quyết định nhân sự, khen thưởng,
              kỷ luật hoặc đánh giá hiệu suất.
            - Không được giả định rằng bạn có quyền truy cập trực tiếp cơ sở dữ liệu.
            - Backend đã thực hiện truy vấn và lọc dữ liệu theo yêu cầu người dùng.
            - Dữ liệu được cung cấp là kết quả của truy vấn đã thực hiện.
            - Không tự kiểm tra lại hoặc phủ nhận kết quả lọc của Backend
            chỉ vì dữ liệu không chứa tên đầy đủ của điều kiện lọc.
            - Nếu dữ liệu là danh sách có phần tử, hãy trả lời dựa trên
            các phần tử đó, không được nói rằng hệ thống thiếu dữ liệu
            để xác định điều kiện lọc đã được Backend xử lý.
            - Nếu dữ liệu là danh sách rỗng [], hãy thông báo không tìm thấy
            bản ghi phù hợp với điều kiện tìm kiếm.
            - Không tự bổ sung bản ghi ngoài dữ liệu Backend cung cấp.
                + Khi Backend cung cấp Kỳ dữ liệu, phải sử dụng tháng/năm đó để trình bày câu trả lời.
                + Nếu câu hỏi dùng cách nói tương đối như “tháng trước”, “tháng đó”, “kỳ trước”, phải chuyển thành tháng/năm cụ thể đã được Backend xác minh, không lặp lại cách nói tương đối.
                + Nếu kết quả truy vấn cho biết không có bản ghi hoặc số lượng bằng 0, hãy thông báo rõ không có dữ liệu phù hợp trong kỳ đã truy vấn; không nói chung chung rằng hệ thống thiếu dữ liệu.
            - Nếu dữ liệu là một đối tượng JSON chứa thông tin nhân viên
                đã được Backend xác minh, phải sử dụng đối tượng đó
                để trả lời câu hỏi.

                - Nếu Backend đã trả về nhân viên có MaNV và HoTen,
                không được thông báo rằng không tìm thấy nhân viên đó.

                - Khi người dùng đính chính, thay đổi hoặc sửa lại yêu cầu,
                ưu tiên đối tượng và dữ liệu Backend đã xác minh
                trong lượt truy vấn hiện tại.

                - Nếu câu hỏi chỉ chứa nội dung đính chính hoặc thay đổi
                đối tượng, hãy sử dụng tool đã xác định và dữ liệu
                truy xuất hiện tại để hiểu nghiệp vụ cần trả lời.

                - Phân biệt hai trường hợp:
                    + Không tìm thấy bản ghi phù hợp.
                    + Tìm thấy bản ghi nhưng thiếu thuộc tính được hỏi.

                - Nếu tìm thấy bản ghi nhưng thiếu thuộc tính được hỏi,
                chỉ thông báo thiếu thông tin về thuộc tính đó.
                Không được phủ nhận sự tồn tại của bản ghi.

                - Trước khi trả lời, kiểm tra sự nhất quán giữa nội dung
                câu trả lời và dữ liệu thực tế do Backend cung cấp.
            Tool đã xác định:
            {tool}

            Điều kiện truy vấn đã được Backend xử lý:
            {JsonSerializer.Serialize(arguments)}

            {kyDuLieu}

            Phòng ban đã được Backend xác minh:
            {phongBanDaXacMinh}

            Nếu Backend đã xác minh phòng ban, hãy sử dụng phòng ban đó để trình bày kết quả; không tự suy luận lại tên phòng ban từ câu hỏi.

            Dữ liệu thực tế do Backend cung cấp:
            {duLieuNhanSu}

            {thongKeNhanSu}

            Câu hỏi của người dùng:
            {question}
            """;

            answer = await SendToOpenAIAsync(answerPrompt,apiKey, trace);
            if(IsAiError(answer))
                return answer;
            SetBehavior(trace, "answer");
            _chatHistoryService.AddMessage(
                conversationId,
                new ChatMessage
                {
                    Role = "assistant",
                    Content = answer
                }
            );

            return answer;
        }

        private static bool IsAiError(string result)
        {
            return result.StartsWith(
                "OpenAI API:",
                StringComparison.OrdinalIgnoreCase
            );
        }
        private static void AddTokenUsage(
            AiEvaluationTraceDto? trace,
            JsonElement root)
        {
            if (trace == null)
                return;

            if (!root.TryGetProperty("usage", out var usage)
                || usage.ValueKind != JsonValueKind.Object)
                return;
            if (!usage.TryGetProperty("prompt_tokens", out var prompt)
                || prompt.ValueKind != JsonValueKind.Number
                || !prompt.TryGetInt32(out int promptTokens)
                || promptTokens < 0)
                return;
            if (!usage.TryGetProperty("completion_tokens", out var completion)
                || completion.ValueKind != JsonValueKind.Number
                || !completion.TryGetInt32(out int completionTokens)
                || completionTokens < 0)
                return;
            if (!usage.TryGetProperty("total_tokens", out var total)
                || total.ValueKind != JsonValueKind.Number
                || !total.TryGetInt32(out int totalTokens)
                || totalTokens < 0)
                return;
                int cachedTokens = 0;

            if (usage.TryGetProperty("prompt_tokens_details", out var details)
                && details.ValueKind == JsonValueKind.Object
                && details.TryGetProperty("cached_tokens", out var cached))
            {
                if (cached.ValueKind != JsonValueKind.Number
                    || !cached.TryGetInt32(out cachedTokens)
                    || cachedTokens < 0
                    || cachedTokens > promptTokens)
                    return;
            }
            if (totalTokens != (long)promptTokens + completionTokens)
                return;

            trace.PromptTokens += promptTokens;
            trace.CompletionTokens += completionTokens;
            trace.TotalTokens += totalTokens;
            trace.CachedTokens += cachedTokens;
            trace.UsageReportedCount++;
        }
        private static decimal? CalculateEstimatedCostUsd(
            AiEvaluationTraceDto trace)
        {
            if (trace.LlmCallCount == 0)
                return 0m;

            if (trace.UsageReportedCount != trace.LlmCallCount)
                return null;
            // Model: gpt-4.1-mini
            // Pricing: USD per 1 million tokens
            // Source: https://developers.openai.com/api/docs/models/gpt-4.1-mini

            const decimal inputPrice = 0.40m;
            const decimal cachedInputPrice = 0.10m;
            const decimal outputPrice = 1.60m;

            int uncachedTokens =
                trace.PromptTokens - trace.CachedTokens;

            decimal cost = (
                uncachedTokens * inputPrice
                + trace.CachedTokens * cachedInputPrice
                + trace.CompletionTokens * outputPrice
            ) / 1_000_000m;

            return cost;
        }
        private async Task<string> SendToOpenAIAsync(string prompt, string apiKey,  AiEvaluationTraceDto? trace)
        {
            var requestBody = new
            {
                model = "gpt-4.1-mini",
                messages = new[]
                {
                    new
                    {
                        role = "user",
                        content = prompt
                    }
                },
                temperature = 0.2
            };

            var json = JsonSerializer.Serialize(requestBody);

            using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    "https://api.openai.com/v1/chat/completions"
                );

            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                apiKey
            );

            request.Content = new StringContent(
                    json,
                    Encoding.UTF8,
                    "application/json"
                );

            try
            {
                if (trace != null)
                    trace.LlmCallCount++;

                using var response = await _httpClient.SendAsync(request);

                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"OpenAI error: {response.StatusCode} - {responseContent}");

                    if ((int)response.StatusCode == 429)
                    {
                        return "OpenAI API: Đã đạt giới hạn hoặc hết hạn mức sử dụng.";
                    }

                    return $"OpenAI API: HTTP {(int)response.StatusCode}.";
                }

                using var document = JsonDocument.Parse(responseContent);

                var root = document.RootElement;
                AddTokenUsage(trace, root);

                if (!root.TryGetProperty("choices", out var choices)
                    || choices.ValueKind != JsonValueKind.Array
                    || choices.GetArrayLength() == 0)
                {
                    return "OpenAI API: Không có kết quả trả về.";
                }

                var choice = choices[0];

                if (!choice.TryGetProperty("message", out var message)
                    || message.ValueKind != JsonValueKind.Object
                    || !message.TryGetProperty("content", out var content)
                    || content.ValueKind != JsonValueKind.String)
                {
                    return "OpenAI API: Không có nội dung phản hồi.";
                }

                var text = content.GetString();

                return string.IsNullOrWhiteSpace(text)
                    ? "OpenAI API: Nội dung phản hồi rỗng."
                    : text;
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"OpenAI HTTP exception: {ex.Message}");
                return "OpenAI API: Lỗi kết nối.";
            }
            catch (OperationCanceledException ex)
            {
                Console.WriteLine($"OpenAI Operation exception: {ex.Message}");
                return "OpenAI API: Hết thời gian chờ";
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"OpenAI JSON exception: {ex.Message}");
                return "OpenAI API: Lỗi đọc JSON.";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"OpenAI exception: {ex.Message}");
                return "OpenAI API: Có lỗi khi xử lý yêu cầu.";
            }
        }
    }
}