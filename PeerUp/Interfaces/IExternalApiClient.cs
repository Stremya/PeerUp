using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Interfaces
{
    // контракт внешнего API: тянет список учебных заведений с сервера
    public interface IExternalApiClient
    {
        // вернуть список учебных заведений
        Task<List<string>> GetUniversitiesAsync();
    }
}
