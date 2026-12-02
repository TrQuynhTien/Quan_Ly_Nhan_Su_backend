namespace QuanLyNhanSu.API.DTOs
{
    public class NhanVienPhuCapDto
    {
        public int MaPC { get; set; }
        public string TenPC { get; set; } = string.Empty;
        public decimal SoTien { get; set; }
        public DateTime NgayApDung { get; set; }
        public string? TrangThai { get; set; }
        public string? MoTa {get; set;}
    }
}