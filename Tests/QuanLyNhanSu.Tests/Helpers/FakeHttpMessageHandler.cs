using System.Net;
using System.Text;
using System.Text.Json;

namespace QuanLyNhanSu.Tests.Helpers;

public class FakeHttpMessageHandler : HttpMessageHandler
{
    public List<string> RequestBodies { get; } = new();

    private readonly Queue<string> _responses = new();

    public void AddResponse(string content)
    {
        _responses.Enqueue(content);
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        string body = request.Content == null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(
                cancellationToken);

        RequestBodies.Add(body);

        if (_responses.Count == 0)
        {
            throw new InvalidOperationException(
                "Không còn phản hồi giả lập.");
        }

        string content = _responses.Dequeue();

        var responseBody = new
        {
            choices = new[]
            {
                new
                {
                    message = new
                    {
                        role = "assistant",
                        content
                    }
                }
            }
        };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(responseBody),
                Encoding.UTF8,
                "application/json")
        };
    }
}