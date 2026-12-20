using PeerUp.Interfaces;
using PeerUp.Models;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Services.Stubs
{
    // заглушка реализации интерфейса
    public class ChatServiceStub : IChatService
    {
        public Task SendMessageAsync(int requestId, int senderId, string content)
            => Task.CompletedTask;

        public Task<List<ChatMessage>> GetMessagesAsync(int requestId)
            => Task.FromResult(new List<ChatMessage>());

        public Task MarkAsReadAsync(int requestId, int readerId) => Task.CompletedTask;
    }
}
