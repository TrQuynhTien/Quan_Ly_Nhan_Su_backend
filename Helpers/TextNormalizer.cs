using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;

namespace QuanLyNhanSu.API.Helpers
{
    public static class TextNormalizer
    {
        public static string NormalizeDepartmentName(string value)
        {
            string text = NormalizeText(value);
            text = Regex.Replace(text, @"^(phong|pb)\s+", "").Trim();
            return text switch
            {
                "cntt" => "cong nghe thong tin",
                "ns" => "nhan su",
                "kt" => "ke toan",
                "kd" => "kinh doanh",
                _ => text
            };
        }
        public static string NormalizeText(string value)
        {
            // xóa khoảng trắng thừa đầu cuối, chuyển thành chữ thường ko phụ thuộc ngôn ngữ máy, tách ký tự có dấu thành ký tự cơ bản và dấu kết hợp
            string text = value.Trim().ToLowerInvariant()
                .Normalize (NormalizationForm.FormD);
            // tạo object xây dựng chuỗi mới bằng cách thêm từng ký tự (StringBuilder)
            var builder = new StringBuilder();
            foreach (char c in text)
            {
                // xác định loại unicode của ký tự c != nhóm dấu kết hợp NonSpacingMark (nhóm dấu ko chiếm vị trí riêng - dấu tiếng Việt)
                if(CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    builder.Append(c == 'đ' ? 'd' : c); //xử lý riêng với trường hợp dấu ngoại lệ "đ"
                }
            }
            //chuyển nội dung stringbuilder về dạng string, chuẩn hóa về dạng Unicode chuẩn NFC. Thay mọi nhóm ký tự khoảng trắng liên tiếp bằng dấu cách
            return Regex.Replace(builder.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ").Trim();
        }
    }
}