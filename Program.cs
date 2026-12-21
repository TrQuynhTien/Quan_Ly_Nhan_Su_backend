using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using QuanLyNhanSu.API.Data;
using QuanLyNhanSu.API.Services;
using QuanLyNhanSu.API.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
// Đăng ký QuanLyNhanSuDbContext vào DI Container
// và cấu hình sử dụng SQL Server với chuỗi kết nối
// được đọc từ hệ thống cấu hình ứng dụng.
builder.Services.AddDbContext<QuanLyNhanSuDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    )           
);
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:4200",
                "https://hrm-enterprise-steel.vercel.app",
                "https://hrm-enterprise-alxuxbxgy-phats-projects-5afabddf.vercel.app"
            )
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});
// vòng đời instance = 1 HTTP request
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<NghiPhepService>();
builder.Services.AddScoped<BangLuongService>();
builder.Services.AddScoped<ThongKeService>();
builder.Services.AddScoped<HrmAnalyticsService>();
builder.Services.AddHttpClient<AiService>();
builder.Services.AddScoped<INhanVienService, NhanVienService>();
builder.Services.AddScoped<IHopDongService, HopDongService>(); 
// vòng đời instance gắn với 1 lần khởi động BE, ko phụ thuộc phiên đăng nhập
builder.Services.AddSingleton<IChatHistoryService, ChatHistoryService>(); 
builder.Services.AddScoped<IChamCongService, ChamCongService>();
builder.Services.AddScoped<INghiPhepService, NghiPhepService>();
builder.Services.AddScoped<IBangLuongService, BangLuongService>();
builder.Services.AddScoped<IPhuCapService, PhuCapService>();
builder.Services.AddScoped<IKhenThuongKyLuatService, KhenThuongKyLuatService>();
builder.Services.AddScoped<IPhongBanService, PhongBanService>();
builder.Services.AddScoped<PhanQuyenService>();
builder.Services.AddScoped<IChucVuService, ChucVuService>();
builder.Services.AddAuthorization();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],

            IssuerSigningKey = new SymmetricSecurityKey(
                System.Text.Encoding.UTF8.GetBytes(
                    builder.Configuration["Jwt:Key"]!
                )
            )
        };
    });

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Nhập JWT token"
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("bearer", document)] = []
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline.

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();
app.UseCors("AllowFrontend");
app.UseAuthentication(); 
app.UseAuthorization(); 

app.MapGet("/", () => "QuanLyNhanSu API is running");

app.MapControllers();//ánh xạ controller

app.Run();
