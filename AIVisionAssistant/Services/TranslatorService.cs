using System.Text;
using System.Text.Json;

namespace AIVisionAssistant.Services;

public class TranslatorService
{
    private readonly string _key;
    private readonly string _endpoint;
    private readonly string _region;
    private readonly HttpClient _httpClient;

    public TranslatorService(string key, string endpoint, string region)
    {
        _key = key;
        _endpoint = endpoint;
        _region = region;
        _httpClient = new HttpClient();
    }

    public async Task<string> TranslateToUkrainianAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "Немає тексту для перекладу.";

        string route = "/translate?api-version=3.0&to=uk";
        string url = _endpoint.TrimEnd('/') + route;

        var body = new object[]
        {
            new { Text = text }
        };

        string requestBody = JsonSerializer.Serialize(body);

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");

        request.Headers.Add("Ocp-Apim-Subscription-Key", _key);
        request.Headers.Add("Ocp-Apim-Subscription-Region", _region);

        using var response = await _httpClient.SendAsync(request);
        string responseBody = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            return $"Помилка перекладу: {response.StatusCode}. {responseBody}";
        }

        using var document = JsonDocument.Parse(responseBody);

        var translatedText = document.RootElement[0]
            .GetProperty("translations")[0]
            .GetProperty("text")
            .GetString();

        return translatedText ?? text;
    }
}