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
    // Số lần gọi LLM
    public int LlmCallCount { get; set; }

    // Tổng số token đầu vào
    public int PromptTokens { get; set; }

    // Số token đầu vào được cache
    public int CachedTokens { get; set; }

    // Tổng số token đầu ra
    public int CompletionTokens { get; set; }

    // Tổng số token tiêu thụ
    public int TotalTokens { get; set; }

    // Số lần nhận được dữ liệu thống kê token
    public int UsageReportedCount { get; set; }

    // Chi phí ước tính theo USD
    public decimal? EstimatedCostUsd { get; set; }
}