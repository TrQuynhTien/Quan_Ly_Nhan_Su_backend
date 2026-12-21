using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyNhanSu.API.DTOs;
using QuanLyNhanSu.API.Services;
using System.Security.Claims;
using System.Text.Json;

namespace QuanLyNhanSu.API.Controllers
{
    [Route("api/ai")]
    [ApiController]
    public class AiController : ControllerBase
    {
        private readonly AiService _aiService;

        public AiController(AiService aiService)
        {
            _aiService = aiService;
        }
        /*
        Truyền request, nếu Id ko hợp lệ trả lỗi 400
        tạo khóa hội thoại kết hợp danh tính từ JWT, mode "chat"
        nếu ko tạo đc khóa trả lỗi 401 - không xác thực
        ngược lại, gọi Askasync xử lý bình thường
        */
        [HttpPost("ask")]
        [Authorize(Roles = "Quản trị viên,Nhân viên nhân sự,Kế toán,Trưởng phòng,Ban giám đốc")]
        public async Task<IActionResult> Ask(AiQuestionRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.ConversationId))
                return BadRequest("Thiếu mã hội thoại.");

            string? conversationKey = BuildConversationKey (request.ConversationId, "chat");
            if(conversationKey == null)
                return Unauthorized();
            var userContext = GetAiUserContext();
            if(userContext == null)
                return Unauthorized();
            var result = await _aiService.AskAsync(conversationKey, request.Question, userContext);
            return Ok( new
            {
                Answer = result
            });
        }
        // [FromServices]: Lấy đối tượng từ hệ thống DI của ASP.NET Core.
        // IWebHostEnvironment: Interface cung cấp thông tin môi trường chạy ứng dụng.
        // environment: Biến tham số dùng để truy cập thông tin môi trường.
        [HttpPost("evaluate")]
        [Authorize(Roles = "Quản trị viên")]
        public async Task<IActionResult> Evaluate(
            AiQuestionRequest request,
            [FromServices] IWebHostEnvironment environment)
        {
            // chỉ cho phép kiểm thử trong môi trường phát triển
            if (!environment.IsDevelopment())
                return NotFound();
            // kiểm tra mã hội thoại
            if(string.IsNullOrWhiteSpace(request.ConversationId))
                return BadRequest("Thiếu mã hội thoại");
            //tạo khóa hội thoại riêng cho mode đánh giá
            string? conversationKey = BuildConversationKey(request.ConversationId, "evaluation");
            // kiểm tra khóa hội thoại
            if(conversationKey ==  null)
                return Unauthorized();
            var userContext = GetAiUserContext();
            if(userContext == null)
                return Unauthorized();
            // xử lý câu hỏi và ghi nhận thông tin phục vụ đánh giá
            var result = await _aiService.AskWithTraceAsync(
                conversationKey,
                request.Question,
                userContext
            );

            return Ok(result);
        }
        //tạo khóa định danh riêng cho từng cuộc hội thoại của từng tài khoản
        // mode gồm 2 options là chat hoặc evaluation (gọi api Ask => mode = chat, gọi Evaluate => mode = "evaluation")
        /*
        Mỗi khi nhận yêu cầu hỏi đáp, Backend lấy tên đăng nhập và mã nhân viên
        từ các Claim của người dùng đã được xác thực. 
        Nếu một trong hai giá trị bị null, rỗng hoặc chỉ chứa khoảng trắng, phương thức trả về null.
        Ngược lại, phương thức tạo một đối tượng ẩn danh gồm tên đăng nhập, mã nhân viên, 
        chế độ hoạt động và mã hội thoại, sau đó chuyển thành chuỗi JSON để sử dụng làm khóa định danh 
        cho việc lưu trữ và truy xuất lịch sử, ngữ cảnh hội thoại của từng tài khoản.
        */
        private string? BuildConversationKey(string conversationId, string mode)
        {
            string? tenDangNhap = User.FindFirst(ClaimTypes.Name)?.Value;
            string? maNV = User.FindFirst("MaNV")?.Value;

            if(string.IsNullOrWhiteSpace(tenDangNhap) || string.IsNullOrWhiteSpace(maNV))
            {
                return null;
            }
            return JsonSerializer.Serialize(new
            {
                tenDangNhap,
                maNV,
                mode,
                conversationId
            });
        }
        private AiUserContext? GetAiUserContext()
        {
            string? maNVClaim = User.FindFirst("MaNV")?.Value;
            if(!int.TryParse(maNVClaim, out int maNV) || maNV <=0 )
                return null;
            string? tenQuyen = User.FindFirst(ClaimTypes.Role)?.Value;
            if(string.IsNullOrWhiteSpace(tenQuyen))
                return null;
            return new AiUserContext
            {
                MaNV = maNV,
                TenQuyen = tenQuyen
            };
        }
    }
}