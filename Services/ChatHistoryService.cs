using QuanLyNhanSu.API.Models;
using QuanLyNhanSu.API.Services.Interfaces;

namespace QuanLyNhanSu.API.Services
{
    public class ChatHistoryService : IChatHistoryService
    {
        private readonly Dictionary<string, List<ChatMessage>> _histories = new();
        private readonly Dictionary<string, ChatContext> _contexts = new();
        private readonly object _lock = new();
        public void AddMessage(string conversationId, ChatMessage message)
        {
           lock (_lock)
           {
                if(!_histories.ContainsKey(conversationId))
                    _histories[conversationId] = new List<ChatMessage>();
                _histories[conversationId].Add(message);
                if(_histories[conversationId].Count > 20)
                    _histories[conversationId].RemoveAt(0);
           }
        }
        public List<ChatMessage> GetHistory(string conversationId)
        {
            lock (_lock)
            {
                if(!_histories.ContainsKey(conversationId))
                    return new List<ChatMessage>();
                return _histories[conversationId].ToList();
            }
        }
        public ChatContext GetContext(string conversationId)
        {
            lock (_lock)
            {   if(_contexts.TryGetValue(conversationId, out ChatContext? context))
                {
                    return new ChatContext
                    {
                        MaNV = context.MaNV,
                        MaPB = context.MaPB,
                        Thang = context.Thang,
                        Nam = context.Nam,
                        LastTool = context.LastTool
                    };
                }
                return new ChatContext();
            }
        }
        public void UpdateContext(string conversationId, ChatContext context)
        {
            lock (_lock)
            {
                _contexts[conversationId] = new ChatContext
                {
                    MaNV = context.MaNV,
                    MaPB = context.MaPB,
                    Thang = context.Thang,
                    Nam = context.Nam,
                    LastTool = context.LastTool
                };
            }
        }
    }
}