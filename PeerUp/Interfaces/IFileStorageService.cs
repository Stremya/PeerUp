using System.IO;
using System.Threading.Tasks;

namespace PeerUp.Interfaces
{
    public interface IFileStorageService
    {
        // Принимает поток байтов и возвращает относительный путь к файлу
        Task<string> SaveImageAsync(Stream imageStream, string fileName);

        // Проверяет существование файла
        bool Exists(string relativePath);
    }
}