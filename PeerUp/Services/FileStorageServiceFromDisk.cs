using System;
using System.IO;
using System.Threading.Tasks;
using PeerUp.Interfaces;

namespace PeerUp.Services
{
    public class FileStorageServiceFromDisk : IFileStorageService
    {
        private readonly string _uploadFolder;

        public FileStorageServiceFromDisk()
        {
            // Папка Uploads будет лежать рядом с exe файлом приложения
            _uploadFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Uploads");

            if (!Directory.Exists(_uploadFolder))
                Directory.CreateDirectory(_uploadFolder);
        }

        public async Task<string> SaveImageAsync(Stream imageStream, string originalFileName)
        {
            // генерация уникального имени, чтобы избежать конфликтов
            var extension = Path.GetExtension(originalFileName);
            var uniqueName = $"{Guid.NewGuid():N}{extension}";
            var fullPath = Path.Combine(_uploadFolder, uniqueName);

            await using var fileStream = new FileStream(fullPath, FileMode.CreateNew);
            await imageStream.CopyToAsync(fileStream);

            // Возвращаем только имя файла (относительный путь), а не полный путь C:\...
            return uniqueName;
        }

        public bool Exists(string relativePath) => File.Exists(Path.Combine(_uploadFolder, relativePath));
    }
}