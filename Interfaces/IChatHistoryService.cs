using QuanLyNhanSu.API.Models;
namespace QuanLyNhanSu.API.Services.Interfaces
{
    public interface IChatHistoryService
    {
        void AddMessage(string conversationId, ChatMessage message);
        List<ChatMessage> GetHistory(string conversationId);
        ChatContext GetContext(string conversationId);
        void UpdateContext(string conversationId, ChatContext context);
    }
}