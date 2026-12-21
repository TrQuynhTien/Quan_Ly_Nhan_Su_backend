using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using QuanLyNhanSu.API.DTOs;
using QuanLyNhanSu.API.Services;

namespace QuanLyNhanSu.API.Controllers
{
    [Route("api/phan-quyens")]
    [ApiController]
    [Authorize]
    public class PhanQuyenController : ControllerBase
    {
        private readonly PhanQuyenService _phanQuyenService;
        public PhanQuyenController(PhanQuyenService phanQuyenService)
        {
            _phanQuyenService = phanQuyenService;
        }
        /*
        - Lấy tên vai trò từ Claim của người dùng đã xác thực.
        - Nếu thiếu tên vai trò, trả lỗi 401.
        - Gọi PhanQuyenService để lấy danh sách quyền hạn
        tương ứng với vai trò.
        - Nếu không tìm thấy cấu hình phân quyền, trả lỗi 404.
        - Nếu thành công, trả về thông tin phân quyền cho Frontend.
        */
        [HttpGet("me")]
        public IActionResult GetMyPermissions()
        {
            var tenQuyen = User.FindFirst(ClaimTypes.Role)?.Value;

            if (string.IsNullOrWhiteSpace(tenQuyen))
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Không xác định được quyền của người dùng."
                });
            }

            var response = _phanQuyenService.TaoPhanQuyen(tenQuyen);

            if (response == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy cấu hình phân quyền."
                });
            }

            return Ok(new
            {
                success = true,
                message = "Lấy phân quyền thành công.",
                data = response
            });
        }
    }
}