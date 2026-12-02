using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;

namespace QuanLyNhanSu.API.Services
{
    public class ChatHistoryService : IChatHistoryService
    {
        private readonly Dictionary<string, List<ChatMessage>> _histories = new();
        private readonly Dictionary<string, ChatContext> _contexts = new();
        public void AddMessage(string conversationId, ChatMessage message)
        {
            if(!_histories.ContainsKey(conversationId))
            {
                _histories[conversationId] = new List<ChatMessage>();
            }
            _histories[conversationId].Add(message);
            if(_histories[conversationId].Count > 20)
            {
                _histories[conversationId].RemoveAt(0);
            }
        }
        public List<ChatMessage> GetHistory(string conversationId)
        {
            if(!_histories.ContainsKey(conversationId))
                return new List<ChatMessage>();
            return _histories[conversationId];
        }
        public ChatContext GetContext(string conversationId)
        {
            if(_contexts.TryGetValue(conversationId, out ChatContext? context))
                return context;
            return new ChatContext();
        }
        public void UpdateContext(string conversationId, ChatContext context)
        {
            _contexts[conversationId] = context;
        }
    }
}