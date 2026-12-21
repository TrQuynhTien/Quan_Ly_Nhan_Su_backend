using System.Text.Json;

namespace QuanLyNhanSu.API.DTOs;

public class AiEvaluationTraceDto
{
    public string? Tool { get; set; }
    public string? EmployeeReference { get; set; }
    public string? PeriodReference { get; set; }
    public Dictionary<string, JsonElement> Arguments { get; set; } = new();
    public JsonElement? Data { get; set; }
    public string Answer { get; set; } = string.Empty;
    public double ResponseTimeMs { get; set; }
    public string? Error { get; set; }
    public Dictionary<string, JsonElement> ResolvedArguments { get; set; } = new();
    public string? Behavior { get; set; }
}