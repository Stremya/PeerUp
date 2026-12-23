using PeerUp.Interfaces;
using PeerUp.Models;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Services.Stubs
{
    public class RequestServiceStub : IRequestService
    {
        public Task<BuddyRequest?> SendRequestAsync(int senderId, int receiverId, int matchScore = 0)
        {
            // Имитация успеха: создание объекта с фиктивным ID
            return Task.FromResult((BuddyRequest?)new BuddyRequest
            {
                Id = 1,
                SenderId = senderId,
                ReceiverId = receiverId,
                MatchScore = matchScore,
                Status = RequestStatus.Pending

            });
        }

        public Task<List<BuddyRequest>> GetIncomingRequestsAsync(int userId)
            => Task.FromResult(new List<BuddyRequest>());

        public Task<List<BuddyRequest>> GetOutgoingRequestsAsync(int userId)
            => Task.FromResult(new List<BuddyRequest>());

        public Task AcceptRequestAsync(int requestId)
            => Task.CompletedTask;

        public Task RejectRequestAsync(int requestId)
            => Task.CompletedTask;

        public Task<bool> HasActiveRequestAsync(int userA, int userB)
            => Task.FromResult(false); // По умолчанию заявок нет

        public Task CancelRequestAsync(int requestId) => Task.CompletedTask;
    }
}
