using System.Text;
using System.Linq;
using System.Text.Json;
using QuanLyNhanSu.API.DTOs;
using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;
using QuanLyNhanSu.API.Helpers;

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
            IPhongBanService phongBanService)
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
        private async Task<(int? MaNV, string? Error)> ResolveEmployeeAsync(Dictionary<string, JsonElement> arguments)
        {
            int? maNV = GetIntArgument(arguments, "maNV");
            if(arguments.ContainsKey("maNV"))
            {
                if(maNV == null || maNV <= 0)
                    return (null, "Mã nhân viên không hợp lệ");
                NhanVien? nhanVienTheoMa = await _nhanVienService.GetEmployeeByIdAsync(maNV.Value);
                if (nhanVienTheoMa == null)
                    return (null, "Không tìm thấy nhân viên");
                string? hoTenArg = GetStringArgument(arguments, "hoTen");
                if(hoTenArg != null)
                {
                    string tenYeuCau = TextNormalizer.NormalizeText (hoTenArg);
                    string tenThucTe = TextNormalizer.NormalizeText (nhanVienTheoMa.HoTen);
                    if (!tenThucTe.Contains(tenYeuCau))
                        return (null, "Mã và tên nhân viên không khớp");
                }
                if(arguments.ContainsKey("maPB") || arguments.ContainsKey("tenPB"))
                {
                    var phongBan = await ResolveDepartmentAsync(arguments);
                    if(phongBan.MaPB == null || phongBan.Error !=null)
                        return (null, "Không xác định được phòng ban");
                    if(nhanVienTheoMa.MaPB != phongBan.MaPB)
                    {
                        return (null, "Nhân viên không thuộc phòng ban được yêu cầu");
                    }
                }
                return (nhanVienTheoMa.MaNV, null);
            }
            string? hoTen = GetStringArgument(arguments, "hoTen");
            bool coPhongBan = arguments.ContainsKey("maPB") || arguments.ContainsKey("tenPB");
            if(hoTen == null)
                return (null, "Thiếu tên nhân viên");
            List<NhanVien> nhanViens = await _nhanVienService.GetEmployeeByNameAsync(hoTen);
            if(nhanViens.Count == 0)
                return (null, $"Không tìm thấy nhân viên tên {hoTen}");
            if(!coPhongBan)
            {
                if(nhanViens.Count == 1)
                    return (nhanViens[0].MaNV, null);
                return (null, $"Có nhiều nhân viên tên {hoTen}, hãy cung cấp thêm mã nhân viên hoặc phòng ban");
            }
            var result = await ResolveDepartmentAsync(arguments);
            if(result.MaPB == null)
            {
                return (null, result.Error ?? "Không xác định được phòng ban");
            }
            int maPB = result.MaPB.Value;
            List<NhanVien> nhanVienPhongBan =  nhanViens
                .Where(x => x.MaPB == maPB)
                .ToList();
            if(nhanVienPhongBan.Count == 0)
                return (null, $"Không tìm thấy nhân viên tên {hoTen} thuộc phòng ban này");
            if(nhanVienPhongBan.Count > 1)
                return (null, $"Có nhiều nhân viên tên {hoTen} cùng thuộc phòng ban này");
            return (nhanVienPhongBan[0].MaNV, null);
        }
        private async Task<(int? MaPB, string? Error)> ResolveDepartmentAsync(Dictionary<string, JsonElement> arguments)
        {
            int? maPB = GetIntArgument(arguments, "maPB");
            if(arguments.ContainsKey("maPB"))
            {
                if(maPB == null || maPB <=0)
                    return (null, "Mã phòng ban không hợp lệ");
                var phongBan = await _phongBanService.GetDepartmentByIdAsync(maPB.Value);
                if(phongBan==null)
                    return (null, "Không tìm thấy phòng ban");
                return (phongBan.MaPB, null);
            }
            string? tenPB = GetStringArgument(arguments, "tenPB");
            if(arguments.ContainsKey("tenPB"))
            {
                if(tenPB == null)
                    return(null, "Tên Phòng ban không hợp lệ");
                string keyword = TextNormalizer.NormalizeDepartmentName(tenPB);
                if(string.IsNullOrWhiteSpace(keyword))
                    return (null, "Tên phòng ban không hợp lệ");
                var phongBans = await _phongBanService.GetAllDepartmentsAsync();
                var exactMatches = phongBans
                    .Where(x=> TextNormalizer.NormalizeDepartmentName(x.TenPB)== keyword)
                    .ToList();
                if(exactMatches.Count == 1)
                    return(exactMatches[0].MaPB, null);
                if(exactMatches.Count > 1)
                    return (null, "Có nhiều phòng ban trùng tên");
                var partialMatches = phongBans
                    .Where(x => TextNormalizer.NormalizeDepartmentName(x.TenPB).Contains(keyword))
                    .ToList();
                if(partialMatches.Count == 1)
                    return (partialMatches[0].MaPB, null);
                if(partialMatches.Count > 1)
                    return (null, "Có nhiều phòng ban phù hợp, vui lòng nhập rõ hơn");
                return (null, "Không tìm thấy phòng ban phù hợp");
            }
            return(null, "Thiếu thông tin phòng ban");
        }
        public async Task<string> AskAsync(string conversationId, string question)
        {
            if (string.IsNullOrWhiteSpace(question))
            {
                return "Vui lòng nhập câu hỏi.";
            }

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

            List<PhongBan> danhSachPhongBan = await _phongBanService.GetAllDepartmentsAsync();
            string danhSachPhongBanJson = JsonSerializer.Serialize(danhSachPhongBan
                .Select(x => new {x.MaPB, x.TenPB}));
            List<NhanVien> danhSachNhanVien = await _nhanVienService.GetAllEmployeesAsync();
            string danhSachNhanVienJson = JsonSerializer.Serialize(danhSachNhanVien
                .Select(x => new {x.MaNV, x.HoTen, x.MaPB}));
            string danhSachTrangThaiJson = JsonSerializer.Serialize(danhSachNhanVien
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
                - get_overview: Tổng quan tình hình nhân sự.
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
                Nếu chỉ hỏi khen thưởng: loai = "Khen thưởng".
                Nếu chỉ hỏi kỷ luật: loai = "Kỷ luật".
                Nếu hỏi chung cả hai: không truyền loai.

                4. Khác

                - general: Câu hỏi thông thường không cần truy vấn dữ liệu nhân sự.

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

                Chỉ áp dụng bước nhận diện tên/mã khi employeeReference = "explicit".

                - Đối chiếu tên nhân viên với danh sách Backend cung cấp.
                - Hiểu tên đầy đủ, tên không dấu, tên một phần và cách gọi tự nhiên.
                - Nếu xác định duy nhất một nhân viên, truyền maNV tương ứng.
                - Nếu nhiều nhân viên phù hợp, giữ hoTen người dùng cung cấp;
                không tự chọn một maNV.
                - Nếu không tìm thấy nhân viên, giữ hoTen gốc;
                không tự tạo maNV.
                - Nếu người dùng cung cấp mã nhân viên, giữ nguyên mã đó
                để Backend xác minh, kể cả khi mã không có trong danh sách.
                - Nếu người dùng cung cấp cả mã và tên, truyền đầy đủ
                maNV và hoTen để Backend kiểm tra tính nhất quán.
                - Nếu câu hỏi nêu cả nhân viên và phòng ban,
                phải giữ đầy đủ điều kiện phòng ban để Backend xác minh.
                - Không lấy MaNV từ ChatContext để thay thế một nhân viên
                mới được người dùng nêu rõ.

                V. NHẬN DIỆN PHÒNG BAN

                - Đối chiếu với danh sách phòng ban Backend cung cấp.
                - Hiểu tên đầy đủ, viết tắt, không dấu và cách diễn đạt tương đương.
                - Nếu xác định duy nhất một phòng ban, truyền maPB tương ứng.
                - Nếu không xác định được hoặc có nhiều phòng ban phù hợp,
                giữ tenPB người dùng đề cập để Backend xử lý.
                - Không tự tạo maPB hoặc chọn đại một phòng ban.
                - Nếu người dùng yêu cầu một phòng ban cụ thể,
                maPB phải là phòng ban ĐƯỢC YÊU CẦU,
                không phải phòng ban thực tế của nhân viên.
                - Không bỏ điều kiện phòng ban nếu phát hiện mâu thuẫn
                giữa phòng ban yêu cầu và hồ sơ nhân viên.
                - Không tự thêm phòng ban từ hồ sơ nhân viên
                khi người dùng không yêu cầu và ngữ cảnh không liên quan.
                - Nếu người dùng tham chiếu "phòng đó",
                chỉ sử dụng thông tin đã có căn cứ trong lịch sử/ngữ cảnh.
                - Không tự chọn một phòng ban khi ngữ cảnh không rõ.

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

                - Hỏi hồ sơ một nhân viên: get_employee_by_name.
                - Hỏi một nhóm theo phòng ban: get_employees_by_department
                hoặc search_employees khi cần kết hợp điều kiện.
                - Hỏi một nhóm theo chức vụ: get_employees_by_position.
                - Hỏi một nhóm theo trạng thái: get_employees_by_status.
                - Hỏi lọc nhiều điều kiện: ưu tiên search_employees.

                PHÂN BIỆT PHẠM VI CHẤM CÔNG, NGHỈ PHÉP VÀ BẢNG LƯƠNG

                - Thống kê chấm công toàn công ty: get_attendance.
                - Thống kê nghỉ phép toàn công ty: get_leave.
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
                Nếu MaNV của Trần Thị Bình là 2:
                {"tool":"get_rewards_discipline_by_employee","employeeReference":"explicit","periodReference":"none","arguments":{"maNV":2,"loai":"Khen thưởng"}}

                Ví dụ 12
                Câu hỏi: "Người đó có bị kỷ luật không?"
                {"tool":"get_rewards_discipline_by_employee","employeeReference":"context","periodReference":"none","arguments":{"loai":"Kỷ luật"}}

                Ví dụ 13
                Câu hỏi: "Cho tôi bảng lương Nguyễn Văn An tháng 9/2026"
                Nếu Nguyễn Văn An có MaNV = 1:
                {"tool":"get_payroll_by_employee","employeeReference":"explicit","periodReference":"explicit","arguments":{"maNV":1,"thang":9,"nam":2026}}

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

            string toolJson = await SendToOpenAIAsync(prompt, apiKey);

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
            if(employeeReference == "context")
            {
                if(context.MaNV == null)
                {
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
                thangTK = DateTime.Today.Month;
                namTK = DateTime.Today.Year;
            }
            if(laThongKeTheoThang && periodReference == "explicit")
            {
                int? thangArg = GetIntArgument(arguments, "thang");
                int? namArg = GetIntArgument(arguments, "nam");
                if(!arguments.ContainsKey("thang"))
                {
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
                    var result = await ResolveEmployeeAsync(arguments);
                    if(result.Error != null || result.MaNV == null)
                    {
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
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    duLieu = nhanVienTheoMa;
                    break;
                }

                case "get_employees_by_department":
                {
                    var result = await ResolveDepartmentAsync(arguments);
                    if(result.Error != null || result.MaPB == null)
                    {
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
                    PhongBan? phongBanTheoMa = await _phongBanService.GetDepartmentByIdAsync(maPB);
                    if(phongBanTheoMa == null)
                    {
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
                    List<NhanVien> nhanVienPhongBan = await _nhanVienService.GetEmployeesByDepartmentAsync (maPB);
                    if (nhanVienPhongBan.Count == 0)
                    {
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

                    duLieu = nhanVienPhongBan;
                    break;
                }

                case "get_employees_by_position":
                {
                    string? tenCV = GetStringArgument (arguments, "tenCV");
                    if(tenCV == null)
                    {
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
                    context.MaNV = null;
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<NhanVien> nhanVienChucVu = await _nhanVienService.GetEmployeesByPositionAsync(tenCV);

                    if (nhanVienChucVu.Count == 0)
                    {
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

                    duLieu = nhanVienChucVu;
                    break;
                }

                case "get_employees_by_status":
                {
                    string? trangThai = GetStringArgument (arguments, "trangThai");
                    if(trangThai == null)
                    {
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
                    List<NhanVien> nhanVienTrangThai = await _nhanVienService.GetEmployeesByStatusAsync(trangThai);

                    if (nhanVienTrangThai.Count == 0)
                    {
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

                    duLieu = nhanVienTrangThai;
                    break;
                }

                case "get_contracts_by_employee":
                {
                    var result = await ResolveEmployeeAsync(arguments);
                    if(result.Error != null || result.MaNV == null)
                    {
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
                    context.MaNV = result.MaNV.Value;
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<HopDong> hopDongNhanVien = await _hopDongService.GetContractsByEmployeeIdAsync (maNV);

                    if (hopDongNhanVien.Count == 0)
                    {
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
                    duLieu = hopDongNhanVien;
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
                        var result = await ResolveDepartmentAsync(arguments);
                        if(result.Error != null || result.MaPB == null)
                        {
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
                        context.MaPB = maPB;
                        context.MaNV = null;

                    }
                    else
                    {
                        context.MaPB = null;
                    }
                    if(arguments.ContainsKey("maNV") && maNV == null)
                    {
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

                    List<NhanVien> nhanViens = await _nhanVienService.SearchEmployeesAsync(maNV, hoTen, maPB, tenCV, trangThai);

                    if (nhanViens.Count == 0)
                    {
                        answer =
                            "Không tìm thấy nhân viên phù hợp";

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

                    duLieu = nhanViens;
                    break;
                }

                case "get_attendance_by_employee":
                {
                    int? thangInt = null;
                    int? namInt = null;
                    var result = await ResolveEmployeeAsync(arguments);

                    if (result.Error != null || result.MaNV == null)
                    {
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
                    int? thangArg = GetIntArgument(arguments, "thang");
                    if (arguments.ContainsKey("thang"))
                    {
                        if (thangArg == null || thangArg <1 || thangArg > 12)
                        {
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
                    context.Thang = thangInt;
                    context.Nam = namInt;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<ChamCong> chamCongNhanVien = await _chamCongService.GetAttendanceByEmployeeAsync(maNV, thangInt, namInt);

                    if (chamCongNhanVien.Count == 0)
                    {
                        answer =
                            "Không tìm thấy dữ liệu chấm công phù hợp";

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

                    duLieu = chamCongNhanVien;
                    break;
                }

                case "get_leaves_by_employee":
                {
                    int? thangInt = null;
                    int? namInt = null;
                    var result = await ResolveEmployeeAsync(arguments);

                    if (result.Error != null || result.MaNV == null)
                    {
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
                    int? thangArg = GetIntArgument(arguments, "thang");
                    if(arguments.ContainsKey("thang"))
                    {
                        if (thangArg == null || thangArg < 1 || thangArg > 12)
                        {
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
                    context.Thang = thangInt;
                    context.Nam = namInt;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<NghiPhep> nghiPhepNhanVien = await _nghiPhepService.GetLeavesByEmployeeAsync(maNV, thangInt, namInt);

                    if (nghiPhepNhanVien.Count == 0)
                    {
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

                    duLieu = nghiPhepNhanVien;
                    break;
                }

                case "get_payroll_by_employee":
                {
                    int? thangInt = null;
                    int? namInt = null;
                    var result = await ResolveEmployeeAsync(arguments);

                    if (result.Error != null || result.MaNV == null)
                    {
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
                    int? thangArg = GetIntArgument(arguments, "thang");
                    if(arguments.ContainsKey("thang"))
                    {
                        if(thangArg == null || thangArg < 1 || thangArg > 12)
                        {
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
                    context.MaNV = result.MaNV.Value;
                    context.MaPB = null;
                    context.Thang = thangInt;
                    context.Nam = namInt;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<BangLuong> bangLuongNhanVien = await _bangLuongService.GetPayrollByEmployeeAsync(maNV, thangInt, namInt);

                    if (bangLuongNhanVien.Count == 0)
                    {
                        answer =
                            "Không tìm thấy bảng lương phù hợp";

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

                    duLieu = bangLuongNhanVien;
                    break;
                }

                case "get_allowances_by_employee":
                {
                    var result = await ResolveEmployeeAsync(arguments);

                    if (result.Error != null || result.MaNV == null)
                    {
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
                    context.MaNV = maNV;
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    List<NhanVienPhuCapDto> phuCapNhanVien = await _phuCapService.GetAllowancesByEmployeeAsync(maNV);

                    if (phuCapNhanVien.Count == 0)
                    {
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

                    duLieu = phuCapNhanVien;
                    break;
                }
                case "get_rewards_discipline_by_employee":
                {
                    var result = await ResolveEmployeeAsync(arguments);

                    if (result.Error != null || result.MaNV == null)
                    {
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
                    context.MaNV = maNV;
                    context.MaPB = null;
                    context.LastTool = tool;
                    _chatHistoryService.UpdateContext(conversationId, context);
                    string? loai = GetStringArgument(arguments, "loai");
                    List<KhenThuongKyLuat> khenThuongKyLuatNhanVien = await _khenThuongKyLuatService.GetRewardsDisciplineByEmployeeAsync (maNV, loai);
                    if(khenThuongKyLuatNhanVien.Count == 0)
                    {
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
                    duLieu = khenThuongKyLuatNhanVien;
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

                    answer = await SendToOpenAIAsync(prompt,apiKey);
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

            Câu hỏi của người dùng:
            {question}
            """;

            answer = await SendToOpenAIAsync(answerPrompt,apiKey);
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

        private static bool IsAiError(string result)
        {
            return result.StartsWith(
                "OpenAI API:",
                StringComparison.OrdinalIgnoreCase
            );
        }

        private async Task<string> SendToOpenAIAsync(string prompt, string apiKey)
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
                var response = await _httpClient.SendAsync(request);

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