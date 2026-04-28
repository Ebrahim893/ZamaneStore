using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace ZamaneStore.Services
{
    // 1. هنا تعريف الـ Service
    public class UmamiService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;

        public UmamiService(HttpClient httpClient, IConfiguration config)
        {
            _httpClient = httpClient;
            _config = config;
            _httpClient.BaseAddress = new Uri("https://cloud.umami.is/api/");
        }

        public async Task<UmamiStats?> GetStatsAsync()
        {
            var apiKey = _config["Umami:ApiKey"];
            var websiteId = _config["Umami:WebsiteId"];
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            var response = await _httpClient.GetAsync($"websites/{websiteId}/stats");
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<UmamiStats>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            return null;
        }

        public async Task<List<MetricItem>> GetMetricsAsync(string type)
        {
            var apiKey = _config["Umami:ApiKey"];
            var websiteId = _config["Umami:WebsiteId"];
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            var response = await _httpClient.GetAsync($"websites/{websiteId}/metrics?type={type}");
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<List<MetricItem>>(content, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new List<MetricItem>();
            }
            return new List<MetricItem>();
        }
    }

    // 2. هنا الـ Models (موجودين في نفس الملف عشان التنظيم)
    public class UmamiStats
    {
        public StatsData pageviews { get; set; }
        public StatsData visits { get; set; }
        public StatsData bounces { get; set; }
        public StatsData totaltime { get; set; }
    }

    public class StatsData
    {
        public int value { get; set; }
        public int change { get; set; }
    }

    public class MetricItem
    {
        public string x { get; set; }
        public int y { get; set; }
    }
}