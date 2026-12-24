using System;
using System.IO;

namespace PeerUp.Services
{
    public class FileLogger
    {
        // путь куда пойдет результат
        private readonly string _logPath;
        // "замок", чтобы при асинхронности потоки ждали прежде чем входить
        private readonly object _lock = new object();

        public FileLogger()
        {
            // нужно чтобы логгер был в корне проекта
            _logPath = Path.Combine(AppContext.BaseDirectory, "peerup.log");
        }

        // действие логгера
        public void Log(string message)
        {
            // строка с причинами ошибок и т.д
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} | {message}";
            lock (_lock)
            {
                // основное действие
                File.AppendAllText(_logPath, line + Environment.NewLine);
            }
        }
    }
}
