using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace PeerUp.Interfaces
{
    // интерфейс класса, который ходит на внешний червер и возвращает реальный список учебных заведений
    public interface IExternalApiClient
    {
        // вернуть список учебных заведений
        Task<List<string>> GetUniversitiesAsync();
    }
}
