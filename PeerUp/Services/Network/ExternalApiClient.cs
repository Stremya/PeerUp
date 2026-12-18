using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using PeerUp.Interfaces;
using System.Diagnostics;
using PeerUp.Services;


namespace PeerUp.Services.Network
{
    // реализация клиента внешнего API для получения списка учебных заведений
    public class ExternalApiClient : IExternalApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly FileLogger _logger;

        // конструктор принимает HttpClient
        public ExternalApiClient(HttpClient? httpClient = null, FileLogger? logger = null)
        {
            _httpClient = httpClient ?? new HttpClient();
            _logger = logger ?? new FileLogger();

            // API hh.ru требует обязательный заголовок User-Agent, иначе вернет ошибку 403
            if (!_httpClient.DefaultRequestHeaders.Contains("User-Agent"))
            {
                _httpClient.DefaultRequestHeaders.Add("User-Agent", "PeerUpStudentApp/1.0");
            }
        }

        // получить список названий учебных заведений на русском языке
        public async Task<List<string>> GetUniversitiesAsync()
        {
            var resultList = new List<string>();

            try
            {
                // отправляем GET-запрос к справочнику учебных заведений hh.ru (поиск по слову "колледж" и "университет" в РФ)
                string baseUrl = "https://hh.ru";
                string endpoint = "/suggests/educational_institutions?text=%D1%83%D0%BD%D0%B8%D0%B2%D0%B5%D1%80%D1%81%D0%B8%D1%82%D0%B5%D1%82&area=113";
                string url = baseUrl + endpoint;
                HttpResponseMessage response = await _httpClient.GetAsync(url);

                // проверочка, чтобы сервек ответил успешно (код 200 OK)
                if (response.IsSuccessStatusCode)
                {
                    string json = await response.Content.ReadAsStringAsync();
                    var data = JsonSerializer.Deserialize<HhInstitutionsResponse>(json);

                    if (data?.Items != null)
                    {
                        resultList.AddRange(data.Items
                            .Where(i => !string.IsNullOrWhiteSpace(i.Text))
                            .Select(i => i.Text!));
                    }
                }
                else
                {
                    // записываем код ошибки в лог-файл, если сервер вернул не 200 OK
                    _logger.Log($"[ExternalApiClient] Сервер hh.ru вернул ошибку: {(int)response.StatusCode} {response.ReasonPhrase}");
                }
            }
            catch (Exception ex)
            {
                // вывод ошибки, чтобы видеть причину сбоя API
                // выводит ошибку в консоль, окно отладки и записывает в .log через FileLogger
                string errorMessage = $"[ExternalApiClient] Ошибка API: {ex.Message}";
                Console.WriteLine($"[ExternalApiClient] Ошибка API: {ex.Message}");
                Debug.WriteLine($"[ExternalApiClient] Ошибка API: {ex.Message}");
                _logger.Log(errorMessage);
            }


            // объединяю полученные данные с базовым списком и убираю дубликаты
            resultList.AddRange(GetFallbackUniversities());

            return resultList
                .Distinct()
                .ToList();
        }

        // базовый список учебных заведений (всегда доступен даже без интернета)
        private static List<string> GetFallbackUniversities()
        {
            return new List<string>
            {
                "Компьютерная академия ТОП (IT Top College)",
                "Забайкальский государственный университет (ЗабГУ)",
                "Читинская государственная медицинская академия (ЧГМА)",
                "Забайкальский институт железнодорожного транспорта (ЗабИЖТ)",
                "Читинский институт Байкальского государственного университета (ЧИ БГУ)",
                "Московский государственный университет имени М.В. Ломоносова (МГУ)",
                "Московский государственный технический университет имени Н.Э. Баумана (МГТУ)",
                "Национальный исследовательский университет «Высшая школа экономики» (НИУ ВШЭ)",
                "Санкт-Петербургский государственный университет (СПбГУ)",
                "Университет ИТМО"
            };
        }

        // вспомогательная модель корневого ответа API hh.ru
        private class HhInstitutionsResponse
        {
            [JsonPropertyName("items")]
            public List<HhInstitutionItem>? Items { get; set; }
        }

        // вспомогательная модель одного учебного заведения
        private class HhInstitutionItem
        {
            [JsonPropertyName("text")]
            public string? Text { get; set; }
        }
    }
}
