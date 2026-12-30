using System.Text;
using System.Text.Json;
using QuanLyNhanSu.Tests.Helpers;
using Xunit;

namespace QuanLyNhanSu.Tests;

public class FakeHttpMessageHandlerTests
{
    [Fact]
    public async Task SendAsync_CapturesRequestAndReturnsFakeResponse()
    {
        // Arrange
        var handler = new FakeHttpMessageHandler();

        handler.AddResponse("Công ty có 6 nhân viên");

        using var client = new HttpClient(handler);

        string prompt = "Công ty có bao nhiêu nhân viên?";

        using var content = new StringContent(
            prompt,
            Encoding.UTF8,
            "text/plain");

        // Act
        using var response = await client.PostAsync(
            "https://api.openai.com/v1/chat/completions",
            content);

        string json = await response.Content.ReadAsStringAsync();

        using var document = JsonDocument.Parse(json);

        string? answer = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        // Assert
        Assert.True(response.IsSuccessStatusCode);
        Assert.Single(handler.RequestBodies);
        Assert.Equal(prompt, handler.RequestBodies[0]);
        Assert.Equal("Công ty có 6 nhân viên", answer);
    }
}